using System.Globalization;
using System.Windows;
using System.Windows.Input;
using System.Windows.Media;
using AgvSimulator.Core.Models;

namespace AgvSimulator.App.Controls;

/// <summary>
/// 2D depo ızgarasını, ağırlıklı koridorları, Dijkstra/A* tarama dalgalarını,
/// hedef rafları, en kısa rotayı ve hareketli AGV robotunu yüksek performansla çizen özel tuval.
/// Statik depo zemini DrawingGroup içinde önbelleklenerek 60 FPS animasyonlarda sıfır gereksiz tahsis yapılır.
/// </summary>
public sealed class WarehouseGridCanvas : FrameworkElement
{
    private static readonly SolidColorBrush BgBrush = Freeze(Color.FromRgb(17, 22, 29));
    private static readonly SolidColorBrush EmptyCellBrush = Freeze(Color.FromRgb(27, 34, 44));
    private static readonly SolidColorBrush ObstacleBrush = Freeze(Color.FromRgb(51, 62, 77));
    private static readonly SolidColorBrush ObstacleInnerBrush = Freeze(Color.FromRgb(68, 82, 100));
    private static readonly SolidColorBrush ShelfBrush = Freeze(Color.FromRgb(30, 58, 95));
    private static readonly SolidColorBrush ShelfAccentBrush = Freeze(Color.FromRgb(96, 165, 250));
    private static readonly SolidColorBrush SlowZoneBrush = Freeze(Color.FromRgb(92, 67, 28));
    private static readonly SolidColorBrush CongestedZoneBrush = Freeze(Color.FromRgb(107, 44, 27));
    private static readonly SolidColorBrush StartBrush = Freeze(Color.FromRgb(21, 128, 61));
    private static readonly SolidColorBrush GoalBrush = Freeze(Color.FromRgb(185, 28, 28));

    private static readonly SolidColorBrush DijkstraVisitBrush = Freeze(Color.FromArgb(105, 56, 189, 248));
    private static readonly SolidColorBrush AStarVisitBrush = Freeze(Color.FromArgb(128, 192, 132, 252));
    private static readonly SolidColorBrush PathLineBrush = Freeze(Color.FromRgb(34, 197, 94));
    private static readonly SolidColorBrush SecondaryPathLineBrush = Freeze(Color.FromArgb(175, 56, 189, 248));
    private static readonly SolidColorBrush TargetShelfRingBrush = Freeze(Color.FromRgb(250, 204, 21));
    private static readonly SolidColorBrush TargetPillBgBrush = Freeze(Color.FromArgb(228, 17, 22, 29));
    private static readonly SolidColorBrush RobotBodyBrush = Freeze(Color.FromRgb(249, 115, 22));
    private static readonly SolidColorBrush RobotCoreBrush = Freeze(Color.FromRgb(255, 255, 255));
    private static readonly SolidColorBrush TextLightBrush = Freeze(Color.FromRgb(248, 250, 252));
    private static readonly SolidColorBrush TextWarmBrush = Freeze(Color.FromRgb(253, 224, 71));

    private static readonly Pen GridLinePen = FreezePen(Color.FromRgb(20, 26, 35), 1.0);
    private static readonly Pen ShelfAccentPen = new Pen(ShelfAccentBrush, 1.2).FrozenCopy();
    private static readonly Pen TargetShelfPen = FreezePen(Color.FromRgb(250, 204, 21), 2.0);
    private static readonly Pen HoverCellPen = FreezePen(Color.FromArgb(215, 241, 245, 249), 1.5);
    private static readonly Pen RobotRingPen = FreezePen(Color.FromArgb(170, 251, 146, 60), 2.0);

    private static readonly Typeface UiTypeface = new("Segoe UI");
    private static readonly Typeface UiBoldTypeface = new(new FontFamily("Segoe UI"), FontStyles.Normal, FontWeights.Bold, FontStretches.Normal);

    private DrawingGroup? _staticGridCache;
    private WarehouseGrid? _cachedGrid;
    private int _cachedGridVersion = -1;
    private double _cachedWidth = -1;
    private double _cachedHeight = -1;
    private double _cachedDpi = -1;

    private double _cachedPenCellSize = -1;
    private Pen? _cachedPrimaryPathPen;
    private Pen? _cachedSecondaryPathPen;

    private PathResult? _cachedPrimaryGeoResult;
    private int _cachedPrimaryGeoCount = -1;
    private double _cachedPrimaryGeoCellSize = -1;
    private double _cachedPrimaryGeoOffsetX = double.NaN;
    private double _cachedPrimaryGeoOffsetY = double.NaN;
    private StreamGeometry? _cachedPrimaryGeo;

    private PathResult? _cachedSecondaryGeoResult;
    private int _cachedSecondaryGeoCount = -1;
    private double _cachedSecondaryGeoCellSize = -1;
    private double _cachedSecondaryGeoOffsetX = double.NaN;
    private double _cachedSecondaryGeoOffsetY = double.NaN;
    private StreamGeometry? _cachedSecondaryGeo;

    private DrawingGroup? _cachedShelvesGroup;
    private IReadOnlyList<GridCoordinate>? _cachedShelvesRef;
    private double _cachedShelvesCellSize = -1;
    private double _cachedShelvesW = -1;
    private double _cachedShelvesH = -1;
    private double _cachedShelvesDpi = -1;

    private bool _isPainting;
    private bool _isRightErase;
    private GridCoordinate? _lastPaintedCell;
    private GridCoordinate? _hoveredCell;

    public WarehouseGrid? Grid { get; private set; }
    public PathResult? PrimaryResult { get; private set; }
    public PathResult? SecondaryResult { get; private set; }
    public bool PrimaryIsAStar { get; private set; }
    public int PrimaryVisitedCount { get; private set; }
    public int PrimaryPathCount { get; private set; }
    public int SecondaryVisitedCount { get; private set; }
    public int SecondaryPathCount { get; private set; }
    public GridCoordinate? CurrentRobotPosition { get; private set; }
    public IReadOnlyList<GridCoordinate> TargetShelves { get; private set; } = [];

    public event Action<GridCoordinate, bool>? CellInteracted;
    public event Action<GridCoordinate?>? CellHovered;

    public WarehouseGridCanvas()
    {
        ClipToBounds = true;
    }

    public void UpdateScene(
        WarehouseGrid? grid,
        PathResult? primaryResult,
        bool primaryIsAStar,
        int primaryVisitedCount,
        int primaryPathCount,
        PathResult? secondaryResult = null,
        int secondaryVisitedCount = 0,
        int secondaryPathCount = 0,
        GridCoordinate? robotPosition = null,
        IReadOnlyList<GridCoordinate>? targetShelves = null)
    {
        Grid = grid;
        PrimaryResult = primaryResult;
        PrimaryIsAStar = primaryIsAStar;
        PrimaryVisitedCount = primaryVisitedCount;
        PrimaryPathCount = primaryPathCount;
        SecondaryResult = secondaryResult;
        SecondaryVisitedCount = secondaryVisitedCount;
        SecondaryPathCount = secondaryPathCount;
        CurrentRobotPosition = robotPosition;
        TargetShelves = targetShelves ?? [];
        InvalidateVisual();
    }

    protected override void OnMouseLeftButtonDown(MouseButtonEventArgs e)
    {
        base.OnMouseLeftButtonDown(e);
        _isPainting = true;
        _isRightErase = false;
        _lastPaintedCell = null;
        CaptureMouse();
        TryEmitCellAt(e.GetPosition(this), isErase: false);
    }

    protected override void OnMouseRightButtonDown(MouseButtonEventArgs e)
    {
        base.OnMouseRightButtonDown(e);
        _isPainting = true;
        _isRightErase = true;
        _lastPaintedCell = null;
        CaptureMouse();
        TryEmitCellAt(e.GetPosition(this), isErase: true);
    }

    protected override void OnMouseMove(MouseEventArgs e)
    {
        base.OnMouseMove(e);
        Point pt = e.GetPosition(this);
        GridCoordinate? nextHover = TryGetCellAt(pt);

        if (nextHover != _hoveredCell)
        {
            _hoveredCell = nextHover;
            Cursor = nextHover.HasValue ? Cursors.Hand : Cursors.Arrow;
            CellHovered?.Invoke(nextHover);
            InvalidateVisual();
        }

        if (_isPainting)
        {
            TryEmitCellAt(pt, isErase: _isRightErase);
        }
    }

    protected override void OnMouseLeave(MouseEventArgs e)
    {
        base.OnMouseLeave(e);
        if (_hoveredCell.HasValue)
        {
            _hoveredCell = null;
            CellHovered?.Invoke(null);
            InvalidateVisual();
        }
    }

    private GridCoordinate? TryGetCellAt(Point point)
    {
        if (Grid is null || ActualWidth <= 0 || ActualHeight <= 0)
        {
            return null;
        }

        (double offsetX, double offsetY, double cellSize) = ComputeLayout(Grid);
        int col = (int)Math.Floor((point.X - offsetX) / cellSize);
        int row = (int)Math.Floor((point.Y - offsetY) / cellSize);
        var coord = new GridCoordinate(row, col);
        return Grid.InBounds(coord) ? coord : null;
    }

    protected override void OnMouseUp(MouseButtonEventArgs e)
    {
        base.OnMouseUp(e);
        if (_isPainting)
        {
            _isPainting = false;
            _lastPaintedCell = null;
            ReleaseMouseCapture();
        }
    }

    protected override void OnLostMouseCapture(MouseEventArgs e)
    {
        base.OnLostMouseCapture(e);
        _isPainting = false;
        _lastPaintedCell = null;
    }

    private void TryEmitCellAt(Point point, bool isErase)
    {
        if (Grid is null || ActualWidth <= 0 || ActualHeight <= 0)
        {
            return;
        }

        (double offsetX, double offsetY, double cellSize) = ComputeLayout(Grid);
        int col = (int)Math.Floor((point.X - offsetX) / cellSize);
        int row = (int)Math.Floor((point.Y - offsetY) / cellSize);

        var coord = new GridCoordinate(row, col);
        if (!Grid.InBounds(coord) || _lastPaintedCell == coord)
        {
            return;
        }

        _lastPaintedCell = coord;
        CellInteracted?.Invoke(coord, isErase);
    }

    protected override void OnRender(DrawingContext dc)
    {
        base.OnRender(dc);
        dc.DrawRectangle(BgBrush, null, new Rect(0, 0, ActualWidth, ActualHeight));

        if (Grid is null || ActualWidth <= 4 || ActualHeight <= 4)
        {
            return;
        }

        (double offsetX, double offsetY, double cellSize) = ComputeLayout(Grid);
        double dpi = VisualTreeHelper.GetDpi(this).PixelsPerDip;

        // 1. Statik zemin katmanını önbellekten çiz
        EnsureStaticCache(Grid, offsetX, offsetY, cellSize, dpi);
        if (_staticGridCache is not null)
        {
            dc.DrawDrawing(_staticGridCache);
        }

        // 2. Kıyaslama ikincil ziyaret edilen düğümler (Dijkstra arka katman)
        if (SecondaryResult is not null && SecondaryVisitedCount > 0)
        {
            int limit = Math.Min(SecondaryVisitedCount, SecondaryResult.VisitedOrder.Count);
            double size = Math.Max(1, cellSize - 2);
            for (int i = 0; i < limit; i++)
            {
                GridCoordinate coord = SecondaryResult.VisitedOrder[i];
                if (IsEndpoint(coord)) continue;
                dc.DrawRectangle(DijkstraVisitBrush, null,
                    new Rect(offsetX + coord.Col * cellSize + 1, offsetY + coord.Row * cellSize + 1, size, size));
            }
        }

        // 3. Birincil ziyaret edilen düğümler
        if (PrimaryResult is not null && PrimaryVisitedCount > 0)
        {
            Brush visitBrush = PrimaryIsAStar ? AStarVisitBrush : DijkstraVisitBrush;
            int limit = Math.Min(PrimaryVisitedCount, PrimaryResult.VisitedOrder.Count);
            double inset = SecondaryResult is not null ? cellSize * 0.18 : 1.0;
            double size = Math.Max(1, cellSize - inset * 2);
            for (int i = 0; i < limit; i++)
            {
                GridCoordinate coord = PrimaryResult.VisitedOrder[i];
                if (IsEndpoint(coord)) continue;
                dc.DrawRectangle(visitBrush, null,
                    new Rect(offsetX + coord.Col * cellSize + inset, offsetY + coord.Row * cellSize + inset, size, size));
            }
        }

        // 4. Hedef raflar (önbelleklenmiş katman)
        EnsureTargetShelvesCache(offsetX, offsetY, cellSize, dpi);
        if (_cachedShelvesGroup is not null)
        {
            dc.DrawDrawing(_cachedShelvesGroup);
        }

        EnsurePathPens(cellSize);

        // 5. İkincil rota çizgisi (kıyaslama modunda, önbellekli StreamGeometry)
        if (SecondaryResult is not null && SecondaryPathCount > 1 && _cachedSecondaryPathPen is not null)
        {
            StreamGeometry? secGeo = GetOrBuildPathGeometry(
                SecondaryResult, SecondaryPathCount, offsetX, offsetY, cellSize,
                ref _cachedSecondaryGeoResult, ref _cachedSecondaryGeoCount, ref _cachedSecondaryGeoCellSize,
                ref _cachedSecondaryGeoOffsetX, ref _cachedSecondaryGeoOffsetY, ref _cachedSecondaryGeo);
            if (secGeo is not null) dc.DrawGeometry(null, _cachedSecondaryPathPen, secGeo);
        }

        // 6. Birincil en kısa yol çizgisi (önbellekli StreamGeometry)
        if (PrimaryResult is not null && PrimaryPathCount > 1 && _cachedPrimaryPathPen is not null)
        {
            StreamGeometry? priGeo = GetOrBuildPathGeometry(
                PrimaryResult, PrimaryPathCount, offsetX, offsetY, cellSize,
                ref _cachedPrimaryGeoResult, ref _cachedPrimaryGeoCount, ref _cachedPrimaryGeoCellSize,
                ref _cachedPrimaryGeoOffsetX, ref _cachedPrimaryGeoOffsetY, ref _cachedPrimaryGeo);
            if (priGeo is not null) dc.DrawGeometry(null, _cachedPrimaryPathPen, priGeo);
        }

        // 7. Fare vurgusu
        if (_hoveredCell is GridCoordinate hov && Grid.InBounds(hov))
        {
            dc.DrawRectangle(null, HoverCellPen,
                new Rect(offsetX + hov.Col * cellSize + 0.75, offsetY + hov.Row * cellSize + 0.75,
                    Math.Max(1, cellSize - 1.5), Math.Max(1, cellSize - 1.5)));
        }

        // 8. Hareketli AGV Robotu
        if (CurrentRobotPosition is GridCoordinate robot)
        {
            var center = new Point(
                offsetX + (robot.Col + 0.5) * cellSize,
                offsetY + (robot.Row + 0.5) * cellSize);
            double radius = Math.Max(4.0, cellSize * 0.38);
            dc.DrawEllipse(null, RobotRingPen, center, radius * 1.28, radius * 1.28);
            dc.DrawEllipse(RobotBodyBrush, null, center, radius, radius);
            dc.DrawEllipse(RobotCoreBrush, null, center, radius * 0.36, radius * 0.36);
        }
    }

    private void EnsureStaticCache(WarehouseGrid grid, double offsetX, double offsetY, double cellSize, double dpi)
    {
        if (_staticGridCache is not null
            && ReferenceEquals(_cachedGrid, grid)
            && _cachedGridVersion == grid.Version
            && Math.Abs(_cachedWidth - ActualWidth) < 0.01
            && Math.Abs(_cachedHeight - ActualHeight) < 0.01
            && Math.Abs(_cachedDpi - dpi) < 0.01)
        {
            return;
        }

        var dg = new DrawingGroup();
        using (DrawingContext gdc = dg.Open())
        {
            for (int r = 0; r < grid.Rows; r++)
            {
                double y = offsetY + r * cellSize;
                for (int c = 0; c < grid.Cols; c++)
                {
                    double x = offsetX + c * cellSize;
                    var rect = new Rect(x, y, cellSize, cellSize);
                    CellType cell = grid.Cells[r, c];

                    Brush fill = cell switch
                    {
                        CellType.Obstacle => ObstacleBrush,
                        CellType.Shelf => ShelfBrush,
                        CellType.SlowZone2x => SlowZoneBrush,
                        CellType.CongestedZone4x => CongestedZoneBrush,
                        CellType.ChargingStation => StartBrush,
                        CellType.DropOffZone => GoalBrush,
                        _ => EmptyCellBrush
                    };

                    gdc.DrawRectangle(fill, GridLinePen, rect);

                    if (cell == CellType.Obstacle && cellSize >= 10)
                    {
                        double pad = cellSize * 0.22;
                        gdc.DrawRectangle(ObstacleInnerBrush, null,
                            new Rect(x + pad, y + pad, cellSize - pad * 2, cellSize - pad * 2));
                    }
                    else if (cell == CellType.Shelf && cellSize >= 10)
                    {
                        double pad = cellSize * 0.16;
                        gdc.DrawRectangle(null, ShelfAccentPen,
                            new Rect(x + pad, y + pad, cellSize - pad * 2, cellSize - pad * 2));
                    }
                    else if ((cell == CellType.SlowZone2x || cell == CellType.CongestedZone4x) && cellSize >= 15)
                    {
                        string tag = cell == CellType.SlowZone2x ? "2x" : "4x";
                        DrawCenteredLabel(gdc, tag, rect, Math.Max(8, cellSize * 0.36), TextWarmBrush, dpi, bold: false);
                    }
                    else if ((cell == CellType.ChargingStation || cell == CellType.DropOffZone) && cellSize >= 12)
                    {
                        string marker = cell == CellType.ChargingStation ? "S" : "G";
                        DrawCenteredLabel(gdc, marker, rect, Math.Max(9, cellSize * 0.48), TextLightBrush, dpi, bold: true);
                    }
                }
            }
        }
        dg.Freeze();

        _staticGridCache = dg;
        _cachedGrid = grid;
        _cachedGridVersion = grid.Version;
        _cachedWidth = ActualWidth;
        _cachedHeight = ActualHeight;
        _cachedDpi = dpi;
    }

    private void EnsurePathPens(double cellSize)
    {
        if (Math.Abs(_cachedPenCellSize - cellSize) < 0.01 && _cachedPrimaryPathPen is not null)
        {
            return;
        }

        _cachedPenCellSize = cellSize;
        var p1 = new Pen(PathLineBrush, Math.Max(2.8, cellSize * 0.24))
        {
            StartLineCap = PenLineCap.Round,
            EndLineCap = PenLineCap.Round,
            LineJoin = PenLineJoin.Round
        };
        p1.Freeze();
        _cachedPrimaryPathPen = p1;

        var p2 = new Pen(SecondaryPathLineBrush, Math.Max(2.0, cellSize * 0.16))
        {
            StartLineCap = PenLineCap.Round,
            EndLineCap = PenLineCap.Round,
            LineJoin = PenLineJoin.Round
        };
        p2.Freeze();
        _cachedSecondaryPathPen = p2;
    }

    private bool IsEndpoint(GridCoordinate coord) =>
        Grid is not null && (coord == Grid.Start || coord == Grid.Goal);

    private void EnsureTargetShelvesCache(double offsetX, double offsetY, double cellSize, double dpi)
    {
        if (_cachedShelvesGroup is not null
            && ReferenceEquals(_cachedShelvesRef, TargetShelves)
            && Math.Abs(_cachedShelvesCellSize - cellSize) < 0.01
            && Math.Abs(_cachedShelvesW - ActualWidth) < 0.01
            && Math.Abs(_cachedShelvesH - ActualHeight) < 0.01
            && Math.Abs(_cachedShelvesDpi - dpi) < 0.01)
        {
            return;
        }

        if (TargetShelves.Count == 0)
        {
            _cachedShelvesGroup = null;
            _cachedShelvesRef = TargetShelves;
            return;
        }

        var dg = new DrawingGroup();
        using (DrawingContext sdc = dg.Open())
        {
            for (int i = 0; i < TargetShelves.Count; i++)
            {
                GridCoordinate shelf = TargetShelves[i];
                var rect = new Rect(offsetX + shelf.Col * cellSize + 1.5, offsetY + shelf.Row * cellSize + 1.5,
                    Math.Max(2, cellSize - 3), Math.Max(2, cellSize - 3));
                sdc.DrawRectangle(null, TargetShelfPen, rect);

                if (cellSize >= 13)
                {
                    var center = new Point(rect.X + rect.Width * 0.5, rect.Y + rect.Height * 0.5);
                    double r = Math.Max(5.5, cellSize * 0.34);
                    sdc.DrawEllipse(TargetPillBgBrush, null, center, r, r);
                    DrawCenteredLabel(sdc, (i + 1).ToString(CultureInfo.InvariantCulture), rect,
                        Math.Max(8, cellSize * 0.38), TargetShelfRingBrush, dpi, bold: true);
                }
            }
        }
        dg.Freeze();
        _cachedShelvesGroup = dg;
        _cachedShelvesRef = TargetShelves;
        _cachedShelvesCellSize = cellSize;
        _cachedShelvesW = ActualWidth;
        _cachedShelvesH = ActualHeight;
        _cachedShelvesDpi = dpi;
    }

    private static StreamGeometry? GetOrBuildPathGeometry(
        PathResult result,
        int count,
        double offsetX,
        double offsetY,
        double cellSize,
        ref PathResult? cachedResult,
        ref int cachedCount,
        ref double cachedCellSize,
        ref double cachedOffsetX,
        ref double cachedOffsetY,
        ref StreamGeometry? cachedGeo)
    {
        int limit = Math.Min(count, result.Path.Count);
        if (limit < 2)
        {
            return null;
        }

        if (cachedGeo is not null
            && ReferenceEquals(cachedResult, result)
            && cachedCount == limit
            && Math.Abs(cachedCellSize - cellSize) < 0.01
            && Math.Abs(cachedOffsetX - offsetX) < 0.01
            && Math.Abs(cachedOffsetY - offsetY) < 0.01)
        {
            return cachedGeo;
        }

        var geometry = new StreamGeometry();
        using (StreamGeometryContext ctx = geometry.Open())
        {
            Point first = CellCenter(result.Path[0], offsetX, offsetY, cellSize);
            ctx.BeginFigure(first, isFilled: false, isClosed: false);
            for (int i = 1; i < limit; i++)
            {
                ctx.LineTo(CellCenter(result.Path[i], offsetX, offsetY, cellSize), isStroked: true, isSmoothJoin: true);
            }
        }
        geometry.Freeze();

        cachedResult = result;
        cachedCount = limit;
        cachedCellSize = cellSize;
        cachedOffsetX = offsetX;
        cachedOffsetY = offsetY;
        cachedGeo = geometry;
        return geometry;
    }

    private static Point CellCenter(GridCoordinate coord, double offsetX, double offsetY, double cellSize) =>
        new(offsetX + (coord.Col + 0.5) * cellSize, offsetY + (coord.Row + 0.5) * cellSize);

    private static void DrawCenteredLabel(
        DrawingContext dc,
        string text,
        Rect rect,
        double fontSize,
        Brush brush,
        double dpi,
        bool bold)
    {
        var ft = new FormattedText(
            text,
            CultureInfo.CurrentCulture,
            FlowDirection.LeftToRight,
            bold ? UiBoldTypeface : UiTypeface,
            fontSize,
            brush,
            dpi);

        double tx = rect.X + (rect.Width - ft.Width) * 0.5;
        double ty = rect.Y + (rect.Height - ft.Height) * 0.5;
        dc.DrawText(ft, new Point(tx, ty));
    }

    private (double OffsetX, double OffsetY, double CellSize) ComputeLayout(WarehouseGrid grid)
    {
        const double padding = 10.0;
        double availW = Math.Max(20, ActualWidth - padding * 2);
        double availH = Math.Max(20, ActualHeight - padding * 2);
        double cellSize = Math.Min(availW / grid.Cols, availH / grid.Rows);
        double totalW = cellSize * grid.Cols;
        double totalH = cellSize * grid.Rows;
        double offsetX = (ActualWidth - totalW) * 0.5;
        double offsetY = (ActualHeight - totalH) * 0.5;
        return (offsetX, offsetY, cellSize);
    }

    private static SolidColorBrush Freeze(Color color)
    {
        var b = new SolidColorBrush(color);
        b.Freeze();
        return b;
    }

    private static Pen FreezePen(Color color, double thickness)
    {
        var p = new Pen(Freeze(color), thickness);
        p.Freeze();
        return p;
    }
}

internal static class PenExtensions
{
    public static Pen FrozenCopy(this Pen pen)
    {
        pen.Freeze();
        return pen;
    }
}
