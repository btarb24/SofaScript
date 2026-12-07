namespace SofaScript.Charts;

/// <summary>One drawn row: index into <see cref="Acuity.Rows"/>, top y, letter size, and each letter's left x.</summary>
public sealed record CoreRow(int Index, double Y, double Size, double[] Xs)
{
    public int Denominator => Acuity.Rows[Index];
}

/// <param name="Rows">Rows actually drawn (just one when a row is isolated).</param>
/// <param name="Page">Rows that fit on the current page; what the phone lists.</param>
public sealed record CoreLayout(IReadOnlyList<CoreRow> Rows, IReadOnlyList<CoreRow> Page);

public static class CoreLayoutEngine
{
    public const int MaxLetters = 6;

    private const double VerticalMargin = 24;
    /// <summary>Kept clear on both sides; the left one holds the row numbers.</summary>
    public const double SideMargin = 100;

    /// <summary>Space above a row as a fraction of that row's letter height.</summary>
    private const double GapRatio = 0.75;

    /// <summary>Crowding box: gap to the bars (h/2) plus bar width (h/5), as a fraction of letter height.</summary>
    public const double CrowdingGap = 0.5;
    public const double CrowdingBar = 0.2;
    private const double CrowdingPad = CrowdingGap + CrowdingBar;

    /// <summary>Clear space between two stacked crowding boxes, as a fraction of the lower row's height.</summary>
    private const double CrowdingSeparation = 0.3;

    /// <summary>Space between a row of size <paramref name="above"/> and the next row of size <paramref name="below"/>.</summary>
    private static double Gap(double above, double below, bool crowding) => crowding
        ? (CrowdingPad * above) + ((CrowdingPad + CrowdingSeparation) * below)
        : GapRatio * below;

    /// <summary>Row indices that fit vertically, starting at <paramref name="top"/>.</summary>
    /// <param name="protrusion">Extra room above and below, as a fraction of the top row's size (horned nubs).</param>
    /// <param name="crowding">Leave room for a crowding box around every row.</param>
    public static List<int> FitRows(Viewing v, int top, double protrusion = 0, bool crowding = false)
    {
        var rows = new List<int>();
        double pad = crowding ? CrowdingPad : 0;
        double topH = v.LetterPx(Acuity.Rows[top]);
        double available = v.H - (2 * VerticalMargin) - (2 * protrusion * topH) - (pad * topH);
        double total = 0, previous = 0;

        for (int i = top; i < Acuity.Rows.Length; i++)
        {
            double h = v.LetterPx(Acuity.Rows[i]);
            double add = rows.Count == 0 ? h : Gap(previous, h, crowding) + h;
            if (rows.Count > 0 && total + add + (pad * h) > available)
            {
                break;
            }

            rows.Add(i);
            total += add;
            previous = h;
        }

        return rows;
    }

    public static CoreLayout Compute(
        Viewing v, int top, int? isolated, bool equalSpacing, bool duochrome, double protrusion = 0, bool crowding = false)
    {
        var page = Place(v, FitRows(v, top, protrusion, crowding), equalSpacing, duochrome, crowding);
        var drawn = isolated is int i ? Place(v, [i], equalSpacing, duochrome, crowding) : page;
        return new CoreLayout(drawn, page);
    }

    /// <summary>
    /// Letters per row for a given letter size: as many as fit on one line, up to <see cref="MaxLetters"/>.
    /// logMAR spacing puts one letter width between letters. On a duochrome background the count is even so
    /// the red/green boundary falls in a gap. The side margins leave room for the row labels.
    /// </summary>
    public static int LettersThatFit(Viewing v, double size, bool duochrome, bool crowding = false)
    {
        double available = v.W - (2 * SideMargin) - (crowding ? 2 * CrowdingPad * size : 0);
        int n = (int)Math.Floor(((available / size) + 1) / 2);
        n = Math.Clamp(n, 1, MaxLetters);
        // A lone letter that is too big to pair up is centred across the boundary instead of overflowing.
        return duochrome && n >= 2 ? n - (n % 2) : n;
    }

    private static List<CoreRow> Place(Viewing v, List<int> indices, bool equalSpacing, bool duochrome, bool crowding)
    {
        var sizes = indices.Select(i => v.LetterPx(Acuity.Rows[i])).ToList();
        double total = sizes.Sum() + Enumerable.Range(1, sizes.Count - 1).Sum(k => Gap(sizes[k - 1], sizes[k], crowding));

        // Centre the rows together with their crowding boxes, if any.
        double pad = crowding ? CrowdingPad : 0;
        double y = ((v.H - total - (pad * sizes[0]) - (pad * sizes[^1])) / 2) + (pad * sizes[0]);

        int firstCount = LettersThatFit(v, sizes[0], duochrome, crowding);
        double firstPitch = 2 * sizes[0];

        var rows = new List<CoreRow>(indices.Count);
        for (int k = 0; k < indices.Count; k++)
        {
            double h = sizes[k];
            int n = equalSpacing ? firstCount : LettersThatFit(v, h, duochrome, crowding);
            double pitch = equalSpacing ? firstPitch : 2 * h;
            var xs = Enumerable.Range(0, n)
                .Select(j => (v.W / 2) + ((j - ((n - 1) / 2.0)) * pitch) - (h / 2))
                .ToArray();

            rows.Add(new CoreRow(indices[k], y, h, xs));
            y += h + (k + 1 < indices.Count ? Gap(h, sizes[k + 1], crowding) : 0);
        }

        return rows;
    }
}
