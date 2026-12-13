using System.Windows;
using AgvSimulator.App.ViewModels;
using Microsoft.Win32;

namespace AgvSimulator.App;

public partial class MainWindow : Window
{
    private readonly MainViewModel _vm;

    public MainWindow()
    {
        InitializeComponent();
        _vm = new MainViewModel();
        DataContext = _vm;

        _vm.SceneUpdated += SyncGridCanvas;
        _vm.ChartUpdated += (title, unit, labels, series) => ChartCanvas.UpdateChart(title, unit, labels, series);
        GridCanvas.CellInteracted += _vm.HandleCanvasCellInteraction;

        Loaded += (_, _) =>
        {
            SyncGridCanvas();
            _vm.PushChartData();
        };

        Closing += (_, _) => _vm.Cleanup();
    }

    private void SyncGridCanvas()
    {
        GridCanvas.UpdateScene(
            _vm.Grid,
            _vm.AnimPrimary,
            _vm.AnimPrimaryIsAStar,
            _vm.AnimVisitedPrimary,
            _vm.AnimPathPrimary,
            _vm.AnimSecondary,
            _vm.AnimVisitedSecondary,
            _vm.AnimPathSecondary,
            _vm.CurrentRobotPosition,
            _vm.ActiveTargetShelves);
    }

    private void OnGenerateRandomMapClick(object sender, RoutedEventArgs e) => _vm.GenerateRandomMap();
    private void OnRunDijkstraClick(object sender, RoutedEventArgs e) => _vm.RunDijkstraAnimated();
    private void OnRunAStarClick(object sender, RoutedEventArgs e) => _vm.RunAStarAnimated();
    private void OnComparePathfindingClick(object sender, RoutedEventArgs e) => _vm.CompareDijkstraAndAStar();
    private void OnRunFullMissionClick(object sender, RoutedEventArgs e) => _vm.RunFullAgvMission();
    private void OnTogglePauseClick(object sender, RoutedEventArgs e) => _vm.TogglePauseAnimation();
    private void OnResetVisualClick(object sender, RoutedEventArgs e) => _vm.ResetVisualState();

    private void OnGenerateOrdersClick(object sender, RoutedEventArgs e) => _vm.GenerateNewOrders();
    private void OnLoadGreedyTrapClick(object sender, RoutedEventArgs e) => _vm.LoadGreedyTrapScenario();
    private void OnSortOrdersClick(object sender, RoutedEventArgs e) => _vm.SortOrdersWithMergeSort();
    private void OnComparePackingClick(object sender, RoutedEventArgs e) => _vm.SortAndComparePacking();

    private async void OnStartBenchmarkClick(object sender, RoutedEventArgs e)
    {
        try
        {
            await _vm.RunBenchmarkAsync();
        }
        catch (Exception ex)
        {
            MessageBox.Show(this, $"Performans deneyi sırasında hata oluştu: {ex.Message}",
                "Hata", MessageBoxButton.OK, MessageBoxImage.Error);
        }
    }

    private void OnCancelBenchmarkClick(object sender, RoutedEventArgs e) => _vm.CancelBenchmark();

    private void OnExportCsvClick(object sender, RoutedEventArgs e)
    {
        var dialog = new SaveFileDialog
        {
            Title = "Performans Raporunu CSV Olarak Kaydet",
            Filter = "CSV Dosyası (*.csv)|*.csv",
            FileName = $"BMT317_AGV_Performans_{DateTime.Now:yyyyMMdd_HHmm}.csv"
        };

        if (dialog.ShowDialog(this) == true)
        {
            try
            {
                _vm.ExportBenchmarkCsv(dialog.FileName);
            }
            catch (Exception ex)
            {
                MessageBox.Show(this, $"CSV dosyası yazılamadı: {ex.Message}",
                    "Dosya Hatası", MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }
    }

    private void OnPrevSlideClick(object sender, RoutedEventArgs e) => _vm.PrevPresentationSlide();
    private void OnNextSlideClick(object sender, RoutedEventArgs e) => _vm.NextPresentationSlide();
    private void OnOpenHomeSectionClick(object sender, RoutedEventArgs e) => _vm.ActiveSectionIndex = 0;
    private void OnOpenPackingSectionClick(object sender, RoutedEventArgs e) => _vm.ActiveSectionIndex = 2;

    private void OnRunCurrentSlideDemoClick(object sender, RoutedEventArgs e)
    {
        string key = _vm.CurrentSlide?.DemoActionKey ?? string.Empty;
        switch (key)
        {
            case "map_preview":
                _vm.ActiveSectionIndex = 1;
                break;
            case "sort_only":
                _vm.ActiveSectionIndex = 2;
                _vm.SortOrdersWithMergeSort();
                break;
            case "compare_path":
                OnDemoPathCompareClick(sender, e);
                break;
            case "greedy_trap":
                OnDemoGreedyTrapClick(sender, e);
                break;
            case "full_mission":
                OnDemoFullMissionClick(sender, e);
                break;
            case "run_benchmark":
                OnDemoBenchmarkClick(sender, e);
                break;
        }
    }

    private void OnDemoPathCompareClick(object sender, RoutedEventArgs e)
    {
        _vm.ActiveSectionIndex = 1;
        _vm.CompareDijkstraAndAStar();
    }

    private void OnDemoGreedyTrapClick(object sender, RoutedEventArgs e)
    {
        _vm.ActiveSectionIndex = 2;
        _vm.LoadGreedyTrapScenario();
    }

    private void OnDemoFullMissionClick(object sender, RoutedEventArgs e)
    {
        _vm.ActiveSectionIndex = 1;
        _vm.RunFullAgvMission();
    }

    private async void OnDemoBenchmarkClick(object sender, RoutedEventArgs e)
    {
        _vm.ActiveSectionIndex = 3;
        if (!_vm.HasBenchmarkReport && _vm.CanStartBenchmark)
        {
            try
            {
                await _vm.RunBenchmarkAsync();
            }
            catch (Exception ex)
            {
                MessageBox.Show(this, $"Performans deneyi sırasında hata oluştu: {ex.Message}",
                    "Hata", MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }
    }
}
