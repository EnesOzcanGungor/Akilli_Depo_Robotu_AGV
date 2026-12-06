using AgvSimulator.Core.Models;

namespace AgvSimulator.Core.Algorithms.Pathfinding;

/// <summary>
/// Robotun şarj istasyonundan başlayıp sepetteki tüm ürün raflarına uğrayarak
/// teslimat noktasına ulaştığı çok duraklı toplama turunu planlar.
/// </summary>
public static class MultiStopTourPlanner
{
    public static PathResult PlanFullTour(
        WarehouseGrid grid,
        IReadOnlyList<OrderItem> basketItems,
        bool useAStar)
    {
        ArgumentNullException.ThrowIfNull(grid);
        ArgumentNullException.ThrowIfNull(basketItems);

        List<GridCoordinate> orderedStops = BuildGreedyNearestStopSequence(grid.Start, basketItems);
        var tourTargets = new List<GridCoordinate>(orderedStops.Count + 1);
        tourTargets.AddRange(orderedStops);
        tourTargets.Add(grid.Goal);

        var combinedPath = new List<GridCoordinate>();
        var combinedVisited = new List<GridCoordinate>();
        int totalCost = 0;
        int totalHeapOps = 0;
        double totalMs = 0.0;
        long totalAlloc = 0;

        GridCoordinate current = grid.Start;
        bool allFound = true;

        for (int i = 0; i < tourTargets.Count; i++)
        {
            GridCoordinate nextStop = tourTargets[i];
            if (current == nextStop)
            {
                continue;
            }

            PathResult leg = useAStar
                ? AStarPathfinder.FindShortestPath(grid, current, nextStop)
                : DijkstraPathfinder.FindShortestPath(grid, current, nextStop);

            totalMs += leg.ElapsedMilliseconds;
            totalAlloc += leg.AllocatedBytes;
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

        return new PathResult
        {
            AlgorithmName = useAStar ? "A* Search (Tam Tur)" : "Dijkstra (Tam Tur)",
            Found = allFound,
            TotalCost = allFound ? totalCost : 0,
            PathStepCount = combinedPath.Count > 0 ? combinedPath.Count - 1 : 0,
            Path = combinedPath,
            VisitedOrder = combinedVisited,
            VisitedNodeCount = combinedVisited.Count,
            HeapOperations = totalHeapOps,
            ElapsedMilliseconds = totalMs,
            AllocatedBytes = totalAlloc,
            OrderedStops = orderedStops
        };
    }

    private static List<GridCoordinate> BuildGreedyNearestStopSequence(
        GridCoordinate origin,
        IReadOnlyList<OrderItem> basketItems)
    {
        var remaining = new List<GridCoordinate>(basketItems.Count);
        for (int i = 0; i < basketItems.Count; i++)
        {
            GridCoordinate loc = basketItems[i].ShelfLocation;
            bool exists = false;
            for (int j = 0; j < remaining.Count; j++)
            {
                if (remaining[j] == loc)
                {
                    exists = true;
                    break;
                }
            }

            if (!exists)
            {
                remaining.Add(loc);
            }
        }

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
}
