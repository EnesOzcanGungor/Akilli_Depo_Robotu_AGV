using AgvSimulator.Core.Models;

namespace AgvSimulator.Core.Algorithms.Pathfinding;

/// <summary>
/// Manhattan sezgiseli (admissible + consistent) kullanan A* Search rota bulma algoritması.
/// f(n) = g(n) + h(n) eşitliğinde daha düşük h(n) değerine öncelik vererek hedefe odaklanır.
/// Zaman Karmaşıklığı: O((V + E) log V) en kötü durum (sezgiselle çok daha az düğüm) | Bellek: O(V)
/// </summary>
public static class AStarPathfinder
{
    public static PathResult FindShortestPath(WarehouseGrid grid, GridCoordinate start, GridCoordinate goal) =>
        PathfinderCore.FindShortestPath(grid, start, goal, useAStar: true, "A* Search");
}
