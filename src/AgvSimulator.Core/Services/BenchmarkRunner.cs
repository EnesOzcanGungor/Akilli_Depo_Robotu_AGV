using System.Globalization;
using System.Text;
using AgvSimulator.Core.Algorithms.Packing;
using AgvSimulator.Core.Algorithms.Pathfinding;
using AgvSimulator.Core.Algorithms.Sorting;
using AgvSimulator.Core.Models;

namespace AgvSimulator.Core.Services;

/// <summary>
/// Yönerge Madde 6 uyarınca 100, 1.000, 5.000, 10.000 ve 50.000 ölçeklerinde
/// tüm algoritmaların çalışma süresi, bellek kullanımı, düğüm sayısı ve optimalite farkını ölçer.
/// </summary>
public static class BenchmarkRunner
{
    public static readonly int[] DefaultScales = [100, 1_000, 5_000, 10_000, 50_000];

    private static readonly (int Rows, int Cols)[] GridDimensions =
    [
        (10, 10),    // ~100 hücre
        (32, 32),    // ~1.024 hücre
        (71, 71),    // ~5.041 hücre
        (100, 100),  // ~10.000 hücre
        (224, 224)   // ~50.176 hücre
    ];

    public static BenchmarkReport RunAllScales(
        int basketCapacity = 150,
        CapacityMode mode = CapacityMode.WeightKg,
        IProgress<BenchmarkProgress>? progress = null,
        CancellationToken cancellationToken = default)
    {
        if (basketCapacity < 0 || basketCapacity == int.MaxValue)
        {
            throw new ArgumentOutOfRangeException(nameof(basketCapacity), "Sepet kapasitesi geçerli aralıkta olmalıdır.");
        }

        cancellationToken.ThrowIfCancellationRequested();
        Warmup(mode, cancellationToken);

        var entries = new List<BenchmarkScaleEntry>(DefaultScales.Length);
        int total = DefaultScales.Length;

        for (int i = 0; i < total; i++)
        {
            cancellationToken.ThrowIfCancellationRequested();

            int n = DefaultScales[i];
            (int rows, int cols) = GridDimensions[i];

            progress?.Report(new BenchmarkProgress(
                i,
                total,
                $"Ölçek N = {n:N0} (Izgara {rows}x{cols}) çalıştırılıyor..."));

            ForceGcIsolation();
            BenchmarkScaleEntry entry = RunSingleScale(n, rows, cols, i, basketCapacity, mode, cancellationToken);
            entries.Add(entry);
        }

        progress?.Report(new BenchmarkProgress(total, total, "Tüm 5 ölçekli deney tamamlandı."));

        return new BenchmarkReport
        {
            GeneratedAt = DateTime.Now,
            BasketCapacity = basketCapacity,
            Mode = mode,
            Entries = entries
        };
    }

    private static BenchmarkScaleEntry RunSingleScale(
        int n,
        int rows,
        int cols,
        int seedOffset,
        int basketCapacity,
        CapacityMode mode,
        CancellationToken cancellationToken)
    {
        double mergeMs;
        long mergeComp;
        long mergeWrites;
        long mergeMemKb;

        double quickMs;
        long quickComp;
        long quickWrites;
        long quickMemKb;

        double dpMs;
        long dpMemKb;
        int dpPrio;

        double densityMs;
        long densityMemKb;
        int densityPrio;
        double densityGap;

        double ffdMs;
        long ffdMemKb;
        int ffdPrio;
        double ffdGap;
        int ffdBins;
        int minBins;

        {
            List<OrderItem> orders = DatasetGenerator.CreateOrders(n, grid: null, seed: 1000 + seedOffset);
            cancellationToken.ThrowIfCancellationRequested();

            SortResult sortRes = MergeSortEngine.SortOrdersByDeadline(orders);
            mergeMs = Math.Round(sortRes.ElapsedMilliseconds, 3);
            mergeComp = sortRes.Comparisons;
            mergeWrites = sortRes.MergeWrites;
            mergeMemKb = PackingHelpers.BytesToKb(sortRes.AllocatedBytes);

            cancellationToken.ThrowIfCancellationRequested();
            SortResult quickRes = QuickSortEngine.SortOrdersByDeadline(orders);
            quickMs = Math.Round(quickRes.ElapsedMilliseconds, 3);
            quickComp = quickRes.Comparisons;
            quickWrites = quickRes.MergeWrites;
            quickMemKb = PackingHelpers.BytesToKb(quickRes.AllocatedBytes);

            cancellationToken.ThrowIfCancellationRequested();
            var (dpRes, densityRes, ffdRes) = PackingComparisonService.ComputeComparison(
                sortRes.SortedItems,
                basketCapacity,
                mode);

            dpMs = Math.Round(dpRes.ElapsedMilliseconds, 3);
            dpMemKb = PackingHelpers.BytesToKb(dpRes.AllocatedBytes);
            dpPrio = dpRes.TotalPriority;

            densityMs = Math.Round(densityRes.ElapsedMilliseconds, 3);
            densityMemKb = PackingHelpers.BytesToKb(densityRes.AllocatedBytes);
            densityPrio = densityRes.TotalPriority;
            densityGap = densityRes.OptimalityGapPercent;

            ffdMs = Math.Round(ffdRes.ElapsedMilliseconds, 3);
            ffdMemKb = PackingHelpers.BytesToKb(ffdRes.AllocatedBytes);
            ffdPrio = ffdRes.TotalPriority;
            ffdGap = ffdRes.OptimalityGapPercent;
            ffdBins = ffdRes.AllBins.Count;
            minBins = ffdRes.TheoreticalMinBins;
        }

        cancellationToken.ThrowIfCancellationRequested();
        WarehouseGrid grid = WarehouseGrid.CreateRandomBenchmarkMap(rows, cols, seed: 2000 + seedOffset);

        ForceGcIsolation();
        PathResult dijkstraRes = DijkstraPathfinder.FindShortestPath(grid, grid.Start, grid.Goal);

        cancellationToken.ThrowIfCancellationRequested();
        ForceGcIsolation();
        PathResult astarRes = AStarPathfinder.FindShortestPath(grid, grid.Start, grid.Goal);

        return new BenchmarkScaleEntry
        {
            ScaleN = n,
            GridRows = rows,
            GridCols = cols,
            MergeSortMs = mergeMs,
            MergeSortComparisons = mergeComp,
            MergeSortWrites = mergeWrites,
            MergeSortMemoryKb = mergeMemKb,
            QuickSortMs = quickMs,
            QuickSortComparisons = quickComp,
            QuickSortWrites = quickWrites,
            QuickSortMemoryKb = quickMemKb,
            KnapsackDpMs = dpMs,
            KnapsackDpMemoryKb = dpMemKb,
            KnapsackDpPriority = dpPrio,
            GreedyDensityMs = densityMs,
            GreedyDensityMemoryKb = densityMemKb,
            GreedyDensityPriority = densityPrio,
            GreedyDensityGapPercent = densityGap,
            GreedyFfdMs = ffdMs,
            GreedyFfdMemoryKb = ffdMemKb,
            GreedyFfdFirstBinPriority = ffdPrio,
            GreedyFfdFirstBinGapPercent = ffdGap,
            GreedyFfdTotalBins = ffdBins,
            TheoreticalMinBins = minBins,
            DijkstraMs = Math.Round(dijkstraRes.ElapsedMilliseconds, 3),
            DijkstraMemoryKb = PackingHelpers.BytesToKb(dijkstraRes.AllocatedBytes),
            DijkstraVisitedNodes = dijkstraRes.VisitedNodeCount,
            DijkstraCost = dijkstraRes.TotalCost,
            AStarMs = Math.Round(astarRes.ElapsedMilliseconds, 3),
            AStarMemoryKb = PackingHelpers.BytesToKb(astarRes.AllocatedBytes),
            AStarVisitedNodes = astarRes.VisitedNodeCount,
            AStarCost = astarRes.TotalCost
        };
    }

    public static void ExportToCsv(BenchmarkReport report, string filePath)
    {
        ArgumentNullException.ThrowIfNull(report);
        ArgumentException.ThrowIfNullOrWhiteSpace(filePath);

        var sb = new StringBuilder();
        sb.AppendLine(
            "Olcek_N;Izgara_Boyutu;Hucre_Sayisi;Kapasite;Kisit_Modu;" +
            "MergeSort_ms;MergeSort_Karsilastirma;MergeSort_Yazma;MergeSort_KB;" +
            "QuickSort_ms;QuickSort_Karsilastirma;QuickSort_Yazma;QuickSort_KB;" +
            "KnapsackDP_ms;KnapsackDP_KB;KnapsackDP_Puan;" +
            "GreedyDensity_ms;GreedyDensity_KB;GreedyDensity_Puan;GreedyDensity_Gap_Yuzde;" +
            "GreedyFFD_ms;GreedyFFD_KB;GreedyFFD_IlkSepet_Puan;GreedyFFD_Gap_Yuzde;GreedyFFD_KutuSayisi;Teorik_Min_Kutu;" +
            "Dijkstra_ms;Dijkstra_KB;Dijkstra_TarananKare;Dijkstra_Maliyet;" +
            "AStar_ms;AStar_KB;AStar_TarananKare;AStar_Maliyet;Maliyet_Esit;AStar_Azalma_Yuzde");

        CultureInfo inv = CultureInfo.InvariantCulture;
        foreach (BenchmarkScaleEntry e in report.Entries)
        {
            sb.AppendLine(string.Join(";",
                e.ScaleN,
                $"{e.GridRows}x{e.GridCols}",
                e.GridCellCount,
                report.BasketCapacity,
                report.Mode,
                e.MergeSortMs.ToString(inv),
                e.MergeSortComparisons,
                e.MergeSortWrites,
                e.MergeSortMemoryKb,
                e.QuickSortMs.ToString(inv),
                e.QuickSortComparisons,
                e.QuickSortWrites,
                e.QuickSortMemoryKb,
                e.KnapsackDpMs.ToString(inv),
                e.KnapsackDpMemoryKb,
                e.KnapsackDpPriority,
                e.GreedyDensityMs.ToString(inv),
                e.GreedyDensityMemoryKb,
                e.GreedyDensityPriority,
                e.GreedyDensityGapPercent.ToString(inv),
                e.GreedyFfdMs.ToString(inv),
                e.GreedyFfdMemoryKb,
                e.GreedyFfdFirstBinPriority,
                e.GreedyFfdFirstBinGapPercent.ToString(inv),
                e.GreedyFfdTotalBins,
                e.TheoreticalMinBins,
                e.DijkstraMs.ToString(inv),
                e.DijkstraMemoryKb,
                e.DijkstraVisitedNodes,
                e.DijkstraCost,
                e.AStarMs.ToString(inv),
                e.AStarMemoryKb,
                e.AStarVisitedNodes,
                e.AStarCost,
                e.PathCostsMatch,
                e.AStarNodeReductionPercent.ToString(inv)));
        }

        File.WriteAllText(filePath, sb.ToString(), new UTF8Encoding(encoderShouldEmitUTF8Identifier: true));
    }

    private static void Warmup(CapacityMode mode, CancellationToken cancellationToken)
    {
        List<OrderItem> warmOrders = DatasetGenerator.CreateOrders(128, seed: 1);
        WarehouseGrid warmGrid = WarehouseGrid.CreateRandomBenchmarkMap(16, 16, seed: 1);

        // Tier-1 JIT ısınması için yeterli iterasyon çalıştır
        for (int i = 0; i < 35; i++)
        {
            cancellationToken.ThrowIfCancellationRequested();
            SortResult sorted = MergeSortEngine.SortOrdersByDeadline(warmOrders);
            _ = QuickSortEngine.SortOrdersByDeadline(warmOrders);
            _ = PackingComparisonService.ComputeComparison(sorted.SortedItems, 80, mode);
            _ = DijkstraPathfinder.FindShortestPath(warmGrid, warmGrid.Start, warmGrid.Goal);
            _ = AStarPathfinder.FindShortestPath(warmGrid, warmGrid.Start, warmGrid.Goal);
        }

        ForceGcIsolation();
    }

    private static void ForceGcIsolation()
    {
        GC.Collect();
        GC.WaitForPendingFinalizers();
        GC.Collect();
    }
}
