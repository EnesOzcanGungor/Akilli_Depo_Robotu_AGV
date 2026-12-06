using AgvSimulator.Core.Models;

namespace AgvSimulator.Core.Algorithms.Packing;

internal static class PackingHelpers
{
    public static PackingResult CreateEmptyResult(
        string algorithmName,
        CapacityMode mode,
        int capacity,
        double elapsedMs,
        long allocatedBytes) =>
        new()
        {
            AlgorithmName = algorithmName,
            Mode = mode,
            BasketCapacity = capacity,
            ElapsedMilliseconds = elapsedMs,
            AllocatedBytes = allocatedBytes
        };

    public static List<BinContainer> WrapSingleBasket(int capacity, int usedCap, int totalPriority, List<OrderItem> selected)
    {
        if (selected.Count == 0)
        {
            return [];
        }

        var bin = new BinContainer
        {
            BinIndex = 1,
            Capacity = capacity,
            UsedCapacity = usedCap,
            TotalPriority = totalPriority
        };
        bin.Items.AddRange(selected);
        return [bin];
    }

    public static int ComputeTheoreticalMinBins(long totalValidCost, int capacity) =>
        totalValidCost > 0 && capacity > 0
            ? (int)Math.Ceiling(totalValidCost / (double)capacity)
            : 0;

    public static OrderItem[] CopyItems(IReadOnlyList<OrderItem> items)
    {
        var arr = new OrderItem[items.Count];
        for (int i = 0; i < items.Count; i++)
        {
            arr[i] = items[i];
        }
        return arr;
    }

    public static long BytesToKb(long bytes) =>
        bytes <= 0 ? 0 : (bytes + 1023) / 1024;
}
