using System.Diagnostics;
using AgvSimulator.Core.Models;

namespace AgvSimulator.Core.Algorithms.Sorting;

/// <summary>
/// Böl ve Yönet (Divide and Conquer) yaklaşımıyla sıfırdan kodlanmış saf ve kararlı Merge Sort motoru.
/// Zaman Karmaşıklığı: O(N log N) (en iyi, ortalama, en kötü) | Bellek Karmaşıklığı: O(N)
/// </summary>
public static class MergeSortEngine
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

        Sort(copy, CompareByUrgency, out long comparisons, out long mergeWrites);

        double elapsedMs = Stopwatch.GetElapsedTime(startTs).TotalMilliseconds;
        long allocAfter = GC.GetAllocatedBytesForCurrentThread();

        return new SortResult
        {
            SortedItems = copy,
            Comparisons = comparisons,
            MergeWrites = mergeWrites,
            ElapsedMilliseconds = elapsedMs,
            AllocatedBytes = Math.Max(0, allocAfter - allocBefore)
        };
    }

    /// <summary>
    /// Genel amaçlı kararlı (stable) Merge Sort.
    /// Tek bir geçici tampon dizi (temp) ayırarak gereksiz bellek tahsisini önler.
    /// </summary>
    public static void Sort<T>(T[] array, Comparison<T> comparison, out long comparisons, out long writes)
    {
        ArgumentNullException.ThrowIfNull(array);
        ArgumentNullException.ThrowIfNull(comparison);

        comparisons = 0;
        writes = 0;

        if (array.Length <= 1)
        {
            return;
        }

        var temp = new T[array.Length];
        MergeSortRecursive(array, temp, 0, array.Length - 1, comparison, ref comparisons, ref writes);
    }

    private static int CompareByUrgency(OrderItem a, OrderItem b)
    {
        int deadlineCmp = a.DeadlineMinutes.CompareTo(b.DeadlineMinutes);
        if (deadlineCmp != 0)
        {
            return deadlineCmp;
        }

        int priorityCmp = b.PriorityScore.CompareTo(a.PriorityScore);
        if (priorityCmp != 0)
        {
            return priorityCmp;
        }

        return a.Id.CompareTo(b.Id);
    }

    private static void MergeSortRecursive<T>(
        T[] array,
        T[] temp,
        int left,
        int right,
        Comparison<T> comparison,
        ref long comparisons,
        ref long writes)
    {
        if (left >= right)
        {
            return;
        }

        int mid = left + ((right - left) >> 1);
        MergeSortRecursive(array, temp, left, mid, comparison, ref comparisons, ref writes);
        MergeSortRecursive(array, temp, mid + 1, right, comparison, ref comparisons, ref writes);

        comparisons++;
        if (comparison(array[mid], array[mid + 1]) <= 0)
        {
            return;
        }

        Merge(array, temp, left, mid, right, comparison, ref comparisons, ref writes);
    }

    private static void Merge<T>(
        T[] array,
        T[] temp,
        int left,
        int mid,
        int right,
        Comparison<T> comparison,
        ref long comparisons,
        ref long writes)
    {
        int i = left;
        int j = mid + 1;
        int k = left;

        while (i <= mid && j <= right)
        {
            comparisons++;
            // <= 0 ile sol yarıya öncelik vererek kararlı (stable) sıralamayı korur
            if (comparison(array[i], array[j]) <= 0)
            {
                temp[k++] = array[i++];
            }
            else
            {
                temp[k++] = array[j++];
            }
            writes++;
        }

        if (i <= mid)
        {
            int rem = mid - i + 1;
            Array.Copy(array, i, temp, k, rem);
            k += rem;
            writes += rem;
        }

        if (j <= right)
        {
            int rem = right - j + 1;
            Array.Copy(array, j, temp, k, rem);
            writes += rem;
        }

        int len = right - left + 1;
        Array.Copy(temp, left, array, left, len);
        writes += len;
    }
}
