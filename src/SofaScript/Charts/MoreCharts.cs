using SofaScript.State;

namespace SofaScript.Charts;

/// <summary>
/// One plate. <paramref name="Normal"/> is what normal colour vision reads; <paramref name="Deficient"/> what the
/// plate's deficiency reads ("" = nothing). Transformation plates use segment digits, with the deficient number's
/// strokes (drawn in <paramref name="Shared"/>) a subset of the normal number's; the rest of the normal number is in
/// <paramref name="Figure"/>. Other plates draw <paramref name="Normal"/> in a normal font in <paramref name="Figure"/>.
/// </summary>
public sealed record Plate(
    string Normal, string Deficient, bool Segments, string[] Figure, string[] Shared, string[] Background, string Note, int Seed)
{
    public bool IsDemo => Normal == Deficient;
    public bool IsTransformation => Segments;
}

/// <summary>
/// Generated pseudo-isochromatic plates in the style of Ishihara, one set per colour-vision deficiency. The dots
/// are drawn in the browser (sofa.js) from the plate's numbers, seed and colours.
/// <para>
/// Vanishing plates: figure and background differ only in the excitation of one cone type (L for protan, M for
/// deutan, S for tritan), so they lie on that deficiency's confusion line and an eye missing that cone sees one
/// uniform field. Transformation plates add a second cue on a cone that eye still has (S for protan/deutan, L for
/// tritan) to the strokes shared with a second number, so that eye reads the second number instead. Each colour
/// comes in several brightness levels, scattered randomly over the dots, so lightness alone gives nothing away.
/// </para>
/// </summary>
public static class ColorPlates
{
    public const int PlatesPerType = 8;

    // Linear sRGB → LMS cone excitation (Viénot, Brettel & Mollon 1999).
    private static readonly double[,] RgbToLms =
    {
        { 17.8824, 43.5161, 4.11935 },
        { 3.45565, 27.1554, 3.86714 },
        { 0.0299566, 0.184309, 1.46709 },
    };

    private static readonly double[,] LmsToRgb = Invert(RgbToLms);

    /// <summary>Brightness levels applied to every colour (the browser adds ±10% more).</summary>
    private static readonly double[] Shades = [0.78, 0.89, 1.0, 1.1];

    private const double BrowserJitter = 1.1;

    private static readonly string[] DemoFigure = ["#D9622B", "#E57A35", "#CC5426", "#E06A2E"];
    private static readonly string[] DemoBackground = ["#8A97A8", "#9EAABA", "#7A8798", "#93A0B0"];

    /// <summary>Seven-segment digits: a top, b top-right, c bottom-right, d bottom, e bottom-left, f top-left, g middle.</summary>
    public static readonly IReadOnlyDictionary<char, string> SegmentDigits = new Dictionary<char, string>
    {
        ['0'] = "abcdef", ['1'] = "bc", ['2'] = "abdeg", ['3'] = "abcdg", ['4'] = "bcfg",
        ['5'] = "acdfg", ['6'] = "acdefg", ['7'] = "abc", ['8'] = "abcdefg", ['9'] = "abcdfg",
    };

    /// <summary>
    /// Plate order within a set: (transformation?, strength index into the contrast list). Each plate is one step
    /// fainter than the one before (plates 2–4 strong, 5–7 moderate, 8–9 subtle), with the transformation plates
    /// spread through the set.
    /// </summary>
    private static readonly (bool Transform, int Strength)[] Order =
        [(false, 0), (true, 1), (false, 2), (true, 3), (false, 4), (true, 5), (false, 6), (false, 7)];

    private sealed record TypeInfo(string Name, int Cone, int VisibleCone, double VisibleContrast, double[] Base, double[] Contrasts);

    private static TypeInfo Info(ColorDeficiency type) => type switch
    {
        ColorDeficiency.Protan => new("Protan (red)", 0, 2, 0.45, [0.22, 0.20, 0.13], [0.16, 0.12, 0.09, 0.07, 0.05, 0.04, 0.03, 0.02]),
        ColorDeficiency.Deutan => new("Deutan (green)", 1, 2, 0.45, [0.22, 0.20, 0.13], [0.16, 0.12, 0.09, 0.07, 0.05, 0.04, 0.03, 0.02]),
        _ => new("Tritan (blue-yellow)", 2, 0, 0.10, [0.24, 0.24, 0.24], [0.60, 0.45, 0.35, 0.26, 0.19, 0.14, 0.10, 0.07]),
    };

    public static IReadOnlyList<Plate> Generate(ColorDeficiency type, int seed)
    {
        var rng = new Random(HashCode.Combine(seed, type));
        var info = Info(type);
        string demo = RandomNumber(rng, twoDigits: true);
        var plates = new List<Plate>
        {
            new(demo, demo, false, DemoFigure, [], DemoBackground, "Demonstration: everyone should see this", rng.Next()),
        };

        foreach (var (transform, strength) in Order)
        {
            double contrast = info.Contrasts[strength];
            string level = strength < 3 ? "strong" : strength < 6 ? "moderate" : "subtle";
            if (transform)
            {
                var (normal, deficient) = TransformationNumbers(rng);
                var c = FitColors(info.Base, [
                    [(info.Cone, contrast)],
                    [(info.Cone, contrast), (info.VisibleCone, info.VisibleContrast)],
                    [(info.Cone, -contrast)],
                ]);
                plates.Add(new Plate(normal, deficient, true, c[0], c[1], c[2],
                    $"{info.Name} transformation plate, {level}", rng.Next()));
            }
            else
            {
                string number = RandomNumber(rng, twoDigits: rng.Next(3) != 0);
                var c = FitColors(info.Base, [[(info.Cone, contrast)], [(info.Cone, -contrast)]]);
                plates.Add(new Plate(number, "", false, c[0], [], c[1], $"{info.Name} vanishing plate, {level}", rng.Next()));
            }
        }

        return plates;
    }

    private static string RandomNumber(Random rng, bool twoDigits) =>
        twoDigits ? rng.Next(10, 100).ToString() : rng.Next(2, 10).ToString();

    /// <summary>A two-digit number and the number formed by a subset of its segments (8 → 3, 9 → 4, 6 → 5, 0 → 7…).</summary>
    private static (string Normal, string Deficient) TransformationNumbers(Random rng)
    {
        // "1" (two segments) fits inside almost every digit, so it is left out to keep the answers varied.
        List<char> Subsets(char digit) => SegmentDigits.Keys
            .Where(d => d != digit && d != '1' && SegmentDigits[d].All(SegmentDigits[digit].Contains))
            .ToList();

        var withSubsets = SegmentDigits.Keys.Where(d => Subsets(d).Count > 0).ToList();
        var firsts = withSubsets.Where(d => d != '0').ToList();
        char a = firsts[rng.Next(firsts.Count)], b = withSubsets[rng.Next(withSubsets.Count)];
        var sa = Subsets(a);
        var sb = Subsets(b);
        return ($"{a}{b}", $"{sa[rng.Next(sa.Count)]}{sb[rng.Next(sb.Count)]}");
    }

    /// <summary>
    /// Colours for each list of cone changes (cone index, fractional change), with every brightness shade. All
    /// changes are scaled down together, if needed, until every colour fits the sRGB gamut.
    /// </summary>
    private static string[][] FitColors(double[] rgb, (int Cone, double Contrast)[][] colors)
    {
        bool Fits(double k) => colors.All(changes =>
            Shift(rgb, changes.Select(c => (c.Cone, c.Contrast * k)).ToArray()).All(v => v >= 0 && v * Shades[^1] * BrowserJitter <= 1));

        double scale = 1;
        if (!Fits(1))
        {
            double lo = 0, hi = 1;
            for (int i = 0; i < 30; i++)
            {
                double mid = (lo + hi) / 2;
                (lo, hi) = Fits(mid) ? (mid, hi) : (lo, mid);
            }

            scale = lo;
        }

        return colors
            .Select(changes => Shift(rgb, changes.Select(c => (c.Cone, c.Contrast * scale)).ToArray()))
            .Select(linear => Shades.Select(f => Hex(linear, f)).ToArray())
            .ToArray();
    }

    /// <summary>The base colour with each listed cone's excitation changed by its fraction.</summary>
    public static double[] Shift(double[] rgb, params (int Cone, double Contrast)[] changes)
    {
        var lms = Multiply(RgbToLms, rgb);
        foreach (var (cone, contrast) in changes)
        {
            lms[cone] *= 1 + contrast;
        }

        return Multiply(LmsToRgb, lms);
    }

    public static double[] ToLms(double[] rgb) => Multiply(RgbToLms, rgb);

    private static string Hex(double[] linear, double factor)
    {
        static int Encode(double v)
        {
            v = Math.Clamp(v, 0, 1);
            double c = v <= 0.0031308 ? 12.92 * v : (1.055 * Math.Pow(v, 1 / 2.4)) - 0.055;
            return (int)Math.Round(c * 255);
        }

        return $"#{Encode(linear[0] * factor):X2}{Encode(linear[1] * factor):X2}{Encode(linear[2] * factor):X2}";
    }

    private static double[] Multiply(double[,] m, double[] v) =>
        Enumerable.Range(0, 3).Select(r => (m[r, 0] * v[0]) + (m[r, 1] * v[1]) + (m[r, 2] * v[2])).ToArray();

    private static double[,] Invert(double[,] m)
    {
        double a = m[0, 0], b = m[0, 1], c = m[0, 2], d = m[1, 0], e = m[1, 1], f = m[1, 2], g = m[2, 0], h = m[2, 1], i = m[2, 2];
        double det = (a * ((e * i) - (f * h))) - (b * ((d * i) - (f * g))) + (c * ((d * h) - (e * g)));
        return new double[,]
        {
            { ((e * i) - (f * h)) / det, ((c * h) - (b * i)) / det, ((b * f) - (c * e)) / det },
            { ((f * g) - (d * i)) / det, ((a * i) - (c * g)) / det, ((c * d) - (a * f)) / det },
            { ((d * h) - (e * g)) / det, ((b * g) - (a * h)) / det, ((a * e) - (b * d)) / det },
        };
    }
}

public static class MoreCharts
{
    public const double AmslerDistanceIn = 14;

    public static string Render(ChartState s)
    {
        var v = s.Viewing;
        if (s.MoreChart == MoreChart.ColorPlates)
        {
            // The plate itself is a canvas drawn over this background.
            return new SvgWriter(v.W, v.H, "#F4F1EA").Finish();
        }

        string bg = s.AmslerInverted ? "#000000" : "#FFFFFF";
        string fg = s.AmslerInverted ? "#FFFFFF" : "#000000";
        var w = new SvgWriter(v.W, v.H, bg);

        // Each square subtends 1° at 14 inches.
        double square = v.PxPerMm * AmslerDistanceIn * 25.4 * Math.Tan(Math.PI / 180);
        int count = 20;
        while (count > 2 && count * square > v.H - 80)
        {
            count -= 2;
        }

        double size = count * square;
        double x0 = (v.W - size) / 2, y0 = (v.H - size) / 2;
        double line = Math.Max(1, square * 0.04);
        for (int i = 0; i <= count; i++)
        {
            w.Line(x0 + (i * square), y0, x0 + (i * square), y0 + size, fg, line);
            w.Line(x0, y0 + (i * square), x0 + size, y0 + (i * square), fg, line);
        }

        w.Dot(v.W / 2, v.H / 2, square * 0.25, fg);
        w.Text(v.W / 2, y0 / 2, 26, "#888888", $"Hold {AmslerDistanceIn:0} in away · cover one eye · stare at the center dot");
        return w.Finish();
    }
}
