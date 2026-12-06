using System.Diagnostics;
using System.Numerics;
using AgvSimulator.Core.Algorithms.Sorting;
using AgvSimulator.Core.Models;

namespace AgvSimulator.Core.Algorithms.Packing;

/// <summary>
/// Açgözlü (Greedy) sepet yükleme algoritmaları:
/// 1) Öncelik/Yük Yoğunluğu (Greedy Density) - Tek sepet hızlı seçimi
/// 2) First-Fit Decreasing (FFD) Bin Packing - Max-Segment-Tree ile O(N log B) hızında tüm ürünleri kutulara böler.
/// Tüm sıralamalar sıfırdan yazılmış MergeSortEngine ile yapılır.
/// </summary>
public static class GreedyPackingSolver
{
    private static readonly Comparison<OrderItem> DensityCompareWeight = (a, b) => CompareDensity(a, b, CapacityMode.WeightKg);
    private static readonly Comparison<OrderItem> DensityCompareVolume = (a, b) => CompareDensity(a, b, CapacityMode.VolumeDesi);
    private static readonly Comparison<OrderItem> DensityCompareCombined = (a, b) => CompareDensity(a, b, CapacityMode.CombinedUnit);

    private static readonly Comparison<OrderItem> FfdCompareWeight = (a, b) => CompareFfd(a, b, CapacityMode.WeightKg);
    private static readonly Comparison<OrderItem> FfdCompareVolume = (a, b) => CompareFfd(a, b, CapacityMode.VolumeDesi);
    private static readonly Comparison<OrderItem> FfdCompareCombined = (a, b) => CompareFfd(a, b, CapacityMode.CombinedUnit);

    public static PackingResult SolveGreedyDensitySingleBasket(
        IReadOnlyList<OrderItem> items,
        int capacity,
        CapacityMode mode)
    {
        ArgumentNullException.ThrowIfNull(items);
        if (capacity < 0)
        {
            throw new ArgumentOutOfRangeException(nameof(capacity), "Sepet kapasitesi negatif olamaz.");
        }

        long allocBefore = GC.GetAllocatedBytesForCurrentThread();
        long startTs = Stopwatch.GetTimestamp();

        if (items.Count == 0 || capacity == 0)
        {
            return PackingHelpers.CreateEmptyResult(
                "Greedy (Öncelik/Yük)",
                mode,
                capacity,
                Stopwatch.GetElapsedTime(startTs).TotalMilliseconds,
                Math.Max(0, GC.GetAllocatedBytesForCurrentThread() - allocBefore));
        }

        int wMax = capacity;
        OrderItem[] sorted = PackingHelpers.CopyItems(items);
        MergeSortEngine.Sort(sorted, GetDensityComparison(mode), out _, out _);

        var selected = new List<OrderItem>();
        int usedCap = 0;
        int totalPriority = 0;
        long totalValidInputCost = 0;

        for (int i = 0; i < sorted.Length; i++)
        {
            OrderItem item = sorted[i];
            int cost = item.GetCapacityCost(mode);
            if (cost > wMax)
            {
                continue;
            }

            totalValidInputCost += cost;
            if (cost <= wMax - usedCap)
            {
                selected.Add(item);
                usedCap += cost;
                totalPriority += item.PriorityScore;
            }
        }

        double elapsedMs = Stopwatch.GetElapsedTime(startTs).TotalMilliseconds;
        long allocAfter = GC.GetAllocatedBytesForCurrentThread();

        return new PackingResult
        {
            AlgorithmName = "Greedy (Öncelik/Yük)",
            Mode = mode,
            BasketCapacity = wMax,
            SelectedItems = selected,
            TotalPriority = totalPriority,
            UsedCapacity = usedCap,
            AllBins = PackingHelpers.WrapSingleBasket(wMax, usedCap, totalPriority, selected),
            TheoreticalMinBins = PackingHelpers.ComputeTheoreticalMinBins(totalValidInputCost, wMax),
            ElapsedMilliseconds = elapsedMs,
            AllocatedBytes = Math.Max(0, allocAfter - allocBefore)
        };
    }

    /// <summary>
    /// First-Fit Decreasing (FFD) Bin Packing:
    /// Ürünleri büyükten küçüğe sıralar ve Max-Segment-Tree kullanarak en küçük indeksli uygun kutuyu O(log B) sürede bulur.
    /// Toplam Zaman Karmaşıklığı: O(N log N + N log B)
    /// </summary>
    public static PackingResult SolveFirstFitDecreasing(
        IReadOnlyList<OrderItem> items,
        int capacity,
        CapacityMode mode)
    {
        ArgumentNullException.ThrowIfNull(items);
        if (capacity < 0)
        {
            throw new ArgumentOutOfRangeException(nameof(capacity), "Sepet kapasitesi negatif olamaz.");
        }

        long allocBefore = GC.GetAllocatedBytesForCurrentThread();
        long startTs = Stopwatch.GetTimestamp();

        if (items.Count == 0 || capacity == 0)
        {
            return PackingHelpers.CreateEmptyResult(
                "Greedy FFD (Bin Packing)",
                mode,
                capacity,
                Stopwatch.GetElapsedTime(startTs).TotalMilliseconds,
                Math.Max(0, GC.GetAllocatedBytesForCurrentThread() - allocBefore));
        }

        int wMax = capacity;
        OrderItem[] sorted = PackingHelpers.CopyItems(items);
        MergeSortEngine.Sort(sorted, GetFfdComparison(mode), out _, out _);

        int leafCount = (int)BitOperations.RoundUpToPowerOf2((uint)sorted.Length);
        int[] maxRemTree = new int[leafCount << 1];

        var bins = new List<BinContainer>();
        long totalValidInputCost = 0;

        for (int i = 0; i < sorted.Length; i++)
        {
            OrderItem item = sorted[i];
            int cost = item.GetCapacityCost(mode);
            if (cost > wMax)
            {
                continue;
            }

            totalValidInputCost += cost;

            int targetBinIdx = FindFirstFitBin(maxRemTree, leafCount, cost);
            if (targetBinIdx >= 0 && targetBinIdx < bins.Count)
            {
                BinContainer bin = bins[targetBinIdx];
                bin.Items.Add(item);
                bin.UsedCapacity += cost;
                bin.TotalPriority += item.PriorityScore;
                UpdateBinRemaining(maxRemTree, leafCount, targetBinIdx, bin.Capacity - bin.UsedCapacity);
            }
            else
            {
                int newIdx = bins.Count;
                var newBin = new BinContainer
                {
                    BinIndex = newIdx + 1,
                    Capacity = wMax,
                    UsedCapacity = cost,
                    TotalPriority = item.PriorityScore
                };
                newBin.Items.Add(item);
                bins.Add(newBin);
                UpdateBinRemaining(maxRemTree, leafCount, newIdx, wMax - cost);
            }
        }

        BinContainer? firstBin = bins.Count > 0 ? bins[0] : null;
        double elapsedMs = Stopwatch.GetElapsedTime(startTs).TotalMilliseconds;
        long allocAfter = GC.GetAllocatedBytesForCurrentThread();

        return new PackingResult
        {
            AlgorithmName = "Greedy FFD (Bin Packing)",
            Mode = mode,
            BasketCapacity = wMax,
            SelectedItems = firstBin is not null ? new List<OrderItem>(firstBin.Items) : [],
            TotalPriority = firstBin?.TotalPriority ?? 0,
            UsedCapacity = firstBin?.UsedCapacity ?? 0,
            AllBins = bins,
            TheoreticalMinBins = PackingHelpers.ComputeTheoreticalMinBins(totalValidInputCost, wMax),
            ElapsedMilliseconds = elapsedMs,
            AllocatedBytes = Math.Max(0, allocAfter - allocBefore)
        };
    }

    public static (PackingResult Dp, PackingResult GreedyDensity, PackingResult GreedyFfd) ComputeComparison(
        IReadOnlyList<OrderItem> items,
        int capacity,
        CapacityMode mode)
    {
        PackingResult dp = KnapsackDpSolver.SolveSingleBasket(items, capacity, mode);
        PackingResult density = SolveGreedyDensitySingleBasket(items, capacity, mode);
        PackingResult ffd = SolveFirstFitDecreasing(items, capacity, mode);

        dp.OptimalityGapPercent = 0.0;
        density.OptimalityGapPercent = ComputeGapPercent(dp.TotalPriority, density.TotalPriority);
        ffd.OptimalityGapPercent = ComputeGapPercent(dp.TotalPriority, ffd.TotalPriority);

        return (dp, density, ffd);
    }

    /// <summary>
    /// Doğrusal First-Fit taramasıyla birebir aynı ilk (en küçük indeksli) uygun kutuyu bulur;
    /// Max-Segment-Tree sol-öncelikli inişi sayesinde her sorguda O(log B) zamanda çalışır.
    /// </summary>
    private static int FindFirstFitBin(int[] maxRemTree, int leafCount, int required)
    {
        if (maxRemTree[1] < required)
        {
            return -1;
        }

        int node = 1;
        while (node < leafCount)
        {
            int left = node << 1;
            node = maxRemTree[left] >= required ? left : left + 1;
        }

        return node - leafCount;
    }

    private static void UpdateBinRemaining(int[] maxRemTree, int leafCount, int binIdx, int remaining)
    {
        int node = leafCount + binIdx;
        maxRemTree[node] = remaining;
        for (node >>= 1; node >= 1; node >>= 1)
        {
            maxRemTree[node] = Math.Max(maxRemTree[node << 1], maxRemTree[(node << 1) + 1]);
        }
    }

    private static Comparison<OrderItem> GetDensityComparison(CapacityMode mode) => mode switch
    {
        CapacityMode.WeightKg => DensityCompareWeight,
        CapacityMode.VolumeDesi => DensityCompareVolume,
        _ => DensityCompareCombined
    };

    private static Comparison<OrderItem> GetFfdComparison(CapacityMode mode) => mode switch
    {
        CapacityMode.WeightKg => FfdCompareWeight,
        CapacityMode.VolumeDesi => FfdCompareVolume,
        _ => FfdCompareCombined
    };

    private static int CompareDensity(OrderItem a, OrderItem b, CapacityMode mode)
    {
        int cmp = b.GetPriorityDensity(mode).CompareTo(a.GetPriorityDensity(mode));
        if (cmp != 0) return cmp;
        int prioCmp = b.PriorityScore.CompareTo(a.PriorityScore);
        return prioCmp != 0 ? prioCmp : a.Id.CompareTo(b.Id);
    }

    private static int CompareFfd(OrderItem a, OrderItem b, CapacityMode mode)
    {
        int costCmp = b.GetCapacityCost(mode).CompareTo(a.GetCapacityCost(mode));
        if (costCmp != 0) return costCmp;
        int prioCmp = b.PriorityScore.CompareTo(a.PriorityScore);
        return prioCmp != 0 ? prioCmp : a.Id.CompareTo(b.Id);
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
