# BMT317 Algoritmalar Dönem Projesi Raporu
## Akıllı Depo Robotu (AGV) Rota ve Sipariş Yükleme Simülatörü

**Kurum:** Gazi Üniversitesi Teknoloji Fakültesi, Bilgisayar Mühendisliği Bölümü  
**Ders:** 2026-2027 BMT317 – Algoritmalar  
**Öğretim Elemanı:** Doç. Dr. Adem Tekerek  
**Proje Ekibi:** Recep Karabulut (24181616068), Enes Özcan Güngör (24181616017)  
**Proje Başlığı:** Akıllı Depo Robotu (AGV) Rota ve Sipariş Yükleme Simülatörü  
**Programlama Dili ve Platform:** C# (.NET 9.0), WPF Masaüstü Uygulaması (harici kütüphane bağımlılığı olmadan)  

---

## 1. Proje Özeti, Problem Tanımı ve Amaç

Modern e-ticaret depolarında otonom yönlendirmeli araçların (AGV) yüksek hacimli sipariş akışı altında verimli çalışabilmesi üç temel optimizasyon kararının eşgüdümüne bağlıdır:

1. **Acil Sipariş Sıralama:** Teslim süresi yaklaşan ve yüksek öncelik puanlı siparişlerin kararlı biçimde öne alınması.
2. **Kapasite Kısıtlı Sepet ve Çoklu Sefer Yükleme:** Robot sepetinin ağırlık, hacim veya birleşik yük sınırını aşmadan en yüksek öncelik değerinin elde edilmesi ve tüm siparişlerin en az sefer kutusuna yerleştirilmesi.
3. **Ağırlıklı 2D Depo Izgarasında Rota Planlama:** Engellerden ve raflardan kaçınarak dar (`2x`) ve yoğun (`4x`) koridor maliyetlerini hesaba katan en düşük maliyetli şarj–raf–teslimat turunun bulunması.

Bu projenin amacı; böl ve yönet, dinamik programlama, açgözlü yaklaşımlar ve graf/sezgisel arama tekniklerini aynı endüstriyel simülasyon platformunda birleştirerek hem teorik Big-O karmaşıklıklarını hem de `100` ile `50.000` kayıt arasındaki deneysel çalışma süresi, bellek tüketimi, çözüm kalitesi ve ölçeklenebilirlik davranışlarını karşılaştırmalı olarak incelemektir.

---

## 2. Yönerge Zorunlu Şartları ile Uyum Matrisi

| Yönerge Şartı (Madde 5 & 6) | Projede Karşılığı | Kaynak Konum |
| :--- | :--- | :--- |
| Gerçek yaşam / endüstriyel problem | E-ticaret deposunda AGV sipariş sıralama, yükleme ve rota bulma | `AgvSimulator.Core`, `AgvSimulator.App` |
| En az 3 algoritma ve en az 2 tasarım yaklaşımı | 8 temel algoritma ve 4 tasarım yaklaşımı: Böl ve Yönet, Dinamik Programlama, Açgözlü, Graf + Sezgisel | `Algorithms/Sorting`, `Packing`, `Pathfinding` |
| Aynı alt problemin en az 2 yöntemle çözülmesi | Sıralamada Merge vs. Quick Sort; rotada Dijkstra vs. A\* Search; turda NN vs. Held-Karp DP; yüklemede 0/1 Knapsack DP vs. Greedy Yoğunluk & FFD | `MergeSortEngine.cs`, `PathfinderCore.cs`, `PackingComparisonService.cs` |
| Big-O zaman ve bellek karmaşıklığı | Tüm algoritmalar için en iyi, ortalama, en kötü durum zaman ve bellek analizleri | Sekme 3 Tablosu ve Bölüm 4 |
| Sıfırdan kodlama ve hazır fonksiyon gerekçesi | Çekirdek algoritmalar ve `BinaryMinHeap` sıfırdan kodlanmıştır; yardımcı sistem çağrıları gerekçelendirilmiştir | Bölüm 5 |
| `100` – `50.000` ölçeğinde performans analizi | `100`, `1.000`, `5.000`, `10.000`, `50.000` ölçeklerinde süre, bellek, düğüm ve optimalite farkı ölçümleri | `BenchmarkRunner.cs`, Bölüm 6 |
| Test verileri, deney koşulları ve doğrulama | Deterministik seed politikası, 4 harita şablonu, 8 birim/entegrasyon testi | `DatasetGenerator.cs`, `AgvSimulator.Tests`, Bölüm 7 |

---

## 3. Sistem Mimarisi ve Algoritma Tasarımı

Yazılım üç katmanlı bir çözüm olarak kurgulanmıştır:
- **`AgvSimulator.Core`:** Veri modelleri (`WarehouseGrid`, `OrderItem`, `BenchmarkReport`), sıfırdan geliştirilen veri yapıları (`BinaryMinHeap<T>`), algoritmalar, `PackingComparisonService` ve `BenchmarkRunner` deney motoru.
- **`AgvSimulator.App`:** Endüstriyel koyu temalı sol kenar menüsü, 60 FPS animasyonlu ve hücre hover okumalı 2D depo ızgarası (`WarehouseGridCanvas`), Çizgi / $\log_{10}$ / Sütun modlu ve crosshair tooltip'li performans grafiği (`PerformanceChartCanvas`) içeren 3 modüllü WPF arayüzü.
- **`AgvSimulator.Tests`:** Kaba kuvvet optimalite ispatı, karşı-örnek doğrulaması ve 5 ölçekli entegrasyon testlerini çalıştıran doğrulama paketi.

### 3.1. Sipariş Sıralama: Merge Sort vs. Quick Sort (`MergeSortEngine.cs`, `QuickSortEngine.cs`)
Siparişler teslim süresine göre artan, eşitlik durumunda öncelik puanına göre azalan ve her ikisi de eşitse sipariş kimliğine göre artan sırada dizilir:
- **Merge Sort:** Rekürsif böl ve yönet yapısı tek bir geçici tampon dizi (`temp`) paylaşır; `array[mid] <= array[mid + 1]` kontrolü halihazırda sıralı blokları atlar ve kararlı sıralamayı korur.
- **Quick Sort (Median-of-Three):** İlk-orta-son elemanların medyanını pivot seçer, $N < 16$ alt dizilerde Insertion Sort'a geçer ve küçük alt parçayı rekürsif, büyüğünü döngü ile (tail-loop) işleyerek yığın derinliğini $O(\log N)$ ile sınırlar ve Merge Sort'un yarısı kadar bellek (`391 KB` vs. `782 KB` @ `50.000`) tüketir.

### 3.2. Tek Sepet Optimizasyonu: 0/1 Knapsack Dinamik Programlama (`KnapsackDpSolver.cs`)
Tek seferde taşınacak ürün alt kümesini seçmek için 1 boyutlu değer dizisi `dp[0..W]` tersten güncellenir. Hangi ürünün seçildiğini geri izlemek için standart `bool[,]` matrisi yerine `ulong[]` tabanlı bit-paketlenmiş karar matrisi kullanılır; böylece `N = 50.000` ve `W = 150` ölçeğinde karar tablosu `50.000 * 151 / 8 ≈ 943 KB` belleğe sığar.

### 3.3. Açgözlü Yükleme Yaklaşımları (`GreedyPackingSolver.cs`)
- **Greedy Öncelik/Yük Yoğunluğu (`SolveGreedyDensitySingleBasket`):** Ürünleri `PriorityScore / CapacityCost` oranına göre `MergeSortEngine` ile sıralar ve kapasite dolana kadar ekler. Kesirli seçime izin verilmeyen 0/1 kısıtında yüksek yoğunluklu ancak kapasite boşluğu bırakan kalemler yüzünden optimal dışı kalabilir.
- **Greedy First-Fit Decreasing Bin Packing (`SolveFirstFitDecreasing`):** Tüm sipariş havuzunu kutulara bölmek için ürünleri kapasite maliyetine göre azalan sırada dizer. Uygun en küçük indeksli kutuyu doğrusal `O(B)` tarama yerine yapraklarında kalan boşluğu tutan Max-Segment-Tree üzerinde `O(log B)` sürede bulur; toplam karmaşıklık `O(N log N + N log B)` olur.

### 3.4. Ağırlıklı 2D Rota Planlama (`PathfinderCore.cs`, `DijkstraPathfinder.cs`, `AStarPathfinder.cs`)
Depo ızgarası 4-komşuluklu ağırlıklı graf olarak modellenir:
- Normal koridor, başlangıç, teslimat ve hedef raf hücrelerinin geçiş maliyeti `1`, dar koridor `2`, yoğun koridor `4` birimdir.
- Ara raf hücreleri üzerinden geçiş engellenmiştir; ayrıca bitişik iki raf arasında koridora çıkmadan doğrudan geçişe izin verilmez.
- Öncelik kuyruğu olarak sıfırdan yazılmış `BinaryMinHeap<PathNode>` kullanılır. Dijkstra sezgisel terimi `h(n) = 0` alırken, A\* Search kabul edilebilir (admissible) Manhattan mesafesini `h(n) = |r - r_goal| + |c - c_goal|` olarak kullanır ve `f(n)` eşitliğinde daha küçük `h(n)` değerine öncelik verir. En düşük geçiş maliyeti `1` olduğu için Manhattan sezgiseli hiçbir zaman gerçek maliyeti aşmaz ve optimal rota garantisi bozulmaz.

### 3.5. Çok Duraklı Tur Planlayıcı (`MultiStopTourPlanner.cs`)
Tam AGV görevinde robot şarj istasyonundan başlar, 0/1 Knapsack DP ile seçilen ürünlerin benzersiz raf koordinatlarını kullanıcı seçimine göre En Yakın Komşu (`O(K^2)`) veya $K \le 12$ için kesin optimal **Held-Karp Bitmask Dinamik Programlama** (`O(K^2 \cdot 2^K)`) ile sıralar; her raf ayağını ve son teslimat ayağını paylaşımlı `PathfinderWorkspace` tamponlarıyla Dijkstra veya A\* üzerinden birleştirir.

---

## 4. Teorik Big-O Zaman ve Bellek Karmaşıklığı Analizi

| Algoritma | Tasarım Yaklaşımı | En İyi Zaman | Ortalama Zaman | En Kötü Zaman | Bellek Karmaşıklığı |
| :--- | :--- | :--- | :--- | :--- | :--- |
| **Merge Sort** | Böl ve Yönet (Kararlı) | $O(N \log N)$ | $O(N \log N)$ | $O(N \log N)$ | $O(N)$ |
| **Quick Sort (Median-3)** | Böl ve Yönet (Yerinde) | $O(N \log N)$ | $O(N \log N)$ | $O(N^2)$ | $O(\log N)$ |
| **0/1 Knapsack DP** | Dinamik Programlama | $O(N \cdot W)$ | $O(N \cdot W)$ | $O(N \cdot W)$ | $O(W + N \cdot W / 64)$ |
| **Greedy Yoğunluk** | Açgözlü | $O(N \log N)$ | $O(N \log N)$ | $O(N \log N)$ | $O(N)$ |
| **Greedy FFD (Segment Tree)** | Açgözlü + Ağaç Yapısı | $O(N \log N)$ | $O(N \log N + N \log B)$ | $O(N \log N + N \log B)$ | $O(N + B)$ |
| **Dijkstra** | Graf / Açgözlü | $O((V + E) \log V)$ | $O((V + E) \log V)$ | $O((V + E) \log V)$ | $O(V)$ |
| **A\* Search (Manhattan)** | Graf + Sezgisel | $O(d)$ | $O(b^d)$ / $O(E \log V)$ altı | $O((V + E) \log V)$ | $O(V)$ |
| **Çok Duraklı Tur (NN / Held-Karp)** | Sezgisel / Bitmask DP | $O(K^2 + K \cdot E \log V)$ | $O(K^2 + K \cdot E \log V)$ | $O(K^2 \cdot 2^K + K \cdot V \log V)$ | $O(V + K \cdot 2^K)$ |

Not: $N$ sipariş sayısını, $W$ tam sayı sepet kapasitesini, $B$ açılan kutu sayısını, $V = R \times C$ ızgara hücre sayısını, $E \le 4V$ kenar sayısını ve $K$ sepetteki benzersiz raf durağı sayısını ifade eder.

---

## 5. Sıfırdan Kodlama ve Hazır Fonksiyon Gerekçelendirmesi

Yönerge Madde 5 uyarınca algoritmaların temel karar ve veri yapısı mantığı tamamen öğrenciler tarafından `AgvSimulator.Core` altında kodlanmıştır. `Array.Sort`, `List<T>.Sort`, `Enumerable.OrderBy` ve `PriorityQueue<TElement, TPriority>` yapıları kullanılmamıştır.

Kullanılan standart .NET çerçeve yardımcıları ve teknik gerekçeleri aşağıdadır:

| Kullanılan Yapı | Kullanıldığı Yer | Gerekçe |
| :--- | :--- | :--- |
| `Array.Copy` / `Array.Fill` / `Array.Resize` / `Array.Clear` | `MergeSortEngine`, `PathfinderCore`, `BinaryMinHeap` | Karşılaştırma veya öncelik kararı içermeyen sabit blok bellek ilklendirme ve dinamik dizi yeniden boyutlandırma işlemleridir; algoritmik karmaşıklığı değiştirmez. |
| `List<T>`, `HashSet<int>`, `Dictionary<int, int>` | Sonuç listeleri, `MainViewModel` satır eşleştirme | Yalnızca algoritma çıktısı biriktirme ve arayüz tablosunda ID eşleştirme amacıyla kullanılmıştır; arama ve sıralama mantığında yer almaz. |
| `BitOperations.RoundUpToPowerOf2` | `GreedyPackingSolver.SolveFirstFitDecreasing` | Segment ağacı yaprak kapasitesini bir sonraki 2'nin kuvvetine yuvarlayan $O(1)$ donanım bit işlemidir. |
| `Stopwatch.GetTimestamp`, `GC.GetAllocatedBytesForCurrentThread` | Tüm çekirdek algoritmalar | Mikrosaniye hassasiyetinde çalışma süresi ve iş parçacığı bazlı yönetilen bellek tahsisi ölçümü için ölçüm aracı olarak kullanılmıştır. |
| `Queue<GridCoordinate>` | `WarehouseGrid.PruneUnreachableShelves` | Yalnızca sentetik rastgele harita üretimi sırasında duvarlarla tamamen kapanmış erişilemez rafları temizleyen yardımcı harita hazırlama adımıdır; deneysel rota algoritması değildir. |

---

## 6. Test Verileri, Deney Koşulları ve Performans Analizi (`100` – `50.000`)

### 6.1. Deney Ortamı ve Test Koşulları
- **İşlemci:** 13th Gen Intel Core i9-13900H (14 Çekirdek, 20 Mantıksal İşlemci)
- **Bellek ve İşletim Sistemi:** 15,6 GB RAM, Windows 11 (`Microsoft Windows NT 10.0.26300.0`)
- **Çalışma Zamanı ve Derleme Kipi:** .NET `9.0.321`, `Release` yapılandırması
- **Isınma ve İzolasyon:** `BenchmarkRunner.Warmup()` ile 35 iterasyon Tier-1 JIT ısınması ve ardından her ölçek öncesi `GC.Collect()` + `GC.WaitForPendingFinalizers()` çağrısı uygulanmıştır.
- **Veri Üretim Parametreleri (`DatasetGenerator` & `WarehouseGrid`):**
  - Sipariş verileri deterministik tohumlarla (`seed = 1000 + ölçek_indeksi`) üretilmiştir; ağırlık `2–45 kg`, hacim `2–50 desi`, öncelik `15–250`, teslim süresi `15–480 dk` aralığındadır.
  - Izgaralar `seed = 2000 + ölçek_indeksi` ile üretilmiş, başlangıç–hedef arasında en az bir geçilebilir koridor garantisi sağlanmıştır.
  - Sabit deney parametreleri: `BasketCapacity = 150`, `CapacityMode = WeightKg`.

### 6.2. Ölçeklere Göre Deneysel Ölçümler

| Ölçek ($N$) | Izgara ($R \times C$) | Merge Sort (ms / KB / Karş.) | Quick Sort (ms / KB / Karş.) | 0/1 Knapsack DP (ms / KB / Puan) | Greedy Yoğunluk (ms / KB / % Kayıp) | Greedy FFD (ms / KB / Kutu / Teorik Min) | Dijkstra (ms / KB / Kare / Maliyet) | A\* Search (ms / KB / Kare / Maliyet) | A\* Kare Tasarrufu |
| ---: | :---: | :---: | :---: | :---: | :---: | :---: | :---: | :---: | ---: |
| **100** | `10x10` | 0,016 ms / 2 KB / 599 | 0,014 ms / 1 KB / 690 | 0,027 ms / 3 KB / 3.391 | 0,021 ms / 2 KB / %1,15 | 0,034 ms / 6 KB / 16 / 16 | 0,013 ms / 3 KB / 55 / 14 | 0,009 ms / 3 KB / 20 / 14 | **%63,64** |
| **1.000** | `32x32` | 0,192 ms / 16 KB / 9.338 | 0,176 ms / 8 KB / 10.323 | 0,089 ms / 21 KB / 7.731 | 0,254 ms / 17 KB / %0,00 | 0,414 ms / 58 KB / 158 / 158 | 0,129 ms / 25 KB / 680 / 66 | 0,154 ms / 27 KB / 492 / 66 | **%27,65** |
| **5.000** | `71x71` | 0,912 ms / 79 KB / 58.352 | 0,960 ms / 40 KB / 66.167 | 0,374 ms / 94 KB / 13.029 | 2,816 ms / 105 KB / %0,00 | 3,394 ms / 308 KB / 798 / 798 | 0,714 ms / 117 KB / 3.569 / 151 | 0,702 ms / 127 KB / 2.285 / 151 | **%35,98** |
| **10.000** | `100x100` | 1,946 ms / 157 KB / 126.549 | 1,898 ms / 79 KB / 147.459 | 0,725 ms / 188 KB / 15.766 | 3,981 ms / 209 KB / %0,00 | 6,252 ms / 614 KB / 1.558 / 1.558 | 1,286 ms / 286 KB / 7.239 / 210 | 0,697 ms / 155 KB / 2.305 / 210 | **%68,16** |
| **50.000** | `224x224` | 12,891 ms / 782 KB / 747.871 | 12,601 ms / 391 KB / 852.463 | 4,115 ms / 925 KB / 18.314 | 15,519 ms / 905 KB / %0,00 | 21,948 ms / 2.941 KB / 7.837 / 7.837 | 7,156 ms / 1.332 KB / 36.740 / 472 | 5,044 ms / 922 KB / 14.995 / 472 | **%59,19** |

### 6.3. Çözüm Kalitesi, Karşı-Örnek ve Ölçeklenebilirlik Değerlendirmesi

1. **Rota Doğruluğu ve Arama Tasarrufu:** Tüm 5 ölçekte Dijkstra ve A\* Search birebir aynı toplam yol maliyetini (`14`, `66`, `151`, `210`, `472`) bulmuştur. A\* Search, Manhattan sezgiseli sayesinde hedefe doğru odaklanarak Dijkstra'ya kıyasla **%27,65 ile %68,16** arasında daha az kare taramış; paylaşımlı `PathfinderWorkspace` ve 1D bellek düzeniyle `50.000` hücreli (`224x224`) ızgarada Dijkstra `7,156 ms`, A\* ise `5,044 ms` ve `922 KB` ile sonuçlanmıştır.
2. **Sıralama Ölçeklenebilirliği (Merge Sort vs. Quick Sort):** $N=100$'den $N=50.000$'e ($500\times$ artış) çıkıldığında `MergeSortEngine` `12,891 ms` (`782 KB`) sürede kararlı sıralama sunarken, `QuickSortEngine` (Median-of-Three + Insertion fallback) `12,601 ms` süreyle neredeyse aynı hızda yalnızca **`391 KB`** bellek (`%50` tasarruf) tüketmiştir.
3. **DP vs. Açgözlü ve "Açgözlü Tuzağı" Karşı-Örneği:** Rastgele geniş havuzlarda (`N >= 1.000`) küçük maliyetli yüksek puanlı kalemlerin bolluğu nedeniyle Greedy Yoğunluk `%0,00` kayba yaklaşsa da, `N = 100` ölçeğinde `%1,15` kayıp (`3.352` vs `3.391`) ve `DatasetGenerator.CreateGreedyTrapDataset` karşı-örneğinde (`W = 100`) belirgin sapma gözlenmiştir:
   - **0/1 Knapsack DP:** `TUZAK-02` (`50 kg, 150`) + `TUZAK-03` (`50 kg, 150`) = **300 puan** (`100/100 kg`, %0 kayıp).
   - **Greedy Yoğunluk:** İlk sıradaki `TUZAK-01` (`51 kg, 158`, yoğunluk `3,10`) ve ardından `TUZAK-05` (`45 kg, 70`) seçimiyle `96 kg`, **228 puan** (%24,00 kayıp).
   - **Greedy FFD (1. Kutu):** En ağır kalem `TUZAK-04` (`88 kg, 110`) + `TUZAK-06` (`12 kg, 18`) ile `100 kg`, **128 puan** (%57,33 kayıp).
4. **Sözde-Polinom Ölçeklenebilirlik Sınırı:** `0/1 Knapsack DP`, sabit `W = 150` kapasitede $O(N \cdot W)$ doğrusal ölçeklendiği için `50.000` siparişte `4,115 ms` ve `925 KB` ile son derece hızlıdır; ancak kapasite `W` on binlere çıktığında hem zaman hem bellek $W$ ile doğru orantılı artar (`64.000.000` hücre üst sınırı ile korunmuştur). Çok yüksek kapasiteli sürekli seferlerde `Greedy FFD (Max-Segment-Tree)` yaklaşımı tüm 5 ölçekte teorik alt sınıra (`TheoreticalMinBins`) eşit kutu sayısı (`16, 158, 798, 1.558, 7.837`) elde ederek güçlü bir ölçeklenebilirlik alternatifi sunmuştur.

---

## 7. Otomatik Doğrulama Testleri (`AgvSimulator.Tests`)

`tests/AgvSimulator.Tests/Program.cs` altında çalıştırılan **8/8 başarılı** doğrulama testinin kapsamı:
1. **BinaryMinHeap:** Boş yığın istisnası, tek eleman ve `1.000` rastgele sayıda artan sırada çıkarma doğrulaması.
2. **Merge & Quick Sort:** Boş, tekil, eşit anahtarlı kararlılık kontrolü, `QuickSortEngine` paritesi ve `10.000` rastgele siparişte çoklu alan sıralama doğrulaması.
3. **Dijkstra vs. A\* Eşitliği:** 3 şablon harita + 10 rastgele `30x40` haritada birebir maliyet eşitliği, 4-komşuluk sürekliliği ve düğüm sayısı üst sınırı (`A* <= Dijkstra`).
4. **Engel & Ağırlık Kanıtı:** Kapalı hedefte `Found = false` dönüşü ve `4x` yoğun koridor yerine `1x` yan koridorun (`maliyet = 6 < 13`) seçilmesi.
5. **MultiStopTourPlanner:** Çok duraklı raftan teslimata tam tur eşitliği, `Held-Karp DP <= NearestNeighbor` maliyet doğrulaması, bitişik raf arası ışınlanma engeli ve ulaşılamayan rafta güvenli çıkış.
6. **KnapsackDpSolver Brute-Force İspatı:** `N = 15` için $2^{15} = 32.768$ alt kümenin tamamını tarayan kaba kuvvet çözümüyle birebir puan eşitliği.
7. **GreedyPackingSolver & Kapasite Sınırları:** Açgözlü Tuzağı doğrulaması, `500` ürünlük FFD kutu kapasite bütünlüğü, `N = 1000 / W = 45.000` bit-matris doğrulaması, `CombinedUnit` modu ve `capacity = 0 / -1` uç durumları.
8. **BenchmarkRunner Entegrasyonu:** `100` – `50.000` ölçeklerinde maliyet eşitliği, bellek metriklerinin negatif olmaması ve UTF-8 BOM CSV dışa aktarım formatı doğrulaması.
