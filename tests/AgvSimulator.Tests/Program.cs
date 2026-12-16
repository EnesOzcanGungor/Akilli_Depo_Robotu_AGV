using System.Text;
using AgvSimulator.Core.Algorithms.Packing;
using AgvSimulator.Core.Algorithms.Pathfinding;
using AgvSimulator.Core.Algorithms.Sorting;
using AgvSimulator.Core.DataStructures;
using AgvSimulator.Core.Models;
using AgvSimulator.Core.Services;

Console.OutputEncoding = Encoding.UTF8;

int passed = 0;
int failed = 0;

void RunTest(string name, Action testAction)
{
    try
    {
        testAction();
        passed++;
        Console.WriteLine($"[PASS] {name}");
    }
    catch (Exception ex)
    {
        failed++;
        Console.WriteLine($"[FAIL] {name} -> {ex.Message}");
    }
}

void Assert(bool condition, string message)
{
    if (!condition)
    {
        throw new InvalidOperationException(message);
    }
}

// 1. BinaryMinHeap Testleri
RunTest("BinaryMinHeap: 1.000 rastgele elemanda artan sırada çıkarma ve sınır durumları", () =>
{
    var heap = new BinaryMinHeap<int>((a, b) => a.CompareTo(b));
    Assert(heap.IsEmpty, "Başlangıçta yığın boş olmalı.");

    bool threwOnEmpty = false;
    try { heap.Pop(); } catch (InvalidOperationException) { threwOnEmpty = true; }
    Assert(threwOnEmpty, "Boş yığında Pop() InvalidOperationException fırlatmalı.");

    heap.Push(42);
    Assert(heap.Peek() == 42 && heap.Pop() == 42 && heap.IsEmpty, "Tek eleman testi başarısız.");

    var rng = new Random(123);
    for (int i = 0; i < 1000; i++)
    {
        heap.Push(rng.Next(-5000, 5000));
    }

    int prev = int.MinValue;
    int count = 0;
    while (!heap.IsEmpty)
    {
        int curr = heap.Pop();
        Assert(curr >= prev, $"Min-Heap sırası bozuldu: {curr} < {prev}");
        prev = curr;
        count++;
    }
    Assert(count == 1000, "Çıkarılan eleman sayısı 1000 olmalı.");
});

// 2. MergeSortEngine Testleri
RunTest("MergeSortEngine: Boş, tekil, ters sıralı, kararlılık ve 10.000 rastgele sipariş", () =>
{
    SortResult emptyRes = MergeSortEngine.SortOrdersByDeadline([]);
    Assert(emptyRes.SortedItems.Length == 0, "Boş dizi sonucu boş olmalı.");

    var single = new List<OrderItem>
    {
        new() { Id = 1, DeadlineMinutes = 30, PriorityScore = 50 }
    };
    SortResult singleRes = MergeSortEngine.SortOrdersByDeadline(single);
    Assert(singleRes.SortedItems.Length == 1 && singleRes.SortedItems[0].Id == 1, "Tekil sıralama hatalı.");

    // Kararlılık (aynı DeadlineMinutes ve PriorityScore değerlerinde Id sırası korunmalı)
    var stabilityList = new List<OrderItem>
    {
        new() { Id = 10, DeadlineMinutes = 40, PriorityScore = 100 },
        new() { Id = 20, DeadlineMinutes = 40, PriorityScore = 100 },
        new() { Id = 30, DeadlineMinutes = 20, PriorityScore = 80 },
        new() { Id = 40, DeadlineMinutes = 40, PriorityScore = 120 }
    };
    SortResult stabRes = MergeSortEngine.SortOrdersByDeadline(stabilityList);
    Assert(stabRes.SortedItems[0].Id == 30, "En düşük deadline 30 önce gelmeli.");
    Assert(stabRes.SortedItems[1].Id == 40, "Aynı deadline'da yüksek öncelik 40 önce gelmeli.");
    Assert(stabRes.SortedItems[2].Id == 10 && stabRes.SortedItems[3].Id == 20, "Kararlılık korunmadı.");

    // 10.000 rastgele sipariş
    List<OrderItem> many = DatasetGenerator.CreateOrders(10_000, seed: 77);
    SortResult manyRes = MergeSortEngine.SortOrdersByDeadline(many);
    Assert(manyRes.SortedItems.Length == 10_000, "10.000 sipariş uzunluğu korunmalı.");
    for (int i = 1; i < manyRes.SortedItems.Length; i++)
    {
        OrderItem p = manyRes.SortedItems[i - 1];
        OrderItem c = manyRes.SortedItems[i];
        bool validOrder = p.DeadlineMinutes < c.DeadlineMinutes
            || (p.DeadlineMinutes == c.DeadlineMinutes && p.PriorityScore > c.PriorityScore)
            || (p.DeadlineMinutes == c.DeadlineMinutes && p.PriorityScore == c.PriorityScore && p.Id <= c.Id);
        Assert(validOrder, $"Sıra bozuldu index {i}");
    }

    // QuickSortEngine doğruluk ve MergeSort ile birebir eşdeğerlik doğrulaması
    SortResult quickEmpty = QuickSortEngine.SortOrdersByDeadline([]);
    Assert(quickEmpty.SortedItems.Length == 0, "QuickSort boş dizi sonucu boş olmalı.");
    SortResult quickMany = QuickSortEngine.SortOrdersByDeadline(many);
    Assert(quickMany.SortedItems.Length == manyRes.SortedItems.Length, "QuickSort 10.000 uzunluğu korumalı.");
    for (int i = 0; i < manyRes.SortedItems.Length; i++)
    {
        Assert(quickMany.SortedItems[i].Id == manyRes.SortedItems[i].Id,
            $"QuickSort vs MergeSort çıktı farkı index={i}");
    }
});

// 3. Dijkstra vs A* Search Optimalite ve Yol Geçerliliği Testleri
RunTest("Dijkstra vs. A* Search: 10 rastgele ve 3 şablon haritada birebir maliyet eşitliği", () =>
{
    var maps = new List<WarehouseGrid>
    {
        WarehouseGrid.CreateStandardEcommerceMap(),
        WarehouseGrid.CreateCongestedCorridorsMap(),
        WarehouseGrid.CreateMazeStressMap()
    };
    for (int s = 1; s <= 10; s++)
    {
        maps.Add(WarehouseGrid.CreateRandomBenchmarkMap(30, 40, seed: 500 + s));
    }

    foreach (WarehouseGrid map in maps)
    {
        PathResult d = DijkstraPathfinder.FindShortestPath(map, map.Start, map.Goal);
        PathResult a = AStarPathfinder.FindShortestPath(map, map.Start, map.Goal);

        Assert(d.Found && a.Found, "Geçerli haritada iki algoritma da hedefi bulmalı.");
        Assert(d.TotalCost == a.TotalCost, $"Maliyetler eşit olmalı! Dijkstra={d.TotalCost}, A*={a.TotalCost}");
        Assert(a.VisitedNodeCount <= d.VisitedNodeCount,
            $"Admissible + tie-break A* Dijkstra'dan fazla düğüm açmamalı: A*={a.VisitedNodeCount}, D={d.VisitedNodeCount}");

        // Yol sürekliliği ve 4-komşuluk kontrolü
        Assert(a.Path[0] == map.Start && a.Path[^1] == map.Goal, "Başlangıç veya bitiş koordinatı hatalı.");
        for (int i = 1; i < a.Path.Count; i++)
        {
            int manhattan = a.Path[i - 1].ManhattanDistance(a.Path[i]);
            Assert(manhattan == 1, $"Yolda sıçrama tespit edildi: {a.Path[i - 1]} -> {a.Path[i]}");
            Assert(map.IsWalkable(a.Path[i], map.Start, map.Goal), "Yol yürünebilir olmayan hücreden geçiyor.");
        }
    }
});

RunTest("Dijkstra vs. A* Search: Duvarla kapatılmış hedefte güvenli çıkış ve ağırlıklı zemin seçimi", () =>
{
    var blocked = new WarehouseGrid(8, 8);
    for (int r = 0; r < 8; r++)
    {
        blocked.Cells[r, 4] = CellType.Obstacle;
    }
    PathResult dBlock = DijkstraPathfinder.FindShortestPath(blocked, blocked.Start, blocked.Goal);
    PathResult aBlock = AStarPathfinder.FindShortestPath(blocked, blocked.Start, blocked.Goal);
    Assert(!dBlock.Found && !aBlock.Found, "Kapatılmış hedefte Found=false dönmeli.");

    // Ağırlıklı zemin kanıtı: 1x etrafından dolaşmak 4x düz geçmekten ucuzdur
    var weighted = new WarehouseGrid(5, 7);
    weighted.SetEndpoints(new GridCoordinate(2, 1), new GridCoordinate(2, 5));
    // Orta hat: (2,2), (2,3), (2,4) = 4+4+4+1 = 13 maliyet (4 adım)
    weighted.Cells[2, 2] = CellType.CongestedZone4x;
    weighted.Cells[2, 3] = CellType.CongestedZone4x;
    weighted.Cells[2, 4] = CellType.CongestedZone4x;
    // Üst hat (row 1): (1,1)->(1,2)->(1,3)->(1,4)->(1,5)->(2,5) = 6 adım, maliyet = 6
    PathResult dw = DijkstraPathfinder.FindShortestPath(weighted, weighted.Start, weighted.Goal);
    PathResult aw = AStarPathfinder.FindShortestPath(weighted, weighted.Start, weighted.Goal);
    Assert(dw.Found && aw.Found && dw.TotalCost == 6 && aw.TotalCost == 6,
        $"4x yoğun koridor yerine 1x koridor seçilmeliydi (beklenen 6, D={dw.TotalCost}, A*={aw.TotalCost}).");
});

RunTest("MultiStopTourPlanner: Çok duraklı tam AGV sipariş turu eşitliği", () =>
{
    WarehouseGrid grid = WarehouseGrid.CreateStandardEcommerceMap();
    List<OrderItem> orders = DatasetGenerator.CreateOrders(12, grid, seed: 88);
    PackingResult basket = KnapsackDpSolver.SolveSingleBasket(orders, 120, CapacityMode.WeightKg);

    PathResult dTour = MultiStopTourPlanner.PlanFullTour(grid, basket.SelectedItems, useAStar: false);
    PathResult aTour = MultiStopTourPlanner.PlanFullTour(grid, basket.SelectedItems, useAStar: true);

    Assert(dTour.Found && aTour.Found, "Tam tur hedefe ulaşmalı.");
    Assert(dTour.TotalCost == aTour.TotalCost, $"Tam tur maliyetleri eşit olmalı: D={dTour.TotalCost}, A*={aTour.TotalCost}");
    Assert(aTour.VisitedNodeCount <= dTour.VisitedNodeCount, "A* tam turda daha az veya eşit kare taramalı.");

    // Bitişik raftan rafa ışınlanma engeli ve ulaşılamayan rafta boş rota sözleşmesi
    var shelfGrid = new WarehouseGrid(5, 6);
    shelfGrid.SetCell(2, 2, CellType.Shelf);
    shelfGrid.SetCell(2, 3, CellType.Shelf);
    PathResult shelfJumpA = AStarPathfinder.FindShortestPath(shelfGrid, new GridCoordinate(2, 2), new GridCoordinate(2, 3));
    Assert(shelfJumpA.Found && shelfJumpA.TotalCost > 1,
        $"Bitişik raflar arasında koridordan dolaşılmalı (maliyet > 1, gelen={shelfJumpA.TotalCost}).");

    var unreachGrid = new WarehouseGrid(6, 6);
    for (int r = 0; r < 6; r++) unreachGrid.SetCell(r, 3, CellType.Obstacle);
    var unreachOrder = new OrderItem { Id = 1, WeightKg = 5, PriorityScore = 50, ShelfLocation = new GridCoordinate(2, 4) };
    PathResult unreachTour = MultiStopTourPlanner.PlanFullTour(unreachGrid, [unreachOrder], useAStar: true);
    Assert(!unreachTour.Found && unreachTour.Path.Count == 0 && unreachTour.PathStepCount == 0,
        "Ulaşılamayan rafta Found=false ve Path boş dönmeli.");

    // Held-Karp DP vs Manhattan Nearest Neighbor: Duvarlı haritada Held-Karp daha düşük toplam tur maliyeti bulmalı
    var wallTourGrid = new WarehouseGrid(9, 11);
    wallTourGrid.SetEndpoints(new GridCoordinate(4, 4), new GridCoordinate(3, 2));
    // Dikey duvar (r=0..7, c=3): A(4,2) Manhattan'da Start(4,4)'e en yakın (2 < 4) görünür ama duvar nedeniyle 10 adımda ulaşılır;
    // Goal(3,2) duvar arkasında olduğundan B(4,8)->A(4,2)->Goal(3,2) sırası (19) NN sırasından (A->B->G = 39) çok daha ucuzdur.
    for (int r = 0; r <= 7; r++) wallTourGrid.SetCell(r, 3, CellType.Obstacle);
    wallTourGrid.SetCell(4, 2, CellType.Shelf);
    wallTourGrid.SetCell(4, 8, CellType.Shelf);
    var hkItems = new List<OrderItem>
    {
        new() { Id = 1, WeightKg = 1, PriorityScore = 10, ShelfLocation = new GridCoordinate(4, 2) },
        new() { Id = 2, WeightKg = 1, PriorityScore = 10, ShelfLocation = new GridCoordinate(4, 8) }
    };
    PathResult nnTour = MultiStopTourPlanner.PlanFullTour(wallTourGrid, hkItems, useAStar: true, useHeldKarp: false);
    PathResult hkTour = MultiStopTourPlanner.PlanFullTour(wallTourGrid, hkItems, useAStar: true, useHeldKarp: true);
    Assert(nnTour.Found && hkTour.Found && hkTour.TotalCost < nnTour.TotalCost,
        $"Held-Karp tur maliyeti duvarlı haritada En Yakın Komşu'dan kesinlikle düşük olmalı (HK={hkTour.TotalCost}, NN={nnTour.TotalCost}).");
});

// 4. Knapsack DP vs Greedy / FFD Testleri
RunTest("KnapsackDpSolver: N=15 Kaba Kuvvet (Brute-Force) ile %100 birebir optimalite kanıtı", () =>
{
    List<OrderItem> items = DatasetGenerator.CreateOrders(15, seed: 99);
    const int capacity = 95;

    PackingResult dp = KnapsackDpSolver.SolveSingleBasket(items, capacity, CapacityMode.WeightKg);

    // 2^15 kaba kuvvet taraması
    int bestBrutePriority = 0;
    int n = items.Count;
    for (int mask = 0; mask < (1 << n); mask++)
    {
        int w = 0;
        int p = 0;
        for (int i = 0; i < n; i++)
        {
            if ((mask & (1 << i)) != 0)
            {
                w += items[i].GetCapacityCost(CapacityMode.WeightKg);
                p += items[i].PriorityScore;
            }
        }
        if (w <= capacity && p > bestBrutePriority)
        {
            bestBrutePriority = p;
        }
    }

    Assert(dp.TotalPriority == bestBrutePriority,
        $"DP optimalite hatası! DP={dp.TotalPriority}, BruteForce={bestBrutePriority}");
    Assert(dp.UsedCapacity <= capacity, "Kapasite sınırı aşıldı.");
});

RunTest("GreedyPackingSolver: Açgözlü Tuzağı (Counterexample) ve FFD tüm ürün yerleştirme kanıtı", () =>
{
    List<OrderItem> trap = DatasetGenerator.CreateGreedyTrapDataset();
    var (dp, density, ffd) = PackingComparisonService.ComputeComparison(trap, 100, CapacityMode.WeightKg);

    Assert(dp.TotalPriority == 300, $"Tuzak verisinde DP=300 olmalıydı, gelen={dp.TotalPriority}");
    Assert(dp.TotalPriority > density.TotalPriority && density.OptimalityGapPercent > 0,
        "Greedy Yoğunluk tuzak verisinde DP'den düşük kalmalı.");
    Assert(dp.TotalPriority > ffd.TotalPriority && ffd.OptimalityGapPercent > 0,
        "Greedy FFD tuzak verisinde DP'den düşük kalmalı.");

    // 500 ürünlük FFD Bin Packing bütünlük testi
    List<OrderItem> batch = DatasetGenerator.CreateOrders(500, seed: 303);
    PackingResult ffd500 = GreedyPackingSolver.SolveFirstFitDecreasing(batch, 150, CapacityMode.VolumeDesi);
    int placedCount = 0;
    foreach (BinContainer bin in ffd500.AllBins)
    {
        Assert(bin.UsedCapacity <= bin.Capacity, $"Kutu #{bin.BinIndex} kapasiteyi aştı.");
        placedCount += bin.Items.Count;
    }
    Assert(placedCount == 500, $"Tüm 500 ürün yerleştirilmeliydi, yerleşen={placedCount}");
    Assert(ffd500.AllBins.Count >= ffd500.TheoreticalMinBins, "Kutu sayısı teorik alt sınırdan az olamaz.");

    // Bit-paketlenmiş karar matrisi yolu ve capacity == 0 / < 0 uç durum doğrulaması
    List<OrderItem> bitTestItems = DatasetGenerator.CreateOrders(1000, seed: 404, maxItemCapacityCost: 100);
    PackingResult bitDp = KnapsackDpSolver.SolveSingleBasket(bitTestItems, 45_000, CapacityMode.WeightKg);
    Assert(bitDp.UsedCapacity <= 45_000 && bitDp.TotalPriority > 0, "Bit-paketlenmiş DP matrisi başarısız.");

    PackingResult zeroCapDp = KnapsackDpSolver.SolveSingleBasket(bitTestItems, 0, CapacityMode.WeightKg);
    Assert(zeroCapDp.SelectedItems.Count == 0 && zeroCapDp.TotalPriority == 0, "Kapasite=0 boş dönmeli.");

    bool threwNeg = false;
    try { KnapsackDpSolver.SolveSingleBasket(bitTestItems, -1, CapacityMode.WeightKg); }
    catch (ArgumentOutOfRangeException) { threwNeg = true; }
    Assert(threwNeg, "Negatif kapasitede ArgumentOutOfRangeException fırlatılmalı.");
    // Birleşik yük birimi (CombinedUnit) modu brute-force optimalite ve tutarlılık doğrulaması
    var (dpComb, densityComb, ffdComb) = PackingComparisonService.ComputeComparison(trap, 100, CapacityMode.CombinedUnit);
    int bestCombBrute = 0;
    for (int mask = 0; mask < (1 << trap.Count); mask++)
    {
        int w = 0, p = 0;
        for (int i = 0; i < trap.Count; i++)
        {
            if ((mask & (1 << i)) != 0)
            {
                w += trap[i].GetCapacityCost(CapacityMode.CombinedUnit);
                p += trap[i].PriorityScore;
            }
        }
        if (w <= 100 && p > bestCombBrute) bestCombBrute = p;
    }
    Assert(dpComb.TotalPriority == bestCombBrute && dpComb.TotalPriority >= densityComb.TotalPriority && dpComb.UsedCapacity <= 100 && ffdComb.AllBins.Count >= 1,
        $"CombinedUnit modunda DP brute-force ile eşleşmeli (DP={dpComb.TotalPriority}, Brute={bestCombBrute}).");
});

// 5. BenchmarkRunner (100 .. 50.000) Entegrasyon Testi
RunTest("BenchmarkRunner: 100, 1.000, 5.000, 10.000 ve 50.000 ölçekleri ve CSV dışa aktarım", () =>
{
    BenchmarkReport report = BenchmarkRunner.RunAllScales(basketCapacity: 150, mode: CapacityMode.WeightKg);
    Assert(report.Entries.Count == 5, "5 ölçek sonucu dönmeli.");

    foreach (BenchmarkScaleEntry e in report.Entries)
    {
        Assert(e.PathCostsMatch, $"Ölçek {e.ScaleN} Dijkstra/A* maliyeti uyuşmuyor.");
        Assert(e.AStarVisitedNodes <= e.DijkstraVisitedNodes, $"Ölçek {e.ScaleN} A* daha fazla kare taradı.");
        Assert(e.KnapsackDpPriority >= e.GreedyDensityPriority, $"Ölçek {e.ScaleN} DP < Greedy.");
        Assert(e.MergeSortMemoryKb >= 0 && e.KnapsackDpMemoryKb >= 0 && e.DijkstraMemoryKb >= 0 && e.AStarMemoryKb >= 0,
            $"Ölçek {e.ScaleN} bellek ölçümü negatif olamaz.");
        Console.WriteLine(
            $"   -> N={e.ScaleN,6:N0} | Merge={e.MergeSortMs,6:F2}ms ({e.MergeSortMemoryKb}KB) | Quick={e.QuickSortMs,6:F2}ms ({e.QuickSortMemoryKb}KB) | DP={e.KnapsackDpMs,6:F2}ms ({e.KnapsackDpMemoryKb}KB) | " +
            $"GreedyGap=%{e.GreedyDensityGapPercent,5:F2} | FFD={e.GreedyFfdTotalBins,5:N0} kutu | " +
            $"Dijkstra={e.DijkstraVisitedNodes,6:N0} ({e.DijkstraMs:F2}ms,{e.DijkstraMemoryKb}KB) vs A*={e.AStarVisitedNodes,6:N0} ({e.AStarMs:F2}ms,{e.AStarMemoryKb}KB) (%{e.AStarNodeReductionPercent:F1} tasarruf)");
    }

    string tempCsv = Path.Combine(Path.GetTempPath(), $"bmt317_test_{Guid.NewGuid():N}.csv");
    try
    {
        BenchmarkRunner.ExportToCsv(report, tempCsv);
        string[] lines = File.ReadAllLines(tempCsv);
        Assert(lines.Length == 6, $"CSV 1 başlık + 5 veri satırı olmalı (gelen={lines.Length}).");
        string[] headerCols = lines[0].Split(';');
        Assert(headerCols.Length == 36, $"CSV başlığı 36 sütun olmalı (gelen={headerCols.Length}).");
        for (int idx = 1; idx < lines.Length; idx++)
        {
            Assert(lines[idx].Split(';').Length == headerCols.Length, $"CSV satır #{idx} sütun sayısı başlıkla eşleşmeli.");
        }
        Assert(lines[0].Contains("MergeSort_KB") && lines[0].Contains("QuickSort_ms") && lines[0].Contains("Kapasite") && lines[0].Contains("Kisit_Modu") && lines[0].Contains("MergeSort_Yazma") && lines[0].Contains("Dijkstra_KB") && lines[0].Contains("AStar_KB"),
            "CSV başlığı sıralama, kapasite ve bellek (KB) sütunlarını içermeli.");
        Console.WriteLine("   -> CSV_HEADER: " + lines[0]);
        for (int idx = 1; idx < lines.Length; idx++)
        {
            Console.WriteLine("   -> CSV_ROW: " + lines[idx]);
        }
    }
    finally
    {
        if (File.Exists(tempCsv)) File.Delete(tempCsv);
    }

    // İptal edilmiş CancellationToken ve null CSV raporu sınır doğrulaması
    using var canceledCts = new CancellationTokenSource();
    canceledCts.Cancel();
    bool threwCancel = false;
    try { BenchmarkRunner.RunAllScales(150, CapacityMode.WeightKg, cancellationToken: canceledCts.Token); }
    catch (OperationCanceledException) { threwCancel = true; }
    Assert(threwCancel, "İptal edilmiş CancellationToken ile RunAllScales OperationCanceledException fırlatmalı.");

    bool threwNullReport = false;
    try { BenchmarkRunner.ExportToCsv(null!, tempCsv); }
    catch (ArgumentNullException) { threwNullReport = true; }
    Assert(threwNullReport, "Null BenchmarkReport ile ExportToCsv ArgumentNullException fırlatmalı.");

    // Sınır ve taşma korumaları (RED -> GREEN)
    var extremeItem = new OrderItem { Id = 1, WeightKg = int.MaxValue, VolumeDesi = int.MaxValue, PriorityScore = 10 };
    Assert(extremeItem.GetCapacityCost(CapacityMode.CombinedUnit) == int.MaxValue,
        $"CombinedUnit büyük girdide taşmamalı (gelen={extremeItem.GetCapacityCost(CapacityMode.CombinedUnit)}).");

    bool threwHugeCap = false;
    try { KnapsackDpSolver.SolveSingleBasket(report.Entries.Count > 0 ? DatasetGenerator.CreateOrders(10) : [], int.MaxValue, CapacityMode.WeightKg); }
    catch (ArgumentOutOfRangeException) { threwHugeCap = true; }
    Assert(threwHugeCap, "Aşırı DP kapasitesi ArgumentOutOfRangeException fırlatmalı.");

    var versionGrid = new WarehouseGrid(5, 5);
    int v0 = versionGrid.Version;
    versionGrid.SetCell(2, 2, CellType.Empty);
    Assert(versionGrid.Version == v0, "Aynı hücre tipi atanınca WarehouseGrid.Version artmamalı.");

    bool threwEmptyPath = false;
    try { BenchmarkRunner.ExportToCsv(report, "   "); }
    catch (ArgumentException) { threwEmptyPath = true; }
    Assert(threwEmptyPath, "Boş CSV dosya yolu ArgumentException fırlatmalı.");

    bool threwNegBench = false;
    try { BenchmarkRunner.RunAllScales(-1, CapacityMode.WeightKg); }
    catch (ArgumentOutOfRangeException) { threwNegBench = true; }
    Assert(threwNegBench, "Negatif BenchmarkRunner kapasitesi ArgumentOutOfRangeException fırlatmalı.");

    // DP MaxMatrixCells, WarehouseGrid boyut/şablon/sınır ve Benchmark max kapasite doğrulamaları
    bool threwDpMatrix = false;
    try { KnapsackDpSolver.SolveSingleBasket(DatasetGenerator.CreateOrders(50_000, seed: 11), 1500, CapacityMode.WeightKg); }
    catch (ArgumentOutOfRangeException) { threwDpMatrix = true; }
    Assert(threwDpMatrix, "DP matris hücre üst sınırı (64M) aşıldığında ArgumentOutOfRangeException fırlatılmalı.");

    bool threwGridSmall = false;
    try { _ = new WarehouseGrid(2, 5); }
    catch (ArgumentOutOfRangeException) { threwGridSmall = true; }
    Assert(threwGridSmall, "3'ten küçük ızgara boyutu reddedilmeli.");

    bool threwGridMaxCells = false;
    try { _ = new WarehouseGrid(4000, 4000); }
    catch (ArgumentOutOfRangeException) { threwGridMaxCells = true; }
    Assert(threwGridMaxCells, "MaxCells üzerindeki ızgara boyutu reddedilmeli.");

    bool threwStdTemplate = false;
    try { WarehouseGrid.CreateStandardEcommerceMap(10, 10); }
    catch (ArgumentOutOfRangeException) { threwStdTemplate = true; }
    Assert(threwStdTemplate, "Standart depo şablonu alt boyut sınırını denetlemeli.");

    bool threwMazeTemplate = false;
    try { WarehouseGrid.CreateMazeStressMap(8, 8); }
    catch (ArgumentOutOfRangeException) { threwMazeTemplate = true; }
    Assert(threwMazeTemplate, "Labirent şablonu alt boyut sınırını denetlemeli.");

    versionGrid.SetCell(-1, 0, CellType.Obstacle);
    GridCoordinate origStart = versionGrid.Start;
    versionGrid.SetEndpoints(new GridCoordinate(-1, 0), versionGrid.Goal);
    Assert(!versionGrid.IsWalkable(new GridCoordinate(-1, 0), versionGrid.Start, versionGrid.Goal)
        && versionGrid.Version == v0
        && versionGrid.Start == origStart,
        "Izgara dışı SetCell/SetEndpoints/IsWalkable güvenli çıkmalı.");

    bool threwMaxBenchCap = false;
    try { BenchmarkRunner.RunAllScales(int.MaxValue, CapacityMode.WeightKg); }
    catch (ArgumentOutOfRangeException) { threwMaxBenchCap = true; }
    Assert(threwMaxBenchCap, "BenchmarkRunner int.MaxValue kapasitesi reddedilmeli.");
});

Console.WriteLine();
Console.WriteLine($"Toplam: {passed + failed} test | Başarılı: {passed} | Başarısız: {failed}");
if (failed > 0)
{
    Environment.Exit(1);
}
