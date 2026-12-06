using AgvSimulator.Core.Models;

namespace AgvSimulator.Core.Services;

/// <summary>
/// Test, simülasyon ve performans deneyleri için deterministik ve tekrarlanabilir sipariş veri setleri üretir.
/// </summary>
public static class DatasetGenerator
{
    private static readonly string[] ProductCatalog =
    [
        "Mekanik Klavye RGB",
        "Kablosuz Optik Mouse",
        "NVMe SSD 1 TB",
        "USB-C Çoklayıcı Hub",
        "Akıllı Saat Pro",
        "Bluetooth Kulaklık",
        "Monitör Yükseltici",
        "20000 mAh Powerbank",
        "Laptop Soğutucu Stand",
        "Webcam 1080p",
        "Taşınabilir HDD 2 TB",
        "Wi-Fi 6 Router",
        "Oyuncu Kulaklık Standı",
        "Ergonomik Bilek Desteği",
        "Grafik Çizim Tableti",
        "Akıllı Priz Modülü"
    ];

    public static List<OrderItem> CreateOrders(
        int count,
        WarehouseGrid? grid = null,
        int seed = 42,
        int maxItemCapacityCost = 45)
    {
        if (count < 0)
        {
            throw new ArgumentOutOfRangeException(nameof(count));
        }

        var rng = new Random(seed);
        List<GridCoordinate> shelves = grid?.GetShelfCoordinates() ?? [];
        var result = new List<OrderItem>(count);

        int maxCost = Math.Clamp(maxItemCapacityCost, 5, 100);

        for (int i = 1; i <= count; i++)
        {
            GridCoordinate shelf = shelves.Count > 0
                ? shelves[rng.Next(shelves.Count)]
                : new GridCoordinate(2 + (i % 18), 3 + ((i * 3) % 30));

            int weight = rng.Next(2, maxCost + 1);
            int volume = rng.Next(2, maxCost + 6);
            int priority = rng.Next(15, 251);
            int deadline = rng.Next(15, 481);

            string product = ProductCatalog[(i - 1) % ProductCatalog.Length];

            result.Add(new OrderItem
            {
                Id = i,
                Code = $"SIP-{i:D5}",
                ProductName = product,
                WeightKg = weight,
                VolumeDesi = volume,
                PriorityScore = priority,
                DeadlineMinutes = deadline,
                ShelfLocation = shelf
            });
        }

        return result;
    }

    /// <summary>
    /// Kapasite = 100 için Greedy Yoğunluk ve Greedy FFD yaklaşımlarının optimal çözümü kaçırdığını,
    /// 0/1 Knapsack DP'nin ise kesin optimal (300 puan) çözümü bulduğunu kanıtlayan karşı-örnek veri seti.
    /// </summary>
    public static List<OrderItem> CreateGreedyTrapDataset(WarehouseGrid? grid = null)
    {
        List<GridCoordinate> shelves = grid?.GetShelfCoordinates() ?? [];
        GridCoordinate ShelfAt(int index, int fallbackR, int fallbackC) =>
            shelves.Count > 0 ? shelves[index % shelves.Count] : new GridCoordinate(fallbackR, fallbackC);

        return
        [
            new OrderItem
            {
                Id = 1, Code = "TUZAK-01", ProductName = "Acil Sunucu Diski (Tuzak)",
                WeightKg = 51, VolumeDesi = 51, PriorityScore = 158, DeadlineMinutes = 25,
                ShelfLocation = ShelfAt(0, 4, 7)
            },
            new OrderItem
            {
                Id = 2, Code = "TUZAK-02", ProductName = "Optik Lazer Sensörü",
                WeightKg = 50, VolumeDesi = 50, PriorityScore = 150, DeadlineMinutes = 40,
                ShelfLocation = ShelfAt(3, 6, 12)
            },
            new OrderItem
            {
                Id = 3, Code = "TUZAK-03", ProductName = "Endüstriyel Lityum Batarya",
                WeightKg = 50, VolumeDesi = 50, PriorityScore = 150, DeadlineMinutes = 35,
                ShelfLocation = ShelfAt(6, 10, 17)
            },
            new OrderItem
            {
                Id = 4, Code = "TUZAK-04", ProductName = "Büyük Koli Çift Monitör",
                WeightKg = 88, VolumeDesi = 88, PriorityScore = 110, DeadlineMinutes = 90,
                ShelfLocation = ShelfAt(9, 14, 22)
            },
            new OrderItem
            {
                Id = 5, Code = "TUZAK-05", ProductName = "Yedek Kontrol Kartı",
                WeightKg = 45, VolumeDesi = 45, PriorityScore = 70, DeadlineMinutes = 65,
                ShelfLocation = ShelfAt(12, 16, 27)
            },
            new OrderItem
            {
                Id = 6, Code = "TUZAK-06", ProductName = "Kablo Bağlantı Seti",
                WeightKg = 12, VolumeDesi = 12, PriorityScore = 18, DeadlineMinutes = 120,
                ShelfLocation = ShelfAt(15, 20, 32)
            }
        ];
    }
}
