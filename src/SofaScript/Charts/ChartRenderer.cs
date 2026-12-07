using SofaScript.State;

namespace SofaScript.Charts;

/// <summary>Builds the laptop's full-screen SVG for the current state.</summary>
public static class ChartRenderer
{
    public static string Render(ChartState s) => s.Mode switch
    {
        Mode.Core => Core(s),
        Mode.Duo => DuoCharts.Render(s),
        Mode.Asti => AstiCharts.Render(s),
        Mode.Dyop => DyopChart.Render(s),
        Mode.Bino => BinoCharts.Render(s),
        _ => MoreCharts.Render(s),
    };

    internal static string Core(ChartState s)
    {
        var v = s.Viewing;
        bool duo = s.CoreIsDuo;
        var (bg, fg) = duo
            ? ("#000000", "#000000")
            : s.Background == ChartBackground.Black
                ? ("#000000", Colors.Gray(s.Contrast))
                : ("#FFFFFF", Colors.Gray(1 - s.Contrast));

        var w = new SvgWriter(v.W, v.H, bg);
        if (duo)
        {
            w.Rect(0, 0, v.W / 2, v.H, Colors.DuoRed);
            w.Rect(v.W / 2, 0, v.W / 2, v.H, Colors.DuoGreen);
        }

        var layout = s.GetCoreLayout();
        // On white or black the ink colour carries the contrast; on duochrome black ink is faded over both colours.
        w.BeginContrast(duo ? s.Contrast : 1);
        foreach (var row in layout.Rows)
        {
            DrawRow(w, s.Optotype, s.CoreSymbols[row.Index], row, 0, fg);
        }

        if (s.CoreCrowded)
        {
            foreach (var row in layout.Rows)
            {
                CrowdingBars(w, row.Xs[0], row.Xs[^1] + row.Size, row.Y, row.Size, fg);
            }
        }

        w.EndGroup();

        if (s.RowLabels)
        {
            RowLabels(w, v, layout, 0, v.H, duo ? "#000000" : LabelGray);
        }

        return w.Finish();
    }

    private const string LabelGray = "#888888";

    /// <summary>Digit height of the row numbers when there is room: about a 20/40 letter, easy to read.</summary>
    private const int LabelAcuity = 40;

    // Arial bold proportions, as fractions of the font size.
    private const double DigitHeight = 0.716;
    private const double DigitWidth = 0.556;

    /// <summary>
    /// Row numbers (1 = top row of the page) centred in the side margin. The phone shows the same number
    /// next to the row's acuity. Digits are as tall as a 20/40 letter, or smaller where rows are close
    /// together, and never wider than the margin. Where rows are close, labels alternate left and right.
    /// </summary>
    internal static void RowLabels(SvgWriter w, Viewing v, CoreLayout layout, double yOffset, double bandHeight, string color)
    {
        var rows = layout.Rows;
        double margin = CoreLayoutEngine.SideMargin;
        double maxFont = (margin - 16) / DigitWidth;
        double target = Math.Min(v.LetterPx(LabelAcuity), maxFont * DigitHeight);

        // Small rows sit close together, which would shrink their labels. Then alternate the labels between the
        // left and right margins, so each label only has to clear the row two away.
        bool alternate = Enumerable.Range(0, rows.Count).Any(k => 0.8 * Room(rows, k, 1) < target - 0.5);
        int reach = alternate ? 2 : 1;

        // Columns sit just outside the chart (and any crowding bars), so a page of small, narrow rows keeps its
        // labels beside it rather than at the screen edges; wide rows push them out to the margin centres.
        const double Pad = CoreLayoutEngine.CrowdingGap + CoreLayoutEngine.CrowdingBar;
        double chartLeft = rows.Min(r => r.Xs[0] - (Pad * r.Size));
        double chartRight = rows.Max(r => r.Xs[^1] + r.Size + (Pad * r.Size));
        int digits = rows.Max(r => RowNumber(layout, r.Index).ToString().Length);
        double half = digits * DigitWidth * (target / DigitHeight) / 2;
        double leftX = Math.Max(margin / 2, chartLeft - (target / 2) - half);
        double rightX = Math.Min(v.W - (margin / 2), chartRight + (target / 2) + half);

        for (int k = 0; k < rows.Count; k++)
        {
            var row = rows[k];
            double center = row.Y + (row.Size / 2);
            double digit = Math.Min(target, 0.8 * Room(rows, k, reach));
            double font = digit / DigitHeight;

            // Centre the digit on the row, kept inside its band, by placing its baseline explicitly.
            double mid = Math.Clamp(center, (digit / 2) + 6, bandHeight - (digit / 2) - 6);
            double x = alternate && k % 2 == 1 ? rightX : leftX;
            w.Text(x, mid + (digit / 2) + yOffset, font, color, RowNumber(layout, row.Index).ToString(), baseline: "alphabetic");
        }
    }

    /// <summary>Distance from row k's centre to the nearest row centre <paramref name="reach"/> rows away.</summary>
    private static double Room(IReadOnlyList<CoreRow> rows, int k, int reach)
    {
        static double Center(CoreRow r) => r.Y + (r.Size / 2);
        double room = double.PositiveInfinity;
        if (k - reach >= 0)
        {
            room = Math.Min(room, Center(rows[k]) - Center(rows[k - reach]));
        }

        if (k + reach < rows.Count)
        {
            room = Math.Min(room, Center(rows[k + reach]) - Center(rows[k]));
        }

        return room;
    }

    /// <summary>The row's number on the phone and laptop: its position on the current page, from 1.</summary>
    public static int RowNumber(CoreLayout layout, int index) => layout.Page.ToList().FindIndex(p => p.Index == index) + 1;

    internal static void DrawRow(SvgWriter w, Optotype optotype, string[] symbols, CoreRow row, double yOffset, string color)
    {
        for (int k = 0; k < row.Xs.Length; k++)
        {
            w.Glyph(Optotypes.Glyph(optotype, symbols[k]), row.Xs[k], row.Y + yOffset, row.Size, color);
        }
    }

    /// <summary>A box of one-stroke-wide bars, half a letter away from a row spanning x0..x1 with letters of size h at y.</summary>
    internal static void CrowdingBars(SvgWriter w, double x0, double x1, double y, double h, string color)
    {
        double bar = h * CoreLayoutEngine.CrowdingBar;
        double gap = h * CoreLayoutEngine.CrowdingGap;
        double left = x0 - gap - bar;
        double right = x1 + gap;
        double top = y - gap - bar;
        double bottom = y + h + gap;
        double width = right + bar - left;
        double height = bottom + bar - top;

        w.Rect(left, top, width, bar, color);
        w.Rect(left, bottom, width, bar, color);
        w.Rect(left, top, bar, height, color);
        w.Rect(right, top, bar, height, color);
    }
}
