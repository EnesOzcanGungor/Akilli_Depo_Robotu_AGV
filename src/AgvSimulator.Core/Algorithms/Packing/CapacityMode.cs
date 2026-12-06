namespace AgvSimulator.Core.Algorithms.Packing;

/// <summary>
/// Sepet / kutu yükleme algoritmalarında kullanılacak kapasite kısıtı türü.
/// </summary>
public enum CapacityMode
{
    WeightKg = 0,     // Ağırlık (kg)
    VolumeDesi = 1,   // Hacim (desi)
    CombinedUnit = 2  // Ağırlık ve hacmin birleşik taşıma birimi
}
