namespace AgvSimulator.Core.Models;

/// <summary>
/// Merge Sort sipariş sıralama sonucunu ve işlem sayaçlarını tutar.
/// </summary>
public sealed class SortResult
{
    public OrderItem[] SortedItems { get; init; } = [];
    public long Comparisons { get; init; }
    public long MergeWrites { get; init; }
    public double ElapsedMilliseconds { get; init; }
    public long AllocatedBytes { get; init; }
}
