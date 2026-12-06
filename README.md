# Akıllı Depo Robotu (AGV) Rota ve Sipariş Yükleme Simülatörü

[![.NET 9.0](https://img.shields.io/badge/.NET-9.0-512BD4?logo=dotnet)](https://dotnet.microsoft.com/)
[![WPF Desktop](https://img.shields.io/badge/UI-WPF%20Desktop-0284C7)](https://learn.microsoft.com/dotnet/desktop/wpf/)
[![License: MIT](https://img.shields.io/badge/License-MIT-10B981.svg)](LICENSE)

Gazi Üniversitesi Teknoloji Fakültesi Bilgisayar Mühendisliği Bölümü **BMT317 Algoritmalar** dersi dönem projesi kapsamında C# (.NET 9 WPF) ile geliştirilmiş; e-ticaret depolarındaki otonom robotların sipariş sıralama, kapasite kısıtlı sepet yükleme ve ağırlıklı 2D ızgarada rota bulma problemlerini deneysel olarak kıyaslayan simülasyon yazılımıdır.

---

## Sistem Akışı

```mermaid
flowchart LR
    A["Sipariş Havuzu"] --> B["Merge Sort (Teslim Süresi)"]
    B --> C{"Sepet & Kutu Yükleme"}
    C -->|"Tek Sepet Optimum"| D["0/1 Knapsack DP"]
    C -->|"Çoklu Sefer & Hızlı"| E["Greedy Yoğunluk / FFD (Segment Tree)"]
    D --> F["Çok Duraklı Raf Turu"]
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
| `Algorithms/Pathfinding/PathfinderCore.cs` | Dijkstra vs. A\* Search (Manhattan) | $1\times / 2\times / 4\times$ ağırlıklı 2D ızgarada en kısa rota ve düğüm tarama farkı |
| `Algorithms/Pathfinding/MultiStopTourPlanner.cs` | Çok Duraklı Tur Planlayıcı | Şarj istasyonundan ürün raflarına uğrayarak teslimat noktasına tur |
| `Algorithms/Packing/KnapsackDpSolver.cs` | 0/1 Knapsack (Dinamik Programlama) | Bit-paketlenmiş (`ulong[]`) geri izleme ile kesin optimal sepet seçimi |
| `Algorithms/Packing/GreedyPackingSolver.cs` | Greedy Yoğunluk & FFD Bin Packing | Max-Segment-Tree ile $O(N \log N + N \log B)$ kutu yerleştirme |

---

## Arayüz Özellikleri (3 Sekme)

1. **2D Depo Izgarası ve AGV Rota Simülatörü:** Fareyle canlı engel, raf, dar (`2x`) ve yoğun (`4x`) koridor çizimi; Dijkstra ile A\* tarama dalgalarının animasyonlu ve yan yana kıyaslanması; tek tıkla tam AGV görev simülasyonu.
2. **Sipariş Sıralama & Sepet Yükleme:** Merge Sort istatistikleri, ağırlık/hacim/birleşik yük kısıtı seçimi, FFD sefer kutularının doluluk çubukları ve açgözlü yaklaşımın optimalden sapmasını gösteren **Açgözlü Tuzağı** senaryosu.
3. **Performans Analizi (`100` – `50.000`) ve Big-O Laboratuvarı:** Arka planda donmadan çalışan 5 ölçekli deney motoru, özel çizim performans grafikleri, Big-O özet tablosu ve UTF-8 BOM CSV dışa aktarım desteği.

---

## Big-O Karmaşıklık Özeti ve Deneysel Sonuçlar

| Algoritma | Yaklaşım | Zaman Karmaşıklığı | Bellek Karmaşıklığı |
| :--- | :--- | :--- | :--- |
| **Dijkstra** | Graf / Açgözlü | $O((V + E) \log V)$ | $O(V)$ |
| **A\* Search** | Graf + Manhattan Sezgiseli | En kötü $O((V + E) \log V)$ | $O(V)$ |
| **0/1 Knapsack (DP)** | Dinamik Programlama | $O(N \cdot W)$ | $O(W + N \cdot W / 64)$ |
| **Greedy FFD (Segment Tree)** | Açgözlü (Bin Packing) | $O(N \log N + N \log B)$ | $O(N + B)$ |
| **Merge Sort** | Böl ve Yönet | $O(N \log N)$ | $O(N)$ |

`Release` kipinde ve `BasketCapacity = 150` ile elde edilen doğrulama ölçümleri:

| Ölçek ($N$) | Merge Sort | 0/1 Knapsack DP | Greedy FFD Kutu | Dijkstra Kare | A\* Kare | A\* Tasarrufu |
| ---: | ---: | ---: | ---: | ---: | ---: | ---: |
| **100** | 0,04 ms | 0,05 ms | 16 | 55 | 20 | %63,6 |
| **1.000** | 0,48 ms | 0,19 ms | 158 | 680 | 492 | %27,6 |
| **5.000** | 2,49 ms | 0,72 ms | 798 | 3.569 | 2.285 | %36,0 |
| **10.000** | 6,28 ms | 1,80 ms | 1.558 | 7.239 | 2.305 | %68,2 |
| **50.000** | 35,59 ms | 8,14 ms | 7.837 | 36.740 | 14.995 | %59,2 |

---

## Proje Dizin Yapısı

```text
├── .github/workflows/ci.yml        # Windows .NET 9 CI derleme ve test hattı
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
