using System.Diagnostics;
using AgvSimulator.Core.Models;

namespace AgvSimulator.Core.Algorithms.Packing;

/// <summary>
/// 0/1 Knapsack Dinamik Programlama (Tabulation) çözücüsü.
/// Robotun tek sepet kapasitesine göre toplam öncelik/değer puanını kesin optimal olarak maksimize eder.
/// Geri izleme karar tablosu bit-paketlenmiş (ulong[]) tutulduğundan 50.000 ölçeğinde bile düşük bellek kullanır.
/// Zaman Karmaşıklığı: O(N * W) | Bellek Karmaşıklığı: O(W) değer dizisi + O(N * W / 64) bit karar matrisi
/// </summary>
public static class KnapsackDpSolver
{
    private const long MaxMatrixCells = 64_000_000;

    public static PackingResult SolveSingleBasket(
        IReadOnlyList<OrderItem> items,
        int capacity,
        CapacityMode mode)
    {
        ArgumentNullException.ThrowIfNull(items);
        if (capacity < 0 || capacity == int.MaxValue)
        {
            throw new ArgumentOutOfRangeException(nameof(capacity), "Sepet kapasitesi [0, int.MaxValue - 1] aralığında olmalıdır.");
        }

        long allocBefore = GC.GetAllocatedBytesForCurrentThread();
        long startTs = Stopwatch.GetTimestamp();

        int n = items.Count;
        if (n == 0 || capacity == 0)
        {
            return PackingHelpers.CreateEmptyResult(
                "0/1 Knapsack (DP)",
                mode,
                capacity,
                Stopwatch.GetElapsedTime(startTs).TotalMilliseconds,
                Math.Max(0, GC.GetAllocatedBytesForCurrentThread() - allocBefore));
        }

        int wMax = capacity;
        long strideLong = (long)wMax + 1;
        long totalCells = n * strideLong;
        if (totalCells > MaxMatrixCells)
        {
            throw new ArgumentOutOfRangeException(
                nameof(capacity),
                $"DP karar matrisi bellek sınırını aşıyor (N*W={totalCells:N0} > {MaxMatrixCells:N0}).");
        }

        int stride = (int)strideLong;
        int[] dp = new int[stride];
        ulong[] takeBits = new ulong[(totalCells + 63) >> 6];
        long totalValidInputCost = 0;

        for (int i = 0; i < n; i++)
        {
            OrderItem item = items[i];
            int cost = item.GetCapacityCost(mode);
            if (cost > wMax)
            {
                continue;
            }

            totalValidInputCost += cost;
            int value = item.PriorityScore;
            long rowOffset = (long)i * stride;

            for (int w = wMax; w >= cost; w--)
            {
                int candidateValue = dp[w - cost] + value;
                if (candidateValue > dp[w])
                {
                    dp[w] = candidateValue;
                    long cellIndex = rowOffset + w;
                    takeBits[cellIndex >> 6] |= 1UL << (int)(cellIndex & 63);
                }
            }
        }

        // Geri izleme (Backtracking)
        var selected = new List<OrderItem>();
        int remainingW = wMax;
        int usedCap = 0;
        int totalPriority = 0;

        for (int i = n - 1; i >= 0 && remainingW > 0; i--)
        {
            long cellIndex = (long)i * stride + remainingW;
            if ((takeBits[cellIndex >> 6] & (1UL << (int)(cellIndex & 63))) != 0)
            {
                OrderItem item = items[i];
                int cost = item.GetCapacityCost(mode);
                selected.Add(item);
                remainingW -= cost;
                usedCap += cost;
                totalPriority += item.PriorityScore;
            }
        }

        selected.Reverse();

        double elapsedMs = Stopwatch.GetElapsedTime(startTs).TotalMilliseconds;
        long allocAfter = GC.GetAllocatedBytesForCurrentThread();

        return new PackingResult
        {
            AlgorithmName = "0/1 Knapsack (DP)",
            Mode = mode,
            BasketCapacity = wMax,
            SelectedItems = selected,
            TotalPriority = totalPriority,
            UsedCapacity = usedCap,
            AllBins = PackingHelpers.WrapSingleBasket(wMax, usedCap, totalPriority, selected),
            TheoreticalMinBins = PackingHelpers.ComputeTheoreticalMinBins(totalValidInputCost, wMax),
            OptimalityGapPercent = 0.0,
            ElapsedMilliseconds = elapsedMs,
            AllocatedBytes = Math.Max(0, allocAfter - allocBefore)
        };
    }
}
