using AgvSimulator.Core.Algorithms.Packing;

namespace AgvSimulator.Core.Models;

/// <summary>
/// Tek bir veri ölçeğindeki (örn. 100, 1.000, 5.000, 10.000, 50.000) deney ölçümü.
/// </summary>
public sealed class BenchmarkScaleEntry
{
    public int ScaleN { get; init; }
    public int GridRows { get; init; }
    public int GridCols { get; init; }
    public int GridCellCount => GridRows * GridCols;

    // Sıralama (Merge Sort vs Quick Sort)
    public double MergeSortMs { get; init; }
    public long MergeSortComparisons { get; init; }
    public long MergeSortWrites { get; init; }
    public long MergeSortMemoryKb { get; init; }

    public double QuickSortMs { get; init; }
    public long QuickSortComparisons { get; init; }
    public long QuickSortWrites { get; init; }
    public long QuickSortMemoryKb { get; init; }

    // Yükleme (0/1 Knapsack DP vs Greedy vs FFD)
    public double KnapsackDpMs { get; init; }
    public long KnapsackDpMemoryKb { get; init; }
    public int KnapsackDpPriority { get; init; }

    public double GreedyDensityMs { get; init; }
    public long GreedyDensityMemoryKb { get; init; }
    public int GreedyDensityPriority { get; init; }
    public double GreedyDensityGapPercent { get; init; }

    public double GreedyFfdMs { get; init; }
    public long GreedyFfdMemoryKb { get; init; }
    public int GreedyFfdFirstBinPriority { get; init; }
    public double GreedyFfdFirstBinGapPercent { get; init; }
    public int GreedyFfdTotalBins { get; init; }
    public int TheoreticalMinBins { get; init; }

    // Rota (Dijkstra vs A*)
    public double DijkstraMs { get; init; }
    public long DijkstraMemoryKb { get; init; }
    public int DijkstraVisitedNodes { get; init; }
    public int DijkstraCost { get; init; }

    public double AStarMs { get; init; }
    public long AStarMemoryKb { get; init; }
    public int AStarVisitedNodes { get; init; }
    public int AStarCost { get; init; }

    public double AStarNodeReductionPercent => DijkstraVisitedNodes > 0
        ? Math.Round((DijkstraVisitedNodes - AStarVisitedNodes) * 100.0 / DijkstraVisitedNodes, 2)
        : 0.0;

    public bool PathCostsMatch => DijkstraCost == AStarCost;
}

/// <summary>
/// Çok ölçekli performans analiz raporu.
/// </summary>
public sealed class BenchmarkReport
{
    public DateTime GeneratedAt { get; init; } = DateTime.Now;
    public int BasketCapacity { get; init; }
    public CapacityMode Mode { get; init; }
    public List<BenchmarkScaleEntry> Entries { get; init; } = [];
}

/// <summary>
/// Benchmark yürütülürken arayüze ilerleme bildirimi taşır.
/// </summary>
public readonly record struct BenchmarkProgress(int CompletedScales, int TotalScales, string StatusText);
