namespace AgvSimulator.Core.Models;

/// <summary>
/// Dijkstra veya A* Search rota bulma sonucunu ve metriklerini tutar.
/// </summary>
public sealed class PathResult
{
    public string AlgorithmName { get; init; } = string.Empty;
    public bool Found { get; init; }
    public int TotalCost { get; init; }
    public int PathStepCount { get; init; }
    public List<GridCoordinate> Path { get; init; } = [];
    public List<GridCoordinate> VisitedOrder { get; init; } = [];
    public int VisitedNodeCount { get; init; }
    public int HeapOperations { get; init; }
    public double ElapsedMilliseconds { get; init; }
    public long AllocatedBytes { get; init; }
    public List<GridCoordinate> OrderedStops { get; init; } = [];
}
