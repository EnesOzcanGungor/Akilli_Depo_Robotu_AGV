using System.Diagnostics;
using System.Runtime.InteropServices;
using AgvSimulator.Core.DataStructures;
using AgvSimulator.Core.Models;

namespace AgvSimulator.Core.Algorithms.Pathfinding;

internal sealed class PathfinderWorkspace
{
    public int[] Dist = [];
    public bool[] Closed = [];
    public int[] ParentPlusOne = [];
    public readonly BinaryMinHeap<PathfinderCore.PathNode, PathfinderCore.PathNodeComparer> Heap =
        new(default(PathfinderCore.PathNodeComparer), 256);

    public void EnsureCapacity(int totalCells)
    {
        if (Dist.Length < totalCells)
        {
            Dist = new int[totalCells];
            Closed = new bool[totalCells];
            ParentPlusOne = new int[totalCells];
        }

        Array.Fill(Dist, int.MaxValue, 0, totalCells);
        Array.Clear(Closed, 0, totalCells);
        Array.Clear(ParentPlusOne, 0, totalCells);
        Heap.Clear();
    }
}

/// <summary>
/// Dijkstra ve A* Search algoritmalarının paylaştığı tek boyutlu (1D düz indeksli) yüksek performanslı arama motoru.
/// İki algoritma arasındaki tek fark sezgisel maliyet h(n) (Dijkstra için 0, A* için Manhattan mesafesi) ve f(n) eşitliğinde h(n) önceliğidir.
/// </summary>
internal static class PathfinderCore
{
    internal readonly record struct PathNode(int Index, int GCost, int HCost)
    {
        public int FCost => GCost + HCost;
    }

    internal readonly struct PathNodeComparer : IComparer<PathNode>
    {
        public int Compare(PathNode a, PathNode b)
        {
            int fCmp = a.FCost.CompareTo(b.FCost);
            return fCmp != 0 ? fCmp : a.HCost.CompareTo(b.HCost);
        }
    }

    private static readonly int[] DRow = [-1, 1, 0, 0];
    private static readonly int[] DCol = [0, 0, -1, 1];

    public static PathResult FindShortestPath(
        WarehouseGrid grid,
        GridCoordinate start,
        GridCoordinate goal,
        bool useAStar,
        string algorithmName,
        PathfinderWorkspace? workspace = null)
    {
        ArgumentNullException.ThrowIfNull(grid);

        long allocBefore = GC.GetAllocatedBytesForCurrentThread();
        long startTs = Stopwatch.GetTimestamp();

        if (!grid.IsWalkable(start, start, goal) || !grid.IsWalkable(goal, start, goal))
        {
            return new PathResult
            {
                AlgorithmName = algorithmName,
                Found = false,
                ElapsedMilliseconds = Stopwatch.GetElapsedTime(startTs).TotalMilliseconds,
                AllocatedBytes = Math.Max(0, GC.GetAllocatedBytesForCurrentThread() - allocBefore)
            };
        }

        int rows = grid.Rows;
        int cols = grid.Cols;
        int totalCells = checked(rows * cols);
        int startIdx = start.Row * cols + start.Col;
        int goalIdx = goal.Row * cols + goal.Col;

        int[] dist;
        bool[] closed;
        int[] parentPlusOne;
        BinaryMinHeap<PathNode, PathNodeComparer> heap;

        if (workspace is not null)
        {
            workspace.EnsureCapacity(totalCells);
            dist = workspace.Dist;
            closed = workspace.Closed;
            parentPlusOne = workspace.ParentPlusOne;
            heap = workspace.Heap;
        }
        else
        {
            dist = new int[totalCells];
            Array.Fill(dist, int.MaxValue);
            closed = new bool[totalCells];
            parentPlusOne = new int[totalCells];
            heap = new BinaryMinHeap<PathNode, PathNodeComparer>(default(PathNodeComparer), Math.Clamp(rows + cols, 64, 1024));
        }

        ReadOnlySpan<CellType> cells = MemoryMarshal.CreateReadOnlySpan(ref grid.Cells[0, 0], totalCells);
        int initialVisitCap = Math.Clamp(start.ManhattanDistance(goal) * 2, 64, 1024);
        var visitedOrder = new List<GridCoordinate>(initialVisitCap);

        int heapOps = 0;
        int initialH = useAStar ? start.ManhattanDistance(goal) : 0;

        dist[startIdx] = 0;
        heap.Push(new PathNode(startIdx, 0, initialH));
        heapOps++;

        bool found = false;

        while (!heap.IsEmpty)
        {
            PathNode current = heap.Pop();
            heapOps++;

            int idx = current.Index;
            if (closed[idx])
            {
                continue;
            }

            closed[idx] = true;
            int r = idx / cols;
            int c = idx - r * cols;
            visitedOrder.Add(new GridCoordinate(r, c));

            if (idx == goalIdx)
            {
                found = true;
                break;
            }

            CellType currentCell = cells[idx];

            for (int dir = 0; dir < 4; dir++)
            {
                int nr = r + DRow[dir];
                int nc = c + DCol[dir];
                if ((uint)nr >= (uint)rows || (uint)nc >= (uint)cols)
                {
                    continue;
                }

                int nIdx = nr * cols + nc;
                if (closed[nIdx])
                {
                    continue;
                }

                CellType nextCell = cells[nIdx];
                if (nextCell == CellType.Obstacle)
                {
                    continue;
                }

                if (nextCell == CellType.Shelf)
                {
                    // Ara raf geçişi yasaktır; bitişik raftan rafa doğrudan atlamaya da izin verilmez
                    if (nIdx != goalIdx && nIdx != startIdx)
                    {
                        continue;
                    }
                    if (currentCell == CellType.Shelf && nIdx != idx)
                    {
                        continue;
                    }
                }

                int stepCost = WarehouseGrid.GetTraversalCostRaw(nextCell);
                if (stepCost == int.MaxValue)
                {
                    continue;
                }

                int newG = current.GCost + stepCost;
                if (newG < dist[nIdx])
                {
                    dist[nIdx] = newG;
                    parentPlusOne[nIdx] = idx + 1;
                    int h = useAStar ? Math.Abs(nr - goal.Row) + Math.Abs(nc - goal.Col) : 0;
                    heap.Push(new PathNode(nIdx, newG, h));
                    heapOps++;
                }
            }
        }

        List<GridCoordinate> path = found
            ? ReconstructPath(startIdx, goalIdx, cols, parentPlusOne)
            : [];

        double elapsedMs = Stopwatch.GetElapsedTime(startTs).TotalMilliseconds;
        long allocAfter = GC.GetAllocatedBytesForCurrentThread();

        return new PathResult
        {
            AlgorithmName = algorithmName,
            Found = found,
            TotalCost = found ? dist[goalIdx] : 0,
            PathStepCount = path.Count > 0 ? path.Count - 1 : 0,
            Path = path,
            VisitedOrder = visitedOrder,
            VisitedNodeCount = visitedOrder.Count,
            HeapOperations = heapOps,
            ElapsedMilliseconds = elapsedMs,
            AllocatedBytes = Math.Max(0, allocAfter - allocBefore)
        };
    }

    private static List<GridCoordinate> ReconstructPath(int startIdx, int goalIdx, int cols, int[] parentPlusOne)
    {
        var path = new List<GridCoordinate>();
        int curr = goalIdx;
        while (true)
        {
            int r = curr / cols;
            int c = curr - r * cols;
            path.Add(new GridCoordinate(r, c));

            if (curr == startIdx)
            {
                break;
            }

            int pPlusOne = parentPlusOne[curr];
            if (pPlusOne == 0)
            {
                return [];
            }

            curr = pPlusOne - 1;
        }

        path.Reverse();
        return path;
    }
}
