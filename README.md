# Akıllı Depo Robotu (AGV) Rota ve Sipariş Yükleme Simülatörü

[![.NET 9.0](https://img.shields.io/badge/.NET-9.0-512BD4?logo=dotnet)](https://dotnet.microsoft.com/)
[![WPF Desktop](https://img.shields.io/badge/UI-WPF%20Desktop-0284C7)](https://learn.microsoft.com/dotnet/desktop/wpf/)
[![License: MIT](https://img.shields.io/badge/License-MIT-10B981.svg)](LICENSE)

Gazi Üniversitesi Teknoloji Fakültesi Bilgisayar Mühendisliği Bölümü **BMT317 Algoritmalar** dersi dönem projesi kapsamında C# (.NET 9 WPF) ile geliştirilmiş; e-ticaret depolarındaki otonom robotların sipariş sıralama, kapasite kısıtlı sepet yükleme ve ağırlıklı 2D ızgarada rota bulma problemlerini deneysel olarak kıyaslayan simülasyon yazılımıdır.

**Proje Ekibi:** Recep Karabulut (`24181616068`) • Enes Özcan Güngör (`24181616017`) | **Öğretim Elemanı:** Doç. Dr. Adem Tekerek

---

## Sistem Akışı

```mermaid
flowchart LR
    A["Sipariş Havuzu"] --> B["Merge Sort / Quick Sort"]
    B --> C{"Sepet & Kutu Yükleme"}
    C -->|"Tek Sepet Optimum"| D["0/1 Knapsack DP"]
    C -->|"Çoklu Sefer & Hızlı"| E["Greedy Yoğunluk / FFD (Segment Tree)"]
    D --> F["Çok Duraklı Raf Turu (NN / Held-Karp DP)"]
    F --> G["Dijkstra vs. A* Search (2D Izgara)"]
    G --> H["60 FPS Canlı Simülasyon & 100-50.000 Analiz"]
```

---

## Sıfırdan Kodlanan Algoritmalar (Sıfır Harici Paket)

`AgvSimulator.Core` altında `Array.Sort`, `List<T>.Sort`, `OrderBy` veya `PriorityQueue<T, P>` gibi yerleşik sıralama/öncelik kuyruğu yapıları kullanılmamıştır; veri yapıları ve algoritmalar doğrudan kaynak kodda uygulanmıştır:

| Katman / Dosya | Algoritma & Yaklaşım | Görevi |
| :--- | :--- | :--- |
| `DataStructures/BinaryMinHeap.cs` | İkili Minimum Yığın | `Dijkstra` ve `A* Search` için $O(\log N)$ öncelik kuyruğu |
| `Algorithms/Sorting/MergeSortEngine.cs` | Merge Sort (Böl ve Yönet) | Acil siparişleri teslim saatine göre kararlı $O(N \log N)$ sıralama |
| `Algorithms/Sorting/QuickSortEngine.cs` | Quick Sort (Median-of-Three) | Yerinde (in-place) $O(\log N)$ yığınlı $O(N \log N)$ sıralama ve bellek kıyası |
| `Algorithms/Pathfinding/PathfinderCore.cs` | Dijkstra vs. A\* Search (Manhattan) | $1\times / 2\times / 4\times$ ağırlıklı 2D ızgarada en kısa rota ve düğüm tarama farkı |
| `Algorithms/Pathfinding/MultiStopTourPlanner.cs` | Çok Duraklı Tur Planlayıcı | En Yakın Komşu veya $K \le 12$ için kesin optimal **Held-Karp Bitmask DP** turu |
| `Algorithms/Packing/KnapsackDpSolver.cs` | 0/1 Knapsack (Dinamik Programlama) | Bit-paketlenmiş (`ulong[]`) geri izleme ile kesin optimal sepet seçimi |
| `Algorithms/Packing/GreedyPackingSolver.cs` | Greedy Yoğunluk & FFD Bin Packing | Max-Segment-Tree ile $O(N \log N + N \log B)$ kutu yerleştirme |
| `Services/PackingComparisonService.cs` | Optimalite Farkı Servisi | DP ve Greedy çıktılarının bağımsız kıyaslama ve sapma hesabı |

---

## Arayüz Özellikleri (Sol Kenar Menülü 3 Modül)

1. **1. Depo ve Rota (2D Depo Izgarası):** Sol tıkla canlı engel/raf/dar (`2x`)/yoğun (`4x`) koridor çizimi ve hover hücre koordinat okuması; Dijkstra ile A\* tarama dalgalarının yan yana kıyaslanması; opsiyonel **Held-Karp DP ($K \le 12$)** seçimiyle tek tıkla tam AGV görev simülasyonu.
2. **2. Sipariş ve Yükleme:** Veri üretimi, Merge Sort vs. Quick Sort ikili sıralama ve bellek kıyası, ağırlık/hacim/birleşik yük kısıtı seçimi, FFD sefer kutuları ve açgözlü sapmasını gösteren **Greedy Tuzak Örneği** senaryosu.
3. **3. Performans (`100` – `50.000`) ve Big-O:** İptal edilebilir 5 ölçekli deney motoru; **Çizgi / $\log_{10}$ / Gruplu Sütun** modları ve fare üstü crosshair ipucu destekli performans grafiği (`PerformanceChartCanvas`), 14 sütunlu ölçüm tablosu, 8 algoritmalık Big-O tablosu ve UTF-8 BOM CSV dışa aktarımı.

---

## Big-O Karmaşıklık Özeti ve Deneysel Sonuçlar

| Algoritma | Yaklaşım | Zaman Karmaşıklığı | Bellek Karmaşıklığı |
| :--- | :--- | :--- | :--- |
| **Dijkstra** | Graf / Açgözlü | $O((V + E) \log V)$ | $O(V)$ |
| **A\* Search** | Graf + Manhattan Sezgiseli | En kötü $O((V + E) \log V)$ | $O(V)$ |
| **0/1 Knapsack (DP)** | Dinamik Programlama | $O(N \cdot W)$ | $O(W + N \cdot W / 64)$ |
| **Greedy Yoğunluk** | Açgözlü (Sezgisel) | $O(N \log N)$ | $O(N)$ |
| **Greedy FFD (Segment Tree)** | Açgözlü (Bin Packing) | $O(N \log N + N \log B)$ | $O(N + B)$ |
| **Merge Sort** | Böl ve Yönet (Kararlı) | $O(N \log N)$ | $O(N)$ |
| **Quick Sort (Median-3)** | Böl ve Yönet (Yerinde) | Ort. $O(N \log N)$, Kötü $O(N^2)$ | $O(\log N)$ |
| **Çok Duraklı Tur** | NN / Held-Karp Bitmask DP | $O(K^2 + K\cdot E\log V)$ / $O(K^2\cdot 2^K)$ | $O(V + K\cdot 2^K)$ |

`Release` kipinde (`Intel i9-13900H`, `.NET 9.0.321`) ve `BasketCapacity = 150` ile elde edilen doğrulama ölçümleri:

| Ölçek ($N$) | Merge Sort | Quick Sort | 0/1 Knapsack DP | Greedy FFD Kutu | Dijkstra Kare / Bellek | A\* Kare / Bellek | A\* Tasarrufu |
| ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: |
| **100** | 0,02 ms (2 KB) | 0,01 ms (1 KB) | 0,03 ms (3 KB) | 16 | 55 (3 KB) | 20 (3 KB) | %63,6 |
| **1.000** | 0,19 ms (16 KB) | 0,18 ms (8 KB) | 0,09 ms (21 KB) | 158 | 680 (25 KB) | 492 (27 KB) | %27,6 |
| **5.000** | 0,91 ms (79 KB) | 0,96 ms (40 KB) | 0,37 ms (94 KB) | 798 | 3.569 (117 KB) | 2.285 (127 KB) | %36,0 |
| **10.000** | 1,95 ms (157 KB) | 1,90 ms (79 KB) | 0,73 ms (188 KB) | 1.558 | 7.239 (286 KB) | 2.305 (155 KB) | %68,2 |
| **50.000** | 12,89 ms (782 KB) | 12,60 ms (391 KB) | 4,12 ms (925 KB) | 7.837 | 36.740 (1.332 KB) | 14.995 (922 KB) | %59,2 |

---

## Proje Raporu ve Dokümantasyon

Yönerge (`BMT317_Algoritmalar_Donem_Projesi.pdf`) Madde 5, 6 ve 7 kapsamındaki ayrıntılı rapor, test verileri, deney koşulları ve hazır fonksiyon gerekçelendirmeleri için:
- [docs/PROJE_RAPORU.md](docs/PROJE_RAPORU.md)
- [docs/BMT317_Proje_Raporu.docx](docs/BMT317_Proje_Raporu.docx)

---

## Proje Dizin Yapısı

```text
├── .github/workflows/ci.yml        # Windows .NET 9 CI derleme ve test hattı
├── docs/
│   ├── PROJE_RAPORU.md             # Yönerge uyumlu teknik rapor (Markdown)
│   └── BMT317_Proje_Raporu.docx    # Yönerge uyumlu teslim raporu (Word)
├── AgvSimulator.sln                # Visual Studio çözümü (Başlangıç: AgvSimulator.App)
├── src/
│   ├── AgvSimulator.Core/          # Veri yapıları, modeller, algoritmalar ve benchmark motoru
│   └── AgvSimulator.App/           # WPF arayüzü, 2D ızgara ve grafik bileşenleri
├── tests/
│   └── AgvSimulator.Tests/         # Brute-force DP, rota eşitliği ve 50K entegrasyon testleri
├── LICENSE                         # MIT Lisansı
└── README.md
```

---

## Kurulum ve Çalıştırma

### Gereksinimler
- Windows 10/11 (WPF masaüstü arayüzü için)
- [.NET 9.0 SDK](https://dotnet.microsoft.com/download/dotnet/9.0) veya Visual Studio 2022 (17.12+)

### Visual Studio Üzerinden
1. `AgvSimulator.sln` dosyasını Visual Studio'da açın.
2. `AgvSimulator.App` başlangıç projesi olarak yapılandırılmıştır; `F5` ile derleyip çalıştırın.

### Komut Satırından (CLI)
```powershell
# Derleme
dotnet build AgvSimulator.sln -c Release

# Otomatik Doğrulama ve Performans Testleri (8/8 Test)
dotnet run --project tests/AgvSimulator.Tests/AgvSimulator.Tests.csproj -c Release

# Uygulamayı Çalıştırma
dotnet run --project src/AgvSimulator.App/AgvSimulator.App.csproj -c Release

# Tek Dosya (.exe) Yayınlama
dotnet publish src/AgvSimulator.App/AgvSimulator.App.csproj -c Release -r win-x64 --self-contained false -p:PublishSingleFile=true -p:DebugType=none -o publish
```
