using System.Globalization;
using System.Windows;
using System.Windows.Media;

namespace AgvSimulator.App.Controls;

public sealed record ChartSeries(string Name, Color Color, IReadOnlyList<double> Values);

/// <summary>
/// Harici paket kullanmadan 100..50.000 ölçekli performans grafiklerini çizen özel WPF tuvali.
/// </summary>
public sealed class PerformanceChartCanvas : FrameworkElement
{
    private static readonly SolidColorBrush BgBrush = Freeze(Color.FromRgb(15, 23, 42));
    private static readonly SolidColorBrush PlotBgBrush = Freeze(Color.FromRgb(23, 33, 52));
    private static readonly SolidColorBrush TextPrimaryBrush = Freeze(Color.FromRgb(248, 250, 252));
    private static readonly SolidColorBrush TextMutedBrush = Freeze(Color.FromRgb(148, 163, 184));
    private static readonly Pen GridPen = FreezePen(Color.FromRgb(51, 65, 85), 1.0);
    private static readonly Pen AxisPen = FreezePen(Color.FromRgb(100, 116, 139), 1.4);

    private static readonly Typeface UiTypeface = new("Segoe UI");
    private static readonly Typeface UiBoldTypeface = new(new FontFamily("Segoe UI"), FontStyles.Normal, FontWeights.SemiBold, FontStretches.Normal);

    private readonly List<(SolidColorBrush Brush, Pen LinePen)> _seriesResources = [];

    public string ChartTitle { get; private set; } = "Performans Grafiği";
    public string YAxisUnit { get; private set; } = string.Empty;
    public IReadOnlyList<string> XLabels { get; private set; } = [];
    public IReadOnlyList<ChartSeries> SeriesList { get; private set; } = [];

    public PerformanceChartCanvas()
    {
        ClipToBounds = true;
    }

    public void UpdateChart(string title, string yAxisUnit, IReadOnlyList<string> xLabels, IReadOnlyList<ChartSeries> series)
    {
        ChartTitle = title;
        YAxisUnit = yAxisUnit;
        XLabels = xLabels;
        SeriesList = series;

        _seriesResources.Clear();
        for (int i = 0; i < series.Count; i++)
        {
            SolidColorBrush brush = Freeze(series[i].Color);
            var pen = new Pen(brush, 2.4) { LineJoin = PenLineJoin.Round };
            pen.Freeze();
            _seriesResources.Add((brush, pen));
        }

        InvalidateVisual();
    }

    protected override void OnRender(DrawingContext dc)
    {
        base.OnRender(dc);
        dc.DrawRectangle(BgBrush, null, new Rect(0, 0, ActualWidth, ActualHeight));

        if (ActualWidth < 160 || ActualHeight < 120)
        {
            return;
        }

        double dpi = VisualTreeHelper.GetDpi(this).PixelsPerDip;

        // Başlık (üst satır)
        var titleFt = MakeText(ChartTitle, 13.5, TextPrimaryBrush, dpi, bold: true);
        dc.DrawText(titleFt, new Point(16, 8));

        if (XLabels.Count == 0 || SeriesList.Count == 0)
        {
            var emptyFt = MakeText("Grafik verisi için '5 Ölçekli Tam Performans Deneyini Başlat' butonuna basın.",
                12.5, TextMutedBrush, dpi, bold: false);
            dc.DrawText(emptyFt, new Point((ActualWidth - emptyFt.Width) * 0.5, ActualHeight * 0.5));
            return;
        }

        // Lejantı başlıkla çakışmaması için ikinci satıra (y=30) yerleştir
        double legendX = 16;
        for (int sIdx = 0; sIdx < SeriesList.Count; sIdx++)
        {
            ChartSeries s = SeriesList[sIdx];
            SolidColorBrush sBrush = _seriesResources[sIdx].Brush;
            dc.DrawEllipse(sBrush, null, new Point(legendX + 5, 36), 4.5, 4.5);
            legendX += 14;
            var ft = MakeText(s.Name, 11, TextPrimaryBrush, dpi, bold: false);
            dc.DrawText(ft, new Point(legendX, 29));
            legendX += ft.Width + 18;
        }

        double leftPad = 68;
        double rightPad = 28;
        double topPad = 56;
        double bottomPad = 40;
        var plotRect = new Rect(
            leftPad,
            topPad,
            Math.Max(40, ActualWidth - leftPad - rightPad),
            Math.Max(40, ActualHeight - topPad - bottomPad));

        dc.DrawRectangle(PlotBgBrush, null, plotRect);

        double maxVal = 0.0;
        foreach (ChartSeries s in SeriesList)
        {
            for (int i = 0; i < s.Values.Count; i++)
            {
                if (s.Values[i] > maxVal) maxVal = s.Values[i];
            }
        }
        double yMax = maxVal <= 0 ? 10.0 : maxVal * 1.15;

        const int yTicks = 5;
        for (int t = 0; t <= yTicks; t++)
        {
            double ratio = t / (double)yTicks;
            double y = plotRect.Bottom - ratio * plotRect.Height;
            dc.DrawLine(GridPen, new Point(plotRect.Left, y), new Point(plotRect.Right, y));

            double tickVal = ratio * yMax;
            string label = FormatValue(tickVal);
            var ft = MakeText(label, 10.5, TextMutedBrush, dpi, bold: false);
            dc.DrawText(ft, new Point(plotRect.Left - ft.Width - 8, y - ft.Height * 0.5));
        }

        if (!string.IsNullOrWhiteSpace(YAxisUnit))
        {
            var unitFt = MakeText(YAxisUnit, 10, TextMutedBrush, dpi, bold: true);
            dc.DrawText(unitFt, new Point(plotRect.Right - unitFt.Width, topPad - 17));
        }

        dc.DrawLine(AxisPen, new Point(plotRect.Left, plotRect.Top), new Point(plotRect.Left, plotRect.Bottom));
        dc.DrawLine(AxisPen, new Point(plotRect.Left, plotRect.Bottom), new Point(plotRect.Right, plotRect.Bottom));

        int xCount = XLabels.Count;
        double xInset = xCount == 1 ? plotRect.Width * 0.5 : 26.0;
        double usableW = Math.Max(10, plotRect.Width - xInset * 2);

        double GetX(int idx) => xCount == 1
            ? plotRect.Left + plotRect.Width * 0.5
            : plotRect.Left + xInset + idx * (usableW / (xCount - 1));

        for (int i = 0; i < xCount; i++)
        {
            double x = GetX(i);
            dc.DrawLine(GridPen, new Point(x, plotRect.Top), new Point(x, plotRect.Bottom));
            var xFt = MakeText(XLabels[i], 11, TextPrimaryBrush, dpi, bold: true);
            dc.DrawText(xFt, new Point(x - xFt.Width * 0.5, plotRect.Bottom + 8));
        }

        ReadOnlySpan<double> labelOffsets = [-17.0, 6.0, -31.0];

        for (int sIdx = 0; sIdx < SeriesList.Count; sIdx++)
        {
            ChartSeries series = SeriesList[sIdx];
            (SolidColorBrush brush, Pen pen) = _seriesResources[sIdx];

            int count = Math.Min(xCount, series.Values.Count);
            if (count == 0) continue;

            var points = new Point[count];
            for (int i = 0; i < count; i++)
            {
                double x = GetX(i);
                double norm = Math.Clamp(series.Values[i] / yMax, 0.0, 1.0);
                double y = plotRect.Bottom - norm * plotRect.Height;
                points[i] = new Point(x, y);
            }

            if (count >= 2)
            {
                var geom = new StreamGeometry();
                using (StreamGeometryContext ctx = geom.Open())
                {
                    ctx.BeginFigure(points[0], false, false);
                    for (int i = 1; i < count; i++)
                    {
                        ctx.LineTo(points[i], true, true);
                    }
                }
                geom.Freeze();
                dc.DrawGeometry(null, pen, geom);
            }

            double yOffset = labelOffsets[sIdx % labelOffsets.Length];
            for (int i = 0; i < count; i++)
            {
                dc.DrawEllipse(brush, null, points[i], 4.5, 4.5);
                var valFt = MakeText(FormatValue(series.Values[i]), 10, brush, dpi, bold: true);
                double ty = Math.Clamp(points[i].Y + yOffset, plotRect.Top + 2, plotRect.Bottom - 16);
                dc.DrawText(valFt, new Point(points[i].X - valFt.Width * 0.5, ty));
            }
        }
    }

    private static string FormatValue(double val) =>
        val >= 100
            ? $"{val:N0}"
            : val >= 10
                ? $"{val:N1}"
                : $"{val:N2}";

    private static FormattedText MakeText(string text, double size, Brush brush, double dpi, bool bold) =>
        new(text, CultureInfo.CurrentCulture, FlowDirection.LeftToRight,
            bold ? UiBoldTypeface : UiTypeface, size, brush, dpi);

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
