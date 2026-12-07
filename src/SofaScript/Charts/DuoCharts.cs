using SofaScript.State;

namespace SofaScript.Charts;

/// <summary>
/// Something drawn at (x, y) top-left with a known size, for <see cref="Flow"/>. The flag asks for a
/// left-right mirrored arrangement of its parts (glyphs themselves are never flipped).
/// </summary>
public sealed record FlowItem(double W, double H, Action<SvgWriter, double, double, bool> Draw);

public static class Flow
{
    /// <summary>Splits each row into lines no wider than <paramref name="aw"/> (an oversized item gets a line of its own).</summary>
    public static List<List<FlowItem>> Wrap(IEnumerable<IReadOnlyList<FlowItem>> rows, double aw, double gap)
    {
        var lines = new List<List<FlowItem>>();
        foreach (var row in rows)
        {
            var current = new List<FlowItem>();
            double width = 0;
            foreach (var item in row)
            {
                double needed = current.Count == 0 ? item.W : width + gap + item.W;
                if (current.Count > 0 && needed > aw)
                {
                    lines.Add(current);
                    current = [];
                    needed = item.W;
                }

                current.Add(item);
                width = needed;
            }

            if (current.Count > 0)
            {
                lines.Add(current);
            }
        }

        return lines;
    }

    public static double Width(IReadOnlyList<FlowItem> line, double gap) => line.Sum(i => i.W) + (gap * (line.Count - 1));

    public static double Height(IReadOnlyList<List<FlowItem>> lines, double gap) =>
        lines.Sum(l => l.Max(i => i.H)) + (gap * Math.Max(0, lines.Count - 1));

    /// <summary>Draws lines centred in a rectangle. <paramref name="mirror"/> reverses each line left-to-right.</summary>
    public static void Draw(SvgWriter w, IReadOnlyList<List<FlowItem>> lines, double ax, double ay, double aw, double ah, double gap, bool mirror)
    {
        double y = ay + ((ah - Height(lines, gap)) / 2);
        foreach (var line in lines)
        {
            double lineH = line.Max(i => i.H);
            double x = ax + ((aw - Width(line, gap)) / 2);
            foreach (var item in mirror ? Enumerable.Reverse(line) : line)
            {
                item.Draw(w, x, y + ((lineH - item.H) / 2), mirror);
                x += item.W + gap;
            }

            y += lineH + gap;
        }
    }
}

/// <summary>
/// Red/green duochrome charts with black targets. Vertical split: red left, green right, the green half a
/// mirror image of the red. Horizontal split: red band on top, green below, each with the same chart.
/// </summary>
public static class DuoCharts
{
    /// <summary>Letters and digits for the combo chart (no 0, which looks like O).</summary>
    public static readonly string[] ComboSymbolSet = ["C", "D", "H", "K", "N", "O", "R", "S", "V", "Z", "2", "3", "4", "5", "6", "7", "8", "9"];

    /// <summary>How many letter rows the combo chart can show; one symbol row each.</summary>
    public const int ComboLetterRows = 4;

    /// <summary>Combo size steps (Up/Down). Each step is one acuity row for letters, or ×1.26 (0.1 logMAR) for the rest.</summary>
    public const int ComboMinStep = -2;
    public const int ComboMaxStep = 6;

    private const string Ink = "#000000";
    private const double Pad = 30;

    private enum Kind { Target, Dots, Cross, Diagonal, Os, Letters }

    /// <summary>
    /// One piece of a chart row. Size is the stroke in arc minutes for targets, dots, crosses and diagonal lines, or
    /// the acuity denominator for O rings and letters. Letters show Count symbols from combo symbol row Row; diagonal
    /// lines draw Count lines.
    /// </summary>
    private readonly record struct Piece(Kind Kind, double Size, int Count = 0, int Row = 0);

    private static Piece T(double arcMin) => new(Kind.Target, arcMin);
    private static Piece D(double arcMin) => new(Kind.Dots, arcMin);
    private static Piece X(double arcMin) => new(Kind.Cross, arcMin);
    private static Piece G(double arcMin, int lines) => new(Kind.Diagonal, arcMin, lines);
    private static Piece O(int denominator) => new(Kind.Os, denominator);
    private static Piece L(int denominator, int count, int row) => new(Kind.Letters, denominator, count, row);

    // Combo for a tall area (one half of a vertical split): rows alternate sides, largest at the top.
    private static readonly Piece[][] ComboTall =
    [
        [T(2), D(1.5), X(1.5)],
        [L(40, 3, 0), T(1)],
        [D(1), L(30, 4, 1)],
        [X(1), L(25, 5, 2)],
        [L(20, 3, 3), G(1, 8)],
    ];

    // Combo for a wide, short band (horizontal split).
    private static readonly Piece[][] ComboWide =
    [
        [T(2), D(1.5), L(40, 2, 0), X(1.5), G(1.5, 6)],
        [T(1), L(30, 3, 1), D(1), G(1, 6), L(20, 3, 2), X(1)],
    ];

    public static string Render(ChartState s)
    {
        if (s.DuoChart == DuoChart.Letters)
        {
            return s.DuoStacked ? StackedLetters(s) : ChartRenderer.Core(s);
        }

        var v = s.Viewing;
        bool stacked = s.DuoStacked;
        var w = Background(v, stacked);
        var (aw, ah) = Area(v, stacked);
        double gap = Gap(v);
        var lines = Flow.Wrap(FittedRows(s).Select(r => Items(r, v, s.ComboSymbols, Step(s))), aw, gap);
        w.BeginContrast(s.Contrast);

        if (stacked)
        {
            Flow.Draw(w, lines, Pad, Pad, aw, ah, gap, mirror: false);
            Flow.Draw(w, lines, Pad, (v.H / 2) + Pad, aw, ah, gap, mirror: false);
        }
        else
        {
            Flow.Draw(w, lines, Pad, Pad, aw, ah, gap, mirror: false);
            Flow.Draw(w, lines, (v.W / 2) + Pad, Pad, aw, ah, gap, mirror: true);
        }

        w.EndGroup();
        return w.Finish();
    }

    /// <summary>The combo chart's letter rows currently on screen, largest first, for the phone.</summary>
    public static IEnumerable<(int Denominator, string[] Symbols)> ComboLetters(ChartState s) =>
        s.DuoChart != DuoChart.Combo
            ? []
            : FittedRows(s).SelectMany(r => r)
                .Where(p => p.Kind == Kind.Letters)
                .Select(p => (Denominator((int)p.Size, Step(s)), s.ComboSymbols[p.Row].Take(p.Count).ToArray()));

    /// <summary>Size step for the current chart; only the combo chart can be resized.</summary>
    private static int Step(ChartState s) => s.DuoChart == DuoChart.Combo ? s.ComboStep : 0;

    /// <summary>The acuity row <paramref name="step"/> rows larger than <paramref name="denominator"/>.</summary>
    private static int Denominator(int denominator, int step) =>
        Acuity.Rows[Math.Clamp(Acuity.IndexOf(denominator) - step, 0, Acuity.Rows.Length - 1)];

    private static SvgWriter Background(Viewing v, bool stacked)
    {
        var w = new SvgWriter(v.W, v.H, "#000000");
        if (stacked)
        {
            w.Rect(0, 0, v.W, v.H / 2, Colors.DuoRed);
            w.Rect(0, v.H / 2, v.W, v.H / 2, Colors.DuoGreen);
        }
        else
        {
            w.Rect(0, 0, v.W / 2, v.H, Colors.DuoRed);
            w.Rect(v.W / 2, 0, v.W / 2, v.H, Colors.DuoGreen);
        }

        return w;
    }

    /// <summary>Usable size of one colour area.</summary>
    private static (double W, double H) Area(Viewing v, bool stacked) => stacked
        ? (v.W - (2 * Pad), (v.H / 2) - (2 * Pad))
        : ((v.W / 2) - (2 * Pad), v.H - (2 * Pad));

    private static double Gap(Viewing v) => Math.Max(24, v.ArcMin(4));

    /// <summary>Two bands, each with its own letters at the same sizes.</summary>
    private static string StackedLetters(ChartState s)
    {
        var v = s.Viewing;
        var w = Background(v, stacked: true);
        var layout = s.GetCoreLayout();
        for (int band = 0; band < 2; band++)
        {
            w.BeginContrast(s.Contrast);
            foreach (var row in layout.Rows)
            {
                ChartRenderer.DrawRow(w, s.Optotype, s.BandSymbols[band][row.Index], row, band * v.H / 2, Ink);
            }

            w.EndGroup();

            if (s.RowLabels)
            {
                ChartRenderer.RowLabels(w, v, layout, band * v.H / 2, v.H / 2, Ink);
            }
        }

        return w.Finish();
    }

    private static Piece[][] Spec(DuoChart chart, bool stacked) => chart switch
    {
        DuoChart.Targets => [[T(1), T(1.5), T(2), T(3)]],
        DuoChart.CirclesOfDots => [[D(1), D(1.5), D(2), D(3)]],
        DuoChart.LogCircles => stacked
            ? [[O(60), O(50)], [O(40), O(30)], [O(25), O(20)], [O(15)]]
            : [[O(60)], [O(50)], [O(40)], [O(30)], [O(25)], [O(20)], [O(15)]],
        DuoChart.Crosses => [[X(3)], [X(2)], [X(1.5)], [X(1)]],
        _ => stacked ? ComboWide : ComboTall,
    };

    /// <summary>The chart's rows, dropping the largest ones until the rest fit the colour area.</summary>
    private static List<Piece[]> FittedRows(ChartState s)
    {
        var v = s.Viewing;
        var (aw, ah) = Area(v, s.DuoStacked);
        double gap = Gap(v);
        var rows = Spec(s.DuoChart, s.DuoStacked).ToList();

        while (rows.Count > 1)
        {
            var lines = Flow.Wrap(rows.Select(r => Items(r, v, s.ComboSymbols, Step(s))), aw, gap);
            if (Flow.Height(lines, gap) <= ah && lines.All(l => Flow.Width(l, gap) <= aw))
            {
                break;
            }

            rows.RemoveAt(0);
        }

        return rows;
    }

    private static List<FlowItem> Items(Piece[] row, Viewing v, string[][] symbols, int step)
    {
        double scale = Math.Pow(10, 0.1 * step);
        return row.Select(p => p.Kind switch
        {
            Kind.Target => Target(v.ArcMin(p.Size * scale)),
            Kind.Dots => DotCircle(v.ArcMin(p.Size * scale)),
            Kind.Cross => CrossSet(v.ArcMin(p.Size * scale)),
            Kind.Diagonal => DiagonalLines(v.ArcMin(p.Size * scale), p.Count),
            Kind.Os => ORow(v, Denominator((int)p.Size, step)),
            _ => LetterBox(v, Denominator((int)p.Size, step), symbols[p.Row].Take(p.Count).ToArray()),
        }).ToList();
    }

    /// <summary>Bullseye: centre dot plus three rings, stroke and gaps all equal to <paramref name="s"/>.</summary>
    private static FlowItem Target(double s)
    {
        double d = 13 * s;
        return new FlowItem(d, d, (w, x, y, _) =>
        {
            double cx = x + (d / 2), cy = y + (d / 2);
            for (int k = 1; k <= 3; k++)
            {
                w.Circle(cx, cy, 2 * k * s, Ink, s);
            }

            w.Dot(cx, cy, s / 2, Ink);
        });
    }

    /// <summary>Three concentric rings made of dots of diameter <paramref name="s"/>.</summary>
    private static FlowItem DotCircle(double s)
    {
        double d = 16 * s;
        return new FlowItem(d, d, (w, x, y, _) =>
        {
            double cx = x + (d / 2), cy = y + (d / 2);
            w.Dot(cx, cy, s / 2, Ink);
            for (int k = 1; k <= 3; k++)
            {
                double r = 2.5 * k * s;
                int n = (int)Math.Round(2 * Math.PI * r / (2.5 * s));
                for (int j = 0; j < n; j++)
                {
                    double a = 2 * Math.PI * j / n;
                    w.Dot(cx + (r * Math.Cos(a)), cy + (r * Math.Sin(a)), s / 2, Ink);
                }
            }
        });
    }

    /// <summary>
    /// A band of 45° lines (running up to the right) that get thicker across the row: stroke and gap start at
    /// <paramref name="s"/> and grow ×1.15 per line (eight lines at 1′ go to 2.7′). The thin end faces
    /// the middle of the row, so the two mirrored halves match; the slant itself is never mirrored, so both halves
    /// show 45° lines rather than one turning into 135°.
    /// </summary>
    private static FlowItem DiagonalLines(double s, int lines)
    {
        const double Growth = 1.15;
        double height = 10 * s;
        double root2 = Math.Sqrt(2);

        // Measured along the row, a 45° line of stroke t is t·√2 wide; the gap after it is as wide.
        var widths = Enumerable.Range(0, lines).Select(k => s * Math.Pow(Growth, k) * root2).ToArray();
        double width = (2 * widths.Sum()) - widths[^1] + height;
        return new FlowItem(width, height, (w, x, y, mirror) =>
        {
            var order = mirror ? widths.Reverse().ToArray() : widths;
            double bx = x;
            for (int k = 0; k < order.Length; k++)
            {
                double t = order[k];
                w.Raw($"<polygon points='{SvgWriter.N(bx)},{SvgWriter.N(y + height)} {SvgWriter.N(bx + t)},{SvgWriter.N(y + height)} {SvgWriter.N(bx + t + height)},{SvgWriter.N(y)} {SvgWriter.N(bx + height)},{SvgWriter.N(y)}' fill='{Ink}'/>");

                // The gap after a line matches the thinner of the two lines beside it, so spacing grows with the lines.
                bx += t + (k + 1 < order.Length ? Math.Min(t, order[k + 1]) : 0);
            }
        });
    }

    /// <summary>Three Sloan O rings at the given acuity size.</summary>
    private static FlowItem ORow(Viewing v, int denominator)
    {
        double h = v.LetterPx(denominator);
        var o = Optotypes.Glyph(Optotype.Sloan, "O");
        return new FlowItem(5 * h, h, (w, x, y, _) =>
        {
            for (int k = 0; k < 3; k++)
            {
                w.Glyph(o, x + (2 * k * h), y, h, Ink);
            }
        });
    }

    /// <summary>A plus sign, a vertical grating and a horizontal grating, all of stroke <paramref name="s"/>.</summary>
    private static FlowItem CrossSet(double s)
    {
        double len = 5 * s;
        double step = len + (2 * s);

        void Plus(SvgWriter w, double x, double y)
        {
            w.Rect(x, y + (2 * s), len, s, Ink);
            w.Rect(x + (2 * s), y, s, len, Ink);
        }

        void Vertical(SvgWriter w, double x, double y)
        {
            for (int k = 0; k < 3; k++)
            {
                w.Rect(x + (2 * k * s), y, s, len, Ink);
            }
        }

        void Horizontal(SvgWriter w, double x, double y)
        {
            for (int k = 0; k < 3; k++)
            {
                w.Rect(x, y + (2 * k * s), len, s, Ink);
            }
        }

        Action<SvgWriter, double, double>[] parts = [Plus, Vertical, Horizontal];
        return new FlowItem((3 * len) + (4 * s), len, (w, x, y, mirror) =>
        {
            var ordered = mirror ? Enumerable.Reverse(parts) : parts;
            foreach (var part in ordered)
            {
                part(w, x, y);
                x += step;
            }
        });
    }

    /// <summary>A row of letters/digits with logMAR spacing inside a crowding box.</summary>
    private static FlowItem LetterBox(Viewing v, int denominator, string[] symbols)
    {
        double h = v.LetterPx(denominator);
        double pad = h * (CoreLayoutEngine.CrowdingGap + CoreLayoutEngine.CrowdingBar);
        double span = ((2 * symbols.Length) - 1) * h;
        return new FlowItem(span + (2 * pad), h + (2 * pad), (w, x, y, _) =>
        {
            double lx = x + pad, ly = y + pad;
            for (int k = 0; k < symbols.Length; k++)
            {
                w.Glyph(Optotypes.Glyph(Optotype.Numbers, symbols[k]), lx + (2 * k * h), ly, h, Ink);
            }

            ChartRenderer.CrowdingBars(w, lx, lx + span, ly, h, Ink);
        });
    }
}
