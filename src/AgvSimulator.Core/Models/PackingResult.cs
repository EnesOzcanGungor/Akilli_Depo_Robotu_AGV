using AgvSimulator.Core.Algorithms.Packing;

namespace AgvSimulator.Core.Models;

/// <summary>
/// Tek bir robot sepetini / taşıma kutusunu temsil eder.
/// </summary>
public sealed class BinContainer
{
    public int BinIndex { get; init; }
    public int Capacity { get; init; }
    public int UsedCapacity { get; set; }
    public int TotalPriority { get; set; }
    public List<OrderItem> Items { get; init; } = [];

    public double FillPercentage => Capacity > 0 ? Math.Round(UsedCapacity * 100.0 / Capacity, 1) : 0.0;
}

/// <summary>
/// 0/1 Knapsack DP veya Greedy / FFD sepet yükleme sonucunu ve kıyaslama metriklerini tutar.
/// </summary>
public sealed class PackingResult
{
    public string AlgorithmName { get; init; } = string.Empty;
    public CapacityMode Mode { get; init; }
    public int BasketCapacity { get; init; }
    public List<OrderItem> SelectedItems { get; init; } = [];
    public int TotalPriority { get; init; }
    public int UsedCapacity { get; init; }
    public List<BinContainer> AllBins { get; init; } = [];
    public int TheoreticalMinBins { get; init; }
    public double OptimalityGapPercent { get; internal set; }
    public double ElapsedMilliseconds { get; init; }
    public long AllocatedBytes { get; init; }

    public double FillPercentage => BasketCapacity > 0
        ? Math.Round(UsedCapacity * 100.0 / BasketCapacity, 1)
        : 0.0;
}
