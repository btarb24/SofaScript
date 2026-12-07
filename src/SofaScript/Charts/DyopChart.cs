using System.Text;
using SofaScript.State;

namespace SofaScript.Charts;

/// <summary>
/// DYOP-style rings: 8 segments + 8 gaps, stroke 10% of the outer diameter, 40 rpm. Sizes follow the published
/// conversion logMAR = 0.7674 · ln(diameter′) − 1.5602 (Sum &amp; Woo 2022, matching the developer's own table:
/// 8′ ≈ 20/20, 11′ ≈ 20/40, 13′ ≈ 20/50, 22′ ≈ 20/130), so 20/20 is 7.6′ and 20/40 is 11.3′, not 15.2′.
/// Up to four rings in a row; exactly one spins (CSS animation, runs locally).
/// </summary>
public static class DyopChart
{
    private const double LogMarSlope = 0.7674;
    private const double LogMarOffset = 1.5602;
    private const double Margin = 60;
    private const int MaxRings = 4;
    private const int Segments = 16;

    /// <summary>Linear gray halfway between black and white luminance, so an unresolved ring vanishes.</summary>
    private const string MidGray = "#BCBCBC";

    /// <summary>Outer ring diameter in arc minutes for a 20/<paramref name="denominator"/> acuity.</summary>
    public static double DiameterArcMin(int denominator) =>
        Math.Exp((Math.Log10(denominator / 20.0) + LogMarOffset) / LogMarSlope);

    public static double DiameterPx(Viewing v, int denominator) => v.ArcMin(DiameterArcMin(denominator));

    public static int RingCount(Viewing v, int denominator) =>
        Math.Clamp((int)Math.Floor((v.W - (2 * Margin)) / (1.6 * DiameterPx(v, denominator))), 1, MaxRings);

    public const int MinDenominator = 10;
    public const int MaxDenominator = 200;

    /// <summary>
    /// One fine step from 20/<paramref name="denominator"/>: 1 up to 20/40 (20/20 → 20/19 is about 3% of the ring),
    /// 5 up to 20/100 and 10 beyond, where single steps would be too small to matter.
    /// </summary>
    public static int FineStep(int denominator, int direction)
    {
        int d = direction > 0 ? denominator : denominator - 1;
        int step = d < 40 ? 1 : d < 100 ? 5 : 10;
        return Math.Clamp(denominator + (Math.Sign(direction) * step), MinDenominator, MaxDenominator);
    }

    public static (string A, string? B, string Background) Palette(DyopColors c) => c switch
    {
        DyopColors.BlackOnWhite => ("#000000", null, "#FFFFFF"),
        DyopColors.WhiteOnBlack => ("#FFFFFF", null, "#000000"),
        DyopColors.RedGreenOnGray => ("#FF0000", "#00C000", MidGray),
        DyopColors.BlueYellowOnGray => ("#0000FF", "#FFFF00", MidGray),
        _ => ("#000000", "#FFFFFF", MidGray),
    };

    /// <summary>Ring diameter and centres on the laptop, in CSS pixels.</summary>
    public static (double D, double[] Xs, double Y) Layout(ChartState s)
    {
        var v = s.Viewing;
        double d = DiameterPx(v, s.DyopDenominator);
        int n = RingCount(v, s.DyopDenominator);
        double pitch = Math.Min((v.W - (2 * Margin)) / n, 2.5 * d);
        var xs = Enumerable.Range(0, n).Select(k => (v.W / 2) + ((k - ((n - 1) / 2.0)) * pitch)).ToArray();
        return (d, xs, v.H / 2);
    }

    /// <summary>
    /// The laptop chart, always at full contrast (the size calibration assumes black and white segments).
    /// </summary>
    public static string Render(ChartState s)
    {
        var v = s.Viewing;
        var (a, b, bg) = Palette(s.DyopColors);
        var w = new SvgWriter(v.W, v.H, bg);
        var (d, xs, y) = Layout(s);
        for (int k = 0; k < xs.Length; k++)
        {
            Ring(w, xs[k], y, d, a, b, k == s.DyopSpin, s.DyopClockwise);
        }

        return w.Finish();
    }

    /// <summary>Small picture of the laptop's rings for the phone, with the spinning one highlighted.</summary>
    public static string PhonePreview(ChartState s)
    {
        var (a, b, bg) = Palette(s.DyopColors);
        int n = s.DyopRingCount();
        const double d = 56, pitch = 76, pad = 12;
        double width = (n * pitch) + (2 * pad), height = pitch + (2 * pad);
        var w = new SvgWriter(width, height, bg);

        for (int k = 0; k < n; k++)
        {
            double cx = pad + (pitch * (k + 0.5)), cy = height / 2;
            bool spinning = k == s.DyopSpin;
            if (spinning)
            {
                w.Circle(cx, cy, (pitch / 2) - 2, "#FF6A00", 4);
            }

            Ring(w, cx, cy, d, a, b, spinning, s.DyopClockwise);
            if (spinning)
            {
                SpinArrow(w, cx, cy, 0.24 * d, s.DyopClockwise, "#FF6A00");
            }
        }

        return w.Finish();
    }

    /// <summary>A three-quarter circular arrow showing the spin direction, for the phone preview.</summary>
    private static void SpinArrow(SvgWriter w, double cx, double cy, double r, bool clockwise, string color)
    {
        double sign = clockwise ? 1 : -1;
        double start = -Math.PI / 2 - (sign * Math.PI / 4);
        double end = start + (sign * 1.5 * Math.PI);
        (double X, double Y) At(double angle, double radius) => (cx + (radius * Math.Cos(angle)), cy + (radius * Math.Sin(angle)));

        var (sx, sy) = At(start, r);
        var (ex, ey) = At(end, r);
        double width = 0.28 * r;
        w.Raw($"<path d='M {SvgWriter.N(sx)} {SvgWriter.N(sy)} A {SvgWriter.N(r)} {SvgWriter.N(r)} 0 1 {(clockwise ? 1 : 0)} {SvgWriter.N(ex)} {SvgWriter.N(ey)}' fill='none' stroke='{color}' stroke-width='{SvgWriter.N(width)}'/>");

        // Arrowhead at the end, pointing along the direction of travel.
        double head = 0.75 * r;
        var (tx, ty) = (-Math.Sin(end) * sign, Math.Cos(end) * sign);
        var (ox, oy) = At(end, r + (head * 0.5));
        var (ix, iy) = At(end, r - (head * 0.5));
        w.Raw($"<path d='M {SvgWriter.N(ox)} {SvgWriter.N(oy)} L {SvgWriter.N(ex + (tx * head))} {SvgWriter.N(ey + (ty * head))} L {SvgWriter.N(ix)} {SvgWriter.N(iy)} Z' fill='{color}'/>");
    }

    private static void Ring(SvgWriter w, double cx, double cy, double d, string a, string? b, bool spin, bool clockwise)
    {
        double rc = 0.45 * d, sw = 0.1 * d;
        var pathA = new StringBuilder();
        var pathB = new StringBuilder();
        for (int i = 0; i < Segments; i++)
        {
            double a0 = 2 * Math.PI * i / Segments, a1 = 2 * Math.PI * (i + 1) / Segments;
            (i % 2 == 0 ? pathA : pathB).Append(
                $"M {SvgWriter.N(cx + (rc * Math.Cos(a0)))} {SvgWriter.N(cy + (rc * Math.Sin(a0)))} " +
                $"A {SvgWriter.N(rc)} {SvgWriter.N(rc)} 0 0 1 {SvgWriter.N(cx + (rc * Math.Cos(a1)))} {SvgWriter.N(cy + (rc * Math.Sin(a1)))} ");
        }

        if (spin)
        {
            w.BeginGroup($"class='spin {(clockwise ? "cw" : "ccw")}' style='transform-origin:{SvgWriter.N(cx)}px {SvgWriter.N(cy)}px'");
        }

        w.Raw($"<path d='{pathA}' fill='none' stroke='{a}' stroke-width='{SvgWriter.N(sw)}'/>");
        if (b is not null)
        {
            w.Raw($"<path d='{pathB}' fill='none' stroke='{b}' stroke-width='{SvgWriter.N(sw)}'/>");
        }

        if (spin)
        {
            w.EndGroup();
        }
    }
}
