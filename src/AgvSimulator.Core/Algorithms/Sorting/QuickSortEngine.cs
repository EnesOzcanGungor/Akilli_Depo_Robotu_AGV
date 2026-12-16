using System.Diagnostics;
using AgvSimulator.Core.Models;

namespace AgvSimulator.Core.Algorithms.Sorting;

/// <summary>
/// Ortanca-3 (Median-of-Three) pivot seçimi ve küçük alt dizilerde Insertion Sort kesmesiyle
/// sıfırdan kodlanmış yerinde (in-place) Quick Sort motoru.
/// Önce küçük alt aralığa özyineleme yaparak yığın derinliğini en kötü durumda O(log N) ile sınırlar.
/// </summary>
public static class QuickSortEngine
{
    public static SortResult SortOrdersByDeadline(IReadOnlyList<OrderItem> orders)
    {
        ArgumentNullException.ThrowIfNull(orders);

        long allocBefore = GC.GetAllocatedBytesForCurrentThread();
        long startTs = Stopwatch.GetTimestamp();

        var copy = new OrderItem[orders.Count];
        for (int i = 0; i < orders.Count; i++)
        {
            copy[i] = orders[i];
        }

        Sort(copy, default(MergeSortEngine.OrderUrgencyComparer), out long comparisons, out long swaps);

        double elapsedMs = Stopwatch.GetElapsedTime(startTs).TotalMilliseconds;
        long allocAfter = GC.GetAllocatedBytesForCurrentThread();

        return new SortResult
        {
            SortedItems = copy,
            Comparisons = comparisons,
            MergeWrites = swaps,
            ElapsedMilliseconds = elapsedMs,
            AllocatedBytes = Math.Max(0, allocAfter - allocBefore)
        };
    }

    public static void Sort<T>(T[] array, Comparison<T> comparison, out long comparisons, out long writes)
    {
        ArgumentNullException.ThrowIfNull(array);
        ArgumentNullException.ThrowIfNull(comparison);
        Sort(array, new MergeSortEngine.ComparisonComparer<T>(comparison), out comparisons, out writes);
    }

    internal static void Sort<T, TComparer>(T[] array, TComparer comparer, out long comparisons, out long writes)
        where TComparer : IComparer<T>
    {
        comparisons = 0;
        writes = 0;
        if (array.Length <= 1)
        {
            return;
        }

        QuickSortLoop(array, 0, array.Length - 1, comparer, ref comparisons, ref writes);
    }

    private static void QuickSortLoop<T, TComparer>(
        T[] array,
        int left,
        int right,
        TComparer comparer,
        ref long comparisons,
        ref long writes) where TComparer : IComparer<T>
    {
        while (left < right)
        {
            if (right - left < 16)
            {
                InsertionSort(array, left, right, comparer, ref comparisons, ref writes);
                return;
            }

            int pivotIdx = PartitionMedianOfThree(array, left, right, comparer, ref comparisons, ref writes);

            // Küçük parçaya özyineleme yap, büyük parçada döngüyle devam et -> O(log N) yığın
            if (pivotIdx - left < right - pivotIdx)
            {
                if (left < pivotIdx - 1)
                {
                    QuickSortLoop(array, left, pivotIdx - 1, comparer, ref comparisons, ref writes);
                }
                left = pivotIdx + 1;
            }
            else
            {
                if (pivotIdx + 1 < right)
                {
                    QuickSortLoop(array, pivotIdx + 1, right, comparer, ref comparisons, ref writes);
                }
                right = pivotIdx - 1;
            }
        }
    }

    private static int PartitionMedianOfThree<T, TComparer>(
        T[] array,
        int left,
        int right,
        TComparer comparer,
        ref long comparisons,
        ref long writes) where TComparer : IComparer<T>
    {
        int mid = left + ((right - left) >> 1);

        comparisons++;
        if (comparer.Compare(array[mid], array[left]) < 0)
        {
            Swap(array, left, mid, ref writes);
        }

        comparisons++;
        if (comparer.Compare(array[right], array[left]) < 0)
        {
            Swap(array, left, right, ref writes);
        }

        comparisons++;
        if (comparer.Compare(array[mid], array[right]) < 0)
        {
            Swap(array, mid, right, ref writes);
        }

        T pivot = array[right];
        int i = left - 1;
        for (int j = left; j < right; j++)
        {
            comparisons++;
            if (comparer.Compare(array[j], pivot) <= 0)
            {
                i++;
                if (i != j)
                {
                    Swap(array, i, j, ref writes);
                }
            }
        }

        int target = i + 1;
        if (target != right)
        {
            Swap(array, target, right, ref writes);
        }

        return target;
    }

    private static void InsertionSort<T, TComparer>(
        T[] array,
        int left,
        int right,
        TComparer comparer,
        ref long comparisons,
        ref long writes) where TComparer : IComparer<T>
    {
        for (int i = left + 1; i <= right; i++)
        {
            T key = array[i];
            int j = i - 1;
            while (j >= left)
            {
                comparisons++;
                if (comparer.Compare(array[j], key) <= 0)
                {
                    break;
                }

                array[j + 1] = array[j];
                writes++;
                j--;
            }
            array[j + 1] = key;
            writes++;
        }
    }

    private static void Swap<T>(T[] array, int a, int b, ref long writes)
    {
        (array[a], array[b]) = (array[b], array[a]);
        writes += 2;
    }
}
