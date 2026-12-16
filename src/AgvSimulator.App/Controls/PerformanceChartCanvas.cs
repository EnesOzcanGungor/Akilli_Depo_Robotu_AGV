using System.Globalization;
using System.Windows;
using System.Windows.Input;
using System.Windows.Media;

namespace AgvSimulator.App.Controls;

public enum ChartVisualMode
{
    LineLinear = 0,
    LineLog10 = 1,
    GroupedBar = 2
}

public sealed record ChartSeries(string Name, Color Color, IReadOnlyList<double> Values);

/// <summary>
/// Harici paket kullanmadan 100..50.000 ölçekli performans grafiklerini
/// Lineer Çizgi, Log10 Çizgi ve Gruplu Sütun kiplerinde çizen,
/// dondurulmuş DrawingGroup önbellekli ve fare üzeri crosshair/tooltip destekli WPF tuvali.
/// </summary>
public sealed class PerformanceChartCanvas : FrameworkElement
{
    private static readonly SolidColorBrush BgBrush = Freeze(Color.FromRgb(17, 22, 29));
    private static readonly SolidColorBrush PlotBgBrush = Freeze(Color.FromRgb(23, 29, 38));
    private static readonly SolidColorBrush TooltipBgBrush = Freeze(Color.FromArgb(242, 17, 22, 29));
    private static readonly SolidColorBrush PillBgBrush = Freeze(Color.FromArgb(215, 17, 22, 29));
    private static readonly SolidColorBrush TextPrimaryBrush = Freeze(Color.FromRgb(241, 245, 249));
    private static readonly SolidColorBrush TextMutedBrush = Freeze(Color.FromRgb(148, 163, 184));
    private static readonly Pen GridPen = FreezePen(Color.FromRgb(39, 49, 63), 1.0);
    private static readonly Pen AxisPen = FreezePen(Color.FromRgb(82, 97, 118), 1.2);
    private static readonly Pen CrosshairPen = FreezeDashedPen(Color.FromArgb(190, 148, 163, 184), 1.2);
    private static readonly Pen TooltipBorderPen = FreezePen(Color.FromRgb(56, 189, 248), 1.2);
    private static readonly Pen HaloPen = FreezePen(Color.FromRgb(248, 250, 252), 1.8);

    private static readonly Typeface UiTypeface = new("Segoe UI");
    private static readonly Typeface UiBoldTypeface = new(new FontFamily("Segoe UI"), FontStyles.Normal, FontWeights.SemiBold, FontStretches.Normal);

    private readonly List<(SolidColorBrush Brush, SolidColorBrush FillBrush, Pen LinePen)> _seriesResources = [];

    private DrawingGroup? _baseCache;
    private double _cachedW = -1;
    private double _cachedH = -1;
    private double _cachedDpi = -1;
    private int _dataVersion;
    private int _cachedDataVersion = -1;

    private Rect _plotRect;
    private double _yMaxAxis = 10.0;
    private bool _isLogScale;
    private int _hoveredXIndex = -1;

    public string ChartTitle { get; private set; } = "Performans Grafiği";
    public string YAxisUnit { get; private set; } = string.Empty;
    public IReadOnlyList<string> XLabels { get; private set; } = [];
    public IReadOnlyList<ChartSeries> SeriesList { get; private set; } = [];
    public ChartVisualMode VisualMode { get; private set; } = ChartVisualMode.LineLinear;

    public PerformanceChartCanvas()
    {
        ClipToBounds = true;
    }

    public void UpdateChart(
        string title,
        string yAxisUnit,
        IReadOnlyList<string> xLabels,
        IReadOnlyList<ChartSeries> series,
        ChartVisualMode mode = ChartVisualMode.LineLinear)
    {
        ChartTitle = title;
        YAxisUnit = yAxisUnit;
        XLabels = xLabels;
        SeriesList = series;
        VisualMode = mode;
        _hoveredXIndex = -1;
        _dataVersion++;

        _seriesResources.Clear();
        for (int i = 0; i < series.Count; i++)
        {
            Color c = series[i].Color;
            SolidColorBrush brush = Freeze(c);
            SolidColorBrush fillBrush = Freeze(Color.FromArgb(36, c.R, c.G, c.B));
            var pen = new Pen(brush, 2.2) { LineJoin = PenLineJoin.Round, StartLineCap = PenLineCap.Round, EndLineCap = PenLineCap.Round };
            pen.Freeze();
            _seriesResources.Add((brush, fillBrush, pen));
        }

        InvalidateVisual();
    }

    protected override void OnMouseMove(MouseEventArgs e)
    {
        base.OnMouseMove(e);
        if (XLabels.Count == 0 || SeriesList.Count == 0 || _plotRect.Width <= 0)
        {
            return;
        }

        Point pos = e.GetPosition(this);
        int nextHover = -1;
        if (pos.X >= _plotRect.Left - 12 && pos.X <= _plotRect.Right + 12
            && pos.Y >= _plotRect.Top - 8 && pos.Y <= _plotRect.Bottom + 24)
        {
            double bestDist = double.MaxValue;
            for (int i = 0; i < XLabels.Count; i++)
            {
                double x = GetX(i);
                double d = Math.Abs(pos.X - x);
                if (d < bestDist)
                {
                    bestDist = d;
                    nextHover = i;
                }
            }
        }

        if (nextHover != _hoveredXIndex)
        {
            _hoveredXIndex = nextHover;
            InvalidateVisual();
        }
    }

    protected override void OnMouseLeave(MouseEventArgs e)
    {
        base.OnMouseLeave(e);
        if (_hoveredXIndex != -1)
        {
            _hoveredXIndex = -1;
            InvalidateVisual();
        }
    }

    protected override void OnRender(DrawingContext dc)
    {
        base.OnRender(dc);
        dc.DrawRectangle(BgBrush, null, new Rect(0, 0, ActualWidth, ActualHeight));

        if (ActualWidth < 180 || ActualHeight < 130)
        {
            return;
        }

        double dpi = VisualTreeHelper.GetDpi(this).PixelsPerDip;
        EnsureBaseCache(dpi);
        if (_baseCache is not null)
        {
            dc.DrawDrawing(_baseCache);
        }

        if (_hoveredXIndex >= 0 && _hoveredXIndex < XLabels.Count && SeriesList.Count > 0)
        {
            DrawHoverOverlay(dc, dpi, _hoveredXIndex);
        }
    }

    private void EnsureBaseCache(double dpi)
    {
        if (_baseCache is not null
            && _cachedDataVersion == _dataVersion
            && Math.Abs(_cachedW - ActualWidth) < 0.01
            && Math.Abs(_cachedH - ActualHeight) < 0.01
            && Math.Abs(_cachedDpi - dpi) < 0.01)
        {
            return;
        }

        var dg = new DrawingGroup();
        using (DrawingContext gdc = dg.Open())
        {
            var titleFt = MakeText(ChartTitle, 13, TextPrimaryBrush, dpi, bold: true);
            gdc.DrawText(titleFt, new Point(16, 10));

            if (XLabels.Count == 0 || SeriesList.Count == 0)
            {
                _plotRect = Rect.Empty;
                var emptyFt = MakeText(
                    "Ölçüm grafikleri için '5 Ölçekli Deneyi Başlat' butonunu kullanın.",
                    12, TextMutedBrush, dpi, bold: false);
                gdc.DrawText(emptyFt, new Point((ActualWidth - emptyFt.Width) * 0.5, ActualHeight * 0.5 - emptyFt.Height * 0.5));
            }
            else
            {
                RenderChartToCache(gdc, dpi);
            }
        }

        dg.Freeze();
        _baseCache = dg;
        _cachedDataVersion = _dataVersion;
        _cachedW = ActualWidth;
        _cachedH = ActualHeight;
        _cachedDpi = dpi;
    }

    private void RenderChartToCache(DrawingContext dc, double dpi)
    {
        // 1. Satır sarmalı (wrapping) lejant yerleşimi
        double legendX = 16;
        double legendY = 33;
        double maxLegendRight = ActualWidth - 20;
        for (int sIdx = 0; sIdx < SeriesList.Count; sIdx++)
        {
            var ft = MakeText(SeriesList[sIdx].Name, 11, TextPrimaryBrush, dpi, bold: false);
            double itemW = 14 + ft.Width + 18;
            if (legendX > 16 && legendX + itemW > maxLegendRight)
            {
                legendX = 16;
                legendY += 18;
            }

            SolidColorBrush sBrush = _seriesResources[sIdx].Brush;
            dc.DrawRoundedRectangle(sBrush, null, new Rect(legendX, legendY + 3, 9, 9), 2, 2);
            dc.DrawText(ft, new Point(legendX + 14, legendY));
            legendX += itemW;
        }

        double topPad = legendY + 42;
        double bottomPad = 34;

        // 2. Y-ekseni ölçeği ve dinamik leftPad hesaplama
        double maxVal = 0.0;
        foreach (ChartSeries s in SeriesList)
        {
            for (int i = 0; i < s.Values.Count; i++)
            {
                if (s.Values[i] > maxVal) maxVal = s.Values[i];
            }
        }

        _isLogScale = VisualMode == ChartVisualMode.LineLog10;
        List<double> ticks = _isLogScale
            ? ComputeLogTicks(maxVal, out _yMaxAxis)
            : ComputeNiceLinearTicks(maxVal, 5, out _yMaxAxis);

        double maxTickWidth = 36;
        var tickTexts = new List<(double Value, FormattedText Text)>(ticks.Count);
        foreach (double tv in ticks)
        {
            var ft = MakeText(FormatAxisTick(tv), 10.5, TextMutedBrush, dpi, bold: false);
            if (ft.Width > maxTickWidth) maxTickWidth = ft.Width;
            tickTexts.Add((tv, ft));
        }

        double leftPad = Math.Clamp(maxTickWidth + 22, 60, 108);
        double rightPad = 24;

        _plotRect = new Rect(
            leftPad,
            topPad,
            Math.Max(60, ActualWidth - leftPad - rightPad),
            Math.Max(50, ActualHeight - topPad - bottomPad));

        dc.DrawRectangle(PlotBgBrush, null, _plotRect);

        // Y-ekseni birimini lejant ve en üst kademe etiketi arasında çakışmasız göster
        if (!string.IsNullOrWhiteSpace(YAxisUnit))
        {
            string unitLabel = _isLogScale ? $"{YAxisUnit} (Log₁₀)" : YAxisUnit;
            var unitFt = MakeText(unitLabel, 10, TextMutedBrush, dpi, bold: true);
            dc.DrawText(unitFt, new Point(Math.Max(14, _plotRect.Left - unitFt.Width - 6), topPad - 23));
        }

        // 3. Yatay ızgara çizgileri
        foreach ((double val, FormattedText ft) in tickTexts)
        {
            double y = ValueToY(val);
            dc.DrawLine(GridPen, new Point(_plotRect.Left, y), new Point(_plotRect.Right, y));
            dc.DrawText(ft, new Point(_plotRect.Left - ft.Width - 8, y - ft.Height * 0.5));
        }

        dc.DrawLine(AxisPen, new Point(_plotRect.Left, _plotRect.Top), new Point(_plotRect.Left, _plotRect.Bottom));
        dc.DrawLine(AxisPen, new Point(_plotRect.Left, _plotRect.Bottom), new Point(_plotRect.Right, _plotRect.Bottom));

        // 4. X ekseni etiketleri
        int xCount = XLabels.Count;
        for (int i = 0; i < xCount; i++)
        {
            double x = GetX(i);
            dc.DrawLine(GridPen, new Point(x, _plotRect.Top), new Point(x, _plotRect.Bottom));
            var xFt = MakeText(XLabels[i], 11, TextPrimaryBrush, dpi, bold: true);
            dc.DrawText(xFt, new Point(x - xFt.Width * 0.5, _plotRect.Bottom + 7));
        }

        // 5. Seri çizimi
        if (VisualMode == ChartVisualMode.GroupedBar)
        {
            DrawGroupedBars(dc, dpi, xCount);
        }
        else
        {
            DrawLineSeries(dc, dpi, xCount);
        }
    }

    private void DrawGroupedBars(DrawingContext dc, double dpi, int xCount)
    {
        int sCount = SeriesList.Count;
        if (xCount == 0 || sCount == 0) return;

        double groupSlotW = xCount == 1 ? _plotRect.Width * 0.55 : (_plotRect.Width / xCount) * 0.68;
        double barGap = 4.0;
        double barW = Math.Clamp((groupSlotW - barGap * (sCount - 1)) / sCount, 8, 38);
        double totalGroupW = barW * sCount + barGap * (sCount - 1);

        for (int xIdx = 0; xIdx < xCount; xIdx++)
        {
            double centerX = GetX(xIdx);
            double startX = centerX - totalGroupW * 0.5;

            for (int sIdx = 0; sIdx < sCount; sIdx++)
            {
                ChartSeries series = SeriesList[sIdx];
                if (xIdx >= series.Values.Count) continue;

                double val = series.Values[xIdx];
                double yTop = ValueToY(val);
                double barH = Math.Max(val > 0 ? 3.0 : 0.0, _plotRect.Bottom - yTop);
                double bx = startX + sIdx * (barW + barGap);

                if (barH > 0)
                {
                    var rect = new Rect(bx, _plotRect.Bottom - barH, barW, barH);
                    dc.DrawRoundedRectangle(_seriesResources[sIdx].Brush, null, rect, 2.5, 2.5);
                }

                // Yalnızca çakışma olmayacak kadar geniş sütunlarda üst değer etiketi göster
                if (barW >= 24)
                {
                    var valFt = MakeText(FormatCompactValue(val), 9.5, _seriesResources[sIdx].Brush, dpi, bold: true);
                    if (valFt.Width <= barW + 10)
                    {
                        double ly = Math.Max(_plotRect.Top + 2, _plotRect.Bottom - barH - valFt.Height - 2);
                        dc.DrawText(valFt, new Point(bx + (barW - valFt.Width) * 0.5, ly));
                    }
                }
            }
        }
    }

    private void DrawLineSeries(DrawingContext dc, double dpi, int xCount)
    {
        var labelCandidates = new List<(int XIdx, int SIdx, double X, double Y, double Val)>(xCount * SeriesList.Count);

        for (int sIdx = 0; sIdx < SeriesList.Count; sIdx++)
        {
            ChartSeries series = SeriesList[sIdx];
            (SolidColorBrush brush, SolidColorBrush fillBrush, Pen pen) = _seriesResources[sIdx];

            int count = Math.Min(xCount, series.Values.Count);
            if (count == 0) continue;

            var points = new Point[count];
            for (int i = 0; i < count; i++)
            {
                double x = GetX(i);
                double y = ValueToY(series.Values[i]);
                points[i] = new Point(x, y);
                labelCandidates.Add((i, sIdx, x, y, series.Values[i]));
            }

            if (count >= 2)
            {
                if (SeriesList.Count <= 2)
                {
                    var area = new StreamGeometry();
                    using (StreamGeometryContext actx = area.Open())
                    {
                        actx.BeginFigure(new Point(points[0].X, _plotRect.Bottom), true, true);
                        for (int i = 0; i < count; i++) actx.LineTo(points[i], false, false);
                        actx.LineTo(new Point(points[^1].X, _plotRect.Bottom), false, false);
                    }
                    area.Freeze();
                    dc.DrawGeometry(fillBrush, null, area);
                }

                var line = new StreamGeometry();
                using (StreamGeometryContext ctx = line.Open())
                {
                    ctx.BeginFigure(points[0], false, false);
                    for (int i = 1; i < count; i++) ctx.LineTo(points[i], true, true);
                }
                line.Freeze();
                dc.DrawGeometry(null, pen, line);
            }

            for (int i = 0; i < count; i++)
            {
                dc.DrawEllipse(PlotBgBrush, pen, points[i], 4.2, 4.2);
                dc.DrawEllipse(brush, null, points[i], 2.6, 2.6);
            }
        }

        // Çakışmasız etiket yerleşimi: yalnızca sütunda üst üste binmeyen dikey konumlarda hap rozet çiz
        const double minVerticalGap = 17.0;
        for (int xIdx = 0; xIdx < xCount; xIdx++)
        {
            var col = labelCandidates.FindAll(p => p.XIdx == xIdx);
            col.Sort((a, b) => a.Y.CompareTo(b.Y));

            var placedY = new List<double>(col.Count);
            for (int k = 0; k < col.Count; k++)
            {
                var pt = col[k];
                // Çakışan başlangıç noktalarında kalabalık olmaması için orta ölçeklerde tekil değerleri koru
                double targetY = Math.Clamp(pt.Y - 19, _plotRect.Top + 3, _plotRect.Bottom - 18);
                foreach (double prevY in placedY)
                {
                    if (Math.Abs(targetY - prevY) < minVerticalGap)
                    {
                        targetY = prevY + minVerticalGap;
                    }
                }

                if (targetY > _plotRect.Bottom - 16)
                {
                    continue; // Aşağı taşan çakışmayı çizmek yerine atla (hover'da tam değer görünür)
                }

                placedY.Add(targetY);
                var valFt = MakeText(FormatCompactValue(pt.Val), 9.8, _seriesResources[pt.SIdx].Brush, dpi, bold: true);
                double px = Math.Clamp(pt.X - valFt.Width * 0.5, _plotRect.Left + 4, _plotRect.Right - valFt.Width - 4);
                var pill = new Rect(px - 4, targetY - 1, valFt.Width + 8, valFt.Height + 2);
                dc.DrawRoundedRectangle(PillBgBrush, null, pill, 3, 3);
                dc.DrawText(valFt, new Point(px, targetY));
            }
        }
    }

    private void DrawHoverOverlay(DrawingContext dc, double dpi, int xIdx)
    {
        double x = GetX(xIdx);
        dc.DrawLine(CrosshairPen, new Point(x, _plotRect.Top), new Point(x, _plotRect.Bottom));

        if (VisualMode != ChartVisualMode.GroupedBar)
        {
            for (int sIdx = 0; sIdx < SeriesList.Count; sIdx++)
            {
                if (xIdx >= SeriesList[sIdx].Values.Count) continue;
                double y = ValueToY(SeriesList[sIdx].Values[xIdx]);
                dc.DrawEllipse(_seriesResources[sIdx].Brush, HaloPen, new Point(x, y), 5.6, 5.6);
            }
        }

        // Yüzen özet tooltip kartı
        var headerFt = MakeText($"Ölçek N = {XLabels[xIdx]}", 11, TextPrimaryBrush, dpi, bold: true);
        var rows = new List<(SolidColorBrush Brush, FormattedText Label, FormattedText Value)>(SeriesList.Count);
        double maxNameW = 0;
        double maxValW = 0;

        for (int sIdx = 0; sIdx < SeriesList.Count; sIdx++)
        {
            if (xIdx >= SeriesList[sIdx].Values.Count) continue;
            var nameFt = MakeText(SeriesList[sIdx].Name, 10.5, TextMutedBrush, dpi, bold: false);
            var valFt = MakeText(FormatTooltipValue(SeriesList[sIdx].Values[xIdx]), 10.5, TextPrimaryBrush, dpi, bold: true);
            if (nameFt.Width > maxNameW) maxNameW = nameFt.Width;
            if (valFt.Width > maxValW) maxValW = valFt.Width;
            rows.Add((_seriesResources[sIdx].Brush, nameFt, valFt));
        }

        if (rows.Count == 0) return;

        double boxW = Math.Max(headerFt.Width + 20, 14 + maxNameW + 14 + maxValW + 20);
        double boxH = 12 + headerFt.Height + 6 + rows.Count * 17 + 6;

        double boxX = x + 14;
        if (boxX + boxW > _plotRect.Right - 4)
        {
            boxX = Math.Max(_plotRect.Left + 4, x - boxW - 14);
        }
        double boxY = _plotRect.Top + 8;

        var cardRect = new Rect(boxX, boxY, boxW, boxH);
        dc.DrawRoundedRectangle(TooltipBgBrush, TooltipBorderPen, cardRect, 6, 6);
        dc.DrawText(headerFt, new Point(boxX + 10, boxY + 7));

        double rowY = boxY + 7 + headerFt.Height + 6;
        foreach ((SolidColorBrush brush, FormattedText nameFt, FormattedText valFt) in rows)
        {
            dc.DrawEllipse(brush, null, new Point(boxX + 14, rowY + 7), 3.8, 3.8);
            dc.DrawText(nameFt, new Point(boxX + 24, rowY));
            dc.DrawText(valFt, new Point(boxX + boxW - valFt.Width - 10, rowY));
            rowY += 17;
        }
    }

    private double GetX(int idx)
    {
        int xCount = XLabels.Count;
        if (xCount <= 1) return _plotRect.Left + _plotRect.Width * 0.5;
        double inset = VisualMode == ChartVisualMode.GroupedBar
            ? (_plotRect.Width / xCount) * 0.5
            : Math.Min(36.0, _plotRect.Width * 0.08);
        double usableW = Math.Max(10, _plotRect.Width - inset * 2);
        return _plotRect.Left + inset + idx * (usableW / (xCount - 1));
    }

    private double ValueToY(double val)
    {
        double clamped = Math.Max(0.0, val);
        double ratio;
        if (_isLogScale)
        {
            double logMax = Math.Log10(_yMaxAxis + 1.0);
            ratio = logMax > 0 ? Math.Log10(clamped + 1.0) / logMax : 0.0;
        }
        else
        {
            ratio = _yMaxAxis > 0 ? clamped / _yMaxAxis : 0.0;
        }

        return _plotRect.Bottom - Math.Clamp(ratio, 0.0, 1.0) * _plotRect.Height;
    }

    private static List<double> ComputeNiceLinearTicks(double maxVal, int targetIntervals, out double yMax)
    {
        if (maxVal <= 0)
        {
            yMax = 10.0;
            return [0, 2, 4, 6, 8, 10];
        }

        double rawStep = maxVal / targetIntervals;
        double mag = Math.Pow(10, Math.Floor(Math.Log10(rawStep)));
        double norm = rawStep / mag;
        double stepFactor = norm <= 1.0 ? 1.0 : norm <= 2.0 ? 2.0 : norm <= 5.0 ? 5.0 : 10.0;
        double step = stepFactor * mag;
        yMax = Math.Ceiling((maxVal * 1.08) / step) * step;

        var ticks = new List<double>();
        for (double v = 0; v <= yMax + step * 0.01; v += step)
        {
            ticks.Add(Math.Round(v, 6));
        }
        return ticks;
    }

    private static List<double> ComputeLogTicks(double maxVal, out double yMax)
    {
        var ticks = new List<double> { 0 };
        if (maxVal <= 0)
        {
            yMax = 10;
            ticks.Add(1);
            ticks.Add(10);
            return ticks;
        }

        double p = 1;
        while (p < maxVal)
        {
            ticks.Add(p);
            p *= 10;
        }
        ticks.Add(p);
        yMax = p;
        return ticks;
    }

    private static string FormatAxisTick(double val)
    {
        if (val == 0) return "0";
        if (val >= 10_000) return $"{val / 1000.0:0.#}K";
        if (val >= 100) return $"{val:N0}";
        if (val >= 1) return $"{val:0.##}";
        return $"{val:0.###}";
    }

    private static string FormatCompactValue(double val) =>
        val >= 10_000
            ? $"{val / 1000.0:0.0}K"
            : val >= 100
                ? $"{val:N0}"
                : val >= 10
                    ? $"{val:F1}"
                    : val >= 1
                        ? $"{val:F2}"
                        : $"{val:F3}";

    private static string FormatTooltipValue(double val) =>
        val >= 100
            ? $"{val:N0}"
            : val >= 10
                ? $"{val:F2}"
                : $"{val:F3}";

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

    private static Pen FreezeDashedPen(Color color, double thickness)
    {
        var p = new Pen(Freeze(color), thickness) { DashStyle = DashStyles.Dash };
        p.Freeze();
        return p;
    }
}
