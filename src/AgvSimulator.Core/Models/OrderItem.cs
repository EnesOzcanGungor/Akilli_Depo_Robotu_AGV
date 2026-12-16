using AgvSimulator.Core.Algorithms.Packing;

namespace AgvSimulator.Core.Models;

/// <summary>
/// E-ticaret deposundaki bir sipariş kalemini temsil eder.
/// </summary>
public sealed class OrderItem
{
    public int Id { get; init; }
    public string Code { get; init; } = string.Empty;
    public string ProductName { get; init; } = string.Empty;
    public int WeightKg { get; init; }
    public int VolumeDesi { get; init; }
    public int PriorityScore { get; init; }
    public int DeadlineMinutes { get; init; }
    public GridCoordinate ShelfLocation { get; init; }

    public int GetCapacityCost(CapacityMode mode) => mode switch
    {
        CapacityMode.WeightKg => Math.Max(1, WeightKg),
        CapacityMode.VolumeDesi => Math.Max(1, VolumeDesi),
        CapacityMode.CombinedUnit => (int)Math.Min(int.MaxValue, Math.Max(1L, ((long)WeightKg + VolumeDesi + 1) / 2)),
        _ => Math.Max(1, WeightKg)
    };

    public double GetPriorityDensity(CapacityMode mode)
    {
        int cost = GetCapacityCost(mode);
        return (double)PriorityScore / cost;
    }
}
