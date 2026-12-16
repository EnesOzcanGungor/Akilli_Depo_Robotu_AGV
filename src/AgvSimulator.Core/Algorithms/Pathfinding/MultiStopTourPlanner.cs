using System.Diagnostics;
using AgvSimulator.Core.Models;

namespace AgvSimulator.Core.Algorithms.Pathfinding;

/// <summary>
/// Robotun şarj istasyonundan başlayıp sepetteki tüm ürün raflarına uğrayarak
/// teslimat noktasına ulaştığı çok duraklı toplama turunu planlar.
/// Küçük durak sayılarında (K <= 12) Held-Karp DP ile gerçek ağırlıklı ızgara maliyeti üzerinde
/// kesin optimal sıra veya büyük K için Manhattan En Yakın Komşu sezgisi sunar.
/// </summary>
public static class MultiStopTourPlanner
{
    public const int MaxHeldKarpStops = 12;

    public static PathResult PlanFullTour(
        WarehouseGrid grid,
        IReadOnlyList<OrderItem> basketItems,
        bool useAStar) =>
        PlanFullTour(grid, basketItems, useAStar, useHeldKarp: false);

    public static PathResult PlanFullTour(
        WarehouseGrid grid,
        IReadOnlyList<OrderItem> basketItems,
        bool useAStar,
        bool useHeldKarp)
    {
        ArgumentNullException.ThrowIfNull(grid);
        ArgumentNullException.ThrowIfNull(basketItems);

        long allocBefore = GC.GetAllocatedBytesForCurrentThread();
        long startTs = Stopwatch.GetTimestamp();

        var workspace = new PathfinderWorkspace();
        List<GridCoordinate> uniqueStops = ExtractUniqueStops(basketItems);

        bool appliedHeldKarp = useHeldKarp && uniqueStops.Count > 1 && uniqueStops.Count <= MaxHeldKarpStops;
        List<GridCoordinate> orderedStops = appliedHeldKarp
            ? BuildHeldKarpStopSequence(grid, uniqueStops, useAStar, workspace)
            : BuildGreedyNearestStopSequence(grid.Start, uniqueStops);

        var tourTargets = new List<GridCoordinate>(orderedStops.Count + 1);
        tourTargets.AddRange(orderedStops);
        tourTargets.Add(grid.Goal);

        var combinedPath = new List<GridCoordinate>();
        var combinedVisited = new List<GridCoordinate>();
        int totalCost = 0;
        int totalHeapOps = 0;

        GridCoordinate current = grid.Start;
        bool allFound = true;
        string algoTitle = appliedHeldKarp
            ? (useAStar ? "A* + Held-Karp DP (Optimal Tur)" : "Dijkstra + Held-Karp DP (Optimal Tur)")
            : (useAStar ? "A* Search (Tam Tur)" : "Dijkstra (Tam Tur)");

        for (int i = 0; i < tourTargets.Count; i++)
        {
            GridCoordinate nextStop = tourTargets[i];
            if (current == nextStop)
            {
                continue;
            }

            PathResult leg = PathfinderCore.FindShortestPath(
                grid,
                current,
                nextStop,
                useAStar,
                algoTitle,
                workspace);

            totalHeapOps += leg.HeapOperations;
            combinedVisited.AddRange(leg.VisitedOrder);

            if (!leg.Found)
            {
                allFound = false;
                break;
            }

            totalCost += leg.TotalCost;

            int startIdx = combinedPath.Count == 0 ? 0 : 1;
            for (int p = startIdx; p < leg.Path.Count; p++)
            {
                combinedPath.Add(leg.Path[p]);
            }

            current = nextStop;
        }

        if (!allFound)
        {
            combinedPath.Clear();
        }

        double elapsedMs = Stopwatch.GetElapsedTime(startTs).TotalMilliseconds;
        long allocAfter = GC.GetAllocatedBytesForCurrentThread();

        return new PathResult
        {
            AlgorithmName = algoTitle,
            Found = allFound,
            TotalCost = allFound ? totalCost : 0,
            PathStepCount = combinedPath.Count > 0 ? combinedPath.Count - 1 : 0,
            Path = combinedPath,
            VisitedOrder = combinedVisited,
            VisitedNodeCount = combinedVisited.Count,
            HeapOperations = totalHeapOps,
            ElapsedMilliseconds = elapsedMs,
            AllocatedBytes = Math.Max(0, allocAfter - allocBefore),
            OrderedStops = orderedStops
        };
    }

    private static List<GridCoordinate> ExtractUniqueStops(IReadOnlyList<OrderItem> basketItems)
    {
        var stops = new List<GridCoordinate>(basketItems.Count);
        for (int i = 0; i < basketItems.Count; i++)
        {
            GridCoordinate loc = basketItems[i].ShelfLocation;
            if (!stops.Contains(loc))
            {
                stops.Add(loc);
            }
        }
        return stops;
    }

    private static List<GridCoordinate> BuildGreedyNearestStopSequence(
        GridCoordinate origin,
        List<GridCoordinate> uniqueStops)
    {
        var remaining = new List<GridCoordinate>(uniqueStops);
        var ordered = new List<GridCoordinate>(remaining.Count);
        GridCoordinate current = origin;

        while (remaining.Count > 0)
        {
            int bestIdx = 0;
            int bestDist = current.ManhattanDistance(remaining[0]);

            for (int i = 1; i < remaining.Count; i++)
            {
                int d = current.ManhattanDistance(remaining[i]);
                if (d < bestDist)
                {
                    bestDist = d;
                    bestIdx = i;
                }
            }

            GridCoordinate chosen = remaining[bestIdx];
            ordered.Add(chosen);
            remaining.RemoveAt(bestIdx);
            current = chosen;
        }

        return ordered;
    }

    /// <summary>
    /// Gerçek ağırlıklı ızgara maliyetleri üzerinde Held-Karp Bitmask DP (O(K² · 2^K)) ile
    /// Start -> K raf -> Goal açık uçlu gezgin satıcı (TSP) turunun kesin minimum maliyetli sırasını bulur.
    /// </summary>
    private static List<GridCoordinate> BuildHeldKarpStopSequence(
        WarehouseGrid grid,
        List<GridCoordinate> stops,
        bool useAStar,
        PathfinderWorkspace workspace)
    {
        int k = stops.Count;
        int[] startToStop = new int[k];
        int[] stopToGoal = new int[k];
        int[,] pairCost = new int[k, k];
        const int inf = int.MaxValue / 4;

        for (int i = 0; i < k; i++)
        {
            PathResult sLeg = PathfinderCore.FindShortestPath(grid, grid.Start, stops[i], useAStar, "HK", workspace);
            startToStop[i] = sLeg.Found ? sLeg.TotalCost : inf;

            PathResult gLeg = PathfinderCore.FindShortestPath(grid, stops[i], grid.Goal, useAStar, "HK", workspace);
            stopToGoal[i] = gLeg.Found ? gLeg.TotalCost : inf;

            for (int j = 0; j < k; j++)
            {
                if (i == j)
                {
                    pairCost[i, j] = 0;
                    continue;
                }

                PathResult pLeg = PathfinderCore.FindShortestPath(grid, stops[i], stops[j], useAStar, "HK", workspace);
                pairCost[i, j] = pLeg.Found ? pLeg.TotalCost : inf;
            }
        }

        int maskCount = 1 << k;
        int[,] dp = new int[maskCount, k];
        int[,] parent = new int[maskCount, k];
        for (int m = 0; m < maskCount; m++)
        {
            for (int i = 0; i < k; i++)
            {
                dp[m, i] = inf;
                parent[m, i] = -1;
            }
        }

        for (int i = 0; i < k; i++)
        {
            dp[1 << i, i] = startToStop[i];
        }

        for (int mask = 1; mask < maskCount; mask++)
        {
            for (int last = 0; last < k; last++)
            {
                if ((mask & (1 << last)) == 0 || dp[mask, last] >= inf)
                {
                    continue;
                }

                int currCost = dp[mask, last];
                for (int next = 0; next < k; next++)
                {
                    if ((mask & (1 << next)) != 0 || pairCost[last, next] >= inf)
                    {
                        continue;
                    }

                    int nextMask = mask | (1 << next);
                    int cand = currCost + pairCost[last, next];
                    if (cand < dp[nextMask, next])
                    {
                        dp[nextMask, next] = cand;
                        parent[nextMask, next] = last;
                    }
                }
            }
        }

        int fullMask = maskCount - 1;
        int bestLast = -1;
        int bestTotal = inf;
        for (int last = 0; last < k; last++)
        {
            int cand = dp[fullMask, last] + stopToGoal[last];
            if (cand < bestTotal)
            {
                bestTotal = cand;
                bestLast = last;
            }
        }

        if (bestLast < 0 || bestTotal >= inf)
        {
            return BuildGreedyNearestStopSequence(grid.Start, stops);
        }

        var ordered = new GridCoordinate[k];
        int curMask = fullMask;
        int curNode = bestLast;
        for (int pos = k - 1; pos >= 0; pos--)
        {
            ordered[pos] = stops[curNode];
            int prev = parent[curMask, curNode];
            curMask ^= 1 << curNode;
            curNode = prev;
        }

        return [.. ordered];
    }
}
