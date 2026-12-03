using System;
using System.Collections.Generic;
using System.Globalization;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;

namespace eFootballProgressionPlanner.Controls;

/// <summary>
/// Dual-polygon radar with P0 target ghost and gap / deficit emphasis.
/// Values are 0–1. Optional ValuesP0 draws the role target ring.
/// </summary>
public class RadarChart : Control
{
    /// <summary>Colours depend on the theme (see Render): redraw when it changes.</summary>
    public RadarChart() => ActualThemeVariantChanged += (_, _) => InvalidateVisual();

    public static readonly StyledProperty<IReadOnlyList<string>?> LabelsProperty =
        AvaloniaProperty.Register<RadarChart, IReadOnlyList<string>?>(nameof(Labels));

    public static readonly StyledProperty<IReadOnlyList<double>?> ValuesAProperty =
        AvaloniaProperty.Register<RadarChart, IReadOnlyList<double>?>(nameof(ValuesA));

    public static readonly StyledProperty<IReadOnlyList<double>?> ValuesBProperty =
        AvaloniaProperty.Register<RadarChart, IReadOnlyList<double>?>(nameof(ValuesB));

    public static readonly StyledProperty<IReadOnlyList<double>?> ValuesP0Property =
        AvaloniaProperty.Register<RadarChart, IReadOnlyList<double>?>(nameof(ValuesP0));

    public static readonly StyledProperty<bool> ShowBProperty =
        AvaloniaProperty.Register<RadarChart, bool>(nameof(ShowB), false);

    public IReadOnlyList<string>? Labels
    {
        get => GetValue(LabelsProperty);
        set => SetValue(LabelsProperty, value);
    }

    public IReadOnlyList<double>? ValuesA
    {
        get => GetValue(ValuesAProperty);
        set => SetValue(ValuesAProperty, value);
    }

    public IReadOnlyList<double>? ValuesB
    {
        get => GetValue(ValuesBProperty);
        set => SetValue(ValuesBProperty, value);
    }

    public IReadOnlyList<double>? ValuesP0
    {
        get => GetValue(ValuesP0Property);
        set => SetValue(ValuesP0Property, value);
    }

    public bool ShowB
    {
        get => GetValue(ShowBProperty);
        set => SetValue(ShowBProperty, value);
    }

    static RadarChart()
    {
        AffectsRender<RadarChart>(
            LabelsProperty, ValuesAProperty, ValuesBProperty, ValuesP0Property, ShowBProperty);
    }

    public override void Render(DrawingContext context)
    {
        base.Render(context);
        var labels = Labels;
        var va = ValuesA;
        if (labels == null || labels.Count < 3 || va == null || va.Count < 3)
            return;

        int n = Math.Min(labels.Count, va.Count);
        if (ShowB && ValuesB != null)
            n = Math.Min(n, ValuesB.Count);
        if (ValuesP0 != null && ValuesP0.Count > 0)
            n = Math.Min(n, ValuesP0.Count);
        if (n < 3) return;

        double w = Bounds.Width;
        double h = Bounds.Height;
        if (w < 40 || h < 40) return;

        var center = new Point(w / 2, h / 2);
        double radius = Math.Min(w, h) * 0.36;

        // Dark: light lines and labels on the dark panel. Light theme: the same roles in darker shades.
        bool light = Services.ThemeBrushes.IsLight;
        Color Pick(string dark, string lightHex) => Color.Parse(light ? lightHex : dark);
        var axisPen = new Pen(new SolidColorBrush(light ? Color.FromArgb(0x50, 0x20, 0x26, 0x3A) : Color.FromArgb(0x40, 0xFF, 0xFF, 0xFF)), 1);
        var ringPen = new Pen(new SolidColorBrush(light ? Color.FromArgb(0x34, 0x20, 0x26, 0x3A) : Color.FromArgb(0x28, 0xFF, 0xFF, 0xFF)), 1);
        var penA = new Pen(new SolidColorBrush(Pick("#4ADE80", "#15803D")), 2.0); // A = green
        var penB = new Pen(new SolidColorBrush(Pick("#60A5FA", "#1D4ED8")), 2.0); // B = blue (Info)
        var penP0 = new Pen(new SolidColorBrush(Color.FromArgb(0xAA, 0xF8, 0xB4, 0x4C)), 1.4)
        {
            DashStyle = new DashStyle(new double[] { 4, 3 }, 0)
        };
        var fillA = new SolidColorBrush(Color.FromArgb(0x48, 0x10, 0xB9, 0x81));
        var fillB = new SolidColorBrush(Color.FromArgb(0x38, 0x3B, 0x82, 0xF6));
        var labelBrush = new SolidColorBrush(light ? Color.Parse("#3E4453") : Color.FromArgb(0xBB, 0xCB, 0xD5, 0xE1));
        var labelDeficit = new SolidColorBrush(Pick("#F87171", "#B91C1C"));
        var labelGap = new SolidColorBrush(Pick("#FDE68A", "#854D0E"));
        var brushBelow = new SolidColorBrush(Pick("#F87171", "#DC2626"));
        var brushGap = new SolidColorBrush(Pick("#FACC15", "#CA8A04"));
        var brushOk = new SolidColorBrush(Pick("#4ADE80", "#16A34A"));

        // Rings
        foreach (double f in new[] { 0.25, 0.5, 0.75, 1.0 })
        {
            var ring = SpokePolygon(center, radius * f, n, null);
            context.DrawGeometry(null, ringPen, ring);
        }

        // Axes — thicker / warmer when large A−B gap
        for (int i = 0; i < n; i++)
        {
            var tip = SpokePoint(center, radius, i, n);
            double gap = 0;
            if (ShowB && ValuesB != null && ValuesB.Count > i)
                gap = Math.Abs(Clamp01(va[i]) - Clamp01(ValuesB[i]));
            var pen = gap >= 0.12
                ? new Pen(new SolidColorBrush(Color.FromArgb(0x90, 0xFB, 0xBF, 0x24)), 1.5)
                : axisPen;
            context.DrawLine(pen, center, tip);
        }

        // P0 targets: only on spokes that have a real floor for this role (skip zeros)
        if (ValuesP0 != null && ValuesP0.Count >= n)
        {
            // Arc ticks + optional polyline connecting only spokes with P0 > 0
            var p0Pts = new List<(int i, Point p)>();
            for (int i = 0; i < n; i++)
            {
                double p0 = Clamp01(ValuesP0[i]);
                if (p0 <= 0.001) continue;
                var pt = SpokePoint(center, radius * p0, i, n);
                p0Pts.Add((i, pt));
                // Small cross-tick perpendicular to radius
                double ang = -Math.PI / 2 + 2 * Math.PI * i / n;
                var tang = new Vector(-Math.Sin(ang), Math.Cos(ang));
                var a = new Point(pt.X - tang.X * 5, pt.Y - tang.Y * 5);
                var b = new Point(pt.X + tang.X * 5, pt.Y + tang.Y * 5);
                context.DrawLine(penP0, a, b);
                // faint radial mark from 90% of p0 to p0
                var inner = SpokePoint(center, radius * p0 * 0.92, i, n);
                context.DrawLine(penP0, inner, pt);
            }
            // Connect consecutive role-P0 spokes (not through zero spokes)
            if (p0Pts.Count >= 2)
            {
                for (int k = 0; k < p0Pts.Count; k++)
                {
                    var p1 = p0Pts[k].p;
                    var p2 = p0Pts[(k + 1) % p0Pts.Count].p;
                    // Only close the ring if most spokes have P0; else open chain by index order
                    if (k + 1 < p0Pts.Count || p0Pts.Count >= Math.Max(3, n - 1))
                        context.DrawLine(penP0, p1, p2);
                }
            }
        }

        // Polygon B then A
        if (ShowB && ValuesB != null && ValuesB.Count >= n)
        {
            var geoB = SpokePolygon(center, radius, n, ValuesB);
            context.DrawGeometry(fillB, penB, geoB);
        }
        var geoA = SpokePolygon(center, radius, n, va);
        context.DrawGeometry(fillA, penA, geoA);

        // Vertex markers + gap arcs emphasis
        for (int i = 0; i < n; i++)
        {
            double na = Clamp01(va[i]);
            var ptA = SpokePoint(center, radius * na, i, n);
            bool belowP0 = ValuesP0 != null && ValuesP0.Count > i && na + 0.001 < Clamp01(ValuesP0[i]);
            double gap = 0;
            if (ShowB && ValuesB != null && ValuesB.Count > i)
                gap = Math.Abs(na - Clamp01(ValuesB[i]));

            // Outer “deficit” tick: line from A point toward P0 if below
            if (belowP0 && ValuesP0 != null)
            {
                var ptP0 = SpokePoint(center, radius * Clamp01(ValuesP0[i]), i, n);
                context.DrawLine(new Pen(brushBelow, 1.5), ptA, ptP0);
            }

            var dotBrush = belowP0 ? brushBelow : gap >= 0.12 ? brushGap : brushOk;
            double rDot = belowP0 || gap >= 0.12 ? 4.2 : 3.0;
            context.DrawEllipse(dotBrush, null, ptA, rDot, rDot);

            if (ShowB && ValuesB != null && ValuesB.Count > i)
            {
                var ptB = SpokePoint(center, radius * Clamp01(ValuesB[i]), i, n);
                context.DrawEllipse(
                    new SolidColorBrush(Color.FromArgb(0xCC, 0x3B, 0x82, 0xF6)),
                    null, ptB, 3.0, 3.0);
            }
        }

        // Labels — red when A below P0, amber when large A/B gap
        var typeface = new Typeface("Inter, Segoe UI, sans-serif");
        for (int i = 0; i < n; i++)
        {
            double na = Clamp01(va[i]);
            bool belowP0 = ValuesP0 != null && ValuesP0.Count > i && na + 0.001 < Clamp01(ValuesP0[i]);
            double gap = 0;
            if (ShowB && ValuesB != null && ValuesB.Count > i)
                gap = Math.Abs(na - Clamp01(ValuesB[i]));

            var tip = SpokePoint(center, radius * 1.18, i, n);
            string text = labels[i];
            if (belowP0) text = "▼ " + text;
            else if (gap >= 0.12) text = "◆ " + text;
            if (text.Length > 16) text = text[..14] + "…";

            IBrush brush = belowP0 ? labelDeficit : gap >= 0.12 ? labelGap : labelBrush;
            var ft = new FormattedText(
                text,
                CultureInfo.CurrentUICulture,
                FlowDirection.LeftToRight,
                typeface,
                belowP0 || gap >= 0.12 ? 10 : 9.5,
                brush);
            double x = Math.Clamp(tip.X - ft.Width / 2, 2, w - ft.Width - 2);
            double y = Math.Clamp(tip.Y - ft.Height / 2, 2, h - ft.Height - 2);
            context.DrawText(ft, new Point(x, y));
        }
    }

    static double Clamp01(double v) => Math.Clamp(v, 0, 1);

    static Point SpokePoint(Point c, double r, int i, int n)
    {
        double angle = -Math.PI / 2 + 2 * Math.PI * i / n;
        return new Point(c.X + r * Math.Cos(angle), c.Y + r * Math.Sin(angle));
    }

    static StreamGeometry SpokePolygon(Point c, double r, int n, IReadOnlyList<double>? values)
    {
        var g = new StreamGeometry();
        using (var ctx = g.Open())
        {
            for (int i = 0; i < n; i++)
            {
                double scale = values == null ? 1.0 : Clamp01(values[i]);
                var p = SpokePoint(c, r * scale, i, n);
                if (i == 0) ctx.BeginFigure(p, true);
                else ctx.LineTo(p);
            }
            ctx.EndFigure(true);
        }
        return g;
    }
}
