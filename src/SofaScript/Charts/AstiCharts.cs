using SofaScript.State;

namespace SofaScript.Charts;

/// <summary>Astigmatism charts, black on white. Line thickness (arc minutes) comes from the phone.</summary>
public static class AstiCharts
{
    private const string Ink = "#000000";
    private const double Deg = Math.PI / 180;

    public static string Render(ChartState s)
    {
        var v = s.Viewing;
        var w = new SvgWriter(v.W, v.H, "#FFFFFF");
        double t = v.ArcMin(s.AstiThickness);
        double cx = v.W / 2, cy = v.H / 2;
        double r = (v.H / 2) - 30;
        w.BeginContrast(s.Contrast);

        switch (s.AstiChart)
        {
            case AstiChart.ConcentricCircles:
                for (double ring = 3 * t; ring <= r; ring += 3 * t)
                {
                    w.Circle(cx, cy, ring, Ink, t);
                }

                w.Dot(cx, cy, t / 2, Ink);
                break;
            case AstiChart.ClockDial:
                ClockDial(w, v, cx, cy, r, t);
                break;
            case AstiChart.AxisDial:
                AxisDial(w, v, cx, cy, r, t);
                break;
            case AstiChart.Lines:
                Lines(w, v, t);
                break;
            case AstiChart.ConcentricDots:
                ConcentricDots(w, cx, cy, r, t);
                break;
            case AstiChart.CrossGrid:
                CrossGrid(w, v, t);
                break;
            case AstiChart.FanAndBlocks:
                FanAndBlocks(w, v, t, s.AstiAngle);
                break;
            case AstiChart.RotatingArrow:
                RotatingArrow(w, v, t, s.AstiAngle);
                break;
            default:
                CrossCylinderDots(w, cx, cy, t);
                break;
        }

        w.EndGroup();
        return w.Finish();
    }

    // Arial bold proportions, as fractions of the font size.
    private const double DigitHeight = 0.716;
    private const double DigitWidth = 0.556;

    /// <summary>
    /// Label font: digits as tall as a 20/40 letter, so they stay readable while fogged to about 20/40,
    /// capped so the chart still fits.
    /// </summary>
    private static double LabelFont(Viewing v, double cap) => Math.Min(v.LetterPx(40) / DigitHeight, cap);

    /// <summary>
    /// How often to label a dial whose labels sit at radius <paramref name="radius"/>: every 10° if neighbouring
    /// 3-digit labels have room, otherwise every 30° (shrinking the font if even that is too tight).
    /// </summary>
    private static (int Step, double Font) LabelStep(double radius, double font)
    {
        double width = 1.3 * 3 * DigitWidth;
        foreach (int step in new[] { 10, 30 })
        {
            if (2 * radius * Math.Sin(step * Deg / 2) >= width * font)
            {
                return (step, font);
            }
        }

        return (30, 2 * radius * Math.Sin(15 * Deg) / width);
    }

    /// <summary>Unit vector toward a clock angle (0° = 12:00, clockwise), in screen coordinates.</summary>
    private static (double X, double Y) Toward(double clockDegrees) =>
        (Math.Sin(clockDegrees * Deg), -Math.Cos(clockDegrees * Deg));

    private static void ClockDial(SvgWriter w, Viewing v, double cx, double cy, double r, double t)
    {
        double font = v.H * 0.065;
        double outer = r - (font * 1.3);
        double separation = 3 * t;

        // Start where neighboring 3-line groups (30° apart) no longer overlap.
        double inner = Math.Min(outer * 0.6, Math.Max(outer * 0.2, ((2 * separation) + (2 * t)) / (2 * Math.Sin(15 * Deg))));

        for (int hour = 1; hour <= 12; hour++)
        {
            var (ux, uy) = Toward(hour * 30);
            var (px, py) = (-uy, ux);
            for (int k = -1; k <= 1; k++)
            {
                double ox = px * k * separation, oy = py * k * separation;
                w.Line(cx + ox + (ux * inner), cy + oy + (uy * inner), cx + ox + (ux * outer), cy + oy + (uy * outer), Ink, t);
            }

            double lr = outer + (font * 0.8);
            w.Text(cx + (ux * lr), cy + (uy * lr), font, Ink, hour.ToString());
        }
    }

    /// <summary>A line every 5°, labelled every 10° with the minus-cylinder axis (rule of 30).</summary>
    private static void AxisDial(SvgWriter w, Viewing v, double cx, double cy, double r, double t)
    {
        // Labels sit at about r − 0.65·font; at a long viewing distance they go every 30° to make room.
        double font = LabelFont(v, v.H * 0.1);
        (int step, font) = LabelStep(r - (0.65 * font), font);
        double outer = r - (font * 1.6);

        for (int a = 0; a < 360; a += 5)
        {
            var (ux, uy) = Toward(a);
            // Start each line where it is at least 2.5 line-widths from its neighbour.
            double inner = a % 10 == 0
                ? Math.Min(outer * 0.6, Math.Max(outer * 0.12, 2.5 * t / (10 * Deg)))
                : Math.Min(outer * 0.8, Math.Max(outer * 0.4, 2.5 * t / (5 * Deg)));
            w.Line(cx + (ux * inner), cy + (uy * inner), cx + (ux * outer), cy + (uy * outer), Ink, t);
            if (a % step == 0)
            {
                double lr = outer + (font * 0.95);
                w.Text(cx + (ux * lr), cy + (uy * lr), font, Ink, Axis.Label(a).ToString());
            }
        }
    }

    /// <summary>
    /// Four circles of parallel lines at 180°, 90°, 45° and 135° (standard angle notation) in a 2×2 grid
    /// whose columns are as far apart as its rows.
    /// </summary>
    private static void Lines(SvgWriter w, Viewing v, double t)
    {
        (int Label, double Angle)[] sets = [(180, 0), (90, 90), (45, 45), (135, 135)];
        double cellH = v.H / 2;
        double font = LabelFont(v, cellH * 0.16);
        double radius = ((cellH - (font * 1.5)) / 2) - 10;
        double pitch = 3 * t;

        for (int i = 0; i < sets.Length; i++)
        {
            double ccx = (v.W / 2) + (cellH * ((i % 2) - 0.5));
            double ccy = (cellH * (i / 2)) + ((cellH - (font * 1.5)) / 2) + 5;
            double a = sets[i].Angle * Deg;
            var (dx, dy) = (Math.Cos(a), -Math.Sin(a));
            var (nx, ny) = (-dy, dx);

            w.Raw($"<clipPath id='lc{i}'><circle cx='{SvgWriter.N(ccx)}' cy='{SvgWriter.N(ccy)}' r='{SvgWriter.N(radius)}'/></clipPath>");
            w.BeginGroup($"clip-path='url(#lc{i})'");
            int n = (int)Math.Ceiling(radius / pitch);
            for (int j = -n; j <= n; j++)
            {
                double ox = ccx + (nx * j * pitch), oy = ccy + (ny * j * pitch);
                w.Line(ox - (dx * radius), oy - (dy * radius), ox + (dx * radius), oy + (dy * radius), Ink, t);
            }

            w.EndGroup();
            w.Circle(ccx, ccy, radius, "#999999", 2);
            w.Text(ccx, ccy + radius + (font * 0.8), font, Ink, sets[i].Label.ToString());
        }
    }

    private static void ConcentricDots(SvgWriter w, double cx, double cy, double r, double t)
    {
        w.Dot(cx, cy, t / 2, Ink);
        for (double ring = 3 * t; ring <= r; ring += 3 * t)
        {
            int n = Math.Max(6, (int)Math.Round(2 * Math.PI * ring / (3 * t)));
            for (int j = 0; j < n; j++)
            {
                double a = 2 * Math.PI * j / n;
                w.Dot(cx + (ring * Math.Cos(a)), cy + (ring * Math.Sin(a)), t / 2, Ink);
            }
        }
    }

    private static void CrossGrid(SvgWriter w, Viewing v, double t)
    {
        double pitch = 4 * t;
        double cx = v.W / 2, cy = v.H / 2;
        for (double x = cx - (Math.Floor(cx / pitch) * pitch); x <= v.W; x += pitch)
        {
            w.Line(x, 0, x, v.H, Ink, t);
        }

        for (double y = cy - (Math.Floor(cy / pitch) * pitch); y <= v.H; y += pitch)
        {
            w.Line(0, y, v.W, y, Ink, t);
        }
    }

    /// <summary>Upper half: fan of lines every 10°. Lower: a rotatable cross of line blocks.</summary>
    private static void FanAndBlocks(SvgWriter w, Viewing v, double t, int angle)
    {
        double font = LabelFont(v, v.H * 0.08);
        (int step, font) = LabelStep((v.H * 0.44) - (0.55 * font), font);
        double fcx = v.W / 2, fcy = v.H * 0.5;
        double fr = (v.H * 0.44) - (font * 1.5);

        for (int a = -90; a <= 90; a += 10)
        {
            var (ux, uy) = Toward(a);
            w.Line(fcx + (ux * fr * 0.12), fcy + (uy * fr * 0.12), fcx + (ux * fr), fcy + (uy * fr), Ink, t);
            if (a % step == 0)
            {
                double lr = fr + (font * 0.95);
                w.Text(fcx + (ux * lr), fcy + (uy * lr), font, Ink, Axis.Label(a).ToString());
            }
        }

        double bx = v.W / 2, by = v.H * 0.77;
        double half = v.H * 0.19;
        double pitch = 3 * t;
        double hole = (2 * pitch) + t;
        double[] offsets = [-1.5 * pitch, -0.5 * pitch, 0.5 * pitch, 1.5 * pitch];

        w.BeginGroup($"transform='rotate({angle} {SvgWriter.N(bx)} {SvgWriter.N(by)})'");
        foreach (var o in offsets)
        {
            w.Line(bx + o, by - half, bx + o, by - hole, Ink, t);
            w.Line(bx + o, by + hole, bx + o, by + half, Ink, t);
            w.Line(bx - half, by + o, bx - hole, by + o, Ink, t);
            w.Line(bx + hole, by + o, bx + half, by + o, Ink, t);
        }

        w.EndGroup();
    }

    /// <summary>Raubitschek-style arrow: two parabolic arms meeting at a tip, rotated from the phone.</summary>
    private static void RotatingArrow(SvgWriter w, Viewing v, double t, int angle)
    {
        double len = v.H * 0.75, a = v.H * 0.24;
        string N(double x) => SvgWriter.N(x);
        w.BeginGroup($"transform='translate({N(v.W / 2)} {N(v.H / 2)}) rotate({angle})'");
        w.Path($"M {N(-a)} {N(len / 2)} Q {N(-0.1 * a)} {N(-0.2 * len)} 0 {N(-len / 2)} Q {N(0.1 * a)} {N(-0.2 * len)} {N(a)} {N(len / 2)}", Ink, t);
        w.EndGroup();
    }

    /// <summary>
    /// Hexagonal cluster of dots for refining with a Jackson cross-cylinder: 5 rings (91 dots), about 26 dots wide, so
    /// it's easy to find from across the room but stays in central vision. No rings or lines to smear into a direction.
    /// </summary>
    private static void CrossCylinderDots(SvgWriter w, double cx, double cy, double d)
    {
        double pitch = 2.5 * d;
        const int rings = 5;
        for (int q = -rings; q <= rings; q++)
        {
            for (int r = -rings; r <= rings; r++)
            {
                if (Math.Abs(q + r) > rings)
                {
                    continue;
                }

                w.Dot(cx + (pitch * (q + (r / 2.0))), cy + (pitch * r * Math.Sqrt(3) / 2), d / 2, Ink);
            }
        }
    }
}
