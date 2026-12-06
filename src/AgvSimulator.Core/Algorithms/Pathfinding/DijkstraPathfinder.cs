using AgvSimulator.Core.Models;

namespace AgvSimulator.Core.Algorithms.Pathfinding;

/// <summary>
/// Ağırlıklı 2D depo ızgarasında en düşük maliyetli rotayı bulan Dijkstra Graf Algoritması.
/// Zaman Karmaşıklığı: O((V + E) log V) | Bellek Karmaşıklığı: O(V)
/// </summary>
public static class DijkstraPathfinder
{
    public static PathResult FindShortestPath(WarehouseGrid grid, GridCoordinate start, GridCoordinate goal) =>
        PathfinderCore.FindShortestPath(grid, start, goal, useAStar: false, "Dijkstra");
}
