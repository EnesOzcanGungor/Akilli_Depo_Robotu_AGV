using System.Collections.ObjectModel;
using System.Collections.Specialized;
using System.ComponentModel;
using System.Runtime.CompilerServices;
using System.Windows.Media;
using System.Windows.Threading;
using AgvSimulator.App.Controls;
using AgvSimulator.Core.Algorithms.Packing;
using AgvSimulator.Core.Algorithms.Pathfinding;
using AgvSimulator.Core.Algorithms.Sorting;
using AgvSimulator.Core.Models;
using AgvSimulator.Core.Services;

namespace AgvSimulator.App.ViewModels;

public sealed class BulkObservableCollection<T> : ObservableCollection<T>
{
    public void ReplaceAll(IEnumerable<T> items)
    {
        CheckReentrancy();
        Items.Clear();
        foreach (T item in items)
        {
            Items.Add(item);
        }

        OnPropertyChanged(new PropertyChangedEventArgs(nameof(Count)));
        OnPropertyChanged(new PropertyChangedEventArgs("Item[]"));
        OnCollectionChanged(new NotifyCollectionChangedEventArgs(NotifyCollectionChangedAction.Reset));
    }
}

public sealed class OrderDisplayRow
{
    public int Id { get; init; }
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

public sealed class ComplexityInfoRow
{
    public string Algorithm { get; init; } = string.Empty;
    public string Paradigm { get; init; } = string.Empty;
    public string BestTime { get; init; } = string.Empty;
    public string AverageTime { get; init; } = string.Empty;
    public string WorstTime { get; init; } = string.Empty;
    public string SpaceComplexity { get; init; } = string.Empty;
    public string Notes { get; init; } = string.Empty;
}

public sealed class PresentationSlide
{
    public int StepNumber { get; init; }
    public string Title { get; init; } = string.Empty;
    public string RubricBadge { get; init; } = string.Empty;
    public string Summary { get; init; } = string.Empty;
    public IReadOnlyList<string> KeyPoints { get; init; } = [];
    public string ComplexityAndFiles { get; init; } = string.Empty;
    public string DemoButtonText { get; init; } = string.Empty;
    public string DemoActionKey { get; init; } = string.Empty;
}

public sealed class RubricChecklistRow
{
    public string Criterion { get; init; } = string.Empty;
    public string Weight { get; init; } = string.Empty;
    public string ImplementationProof { get; init; } = string.Empty;
}

public sealed class BuiltinJustificationRow
{
    public string ApiName { get; init; } = string.Empty;
    public string Reason { get; init; } = string.Empty;
}

public sealed class MainViewModel : INotifyPropertyChanged
{
    private readonly DispatcherTimer _animTimer;
    private readonly Random _mapRng = new(2026);

    private WarehouseGrid _grid;
    private List<OrderItem> _orders = [];

    private PathResult? _dijkstraResult;
    private PathResult? _aStarResult;
    private PathResult? _animPrimary;
    private PathResult? _animSecondary;
    private bool _animPrimaryIsAStar;
    private bool _isComparisonMode;
    private int _animVisitedPrimary;
    private int _animVisitedSecondary;
    private int _animPathPrimary;
    private int _animPathSecondary;
    private int _robotPathIndex;
    private IReadOnlyList<GridCoordinate> _activeTargetShelves = [];

    private CancellationTokenSource? _benchmarkCts;
    private BenchmarkReport? _lastBenchmarkReport;

    public event PropertyChangedEventHandler? PropertyChanged;
    public event Action? SceneUpdated;
    public event Action<string, string, IReadOnlyList<string>, IReadOnlyList<ChartSeries>>? ChartUpdated;

    public MainViewModel()
    {
        _grid = WarehouseGrid.CreateStandardEcommerceMap();
        _orders = DatasetGenerator.CreateOrders(60, _grid, seed: 42);

        _animTimer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(16) };
        _animTimer.Tick += OnAnimationTick;

        InitializeComplexityRows();
        InitializePresentationData();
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
            if (SetField(ref _selectedMapIndex, value))
            {
                LoadSelectedMap();
            }
        }
    }

    public IReadOnlyList<string> BrushTools { get; } =
    [
        "Engel / Duvar (Geçilmez)",
        "Ürün Rafı (Hedef)",
        "Dar Koridor (2x Maliyet)",
        "Yoğun Koridor (4x Maliyet)",
        "Normal Koridor (1x Maliyet)",
        "Şarj İstasyonu (Başlangıç S)",
        "Teslimat Noktası (Hedef G)"
    ];

    private int _activeSectionIndex;
    public int ActiveSectionIndex
    {
        get => _activeSectionIndex;
        set
        {
            int clamped = Math.Clamp(value, 0, 3);
            if (SetField(ref _activeSectionIndex, clamped))
            {
                OnPropertyChanged(nameof(IsHomeSection));
                OnPropertyChanged(nameof(IsRouteSection));
                OnPropertyChanged(nameof(IsPackingSection));
                OnPropertyChanged(nameof(IsPerfSection));
                OnPropertyChanged(nameof(SectionBannerTitle));
                OnPropertyChanged(nameof(SectionBannerDescription));
            }
        }
    }

    public bool IsHomeSection
    {
        get => _activeSectionIndex == 0;
        set { if (value) ActiveSectionIndex = 0; }
    }

    public bool IsRouteSection
    {
        get => _activeSectionIndex == 1;
        set { if (value) ActiveSectionIndex = 1; }
    }

    public bool IsPackingSection
    {
        get => _activeSectionIndex == 2;
        set { if (value) ActiveSectionIndex = 2; }
    }

    public bool IsPerfSection
    {
        get => _activeSectionIndex == 3;
        set { if (value) ActiveSectionIndex = 3; }
    }

    public string SectionBannerTitle => _activeSectionIndex switch
    {
        0 => "Genel Sistem Akışı ve Canlı Sunum Rehberi",
        1 => "1. Rota Planlama: Ağırlıklı 2D Depo Izgarası (Dijkstra vs. A* Search)",
        2 => "2. Sipariş Sıralama (Merge Sort) ve Sepet Yükleme (DP vs. Greedy)",
        _ => "3. Ölçeklenebilirlik Analizi (100 – 50.000) ve Big-O Karmaşıklık"
    };

    public string SectionBannerDescription => _activeSectionIndex switch
    {
        0 => "Bu uygulama bir e-ticaret deposundaki AGV robotunun sipariş sıralama, sepet yükleme ve rota bulma kararlarını karşılaştırır. Aşağıdan modüllere geçebilir veya sunumu adım adım yürütebilirsiniz.",
        1 => "Sol tıkla haritaya engel veya ağırlıklı koridor çizin, sağ tıkla silin. Ardından 'Dijkstra vs. A* Kıyasla' veya tüm sistemi çalıştıran 'Tam AGV Görevi' butonuna basın.",
        2 => "Önce sipariş havuzunu belirleyin (veya Tuzak Örneğini yükleyin), 2. adımda Merge Sort ile sıralayın, 3. adımda 0/1 Knapsack DP ile Greedy yaklaşımların puan farkını karşılaştırın.",
        _ => "100 ile 50.000 kayıt arasında çalışma süresi, bellek kullanımı (KB), taranan kare ve optimalite kaybını canlı ölçün; alt sekmelerden ölçüm tablosu veya Big-O özetini inceleyin."
    };

    public bool HasActiveBasketItems => ActiveBasketSummaryItems.Count > 0;

    private int _selectedBrushIndex;
    public int SelectedBrushIndex
    {
        get => _selectedBrushIndex;
        set => SetField(ref _selectedBrushIndex, value);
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
    public string StatusBadge
    {
        get => _statusBadge;
        set => SetField(ref _statusBadge, value);
    }

    private string _routeStatusText = "Haritada sol tıkla engel/zemin çizin veya algoritma çalıştırın.";
    public string RouteStatusText
    {
        get => _routeStatusText;
        set => SetField(ref _routeStatusText, value);
    }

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
        set => SetField(ref _basketCapacity, value);
    }

    public IReadOnlyList<string> CapacityModeNames { get; } =
    [
        "Ağırlık Kısıtı (kg)",
        "Hacim Kısıtı (desi)",
        "Birleşik Yük Birimi"
    ];

    private int _selectedCapacityModeIndex;
    public int SelectedCapacityModeIndex
    {
        get => _selectedCapacityModeIndex;
        set => SetField(ref _selectedCapacityModeIndex, value);
    }

    private CapacityMode CurrentCapacityMode => (CapacityMode)_selectedCapacityModeIndex;

    public BulkObservableCollection<OrderDisplayRow> OrderRows { get; } = [];
    public BulkObservableCollection<BinDisplayItem> FfdBinRows { get; } = [];

    private string _mergeSortSummaryText = "Sipariş havuzunu teslim süresine göre O(N log N) sıralamak için butona basın.";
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
    public ObservableCollection<PresentationSlide> PresentationSlides { get; } = [];
    public ObservableCollection<RubricChecklistRow> RubricRows { get; } = [];
    public ObservableCollection<BuiltinJustificationRow> BuiltinRows { get; } = [];

    private int _selectedSlideIndex;
    public int SelectedSlideIndex
    {
        get => _selectedSlideIndex;
        set
        {
            int clamped = PresentationSlides.Count == 0 ? 0 : Math.Clamp(value, 0, PresentationSlides.Count - 1);
            if (SetField(ref _selectedSlideIndex, clamped))
            {
                OnPropertyChanged(nameof(CurrentSlide));
                OnPropertyChanged(nameof(SlideCounterText));
                OnPropertyChanged(nameof(CanGoPrevSlide));
                OnPropertyChanged(nameof(CanGoNextSlide));
            }
        }
    }

    public PresentationSlide? CurrentSlide =>
        PresentationSlides.Count > 0 && _selectedSlideIndex >= 0 && _selectedSlideIndex < PresentationSlides.Count
            ? PresentationSlides[_selectedSlideIndex]
            : null;

    public string SlideCounterText => PresentationSlides.Count == 0
        ? "0 / 0"
        : $"Sunum Adımı {_selectedSlideIndex + 1} / {PresentationSlides.Count}";

    public bool CanGoPrevSlide => _selectedSlideIndex > 0;
    public bool CanGoNextSlide => _selectedSlideIndex < PresentationSlides.Count - 1;

    public void NextPresentationSlide()
    {
        if (CanGoNextSlide) SelectedSlideIndex++;
    }

    public void PrevPresentationSlide()
    {
        if (CanGoPrevSlide) SelectedSlideIndex--;
    }

    public IReadOnlyList<string> ChartModeOptions { get; } =
    [
        "Rota: Taranan Kare Sayısı (Dijkstra vs A*)",
        "Rota: Çalışma Süresi (ms)",
        "Yükleme: Çalışma Süresi (DP vs Greedy vs FFD)",
        "Yükleme: Optimal Çözüme Uzaklık (%)",
        "Sıralama: Merge Sort Çalışma Süresi (ms)",
        "Bellek Kullanımı: Rota Algoritmaları (KB)",
        "Bellek Kullanımı: Sıralama ve Yükleme (KB)"
    ];

    private int _selectedChartModeIndex;
    public int SelectedChartModeIndex
    {
        get => _selectedChartModeIndex;
        set
        {
            if (SetField(ref _selectedChartModeIndex, value))
            {
                PushChartData();
            }
        }
    }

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

    private string _benchmarkStatusText = "Deney henüz başlatılmadı. Önerilen ölçekler: 100, 1.000, 5.000, 10.000 ve 50.000 kayıt.";
    public string BenchmarkStatusText { get => _benchmarkStatusText; set => SetField(ref _benchmarkStatusText, value); }

    public bool HasBenchmarkReport => _lastBenchmarkReport is not null && _lastBenchmarkReport.Entries.Count > 0;

    public void LoadSelectedMap()
    {
        StopAnimation();
        _grid = SelectedMapIndex switch
        {
            0 => WarehouseGrid.CreateStandardEcommerceMap(),
            1 => WarehouseGrid.CreateCongestedCorridorsMap(),
            2 => WarehouseGrid.CreateMazeStressMap(),
            _ => WarehouseGrid.CreateRandomBenchmarkMap(26, 40, _mapRng.Next(1, 99999))
        };

        _orders = DatasetGenerator.CreateOrders(SelectedOrderCount, _grid, seed: _mapRng.Next(1, 9999));
        ResetVisualState();
        RefreshOrderDisplays(null, null, null);
        RouteStatusText = $"Harita yüklendi ({_grid.Rows}x{_grid.Cols}). Sol tıkla çizin, sağ tıkla temizleyin.";
    }

    public void GenerateRandomMap()
    {
        _selectedMapIndex = 3;
        OnPropertyChanged(nameof(SelectedMapIndex));
        LoadSelectedMap();
    }

    public void HandleCanvasCellInteraction(GridCoordinate coord, bool isErase)
    {
        if (!_grid.InBounds(coord))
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
        StopAnimation();
        PathResult result = useAStar
            ? AStarPathfinder.FindShortestPath(_grid, _grid.Start, _grid.Goal)
            : DijkstraPathfinder.FindShortestPath(_grid, _grid.Start, _grid.Goal);

        if (useAStar)
        {
            _aStarResult = result;
        }
        else
        {
            _dijkstraResult = result;
        }

        UpdateAlgorithmCard(result, useAStar);
        _activeTargetShelves = [];
        StartAnimation(result, primaryIsAStar: useAStar, secondary: null);

        string name = useAStar ? "A* Search" : "Dijkstra";
        StatusBadge = result.Found ? $"{name} Çalışıyor" : "Ulaşılamaz";
        RouteStatusText = result.Found
            ? $"{name} animasyonu: Maliyet={result.TotalCost}, Taranan={result.VisitedNodeCount} kare."
            : "Hedef ulaşılamaz durumda! Engelleri kontrol edin.";
    }

    public void CompareDijkstraAndAStar()
    {
        StopAnimation();
        _dijkstraResult = DijkstraPathfinder.FindShortestPath(_grid, _grid.Start, _grid.Goal);
        _aStarResult = AStarPathfinder.FindShortestPath(_grid, _grid.Start, _grid.Goal);

        UpdateAlgorithmCard(_dijkstraResult, isAStar: false);
        UpdateAlgorithmCard(_aStarResult, isAStar: true);
        UpdateComparisonBanner(_dijkstraResult, _aStarResult);

        _activeTargetShelves = [];
        StartAnimation(_aStarResult, primaryIsAStar: true, secondary: _dijkstraResult);
        StatusBadge = _aStarResult.Found ? "Kıyaslama Modu" : "Ulaşılamaz";
        RouteStatusText = _aStarResult.Found
            ? "Mavi katman: Dijkstra tarama dalgası | Mor katman: A* odaklanmış taraması | Yeşil hat: Optimal rota."
            : "Hedef ulaşılamaz durumda! Engelleri kontrol edin.";
    }

    public void RunFullAgvMission()
    {
        StopAnimation();

        // 1. Siparişleri Merge Sort ile aciliyete göre sırala
        SortResult sorted = MergeSortEngine.SortOrdersByDeadline(_orders);
        _orders = [.. sorted.SortedItems];
        UpdateMergeSortSummary(sorted);

        // 2. Tek kaynak (Single Source of Truth): Tüm havuzda 0/1 Knapsack DP & Greedy kıyaslaması yap
        var (dpCmp, densityCmp, ffdCmp) = GreedyPackingSolver.ComputeComparison(
            _orders, BasketCapacity, CurrentCapacityMode);
        UpdatePackingCards(dpCmp, densityCmp, ffdCmp);
        RefreshOrderDisplays(dpCmp, densityCmp, ffdCmp);

        // 3. Aynı seçilen sepeti çok duraklı AGV turuna ver
        PathResult dijkstraTour = MultiStopTourPlanner.PlanFullTour(_grid, dpCmp.SelectedItems, useAStar: false);
        PathResult aStarTour = MultiStopTourPlanner.PlanFullTour(_grid, dpCmp.SelectedItems, useAStar: true);

        _dijkstraResult = dijkstraTour;
        _aStarResult = aStarTour;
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

        if (aStarTour.Found)
        {
            StatusBadge = "Tam AGV Görevi";
            RouteStatusText = $"Merge Sort -> 0/1 Knapsack DP ({dpCmp.SelectedItems.Count} ürün, P={dpCmp.TotalPriority}) -> A* Tam Tur ({aStarTour.OrderedStops.Count} raf durağı).";
        }
        else
        {
            StatusBadge = "Rota Bulunamadı";
            RouteStatusText = "Uyarı: Sepetteki raflardan birine veya teslimat noktasına geçilebilir koridor bulunamadı.";
        }
    }

    public void TogglePauseAnimation()
    {
        if (_animPrimary is null)
        {
            return;
        }

        IsAnimationPaused = !IsAnimationPaused;
        if (IsAnimationPaused)
        {
            _animTimer.Stop();
            StatusBadge = "Duraklatıldı";
        }
        else
        {
            _animTimer.Start();
            StatusBadge = "Animasyon Sürüyor";
        }
    }

    public void ResetVisualState()
    {
        StopAnimation();
        _dijkstraResult = null;
        _aStarResult = null;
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
        ComparisonBannerText = "Harita güncellendi; yeniden rota çalıştırın.";
        ActiveBasketSummaryItems.ReplaceAll([]);
        OnPropertyChanged(nameof(HasActiveBasketItems));

        StatusBadge = "Hazır";
        SceneUpdated?.Invoke();
    }

    public void GenerateNewOrders()
    {
        _orders = DatasetGenerator.CreateOrders(SelectedOrderCount, _grid, seed: _mapRng.Next(1, 99999));
        RefreshOrderDisplays(null, null, null);
        MergeSortSummaryText = $"{_orders.Count} adet yeni sipariş oluşturuldu. Sıralamak için 'Merge Sort ile Sırala' butonuna basın.";
        DpResultSummary = "-";
        GreedyDensitySummary = "-";
        GreedyFfdSummary = "-";
        DpFillPercent = 0;
        GreedyDensityFillPercent = 0;
        GreedyFfdFillPercent = 0;
        FfdBinRows.ReplaceAll([]);
    }

    public void LoadGreedyTrapScenario()
    {
        _orders = DatasetGenerator.CreateGreedyTrapDataset(_grid);
        BasketCapacity = 100;
        SortAndComparePacking();
        MergeSortSummaryText = "Açgözlü Tuzağı (Counterexample) yüklendi! Kapasite=100 için Greedy yaklaşımların optimal çözümü nasıl kaçırdığını sağda inceleyin.";
    }

    public void SortOrdersWithMergeSort()
    {
        SortResult res = MergeSortEngine.SortOrdersByDeadline(_orders);
        _orders = [.. res.SortedItems];
        UpdateMergeSortSummary(res);
        RefreshOrderDisplays(null, null, null);
    }

    public void SortAndComparePacking()
    {
        SortResult sorted = MergeSortEngine.SortOrdersByDeadline(_orders);
        _orders = [.. sorted.SortedItems];
        UpdateMergeSortSummary(sorted);

        var (dp, density, ffd) = GreedyPackingSolver.ComputeComparison(_orders, BasketCapacity, CurrentCapacityMode);
        UpdatePackingCards(dp, density, ffd);
        RefreshOrderDisplays(dp, density, ffd);
    }

    public async Task RunBenchmarkAsync()
    {
        if (IsBenchmarkRunning)
        {
            return;
        }

        // UI thread üzerinde güncel değerleri yakala
        int capacity = BasketCapacity;
        CapacityMode mode = CurrentCapacityMode;

        _benchmarkCts = new CancellationTokenSource();
        IsBenchmarkRunning = true;
        BenchmarkProgressValue = 0;
        BenchmarkRows.Clear();
        StatusBadge = "Deney Çalışıyor";

        var progress = new Progress<BenchmarkProgress>(p =>
        {
            BenchmarkProgressValue = p.TotalScales > 0
                ? (int)Math.Round(p.CompletedScales * 100.0 / p.TotalScales)
                : 0;
            BenchmarkStatusText = p.StatusText;
        });

        try
        {
            BenchmarkReport report = await Task.Run(
                () => BenchmarkRunner.RunAllScales(capacity, mode, progress, _benchmarkCts.Token),
                _benchmarkCts.Token);

            _lastBenchmarkReport = report;
            foreach (BenchmarkScaleEntry entry in report.Entries)
            {
                BenchmarkRows.Add(entry);
            }

            OnPropertyChanged(nameof(HasBenchmarkReport));
            PushChartData();
            BenchmarkStatusText = $"Tamamlandı ({report.GeneratedAt:HH:mm:ss}) — 5 ölçekte tüm doğruluk ve hız metrikleri ölçüldü.";
            StatusBadge = "Hazır";
        }
        catch (OperationCanceledException)
        {
            BenchmarkStatusText = "Performans deneyi kullanıcı tarafından iptal edildi.";
            StatusBadge = "İptal Edildi";
        }
        catch (Exception ex)
        {
            BenchmarkStatusText = $"Performans deneyi başarısız oldu: {ex.Message}";
            StatusBadge = "Hata";
        }
        finally
        {
            IsBenchmarkRunning = false;
            _benchmarkCts?.Dispose();
            _benchmarkCts = null;
        }
    }

    public void CancelBenchmark()
    {
        _benchmarkCts?.Cancel();
    }

    public void ExportBenchmarkCsv(string filePath)
    {
        if (_lastBenchmarkReport is not null)
        {
            BenchmarkRunner.ExportToCsv(_lastBenchmarkReport, filePath);
            BenchmarkStatusText = $"CSV raporu dışa aktarıldı: {filePath}";
        }
    }

    public void Cleanup()
    {
        _animTimer.Stop();
        _benchmarkCts?.Cancel();
    }

    public void PushChartData()
    {
        if (_lastBenchmarkReport is null || _lastBenchmarkReport.Entries.Count == 0)
        {
            ChartUpdated?.Invoke("Performans Analizi (100 - 50.000)", string.Empty, [], []);
            return;
        }

        List<BenchmarkScaleEntry> entries = _lastBenchmarkReport.Entries;
        var labels = new List<string>(entries.Count);
        foreach (BenchmarkScaleEntry e in entries)
        {
            labels.Add(e.ScaleN.ToString("N0"));
        }

        switch (SelectedChartModeIndex)
        {
            case 0:
                ChartUpdated?.Invoke(
                    "Rota Bulma: Ziyaret Edilen Kare Sayısı (Dijkstra vs. A* Search)",
                    "Kare Sayısı",
                    labels,
                    [
                        new ChartSeries("Dijkstra", Color.FromRgb(56, 189, 248), entries.ConvertAll(x => (double)x.DijkstraVisitedNodes)),
                        new ChartSeries("A* Search", Color.FromRgb(192, 132, 252), entries.ConvertAll(x => (double)x.AStarVisitedNodes))
                    ]);
                break;
            case 1:
                ChartUpdated?.Invoke(
                    "Rota Bulma: Çalışma Süresi (Dijkstra vs. A* Search)",
                    "Süre (ms)",
                    labels,
                    [
                        new ChartSeries("Dijkstra (ms)", Color.FromRgb(56, 189, 248), entries.ConvertAll(x => x.DijkstraMs)),
                        new ChartSeries("A* Search (ms)", Color.FromRgb(192, 132, 252), entries.ConvertAll(x => x.AStarMs))
                    ]);
                break;
            case 2:
                ChartUpdated?.Invoke(
                    "Sepet Yükleme: Çalışma Süresi (0/1 Knapsack DP vs. Greedy vs. FFD)",
                    "Süre (ms)",
                    labels,
                    [
                        new ChartSeries("0/1 Knapsack DP", Color.FromRgb(16, 185, 129), entries.ConvertAll(x => x.KnapsackDpMs)),
                        new ChartSeries("Greedy Yoğunluk", Color.FromRgb(250, 204, 21), entries.ConvertAll(x => x.GreedyDensityMs)),
                        new ChartSeries("Greedy FFD", Color.FromRgb(249, 115, 22), entries.ConvertAll(x => x.GreedyFfdMs))
                    ]);
                break;
            case 3:
                ChartUpdated?.Invoke(
                    "Sepet Yükleme: Optimal Çözüme Uzaklık (% Kayıp - Düşük Olan İyi)",
                    "Kayıp (%)",
                    labels,
                    [
                        new ChartSeries("0/1 Knapsack DP (%0)", Color.FromRgb(16, 185, 129), entries.ConvertAll(_ => 0.0)),
                        new ChartSeries("Greedy Yoğunluk Kaybı (%)", Color.FromRgb(250, 204, 21), entries.ConvertAll(x => x.GreedyDensityGapPercent)),
                        new ChartSeries("Greedy FFD İlk Sepet Kaybı (%)", Color.FromRgb(249, 115, 22), entries.ConvertAll(x => x.GreedyFfdFirstBinGapPercent))
                    ]);
                break;
            case 4:
                ChartUpdated?.Invoke(
                    "Sipariş Sıralama: Merge Sort Çalışma Süresi O(N log N)",
                    "Süre (ms)",
                    labels,
                    [
                        new ChartSeries("Merge Sort (ms)", Color.FromRgb(34, 197, 94), entries.ConvertAll(x => x.MergeSortMs))
                    ]);
                break;
            case 5:
                ChartUpdated?.Invoke(
                    "Rota Bulma: Bellek Tahsisi (Dijkstra vs. A* Search)",
                    "Bellek (KB)",
                    labels,
                    [
                        new ChartSeries("Dijkstra (KB)", Color.FromRgb(56, 189, 248), entries.ConvertAll(x => (double)x.DijkstraMemoryKb)),
                        new ChartSeries("A* Search (KB)", Color.FromRgb(192, 132, 252), entries.ConvertAll(x => (double)x.AStarMemoryKb))
                    ]);
                break;
            default:
                ChartUpdated?.Invoke(
                    "Sıralama ve Yükleme: Bellek Tahsisi (KB)",
                    "Bellek (KB)",
                    labels,
                    [
                        new ChartSeries("Merge Sort (KB)", Color.FromRgb(34, 197, 94), entries.ConvertAll(x => (double)x.MergeSortMemoryKb)),
                        new ChartSeries("0/1 Knapsack DP (KB)", Color.FromRgb(16, 185, 129), entries.ConvertAll(x => (double)x.KnapsackDpMemoryKb)),
                        new ChartSeries("Greedy FFD (KB)", Color.FromRgb(249, 115, 22), entries.ConvertAll(x => (double)x.GreedyFfdMemoryKb))
                    ]);
                break;
        }
    }

    private void RunInitialComparisonPreview()
    {
        _dijkstraResult = DijkstraPathfinder.FindShortestPath(_grid, _grid.Start, _grid.Goal);
        _aStarResult = AStarPathfinder.FindShortestPath(_grid, _grid.Start, _grid.Goal);
        UpdateAlgorithmCard(_dijkstraResult, isAStar: false);
        UpdateAlgorithmCard(_aStarResult, isAStar: true);
        UpdateComparisonBanner(_dijkstraResult, _aStarResult);

        _animPrimary = _aStarResult;
        _animSecondary = _dijkstraResult;
        _animPrimaryIsAStar = true;
        _isComparisonMode = true;
        _animVisitedPrimary = _aStarResult.VisitedOrder.Count;
        _animVisitedSecondary = _dijkstraResult.VisitedOrder.Count;
        _animPathPrimary = _aStarResult.Path.Count;
        _animPathSecondary = _dijkstraResult.Path.Count;
        _robotPathIndex = Math.Max(0, _aStarResult.Path.Count - 1);
    }

    private void StartAnimation(PathResult primary, bool primaryIsAStar, PathResult? secondary)
    {
        _animPrimary = primary;
        _animSecondary = secondary;
        _animPrimaryIsAStar = primaryIsAStar;
        _isComparisonMode = secondary is not null;
        _animVisitedPrimary = 0;
        _animVisitedSecondary = 0;
        _animPathPrimary = 0;
        _animPathSecondary = 0;
        _robotPathIndex = 0;
        IsAnimationPaused = false;

        if (AnimationSpeed >= 10)
        {
            CompleteAnimationImmediately();
        }
        else
        {
            _animTimer.Start();
            SceneUpdated?.Invoke();
        }
    }

    private void StopAnimation()
    {
        _animTimer.Stop();
        IsAnimationPaused = false;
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
        StatusBadge = _animPrimary.Found ? "Tamamlandı" : "Ulaşılamaz";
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

        if (_animVisitedPrimary < _animPrimary.VisitedOrder.Count)
        {
            _animVisitedPrimary = Math.Min(_animPrimary.VisitedOrder.Count, _animVisitedPrimary + visitStep);
            anyChange = true;
        }

        if (_isComparisonMode && _animSecondary is not null && _animVisitedSecondary < _animSecondary.VisitedOrder.Count)
        {
            _animVisitedSecondary = Math.Min(_animSecondary.VisitedOrder.Count, _animVisitedSecondary + visitStep);
            anyChange = true;
        }

        bool primaryVisitsDone = _animVisitedPrimary >= _animPrimary.VisitedOrder.Count;
        bool secondaryVisitsDone = !_isComparisonMode || _animSecondary is null || _animVisitedSecondary >= _animSecondary.VisitedOrder.Count;

        if (primaryVisitsDone && secondaryVisitsDone)
        {
            int pathStep = Math.Max(1, visitStep / 3);
            if (_animPathPrimary < _animPrimary.Path.Count)
            {
                _animPathPrimary = Math.Min(_animPrimary.Path.Count, _animPathPrimary + pathStep);
                _robotPathIndex = Math.Max(0, _animPathPrimary - 1);
                anyChange = true;
            }
            if (_isComparisonMode && _animSecondary is not null && _animPathSecondary < _animSecondary.Path.Count)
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
        bool secondaryPathDone = !_isComparisonMode || _animSecondary is null || _animPathSecondary >= _animSecondary.Path.Count;

        if (!anyChange || (primaryVisitsDone && secondaryVisitsDone && primaryPathDone && secondaryPathDone))
        {
            _animTimer.Stop();
            StatusBadge = _animPrimary.Found ? "Tamamlandı" : "Ulaşılamaz";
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
            return;
        }

        double reduction = d.VisitedNodeCount > 0
            ? (d.VisitedNodeCount - a.VisitedNodeCount) * 100.0 / d.VisitedNodeCount
            : 0.0;
        string costStatus = d.TotalCost == a.TotalCost ? "EŞİT (Optimal)" : "FARKLI";
        ComparisonBannerText = $"Maliyet: {costStatus} ({a.TotalCost}) | A* Taranan Kare Tasarrufu: %{reduction:F1} ({d.VisitedNodeCount} -> {a.VisitedNodeCount})";
    }

    private void UpdateMergeSortSummary(SortResult res)
    {
        MergeSortSummaryText =
            $"Merge Sort Tamamlandı — {res.SortedItems.Length:N0} sipariş | Süre: {res.ElapsedMilliseconds:F3} ms | " +
            $"Karşılaştırma: {res.Comparisons:N0} | Yazma: {res.MergeWrites:N0} | Bellek: {BytesToKb(res.AllocatedBytes):N0} KB";
    }

    private void UpdatePackingCards(PackingResult dp, PackingResult density, PackingResult ffd)
    {
        DpResultSummary =
            $"Toplam Öncelik: {dp.TotalPriority:N0} puan (OPTIMAL %0 kayıp)\n" +
            $"Seçilen Ürün: {dp.SelectedItems.Count} adet | Doluluk: {dp.UsedCapacity}/{dp.BasketCapacity} (%{dp.FillPercentage:F1})\n" +
            $"Süre: {dp.ElapsedMilliseconds:F3} ms | Bellek: {BytesToKb(dp.AllocatedBytes):N0} KB";
        DpFillPercent = dp.FillPercentage;

        GreedyDensitySummary =
            $"Toplam Öncelik: {density.TotalPriority:N0} puan (Kayıp: %{density.OptimalityGapPercent:F2})\n" +
            $"Seçilen Ürün: {density.SelectedItems.Count} adet | Doluluk: {density.UsedCapacity}/{density.BasketCapacity} (%{density.FillPercentage:F1})\n" +
            $"Süre: {density.ElapsedMilliseconds:F3} ms | Bellek: {BytesToKb(density.AllocatedBytes):N0} KB";
        GreedyDensityFillPercent = density.FillPercentage;

        GreedyFfdSummary =
            $"1. Sepet Önceliği: {ffd.TotalPriority:N0} puan (Kayıp: %{ffd.OptimalityGapPercent:F2})\n" +
            $"Toplam Sefer/Kutu: {ffd.AllBins.Count} kutu (Teorik Alt Sınır: {ffd.TheoreticalMinBins})\n" +
            $"1. Kutu Doluluk: {ffd.UsedCapacity}/{ffd.BasketCapacity} (%{ffd.FillPercentage:F1}) | Süre: {ffd.ElapsedMilliseconds:F3} ms";
        GreedyFfdFillPercent = ffd.FillPercentage;

        int maxBinsToShow = Math.Min(12, ffd.AllBins.Count);
        var binRows = new List<BinDisplayItem>(maxBinsToShow + 1);
        for (int i = 0; i < maxBinsToShow; i++)
        {
            BinContainer b = ffd.AllBins[i];
            binRows.Add(new BinDisplayItem
            {
                Title = $"Sefer Kutusu #{b.BinIndex}",
                Detail = $"{b.Items.Count} ürün | {b.UsedCapacity}/{b.Capacity} (%{b.FillPercentage:F1}) | Puan: {b.TotalPriority}",
                FillPercent = b.FillPercentage
            });
        }

        if (ffd.AllBins.Count > maxBinsToShow)
        {
            binRows.Add(new BinDisplayItem
            {
                Title = $"+ {ffd.AllBins.Count - maxBinsToShow} kutu daha...",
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
                Id = o.Id,
                Code = o.Code,
                ProductName = o.ProductName,
                DeadlineMinutes = o.DeadlineMinutes,
                PriorityScore = o.PriorityScore,
                WeightKg = o.WeightKg,
                VolumeDesi = o.VolumeDesi,
                ShelfText = o.ShelfLocation.ToString(),
                DpSelectedText = dp is null ? "-" : (dpIds.Contains(o.Id) ? "SEÇİLDİ" : "-"),
                GreedyDensityText = density is null ? "-" : (densityIds.Contains(o.Id) ? "SEÇİLDİ" : "-"),
                FfdBinText = ffd is null ? "-" : (ffdMap.TryGetValue(o.Id, out int binIdx) ? $"Kutu #{binIdx}" : "Sığmadı")
            });
        }

        OrderRows.ReplaceAll(rows);
    }

    private static long BytesToKb(long bytes) => bytes <= 0 ? 0 : (bytes + 1023) / 1024;

    private void InitializeComplexityRows()
    {
        ComplexityRows.Clear();
        ComplexityRows.Add(new ComplexityInfoRow
        {
            Algorithm = "Dijkstra",
            Paradigm = "Graf / Açgözlü",
            BestTime = "O((V + E) log V)",
            AverageTime = "O((V + E) log V)",
            WorstTime = "O((V + E) log V)",
            SpaceComplexity = "O(V)",
            Notes = "Hedefe yönelmez; tüm yönlere yayılır, negatif olmayan ağırlıklarda kesin optimaldir."
        });
        ComplexityRows.Add(new ComplexityInfoRow
        {
            Algorithm = "A* Search (Manhattan)",
            Paradigm = "Graf + Sezgisel (Heuristic)",
            BestTime = "O(d) (düz hat)",
            AverageTime = "O(b^d) / O(E log V) altı",
            WorstTime = "O((V + E) log V)",
            SpaceComplexity = "O(V)",
            Notes = "Admissible Manhattan sezgiseli ile aynı optimal maliyeti çok daha az kare tarayarak bulur."
        });
        ComplexityRows.Add(new ComplexityInfoRow
        {
            Algorithm = "0/1 Knapsack (DP)",
            Paradigm = "Dinamik Programlama",
            BestTime = "O(N · W)",
            AverageTime = "O(N · W)",
            WorstTime = "O(N · W)",
            SpaceComplexity = "O(W + N·W/64)",
            Notes = "Sözde-polinom zamanda tek sepet için kesin maksimum öncelik puanını garanti eder."
        });
        ComplexityRows.Add(new ComplexityInfoRow
        {
            Algorithm = "Greedy FFD Bin Packing",
            Paradigm = "Açgözlü + Segment Tree",
            BestTime = "O(N log N)",
            AverageTime = "O(N log N + N log B)",
            WorstTime = "O(N log N + N log B)",
            SpaceComplexity = "O(N + B)",
            Notes = "Max-Segment-Tree ile O(N log B) sürede tüm ürünleri en az kutuya yerleştirmeye çalışır."
        });
        ComplexityRows.Add(new ComplexityInfoRow
        {
            Algorithm = "Merge Sort",
            Paradigm = "Böl ve Yönet (D&C)",
            BestTime = "O(N log N)",
            AverageTime = "O(N log N)",
            WorstTime = "O(N log N)",
            SpaceComplexity = "O(N)",
            Notes = "Kararlıdır (stable); acil teslimat saatlerini en kötü durumda bile O(N log N)'de sıralar."
        });
        ComplexityRows.Add(new ComplexityInfoRow
        {
            Algorithm = "Greedy (Öncelik/Yük)",
            Paradigm = "Açgözlü (Sezgisel)",
            BestTime = "O(N log N)",
            AverageTime = "O(N log N)",
            WorstTime = "O(N log N)",
            SpaceComplexity = "O(N)",
            Notes = "Öncelik/yük yoğunluğuna göre sıralayıp sepete ekler; hızlıdır ancak 0/1 kısıtında optimal garanti etmez."
        });
        ComplexityRows.Add(new ComplexityInfoRow
        {
            Algorithm = "Çok Duraklı Tur Planlayıcı",
            Paradigm = "Açgözlü En Yakın Komşu + Graf",
            BestTime = "O(K² + K·(V+E) log V)",
            AverageTime = "O(K² + K·(V+E) log V)",
            WorstTime = "O(K² + K·(V+E) log V)",
            SpaceComplexity = "O(V + K)",
            Notes = "K raf durağını Manhattan yakınlığına göre sıralar; her ayak Dijkstra/A* ile optimal planlanır."
        });
    }

    private void InitializePresentationData()
    {
        PresentationSlides.Clear();
        PresentationSlides.Add(new PresentationSlide
        {
            StepNumber = 1,
            Title = "1. Problem Tanımı ve Sistem Mimarisi",
            RubricBadge = "Kriter: Problem Tanımı & Özgünlük (10 Puan)",
            Summary = "E-ticaret depolarında otonom robotların (AGV) yüksek sipariş hacmi altında acil sipariş sıralama, kapasite kısıtlı sepet/kutu yükleme ve ağırlıklı 2D rota planlama problemlerini tek platformda çözer.",
            KeyPoints =
            [
                "Proje Ekibi: Recep Karabulut (24181616068) ve Enes Özcan Güngör (24181616017) — BMT317 Dönem Projesi.",
                "3 Katmanlı Mimari: AgvSimulator.Core (saf algoritmalar), AgvSimulator.App (WPF 60 FPS arayüz), AgvSimulator.Tests (8/8 doğrulama).",
                "Harici NuGet paketi kullanılmadan tamamen .NET 9.0 üzerinde sıfırdan geliştirilmiştir.",
                "4 farklı algoritma tasarım yaklaşımı: Böl ve Yönet, Dinamik Programlama, Açgözlü ve Graf + Sezgisel Arama."
            ],
            ComplexityAndFiles = "Çözüm: AgvSimulator.sln | Modeller: WarehouseGrid.cs, OrderItem.cs, BenchmarkReport.cs",
            DemoButtonText = "1. Rota Planlama Ekranını Aç",
            DemoActionKey = "map_preview"
        });
        PresentationSlides.Add(new PresentationSlide
        {
            StepNumber = 2,
            Title = "2. Sıfırdan Kodlama ve Hazır Fonksiyon Gerekçeleri",
            RubricBadge = "Zorunlu Şart: Temel Mantık Sıfırdan Kodlanmalı",
            Summary = "AgvSimulator.Core içinde Array.Sort, List.Sort, LINQ OrderBy veya PriorityQueue kullanılmamıştır; tüm sıralama, yığın ve ağaç yapıları doğrudan kodlanmıştır.",
            KeyPoints =
            [
                "BinaryMinHeap<T>: Dijkstra ve A* için O(log N) Push/Pop öncelik kuyruğu sıfırdan yazılmıştır.",
                "MergeSortEngine: Tek geçici tampon dizi (temp) paylaşan, erken çıkışlı ve kararlı (stable) sıralama motorudur.",
                "KnapsackDpSolver: bool[,] yerine ulong[] bit-paketlenmiş karar matrisi ile 50.000 ölçeğinde düşük bellek kullanır.",
                "GreedyPackingSolver: Max-Segment-Tree ile O(log B) sürede ilk uygun kutuyu bulur."
            ],
            ComplexityAndFiles = "Veri Yapıları: BinaryMinHeap.cs | Sağdaki 'Hazır Fonksiyon Gerekçeleri' tablosuna bakınız.",
            DemoButtonText = "2. Sipariş Ekranında Merge Sort Çalıştır",
            DemoActionKey = "sort_only"
        });
        PresentationSlides.Add(new PresentationSlide
        {
            StepNumber = 3,
            Title = "3. Rota Planlama: Dijkstra vs. A* Search Kıyaslaması",
            RubricBadge = "Kriter: Aynı Problemde 2 Yöntem (15+20 Puan)",
            Summary = "Ağırlıklı 2D depo ızgarasında (normal 1x, dar 2x, yoğun 4x koridor; ara raflar kapalı) Dijkstra ile Manhattan sezgiselini kullanan A* Search yan yana yarıştırılır.",
            KeyPoints =
            [
                "Kabul edilebilir (admissible) Manhattan sezgiseli ve f(n) eşitliğinde küçük h(n) önceliği ile kesin optimal maliyet korunur.",
                "Mavi katman Dijkstra yayılımını, mor katman A* odaklanmasını, yeşil hat ortak optimal rotayı gösterir.",
                "Deneylerde Dijkstra ile birebir aynı maliyeti koruyarak taranan karede %27,6 – %68,2 tasarruf sağlar."
            ],
            ComplexityAndFiles = "PathfinderCore.cs | Zaman: O((V+E) log V) | Bellek: O(V)",
            DemoButtonText = "Canlı Demo: Dijkstra vs. A* Yan Yana Başlat",
            DemoActionKey = "compare_path"
        });
        PresentationSlides.Add(new PresentationSlide
        {
            StepNumber = 4,
            Title = "4. Sepet Yükleme: 0/1 Knapsack DP vs. Greedy & Açgözlü Tuzağı",
            RubricBadge = "Kriter: Doğruluk & Çözüm Kalitesi (20 Puan)",
            Summary = "Aynı kapasite kısıtı altında (kg, desi, birleşik birim) kesin optimal 0/1 Knapsack DP ile hızlı Greedy Yoğunluk ve çoklu sefer FFD Bin Packing yaklaşımları kıyaslanır.",
            KeyPoints =
            [
                "Açgözlü Tuzağı (W=100): Greedy Yoğunluk en yüksek oranlı 51 kg ürünü seçip 228 puanda (%24 kayıp) kalırken, 0/1 Knapsack DP 50+50 kg ile 300 puan (%0 kayıp) bulur.",
                "N=15 için brute-force (2^15 = 32.768 alt küme) testiyle DP optimalitesi %100 kanıtlanmıştır.",
                "Greedy FFD, Max-Segment-Tree sayesinde 50.000 üründe bile teorik alt sınıra eşit kutu sayısı üretir."
            ],
            ComplexityAndFiles = "KnapsackDpSolver.cs O(N·W) | GreedyPackingSolver.cs O(N log N + N log B)",
            DemoButtonText = "Canlı Demo: Açgözlü Tuzağı Senaryosunu Aç",
            DemoActionKey = "greedy_trap"
        });
        PresentationSlides.Add(new PresentationSlide
        {
            StepNumber = 5,
            Title = "5. Tam AGV Görevi (Sırala -> Yükle -> Topla)",
            RubricBadge = "Kriter: Yazılım İşlevselliği & Bütünlük (20 Puan)",
            Summary = "Üç algoritmik katmanın gerçek depo senaryosunda uçtan uca birleşimi: Merge Sort ile acil siparişler sıralanır, 0/1 Knapsack DP ile sepet doldurulur, MultiStopTourPlanner ile tüm raflara uğranır.",
            KeyPoints =
            [
                "Tek kaynak tutarlılığı: Sepete seçilen ürünler hem tabloda işaretlenir hem de AGV raf duraklarına aktarılır.",
                "MultiStopTourPlanner raf duraklarını en yakın komşu sezgisiyle sıralar, her ayağı Dijkstra ve A* ile çözer.",
                "Bitişik raflar arası ışınlanma engellidir; robot koridora çıkarak diğer rafa dolaşır."
            ],
            ComplexityAndFiles = "MultiStopTourPlanner.cs | O(K² + K·(V+E) log V) | Sekme 1 Tam Görev",
            DemoButtonText = "Canlı Demo: Tam AGV Görevini Simüle Et",
            DemoActionKey = "full_mission"
        });
        PresentationSlides.Add(new PresentationSlide
        {
            StepNumber = 6,
            Title = "6. Ölçeklenebilirlik (100 – 50.000), Big-O ve 8/8 Testler",
            RubricBadge = "Kriter: Karmaşıklık & Performans (10+10 Puan)",
            Summary = "Yönerge Madde 6 kapsamındaki 100, 1.000, 5.000, 10.000 ve 50.000 kayıt ölçeklerinde çalışma süresi (ms), bellek tahsisi (KB), taranan kare sayısı ve optimalite farkı canlı ölçülür.",
            KeyPoints =
            [
                "35 iterasyon JIT ısınması ve her ölçek öncesi GC.Collect() izolasyonu ile tekrarlanabilir ölçümler alınır.",
                "N=50.000 (224x224 ızgara): Merge Sort 17,6 ms (782 KB), DP 4,2 ms (925 KB), A* %59,2 daha az kare tarar.",
                "Tüm sonuçlar grafiklerde (ms, KB, kare, % kayıp) incelenebilir ve UTF-8 BOM CSV olarak dışa aktarılabilir."
            ],
            ComplexityAndFiles = "BenchmarkRunner.cs | Program.cs (8/8 Test) | docs/BMT317_Proje_Raporu.docx",
            DemoButtonText = "Canlı Demo: 3. Performans Ekranında Deneyi Başlat",
            DemoActionKey = "run_benchmark"
        });

        RubricRows.Clear();
        RubricRows.Add(new RubricChecklistRow { Criterion = "Problem tanımı ve özgünlük", Weight = "10 puan", ImplementationProof = "E-ticaret AGV depo simülasyonu + 4 harita şablonu" });
        RubricRows.Add(new RubricChecklistRow { Criterion = "Algoritma seçimi ve tasarımı", Weight = "20 puan", ImplementationProof = "Sıfırdan BinaryMinHeap, MergeSort, Bit-DP, SegTree-FFD, A*" });
        RubricRows.Add(new RubricChecklistRow { Criterion = "Farklı yaklaşımların uygulanması", Weight = "15 puan", ImplementationProof = "Rota: Dijkstra vs A*; Yükleme: DP vs Greedy/FFD (4 paradigma)" });
        RubricRows.Add(new RubricChecklistRow { Criterion = "Yazılımın işlevselliği ve doğruluğu", Weight = "20 puan", ImplementationProof = "8/8 test (2^15 brute-force DP ispatı, 13 harita eşitliği)" });
        RubricRows.Add(new RubricChecklistRow { Criterion = "Karmaşıklık analizi", Weight = "10 puan", ImplementationProof = "Sekme 3'te 7 algoritmalık Big-O zaman ve bellek tablosu" });
        RubricRows.Add(new RubricChecklistRow { Criterion = "Performans karşılaştırmaları", Weight = "10 puan", ImplementationProof = "100–50.000 arası canlı ms/KB/kare/gap grafikleri + CSV" });
        RubricRows.Add(new RubricChecklistRow { Criterion = "Proje raporu ve dokümantasyon", Weight = "5 puan", ImplementationProof = "docs/PROJE_RAPORU.md ve docs/BMT317_Proje_Raporu.docx" });
        RubricRows.Add(new RubricChecklistRow { Criterion = "Sunum ve kodun açıklanması", Weight = "10 puan", ImplementationProof = "Sekme 4 Canlı Sunum Rehberi + tek tıkla demo akışı" });

        BuiltinRows.Clear();
        BuiltinRows.Add(new BuiltinJustificationRow { ApiName = "Array.Sort / OrderBy / PriorityQueue", Reason = "KESİNLİKLE KULLANILMADI — sıralama ve yığın sıfırdan kodlandı." });
        BuiltinJustificationRow rowCopy = new() { ApiName = "Array.Copy / Fill / Resize / Clear", Reason = "Karar mantığı içermeyen sabit blok bellek kopyalama ve ilklendirme." };
        BuiltinRows.Add(rowCopy);
        BuiltinRows.Add(new BuiltinJustificationRow { ApiName = "List<T>, HashSet<int>, Dictionary", Reason = "Yalnızca çıktı koleksiyonu toplama ve arayüz satır eşleştirme." });
        BuiltinRows.Add(new BuiltinJustificationRow { ApiName = "BitOperations.RoundUpToPowerOf2", Reason = "FFD Segment Tree yaprak boyutunu 2'nin kuvvetine yuvarlar — O(1)." });
        BuiltinRows.Add(new BuiltinJustificationRow { ApiName = "Stopwatch & GC.GetAllocatedBytes", Reason = "Çalışma süresi (ms) ve yönetilen bellek (KB) ölçüm enstrümantasyonu." });
        BuiltinRows.Add(new BuiltinJustificationRow { ApiName = "Queue (PruneUnreachableShelves)", Reason = "Yalnızca rastgele harita üretirken kapalı rafları ayıklayan hazırlık adımı." });

        SelectedSlideIndex = 0;
    }

    private bool SetField<T>(ref T field, T value, [CallerMemberName] string? propertyName = null)
    {
        if (EqualityComparer<T>.Default.Equals(field, value))
        {
            return false;
        }

        field = value;
        OnPropertyChanged(propertyName);
        return true;
    }

    private void OnPropertyChanged([CallerMemberName] string? propertyName = null) =>
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(propertyName));
}
