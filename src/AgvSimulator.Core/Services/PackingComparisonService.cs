using AgvSimulator.Core.Algorithms.Packing;
using AgvSimulator.Core.Models;

namespace AgvSimulator.Core.Services;

/// <summary>
/// Tek sepet 0/1 Knapsack DP ile açgözlü (Greedy Yoğunluk ve FFD Bin Packing) çözücülerini
/// aynı sipariş havuzu üzerinde karşılaştırarak optimalite farklarını hesaplar.
/// </summary>
public static class PackingComparisonService
{
    public static (PackingResult Dp, PackingResult GreedyDensity, PackingResult GreedyFfd) ComputeComparison(
        IReadOnlyList<OrderItem> items,
        int capacity,
        CapacityMode mode)
    {
        PackingResult dp = KnapsackDpSolver.SolveSingleBasket(items, capacity, mode);
        PackingResult density = GreedyPackingSolver.SolveGreedyDensitySingleBasket(items, capacity, mode);
        PackingResult ffd = GreedyPackingSolver.SolveFirstFitDecreasing(items, capacity, mode);

        dp.OptimalityGapPercent = 0.0;
        density.OptimalityGapPercent = ComputeGapPercent(dp.TotalPriority, density.TotalPriority);
        ffd.OptimalityGapPercent = ComputeGapPercent(dp.TotalPriority, ffd.TotalPriority);

        return (dp, density, ffd);
    }

    private static double ComputeGapPercent(int optimalPriority, int actualPriority)
    {
        if (optimalPriority <= 0)
        {
            return 0.0;
        }

        double gap = (optimalPriority - actualPriority) * 100.0 / optimalPriority;
        return Math.Round(Math.Max(0.0, gap), 2);
    }
}
