using System.Collections.ObjectModel;
using System.Windows.Media;
using System.Windows.Threading;
using AgvSimulator.App.Controls;
using AgvSimulator.Core.Algorithms.Packing;
using AgvSimulator.Core.Algorithms.Pathfinding;
using AgvSimulator.Core.Algorithms.Sorting;
using AgvSimulator.Core.Models;
using AgvSimulator.Core.Services;

namespace AgvSimulator.App.ViewModels;

public sealed class OrderDisplayRow
{
    public string Code { get; init; } = string.Empty;
    public string ProductName { get; init; } = string.Empty;
    public int DeadlineMinutes { get; init; }
    public int PriorityScore { get; init; }
    public int WeightKg { get; init; }
    public int VolumeDesi { get; init; }
    public string ShelfText { get; init; } = string.Empty;
    public string DpSelectedText { get; init; } = "-";
    public string GreedyDensityText { get; init; } = "-";
    public string FfdBinText { get; init; } = "-";
}

public sealed class BinDisplayItem
{
    public string Title { get; init; } = string.Empty;
    public string Detail { get; init; } = string.Empty;
    public double FillPercent { get; init; }
}

public sealed class MainViewModel : ViewModelBase
{
    private readonly DispatcherTimer _animTimer;
    private readonly Random _mapRng = new(2026);

    private WarehouseGrid _grid;
    private WarehouseGrid _baseGridSnapshot;
    private IReadOnlyList<OrderItem> _orders = [];

    private PathResult? _animPrimary;
    private PathResult? _animSecondary;
    private bool _animPrimaryIsAStar;
    private int _animVisitedPrimary;
    private int _animVisitedSecondary;
    private int _animPathPrimary;
    private int _animPathSecondary;
    private int _robotPathIndex;
    private bool _pausedBySectionSwitch;
    private bool _isClosing;
    private long _benchmarkRunId;
    private IReadOnlyList<GridCoordinate> _activeTargetShelves = [];

    private CancellationTokenSource? _benchmarkCts;
    private BenchmarkReport? _lastBenchmarkReport;

    public event Action? SceneUpdated;
    public event Action<string, string, IReadOnlyList<string>, IReadOnlyList<ChartSeries>, ChartVisualMode>? ChartUpdated;

    public MainViewModel()
    {
        _grid = WarehouseGrid.CreateStandardEcommerceMap();
        _baseGridSnapshot = _grid.Clone();
        _orders = DatasetGenerator.CreateOrders(60, _grid, seed: 42);

        _animTimer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(16) };
        _animTimer.Tick += OnAnimationTick;

        foreach (ComplexityInfoRow row in ComplexityCatalog.GetRows())
        {
            ComplexityRows.Add(row);
        }

        RefreshOrderDisplays(null, null, null);
        RunInitialComparisonPreview();
    }

    public WarehouseGrid Grid => _grid;
    public PathResult? AnimPrimary => _animPrimary;
    public PathResult? AnimSecondary => _animSecondary;
    public bool AnimPrimaryIsAStar => _animPrimaryIsAStar;
    public int AnimVisitedPrimary => _animVisitedPrimary;
    public int AnimVisitedSecondary => _animVisitedSecondary;
    public int AnimPathPrimary => _animPathPrimary;
    public int AnimPathSecondary => _animPathSecondary;
    public IReadOnlyList<GridCoordinate> ActiveTargetShelves => _activeTargetShelves;

    public GridCoordinate? CurrentRobotPosition
    {
        get
        {
            if (_animPrimary is null || _animPrimary.Path.Count == 0)
            {
                return _grid.Start;
            }

            if (_robotPathIndex <= 0)
            {
                return _animPrimary.Path[0];
            }

            int idx = Math.Min(_robotPathIndex, _animPrimary.Path.Count - 1);
            return _animPrimary.Path[idx];
        }
    }

    public IReadOnlyList<string> MapTemplates { get; } =
    [
        "Standart E-Ticaret Deposu",
        "Yoğun Koridorlu Depo (4x)",
        "Labirent Stres Haritası",
        "Rastgele Depo Düzeni"
    ];

    private int _selectedMapIndex;
    public int SelectedMapIndex
    {
        get => _selectedMapIndex;
        set
        {
            if (IsBenchmarkRunning) return;
            if (SetField(ref _selectedMapIndex, value))
            {
                LoadSelectedMap();
            }
        }
    }

    public IReadOnlyList<string> BrushTools { get; } =
    [
        "Engel / Duvar",
        "Ürün Rafı",
        "Dar Koridor (2x)",
        "Yoğun Koridor (4x)",
        "Normal Koridor (1x)",
        "Şarj İstasyonu (S)",
        "Teslimat Noktası (G)"
    ];

    private int _activeSectionIndex;
    public int ActiveSectionIndex
    {
        get => _activeSectionIndex;
        set
        {
            int clamped = Math.Clamp(value, 0, 2);
            if (SetField(ref _activeSectionIndex, clamped))
            {
                if (clamped != 0 && _animTimer.IsEnabled)
                {
                    _pausedBySectionSwitch = true;
                    _animTimer.Stop();
                }
                else if (clamped == 0 && _pausedBySectionSwitch && !IsAnimationPaused)
                {
                    _pausedBySectionSwitch = false;
                    _animTimer.Start();
                }

                OnPropertyChanged(nameof(IsRouteSection));
                OnPropertyChanged(nameof(IsPackingSection));
                OnPropertyChanged(nameof(IsPerfSection));
                OnPropertyChanged(nameof(SectionHeaderTitle));
                OnPropertyChanged(nameof(SectionHeaderHint));
            }
        }
    }

    public bool IsRouteSection
    {
        get => _activeSectionIndex == 0;
        set { if (value) ActiveSectionIndex = 0; }
    }

    public bool IsPackingSection
    {
        get => _activeSectionIndex == 1;
        set { if (value) ActiveSectionIndex = 1; }
    }

    public bool IsPerfSection
    {
        get => _activeSectionIndex == 2;
        set { if (value) ActiveSectionIndex = 2; }
    }

    public string SectionHeaderTitle => _activeSectionIndex switch
    {
        0 => "Depo Haritası ve Rota Simülasyonu",
        1 => "Sipariş Sıralama ve Sepet Yükleme",
        _ => "Ölçek Performans Analizi ve Big-O"
    };

    public string SectionHeaderHint => _activeSectionIndex switch
    {
        0 => "Dijkstra vs. A* Search • Çok Duraklı AGV Turu",
        1 => "Merge Sort vs. Quick Sort • 0/1 Knapsack DP vs. Greedy",
        _ => "100 – 50.000 Ölçekli Deneyler ve Karmaşıklık"
    };

    public bool HasActiveBasketItems => ActiveBasketSummaryItems.Count > 0;

    private int _selectedBrushIndex;
    public int SelectedBrushIndex
    {
        get => _selectedBrushIndex;
        set => SetField(ref _selectedBrushIndex, value);
    }

    private bool _useHeldKarpTour;
    public bool UseHeldKarpTour
    {
        get => _useHeldKarpTour;
        set => SetField(ref _useHeldKarpTour, value);
    }

    private int _animationSpeed = 4;
    public int AnimationSpeed
    {
        get => _animationSpeed;
        set => SetField(ref _animationSpeed, value);
    }

    private bool _isAnimationPaused;
    public bool IsAnimationPaused
    {
        get => _isAnimationPaused;
        set
        {
            if (SetField(ref _isAnimationPaused, value))
            {
                OnPropertyChanged(nameof(PauseButtonText));
            }
        }
    }

    public string PauseButtonText => IsAnimationPaused ? "Devam Et" : "Duraklat";

    private string _statusBadge = "Hazır";
    public string StatusBadge { get => _statusBadge; set => SetField(ref _statusBadge, value); }

    private StatusSeverity _statusSeverity = StatusSeverity.Neutral;
    public StatusSeverity StatusLevel { get => _statusSeverity; set => SetField(ref _statusSeverity, value); }

    private string _routeStatusText = "Sol tıkla çizim yapın, sağ tıkla temizleyin.";
    public string RouteStatusText { get => _routeStatusText; set => SetField(ref _routeStatusText, value); }

    private string _hoverCellText = string.Empty;
    public string HoverCellText { get => _hoverCellText; set => SetField(ref _hoverCellText, value); }

    private string _dijkstraCostText = "-";
    public string DijkstraCostText { get => _dijkstraCostText; set => SetField(ref _dijkstraCostText, value); }
    private string _dijkstraStepsText = "-";
    public string DijkstraStepsText { get => _dijkstraStepsText; set => SetField(ref _dijkstraStepsText, value); }
    private string _dijkstraVisitedText = "-";
    public string DijkstraVisitedText { get => _dijkstraVisitedText; set => SetField(ref _dijkstraVisitedText, value); }
    private string _dijkstraTimeText = "-";
    public string DijkstraTimeText { get => _dijkstraTimeText; set => SetField(ref _dijkstraTimeText, value); }

    private string _aStarCostText = "-";
    public string AStarCostText { get => _aStarCostText; set => SetField(ref _aStarCostText, value); }
    private string _aStarStepsText = "-";
    public string AStarStepsText { get => _aStarStepsText; set => SetField(ref _aStarStepsText, value); }
    private string _aStarVisitedText = "-";
    public string AStarVisitedText { get => _aStarVisitedText; set => SetField(ref _aStarVisitedText, value); }
    private string _aStarTimeText = "-";
    public string AStarTimeText { get => _aStarTimeText; set => SetField(ref _aStarTimeText, value); }

    private string _comparisonBannerText = "Henüz kıyaslama yapılmadı.";
    public string ComparisonBannerText { get => _comparisonBannerText; set => SetField(ref _comparisonBannerText, value); }

    private StatusSeverity _comparisonSeverity = StatusSeverity.Neutral;
    public StatusSeverity ComparisonSeverity { get => _comparisonSeverity; set => SetField(ref _comparisonSeverity, value); }

    public BulkObservableCollection<string> ActiveBasketSummaryItems { get; } = [];

    public IReadOnlyList<int> OrderCountOptions { get; } = [25, 60, 150, 500];

    private int _selectedOrderCount = 60;
    public int SelectedOrderCount
    {
        get => _selectedOrderCount;
        set => SetField(ref _selectedOrderCount, value);
    }

    private int _basketCapacity = 150;
    public int BasketCapacity
    {
        get => _basketCapacity;
        set
        {
            int clamped = Math.Clamp(value, 50, 400);
            if (SetField(ref _basketCapacity, clamped))
            {
                OnPropertyChanged(nameof(ActiveBenchmarkParamsText));
            }
        }
    }

    public IReadOnlyList<string> CapacityModeNames { get; } =
    [
        "Ağırlık (kg)",
        "Hacim (desi)",
        "Birleşik Yük"
    ];

    private int _selectedCapacityModeIndex;
    public int SelectedCapacityModeIndex
    {
        get => _selectedCapacityModeIndex;
        set
        {
            if (SetField(ref _selectedCapacityModeIndex, value))
            {
                OnPropertyChanged(nameof(ActiveBenchmarkParamsText));
            }
        }
    }

    private CapacityMode CurrentCapacityMode => (CapacityMode)_selectedCapacityModeIndex;

    public string ActiveBenchmarkParamsText =>
        $"Aktif Kısıt: {CapacityModeNames[Math.Clamp(_selectedCapacityModeIndex, 0, CapacityModeNames.Count - 1)]} • Kapasite: {BasketCapacity}";

    public BulkObservableCollection<OrderDisplayRow> OrderRows { get; } = [];
    public BulkObservableCollection<BinDisplayItem> FfdBinRows { get; } = [];

    private string _mergeSortSummaryText = "Sıralama bekleniyor (Merge Sort vs. Quick Sort).";
    public string MergeSortSummaryText { get => _mergeSortSummaryText; set => SetField(ref _mergeSortSummaryText, value); }

    private string _dpResultSummary = "-";
    public string DpResultSummary { get => _dpResultSummary; set => SetField(ref _dpResultSummary, value); }
    private double _dpFillPercent;
    public double DpFillPercent { get => _dpFillPercent; set => SetField(ref _dpFillPercent, value); }

    private string _greedyDensitySummary = "-";
    public string GreedyDensitySummary { get => _greedyDensitySummary; set => SetField(ref _greedyDensitySummary, value); }
    private double _greedyDensityFillPercent;
    public double GreedyDensityFillPercent { get => _greedyDensityFillPercent; set => SetField(ref _greedyDensityFillPercent, value); }

    private string _greedyFfdSummary = "-";
    public string GreedyFfdSummary { get => _greedyFfdSummary; set => SetField(ref _greedyFfdSummary, value); }
    private double _greedyFfdFillPercent;
    public double GreedyFfdFillPercent { get => _greedyFfdFillPercent; set => SetField(ref _greedyFfdFillPercent, value); }

    public ObservableCollection<BenchmarkScaleEntry> BenchmarkRows { get; } = [];
    public ObservableCollection<ComplexityInfoRow> ComplexityRows { get; } = [];

    public IReadOnlyList<string> ChartModeOptions { get; } =
    [
        "Rota: Taranan Kare (Dijkstra vs A*)",
        "Rota: Çalışma Süresi (ms)",
        "Yükleme: Çalışma Süresi (DP vs Greedy vs FFD)",
        "Yükleme: Optimal Çözüme Uzaklık (%)",
        "Sıralama: Merge Sort vs. Quick Sort (ms)",
        "Bellek: Rota Algoritmaları (KB)",
        "Bellek: Sıralama ve Yükleme (KB)"
    ];

    private int _selectedChartModeIndex;
    public int SelectedChartModeIndex
    {
        get => _selectedChartModeIndex;
        set
        {
            if (SetField(ref _selectedChartModeIndex, value))
            {
                // % Kayıp grafiğinde varsayılan olarak gruplu sütun daha nettir
                if (value == 3 && _selectedChartVisualModeIndex == 0)
                {
                    _selectedChartVisualModeIndex = 2;
                    OnPropertyChanged(nameof(SelectedChartVisualModeIndex));
                    OnPropertyChanged(nameof(IsLineLinearMode));
                    OnPropertyChanged(nameof(IsLineLogMode));
                    OnPropertyChanged(nameof(IsGroupedBarMode));
                }
                PushChartData();
            }
        }
    }

    private int _selectedChartVisualModeIndex;
    public int SelectedChartVisualModeIndex
    {
        get => _selectedChartVisualModeIndex;
        set
        {
            int clamped = Math.Clamp(value, 0, 2);
            if (SetField(ref _selectedChartVisualModeIndex, clamped))
            {
                OnPropertyChanged(nameof(IsLineLinearMode));
                OnPropertyChanged(nameof(IsLineLogMode));
                OnPropertyChanged(nameof(IsGroupedBarMode));
                PushChartData();
            }
        }
    }

    public bool IsLineLinearMode { get => _selectedChartVisualModeIndex == 0; set { if (value) SelectedChartVisualModeIndex = 0; } }
    public bool IsLineLogMode { get => _selectedChartVisualModeIndex == 1; set { if (value) SelectedChartVisualModeIndex = 1; } }
    public bool IsGroupedBarMode { get => _selectedChartVisualModeIndex == 2; set { if (value) SelectedChartVisualModeIndex = 2; } }

    private bool _isBenchmarkRunning;
    public bool IsBenchmarkRunning
    {
        get => _isBenchmarkRunning;
        set
        {
            if (SetField(ref _isBenchmarkRunning, value))
            {
                OnPropertyChanged(nameof(CanStartBenchmark));
            }
        }
    }

    public bool CanStartBenchmark => !IsBenchmarkRunning;

    private int _benchmarkProgressValue;
    public int BenchmarkProgressValue { get => _benchmarkProgressValue; set => SetField(ref _benchmarkProgressValue, value); }

    private string _benchmarkStatusText = "Deney henüz başlatılmadı (100 – 50.000 kayıt).";
    public string BenchmarkStatusText { get => _benchmarkStatusText; set => SetField(ref _benchmarkStatusText, value); }

    public bool HasBenchmarkReport => _lastBenchmarkReport is not null && _lastBenchmarkReport.Entries.Count > 0;

    public void LoadSelectedMap()
    {
        if (IsBenchmarkRunning) return;
        StopAnimation();
        _grid = SelectedMapIndex switch
        {
            0 => WarehouseGrid.CreateStandardEcommerceMap(),
            1 => WarehouseGrid.CreateCongestedCorridorsMap(),
            2 => WarehouseGrid.CreateMazeStressMap(),
            _ => WarehouseGrid.CreateRandomBenchmarkMap(26, 40, _mapRng.Next(1, 99999))
        };
        _baseGridSnapshot = _grid.Clone();

        _orders = DatasetGenerator.CreateOrders(SelectedOrderCount, _grid, seed: _mapRng.Next(1, 9999));
        ResetVisualState();
        ClearPackingSummaries();
        RefreshOrderDisplays(null, null, null);
        RouteStatusText = $"Harita yüklendi ({_grid.Rows}×{_grid.Cols}).";
    }

    public void GenerateRandomMap()
    {
        if (IsBenchmarkRunning) return;
        _selectedMapIndex = 3;
        OnPropertyChanged(nameof(SelectedMapIndex));
        LoadSelectedMap();
    }

    public void ResetMapToTemplate()
    {
        if (IsBenchmarkRunning) return;
        _grid = _baseGridSnapshot.Clone();
        ResetVisualState();
        RouteStatusText = $"Harita başlangıç düzenine sıfırlandı ({_grid.Rows}×{_grid.Cols}).";
    }

    public void HandleCanvasCellHover(GridCoordinate? coord)
    {
        if (coord is not GridCoordinate c || !_grid.InBounds(c))
        {
            HoverCellText = string.Empty;
            return;
        }

        CellType type = _grid.Cells[c.Row, c.Col];
        string label = type switch
        {
            CellType.Obstacle => "Engel",
            CellType.Shelf => "Ürün Rafı",
            CellType.SlowZone2x => "Dar Koridor (2x)",
            CellType.CongestedZone4x => "Yoğun Koridor (4x)",
            CellType.ChargingStation => "Şarj (S)",
            CellType.DropOffZone => "Teslimat (G)",
            _ => "Normal (1x)"
        };
        HoverCellText = $"[{c.Row},{c.Col}] {label}";
    }

    public void HandleCanvasCellInteraction(GridCoordinate coord, bool isErase)
    {
        if (IsBenchmarkRunning || !_grid.InBounds(coord))
        {
            return;
        }

        if (isErase)
        {
            _grid.SetCell(coord.Row, coord.Col, CellType.Empty);
        }
        else
        {
            CellType tool = SelectedBrushIndex switch
            {
                0 => CellType.Obstacle,
                1 => CellType.Shelf,
                2 => CellType.SlowZone2x,
                3 => CellType.CongestedZone4x,
                4 => CellType.Empty,
                5 => CellType.ChargingStation,
                6 => CellType.DropOffZone,
                _ => CellType.Obstacle
            };

            if (tool == CellType.ChargingStation)
            {
                _grid.SetEndpoints(coord, _grid.Goal);
            }
            else if (tool == CellType.DropOffZone)
            {
                _grid.SetEndpoints(_grid.Start, coord);
            }
            else
            {
                _grid.SetCell(coord.Row, coord.Col, tool);
            }
        }

        ResetVisualState();
    }

    public void RunDijkstraAnimated() => RunSinglePathAnimated(useAStar: false);

    public void RunAStarAnimated() => RunSinglePathAnimated(useAStar: true);

    private void RunSinglePathAnimated(bool useAStar)
    {
        if (IsBenchmarkRunning) return;
        StopAnimation();
        PathResult result = useAStar
            ? AStarPathfinder.FindShortestPath(_grid, _grid.Start, _grid.Goal)
            : DijkstraPathfinder.FindShortestPath(_grid, _grid.Start, _grid.Goal);

        UpdateAlgorithmCard(result, useAStar);
        _activeTargetShelves = [];
        StartAnimation(result, primaryIsAStar: useAStar, secondary: null);

        string name = useAStar ? "A* Search" : "Dijkstra";
        SetStatus(result.Found ? $"{name} Tamam" : "Ulaşılamaz", result.Found ? StatusSeverity.Info : StatusSeverity.Error);
        ComparisonBannerText = result.Found
            ? $"{name}: Maliyet {result.TotalCost} • {result.VisitedNodeCount:N0} kare tarandı."
            : "Hedef ulaşılamaz durumda.";
        ComparisonSeverity = result.Found ? StatusSeverity.Info : StatusSeverity.Error;
        RouteStatusText = result.Found
            ? $"{name}: Maliyet={result.TotalCost}, Taranan={result.VisitedNodeCount} kare."
            : "Hedef ulaşılamaz durumda! Engelleri kontrol edin.";
    }

    public void CompareDijkstraAndAStar()
    {
        if (IsBenchmarkRunning) return;
        StopAnimation();
        PathResult dijkstraResult = DijkstraPathfinder.FindShortestPath(_grid, _grid.Start, _grid.Goal);
        PathResult aStarResult = AStarPathfinder.FindShortestPath(_grid, _grid.Start, _grid.Goal);

        UpdateAlgorithmCard(dijkstraResult, isAStar: false);
        UpdateAlgorithmCard(aStarResult, isAStar: true);
        UpdateComparisonBanner(dijkstraResult, aStarResult);

        _activeTargetShelves = [];
        StartAnimation(aStarResult, primaryIsAStar: true, secondary: dijkstraResult);
        SetStatus(aStarResult.Found ? "Kıyaslama" : "Ulaşılamaz", aStarResult.Found ? StatusSeverity.Info : StatusSeverity.Error);
        RouteStatusText = aStarResult.Found
            ? "Mavi: Dijkstra taraması | Mor: A* taraması | Yeşil: Ortak optimal rota."
            : "Hedef ulaşılamaz durumda! Engelleri kontrol edin.";
    }

    public void RunFullAgvMission()
    {
        if (IsBenchmarkRunning) return;
        StopAnimation();

        SortResult sorted = MergeSortEngine.SortOrdersByDeadline(_orders);
        SortResult quickRes = QuickSortEngine.SortOrdersByDeadline(_orders);
        _orders = sorted.SortedItems;
        UpdateSortingSummary(sorted, quickRes);

        var (dpCmp, densityCmp, ffdCmp) = PackingComparisonService.ComputeComparison(
            _orders, BasketCapacity, CurrentCapacityMode);
        UpdatePackingCards(dpCmp, densityCmp, ffdCmp);
        RefreshOrderDisplays(dpCmp, densityCmp, ffdCmp);

        PathResult dijkstraTour = MultiStopTourPlanner.PlanFullTour(_grid, dpCmp.SelectedItems, useAStar: false, useHeldKarp: UseHeldKarpTour);
        PathResult aStarTour = MultiStopTourPlanner.PlanFullTour(_grid, dpCmp.SelectedItems, useAStar: true, useHeldKarp: UseHeldKarpTour);

        UpdateAlgorithmCard(dijkstraTour, isAStar: false);
        UpdateAlgorithmCard(aStarTour, isAStar: true);
        UpdateComparisonBanner(dijkstraTour, aStarTour);

        var summaryList = new List<string>(dpCmp.SelectedItems.Count);
        for (int i = 0; i < dpCmp.SelectedItems.Count; i++)
        {
            OrderItem item = dpCmp.SelectedItems[i];
            summaryList.Add(
                $"{i + 1}. {item.Code} | {item.ProductName} | {item.GetCapacityCost(CurrentCapacityMode)} birim | P:{item.PriorityScore} | Raf {item.ShelfLocation}");
        }
        ActiveBasketSummaryItems.ReplaceAll(summaryList);
        OnPropertyChanged(nameof(HasActiveBasketItems));

        _activeTargetShelves = aStarTour.OrderedStops;
        StartAnimation(aStarTour, primaryIsAStar: true, secondary: dijkstraTour);

        string tourModeText = UseHeldKarpTour && aStarTour.OrderedStops.Count <= MultiStopTourPlanner.MaxHeldKarpStops
            ? "Held-Karp DP"
            : "En Yakın Komşu";

        if (aStarTour.Found)
        {
            SetStatus("Tam AGV Görevi", StatusSeverity.Success);
            RouteStatusText = $"Merge Sort → DP ({dpCmp.SelectedItems.Count} ürün, P={dpCmp.TotalPriority}) → {tourModeText} + A* ({aStarTour.OrderedStops.Count} durak).";
        }
        else
        {
            SetStatus("Rota Bulunamadı", StatusSeverity.Error);
            RouteStatusText = "Uyarı: Sepetteki raflardan birine veya teslimata geçilebilir koridor yok.";
        }
    }

    public void TogglePauseAnimation()
    {
        if (_animPrimary is null)
        {
            return;
        }

        IsAnimationPaused = !IsAnimationPaused;
        _pausedBySectionSwitch = false;
        if (IsAnimationPaused)
        {
            _animTimer.Stop();
            if (!IsBenchmarkRunning) SetStatus("Duraklatıldı", StatusSeverity.Warning);
        }
        else
        {
            if (ActiveSectionIndex == 0) _animTimer.Start();
            else _pausedBySectionSwitch = true;
            if (!IsBenchmarkRunning) SetStatus("Animasyon", StatusSeverity.Info);
        }
    }

    public void ResetVisualState()
    {
        StopAnimation();
        _animPrimary = null;
        _animSecondary = null;
        _animVisitedPrimary = 0;
        _animVisitedSecondary = 0;
        _animPathPrimary = 0;
        _animPathSecondary = 0;
        _robotPathIndex = 0;
        _activeTargetShelves = [];

        DijkstraCostText = "-";
        DijkstraStepsText = "-";
        DijkstraVisitedText = "-";
        DijkstraTimeText = "-";
        AStarCostText = "-";
        AStarStepsText = "-";
        AStarVisitedText = "-";
        AStarTimeText = "-";
        ComparisonBannerText = "Tarama izleri temizlendi; yeniden rota çalıştırın.";
        ComparisonSeverity = StatusSeverity.Neutral;
        RouteStatusText = "Tarama izleri temizlendi; sol tıkla çizim yapın veya rota çalıştırın.";
        ActiveBasketSummaryItems.ReplaceAll([]);
        OnPropertyChanged(nameof(HasActiveBasketItems));

        if (!IsBenchmarkRunning) SetStatus("Hazır", StatusSeverity.Neutral);
        SceneUpdated?.Invoke();
    }

    public void GenerateNewOrders()
    {
        if (IsBenchmarkRunning) return;
        _orders = DatasetGenerator.CreateOrders(SelectedOrderCount, _grid, seed: _mapRng.Next(1, 99999));
        RefreshOrderDisplays(null, null, null);
        ClearPackingSummaries();
        MergeSortSummaryText = $"{_orders.Count} yeni sipariş oluşturuldu.";
    }

    public void LoadGreedyTrapScenario()
    {
        if (IsBenchmarkRunning) return;
        _orders = DatasetGenerator.CreateGreedyTrapDataset(_grid);
        BasketCapacity = 100;
        SortAndComparePacking();
        MergeSortSummaryText = "Tuzak Örneği yüklendi (Kapasite=100) • DP: 300 puan (%0 kayıp) vs Greedy Yoğunluk: 228 puan (%24 kayıp).";
    }

    public void SortOrdersWithMergeSort()
    {
        if (IsBenchmarkRunning) return;
        SortResult mergeRes = MergeSortEngine.SortOrdersByDeadline(_orders);
        SortResult quickRes = QuickSortEngine.SortOrdersByDeadline(_orders);
        _orders = mergeRes.SortedItems;
        UpdateSortingSummary(mergeRes, quickRes);
        ClearPackingSummaries();
        RefreshOrderDisplays(null, null, null);
    }

    public void SortAndComparePacking()
    {
        if (IsBenchmarkRunning) return;
        SortResult mergeRes = MergeSortEngine.SortOrdersByDeadline(_orders);
        SortResult quickRes = QuickSortEngine.SortOrdersByDeadline(_orders);
        _orders = mergeRes.SortedItems;
        UpdateSortingSummary(mergeRes, quickRes);

        var (dp, density, ffd) = PackingComparisonService.ComputeComparison(_orders, BasketCapacity, CurrentCapacityMode);
        UpdatePackingCards(dp, density, ffd);
        RefreshOrderDisplays(dp, density, ffd);
    }

    public async Task RunBenchmarkAsync()
    {
        if (IsBenchmarkRunning)
        {
            return;
        }

        int capacity = BasketCapacity;
        CapacityMode mode = CurrentCapacityMode;

        var cts = new CancellationTokenSource();
        CancellationToken token = cts.Token;
        long runId = ++_benchmarkRunId;
        _benchmarkCts = cts;

        IsBenchmarkRunning = true;
        BenchmarkProgressValue = 0;
        BenchmarkRows.Clear();
        _lastBenchmarkReport = null;
        OnPropertyChanged(nameof(HasBenchmarkReport));
        PushChartData();
        SetStatus("Deney Çalışıyor", StatusSeverity.Info);

        var progress = new Progress<BenchmarkProgress>(p =>
        {
            if (_isClosing || runId != _benchmarkRunId || token.IsCancellationRequested || !IsBenchmarkRunning)
            {
                return;
            }

            BenchmarkProgressValue = p.TotalScales > 0
                ? (int)Math.Round(p.CompletedScales * 100.0 / p.TotalScales)
                : 0;
            BenchmarkStatusText = p.StatusText;
        });

        try
        {
            BenchmarkReport report = await Task.Run(
                () => BenchmarkRunner.RunAllScales(capacity, mode, progress, token),
                token);

            if (_isClosing || runId != _benchmarkRunId)
            {
                return;
            }

            _lastBenchmarkReport = report;
            foreach (BenchmarkScaleEntry entry in report.Entries)
            {
                BenchmarkRows.Add(entry);
            }

            OnPropertyChanged(nameof(HasBenchmarkReport));
            PushChartData();
            BenchmarkStatusText = $"Tamamlandı ({report.GeneratedAt:HH:mm:ss}) — Kapasite {report.BasketCapacity} ({CapacityModeNames[(int)report.Mode]})";
            SetStatus("Hazır", StatusSeverity.Success);
        }
        catch (OperationCanceledException)
        {
            BenchmarkStatusText = "Performans deneyi iptal edildi.";
            SetStatus("İptal Edildi", StatusSeverity.Warning);
        }
        catch (Exception ex)
        {
            BenchmarkStatusText = $"Performans deneyi başarısız: {ex.Message}";
            SetStatus("Hata", StatusSeverity.Error);
        }
        finally
        {
            IsBenchmarkRunning = false;
            _benchmarkCts?.Dispose();
            _benchmarkCts = null;
        }
    }

    public void CancelBenchmark() => _benchmarkCts?.Cancel();

    public void ExportBenchmarkCsv(string filePath)
    {
        if (_lastBenchmarkReport is not null)
        {
            BenchmarkRunner.ExportToCsv(_lastBenchmarkReport, filePath);
            BenchmarkStatusText = $"CSV dışa aktarıldı: {filePath}";
        }
    }

    public void Cleanup()
    {
        _isClosing = true;
        _animTimer.Stop();
        _benchmarkCts?.Cancel();
    }

    public void PushChartData()
    {
        var visualMode = (ChartVisualMode)_selectedChartVisualModeIndex;
        if (_lastBenchmarkReport is null || _lastBenchmarkReport.Entries.Count == 0)
        {
            ChartUpdated?.Invoke("Performans Analizi (100 – 50.000)", string.Empty, [], [], visualMode);
            return;
        }

        List<BenchmarkScaleEntry> entries = _lastBenchmarkReport.Entries;
        var labels = new List<string>(entries.Count);
        foreach (BenchmarkScaleEntry e in entries)
        {
            labels.Add(e.ScaleN.ToString("N0"));
        }

        (string title, string unit, IReadOnlyList<ChartSeries> series) = SelectedChartModeIndex switch
        {
            0 => (
                "Rota Bulma: Taranan Kare Sayısı (Dijkstra vs. A* Search)",
                "Kare",
                (IReadOnlyList<ChartSeries>)new ChartSeries[]
                {
                    new("Dijkstra", Color.FromRgb(56, 189, 248), entries.ConvertAll(x => (double)x.DijkstraVisitedNodes)),
                    new("A* Search", Color.FromRgb(168, 85, 247), entries.ConvertAll(x => (double)x.AStarVisitedNodes))
                }),
            1 => (
                "Rota Bulma: Çalışma Süresi (Dijkstra vs. A* Search)",
                "ms",
                (IReadOnlyList<ChartSeries>)new ChartSeries[]
                {
                    new("Dijkstra (ms)", Color.FromRgb(56, 189, 248), entries.ConvertAll(x => x.DijkstraMs)),
                    new("A* Search (ms)", Color.FromRgb(168, 85, 247), entries.ConvertAll(x => x.AStarMs))
                }),
            2 => (
                "Sepet Yükleme: Çalışma Süresi (0/1 Knapsack DP vs. Greedy vs. FFD)",
                "ms",
                (IReadOnlyList<ChartSeries>)new ChartSeries[]
                {
                    new("0/1 Knapsack DP", Color.FromRgb(34, 197, 94), entries.ConvertAll(x => x.KnapsackDpMs)),
                    new("Greedy Yoğunluk", Color.FromRgb(234, 179, 8), entries.ConvertAll(x => x.GreedyDensityMs)),
                    new("Greedy FFD", Color.FromRgb(249, 115, 22), entries.ConvertAll(x => x.GreedyFfdMs))
                }),
            3 => (
                "Sepet Yükleme: Optimal Çözüme Uzaklık (% Kayıp • Düşük = İyi)",
                "%",
                (IReadOnlyList<ChartSeries>)new ChartSeries[]
                {
                    new("Greedy Yoğunluk Kaybı (%)", Color.FromRgb(234, 179, 8), entries.ConvertAll(x => x.GreedyDensityGapPercent)),
                    new("Greedy FFD 1. Kutu Kaybı (%)", Color.FromRgb(249, 115, 22), entries.ConvertAll(x => x.GreedyFfdFirstBinGapPercent))
                }),
            4 => (
                "Sipariş Sıralama: Merge Sort vs. Quick Sort Çalışma Süresi",
                "ms",
                (IReadOnlyList<ChartSeries>)new ChartSeries[]
                {
                    new("Merge Sort (ms)", Color.FromRgb(34, 197, 94), entries.ConvertAll(x => x.MergeSortMs)),
                    new("Quick Sort (ms)", Color.FromRgb(56, 189, 248), entries.ConvertAll(x => x.QuickSortMs))
                }),
            5 => (
                "Rota Bulma: Yönetilen Bellek Tahsisi (Dijkstra vs. A* Search)",
                "KB",
                (IReadOnlyList<ChartSeries>)new ChartSeries[]
                {
                    new("Dijkstra (KB)", Color.FromRgb(56, 189, 248), entries.ConvertAll(x => (double)x.DijkstraMemoryKb)),
                    new("A* Search (KB)", Color.FromRgb(168, 85, 247), entries.ConvertAll(x => (double)x.AStarMemoryKb))
                }),
            _ => (
                "Sıralama ve Yükleme: Bellek Tahsisi (KB)",
                "KB",
                (IReadOnlyList<ChartSeries>)new ChartSeries[]
                {
                    new("Quick Sort (KB)", Color.FromRgb(56, 189, 248), entries.ConvertAll(x => (double)x.QuickSortMemoryKb)),
                    new("Merge Sort (KB)", Color.FromRgb(34, 197, 94), entries.ConvertAll(x => (double)x.MergeSortMemoryKb)),
                    new("0/1 Knapsack DP (KB)", Color.FromRgb(16, 185, 129), entries.ConvertAll(x => (double)x.KnapsackDpMemoryKb)),
                    new("Greedy FFD (KB)", Color.FromRgb(249, 115, 22), entries.ConvertAll(x => (double)x.GreedyFfdMemoryKb))
                })
        };

        ChartUpdated?.Invoke(title, unit, labels, series, visualMode);
    }

    private void RunInitialComparisonPreview()
    {
        PathResult dijkstraResult = DijkstraPathfinder.FindShortestPath(_grid, _grid.Start, _grid.Goal);
        PathResult aStarResult = AStarPathfinder.FindShortestPath(_grid, _grid.Start, _grid.Goal);
        UpdateAlgorithmCard(dijkstraResult, isAStar: false);
        UpdateAlgorithmCard(aStarResult, isAStar: true);
        UpdateComparisonBanner(dijkstraResult, aStarResult);

        _animPrimary = aStarResult;
        _animSecondary = dijkstraResult;
        _animPrimaryIsAStar = true;
        _animVisitedPrimary = aStarResult.VisitedOrder.Count;
        _animVisitedSecondary = dijkstraResult.VisitedOrder.Count;
        _animPathPrimary = aStarResult.Path.Count;
        _animPathSecondary = dijkstraResult.Path.Count;
        _robotPathIndex = Math.Max(0, aStarResult.Path.Count - 1);
    }

    private void StartAnimation(PathResult primary, bool primaryIsAStar, PathResult? secondary)
    {
        _animPrimary = primary;
        _animSecondary = secondary;
        _animPrimaryIsAStar = primaryIsAStar;
        _animVisitedPrimary = 0;
        _animVisitedSecondary = 0;
        _animPathPrimary = 0;
        _animPathSecondary = 0;
        _robotPathIndex = 0;
        IsAnimationPaused = false;
        _pausedBySectionSwitch = false;

        if (AnimationSpeed >= 10)
        {
            CompleteAnimationImmediately();
        }
        else
        {
            if (ActiveSectionIndex == 0) _animTimer.Start();
            else _pausedBySectionSwitch = true;
            SceneUpdated?.Invoke();
        }
    }

    private void StopAnimation()
    {
        _animTimer.Stop();
        IsAnimationPaused = false;
        _pausedBySectionSwitch = false;
    }

    private void CompleteAnimationImmediately()
    {
        if (_animPrimary is null) return;
        _animVisitedPrimary = _animPrimary.VisitedOrder.Count;
        _animPathPrimary = _animPrimary.Path.Count;
        _robotPathIndex = Math.Max(0, _animPrimary.Path.Count - 1);

        if (_animSecondary is not null)
        {
            _animVisitedSecondary = _animSecondary.VisitedOrder.Count;
            _animPathSecondary = _animSecondary.Path.Count;
        }

        _animTimer.Stop();
        _pausedBySectionSwitch = false;
        if (!IsBenchmarkRunning && StatusLevel != StatusSeverity.Success)
        {
            SetStatus(_animPrimary.Found ? "Tamamlandı" : "Ulaşılamaz", _animPrimary.Found ? StatusSeverity.Success : StatusSeverity.Error);
        }
        SceneUpdated?.Invoke();
    }

    private void OnAnimationTick(object? sender, EventArgs e)
    {
        if (_animPrimary is null)
        {
            _animTimer.Stop();
            return;
        }

        int visitStep = AnimationSpeed switch
        {
            1 => 1,
            2 => 2,
            3 => 4,
            4 => 7,
            5 => 11,
            6 => 16,
            7 => 24,
            8 => 36,
            9 => 55,
            _ => 100
        };

        bool anyChange = false;
        bool hasSecondary = _animSecondary is not null;

        if (_animVisitedPrimary < _animPrimary.VisitedOrder.Count)
        {
            _animVisitedPrimary = Math.Min(_animPrimary.VisitedOrder.Count, _animVisitedPrimary + visitStep);
            anyChange = true;
        }

        if (hasSecondary && _animVisitedSecondary < _animSecondary!.VisitedOrder.Count)
        {
            _animVisitedSecondary = Math.Min(_animSecondary.VisitedOrder.Count, _animVisitedSecondary + visitStep);
            anyChange = true;
        }

        bool primaryVisitsDone = _animVisitedPrimary >= _animPrimary.VisitedOrder.Count;
        bool secondaryVisitsDone = !hasSecondary || _animVisitedSecondary >= _animSecondary!.VisitedOrder.Count;

        if (primaryVisitsDone && secondaryVisitsDone)
        {
            int pathStep = Math.Max(1, visitStep / 3);
            if (_animPathPrimary < _animPrimary.Path.Count)
            {
                _animPathPrimary = Math.Min(_animPrimary.Path.Count, _animPathPrimary + pathStep);
                _robotPathIndex = Math.Max(0, _animPathPrimary - 1);
                anyChange = true;
            }
            if (hasSecondary && _animPathSecondary < _animSecondary!.Path.Count)
            {
                _animPathSecondary = Math.Min(_animSecondary.Path.Count, _animPathSecondary + pathStep);
                anyChange = true;
            }
        }

        if (anyChange)
        {
            SceneUpdated?.Invoke();
        }

        bool primaryPathDone = _animPathPrimary >= _animPrimary.Path.Count;
        bool secondaryPathDone = !hasSecondary || _animPathSecondary >= _animSecondary!.Path.Count;

        if (!anyChange || (primaryVisitsDone && secondaryVisitsDone && primaryPathDone && secondaryPathDone))
        {
            _animTimer.Stop();
            _pausedBySectionSwitch = false;
            if (!IsBenchmarkRunning && StatusLevel != StatusSeverity.Success)
            {
                SetStatus(_animPrimary.Found ? "Tamamlandı" : "Ulaşılamaz", _animPrimary.Found ? StatusSeverity.Success : StatusSeverity.Error);
            }
        }
    }

    private void UpdateAlgorithmCard(PathResult res, bool isAStar)
    {
        string cost = res.Found ? $"{res.TotalCost} birim" : "Ulaşılamaz";
        string steps = res.Found ? $"{res.PathStepCount} adım" : "-";
        string visited = $"{res.VisitedNodeCount:N0} kare";
        string time = $"{res.ElapsedMilliseconds:F3} ms";

        if (isAStar)
        {
            AStarCostText = cost;
            AStarStepsText = steps;
            AStarVisitedText = visited;
            AStarTimeText = time;
        }
        else
        {
            DijkstraCostText = cost;
            DijkstraStepsText = steps;
            DijkstraVisitedText = visited;
            DijkstraTimeText = time;
        }
    }

    private void UpdateComparisonBanner(PathResult d, PathResult a)
    {
        if (!d.Found || !a.Found)
        {
            ComparisonBannerText = "Hedef hücreye geçilebilir bir koridor bulunamadı.";
            ComparisonSeverity = StatusSeverity.Error;
            return;
        }

        double reduction = d.VisitedNodeCount > 0
            ? (d.VisitedNodeCount - a.VisitedNodeCount) * 100.0 / d.VisitedNodeCount
            : 0.0;
        bool match = d.TotalCost == a.TotalCost;
        string costStatus = match ? "Eşit (Optimal)" : "Farklı";
        ComparisonBannerText = $"Maliyet: {costStatus} ({a.TotalCost}) • A* Kare Tasarrufu: %{reduction:F1} ({d.VisitedNodeCount:N0} → {a.VisitedNodeCount:N0})";
        ComparisonSeverity = match ? StatusSeverity.Success : StatusSeverity.Warning;
    }

    private void UpdateSortingSummary(SortResult mergeRes, SortResult quickRes)
    {
        MergeSortSummaryText =
            $"{mergeRes.SortedItems.Length:N0} sipariş | " +
            $"Merge Sort: {mergeRes.ElapsedMilliseconds:F3} ms ({mergeRes.Comparisons:N0} karş., {PackingHelpers.BytesToKb(mergeRes.AllocatedBytes)} KB) | " +
            $"Quick Sort: {quickRes.ElapsedMilliseconds:F3} ms ({quickRes.Comparisons:N0} karş., {PackingHelpers.BytesToKb(quickRes.AllocatedBytes)} KB)";
    }

    private void ClearPackingSummaries()
    {
        DpResultSummary = "-";
        GreedyDensitySummary = "-";
        GreedyFfdSummary = "-";
        DpFillPercent = 0;
        GreedyDensityFillPercent = 0;
        GreedyFfdFillPercent = 0;
        FfdBinRows.ReplaceAll([]);
    }

    private void UpdatePackingCards(PackingResult dp, PackingResult density, PackingResult ffd)
    {
        DpResultSummary =
            $"Öncelik: {dp.TotalPriority:N0} puan (Optimal %0 kayıp)\n" +
            $"Ürün: {dp.SelectedItems.Count} adet • Doluluk: {dp.UsedCapacity}/{dp.BasketCapacity} (%{dp.FillPercentage:F1})\n" +
            $"Süre: {dp.ElapsedMilliseconds:F3} ms • Bellek: {PackingHelpers.BytesToKb(dp.AllocatedBytes):N0} KB";
        DpFillPercent = dp.FillPercentage;

        GreedyDensitySummary =
            $"Öncelik: {density.TotalPriority:N0} puan (Kayıp: %{density.OptimalityGapPercent:F2})\n" +
            $"Ürün: {density.SelectedItems.Count} adet • Doluluk: {density.UsedCapacity}/{density.BasketCapacity} (%{density.FillPercentage:F1})\n" +
            $"Süre: {density.ElapsedMilliseconds:F3} ms • Bellek: {PackingHelpers.BytesToKb(density.AllocatedBytes):N0} KB";
        GreedyDensityFillPercent = density.FillPercentage;

        GreedyFfdSummary =
            $"1. Kutu Puanı: {ffd.TotalPriority:N0} (Kayıp: %{ffd.OptimalityGapPercent:F2})\n" +
            $"Toplam Kutu: {ffd.AllBins.Count} (Teorik Alt Sınır: {ffd.TheoreticalMinBins})\n" +
            $"1. Kutu Doluluk: {ffd.UsedCapacity}/{ffd.BasketCapacity} (%{ffd.FillPercentage:F1}) • {ffd.ElapsedMilliseconds:F3} ms";
        GreedyFfdFillPercent = ffd.FillPercentage;

        int maxBinsToShow = Math.Min(12, ffd.AllBins.Count);
        var binRows = new List<BinDisplayItem>(maxBinsToShow + 1);
        for (int i = 0; i < maxBinsToShow; i++)
        {
            BinContainer b = ffd.AllBins[i];
            binRows.Add(new BinDisplayItem
            {
                Title = $"Kutu #{b.BinIndex}",
                Detail = $"{b.Items.Count} ürün | {b.UsedCapacity}/{b.Capacity} (%{b.FillPercentage:F1}) | Puan: {b.TotalPriority}",
                FillPercent = b.FillPercentage
            });
        }

        if (ffd.AllBins.Count > maxBinsToShow)
        {
            binRows.Add(new BinDisplayItem
            {
                Title = $"+{ffd.AllBins.Count - maxBinsToShow} kutu",
                Detail = $"Toplam {ffd.AllBins.Count} kutu kullanıldı",
                FillPercent = 100
            });
        }

        FfdBinRows.ReplaceAll(binRows);
    }

    private void RefreshOrderDisplays(PackingResult? dp, PackingResult? density, PackingResult? ffd)
    {
        var dpIds = new HashSet<int>(dp?.SelectedItems.Count ?? 0);
        if (dp is not null)
        {
            for (int i = 0; i < dp.SelectedItems.Count; i++) dpIds.Add(dp.SelectedItems[i].Id);
        }

        var densityIds = new HashSet<int>(density?.SelectedItems.Count ?? 0);
        if (density is not null)
        {
            for (int i = 0; i < density.SelectedItems.Count; i++) densityIds.Add(density.SelectedItems[i].Id);
        }

        var ffdMap = new Dictionary<int, int>(ffd is not null ? _orders.Count : 0);
        if (ffd is not null)
        {
            for (int b = 0; b < ffd.AllBins.Count; b++)
            {
                BinContainer bin = ffd.AllBins[b];
                for (int k = 0; k < bin.Items.Count; k++)
                {
                    ffdMap[bin.Items[k].Id] = bin.BinIndex;
                }
            }
        }

        var rows = new List<OrderDisplayRow>(_orders.Count);
        for (int i = 0; i < _orders.Count; i++)
        {
            OrderItem o = _orders[i];
            rows.Add(new OrderDisplayRow
            {
                Code = o.Code,
                ProductName = o.ProductName,
                DeadlineMinutes = o.DeadlineMinutes,
                PriorityScore = o.PriorityScore,
                WeightKg = o.WeightKg,
                VolumeDesi = o.VolumeDesi,
                ShelfText = o.ShelfLocation.ToString(),
                DpSelectedText = dp is null ? "-" : (dpIds.Contains(o.Id) ? "Seçildi" : "-"),
                GreedyDensityText = density is null ? "-" : (densityIds.Contains(o.Id) ? "Seçildi" : "-"),
                FfdBinText = ffd is null ? "-" : (ffdMap.TryGetValue(o.Id, out int binIdx) ? $"#{binIdx}" : "Sığmadı")
            });
        }

        OrderRows.ReplaceAll(rows);
    }

    private void SetStatus(string text, StatusSeverity severity)
    {
        StatusBadge = text;
        StatusLevel = severity;
    }
}
