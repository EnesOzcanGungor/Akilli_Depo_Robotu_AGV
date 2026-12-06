namespace AgvSimulator.Core.Models;

/// <summary>
/// 2D depo ızgarasındaki hücre türleri ve geçiş maliyet katsayıları.
/// </summary>
public enum CellType
{
    Empty = 0,          // Normal koridor (maliyet: 1)
    Obstacle = 1,       // Duvar / sütun engeli (geçilemez)
    Shelf = 2,          // Ürün rafı (ara düğüm olarak geçilemez, start/goal olarak erişilebilir)
    SlowZone2x = 3,     // Dar koridor (maliyet: 2)
    CongestedZone4x = 4,// Yoğun / ıslak koridor (maliyet: 4)
    ChargingStation = 5,// Robot başlangıç / şarj istasyonu (maliyet: 1)
    DropOffZone = 6     // Sipariş paketleme / teslimat noktası (maliyet: 1)
}
