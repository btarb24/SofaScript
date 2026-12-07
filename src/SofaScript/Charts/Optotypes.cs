using SofaScript.State;

namespace SofaScript.Charts;

public enum GlyphKind { Stroke, Fill, FillEvenOdd }

/// <summary>
/// An optotype drawn in a 5×5 design grid (one unit = one stroke width = the critical detail).
/// Stroke glyphs use a 1-unit stroke along the centre line and are clipped to the grid.
/// </summary>
public sealed record Glyph(string Path, GlyphKind Kind, double Rotation = 0, bool Clip = false);

public static class Optotypes
{
    // Letters, digits and LEA symbols: stroke centre lines in the 5×5 grid.
    private static readonly Dictionary<string, string> StrokePaths = new()
    {
        ["C"] = "M 4.032 1.214 A 2 2 0 1 0 4.032 3.786",
        ["D"] = "M 2.5 0.5 H 0.5 V 4.5 H 2.5 A 2 2 0 0 0 2.5 0.5 Z",
        ["E"] = "M 5 0.5 H 0.5 V 4.5 H 5 M 0.5 2.5 H 4.5",
        ["F"] = "M 5 0.5 H 0.5 V 5 M 0.5 2.5 H 4",
        ["H"] = "M 0.5 0 V 5 M 4.5 0 V 5 M 0.5 2.5 H 4.5",
        ["K"] = "M 0.5 0 V 5 M 5.2 -0.4 L 0.5 3.2 M 2.1 2 L 5.1 5.6",
        ["L"] = "M 0.5 0 V 4.5 H 5",
        ["N"] = "M 0.5 0 V 5 M 4.5 0 V 5 M 0.1 -0.5 L 4.9 5.5",
        ["O"] = "M 4.5 2.5 A 2 2 0 1 0 0.5 2.5 A 2 2 0 1 0 4.5 2.5 Z",
        ["P"] = "M 0.5 5 V 0.5 H 3.25 A 1.25 1.25 0 0 1 3.25 3 H 0.5",
        ["R"] = "M 0.5 5 V 0.5 H 3.25 A 1.25 1.25 0 0 1 3.25 3 H 0.5 M 2.6 3 L 4.9 5.6",
        ["S"] = "M 4.3 1.0 C 3.9 0.6 3.2 0.5 2.5 0.5 C 1.4 0.5 0.5 0.9 0.5 1.6 C 0.5 2.4 1.5 2.5 2.5 2.5 C 3.5 2.5 4.5 2.6 4.5 3.4 C 4.5 4.1 3.6 4.5 2.5 4.5 C 1.8 4.5 1.1 4.4 0.7 4.0",
        ["T"] = "M 0 0.5 H 5 M 2.5 0.5 V 5",
        ["V"] = "M 0.3 -0.5 L 2.5 4.6 L 4.7 -0.5",
        ["Z"] = "M 0 0.5 H 4.5 L 0.5 4.5 H 5",

        ["0"] = "M 2.5 0.5 A 1.8 2 0 1 0 2.5 4.5 A 1.8 2 0 1 0 2.5 0.5 Z",
        ["2"] = "M 0.7 1.4 C 1.0 0.8 1.7 0.5 2.5 0.5 C 3.7 0.5 4.5 1.1 4.5 1.9 C 4.5 2.9 2.6 3.4 0.5 4.5 H 5",
        ["3"] = "M 0.6 1.1 C 1.0 0.7 1.7 0.5 2.5 0.5 C 3.6 0.5 4.4 0.9 4.4 1.5 C 4.4 2.1 3.6 2.5 2.4 2.5 C 3.7 2.5 4.5 2.9 4.5 3.5 C 4.5 4.1 3.7 4.5 2.5 4.5 C 1.7 4.5 1.0 4.3 0.6 3.9",
        ["4"] = "M 3.6 5 V 0.4 L 0.5 3.5 H 5",
        ["5"] = "M 4.5 0.5 H 1.1 V 2.8 M 1.1 2.35 C 1.5 2.1 1.9 2.0 2.5 2.0 C 3.7 2.0 4.5 2.6 4.5 3.3 C 4.5 4.0 3.6 4.5 2.5 4.5 C 1.7 4.5 1.0 4.3 0.6 3.9",
        ["6"] = "M 4.2 0.8 C 3.7 0.6 3.1 0.5 2.6 0.5 C 1.3 0.5 0.5 1.6 0.5 2.9 C 0.5 3.9 1.4 4.5 2.5 4.5 C 3.6 4.5 4.5 3.9 4.5 3.1 C 4.5 2.3 3.6 1.8 2.5 1.8 C 1.6 1.8 0.9 2.2 0.55 3.0",
        ["7"] = "M 0 0.5 H 4.5 L 1.8 5.3",
        ["8"] = "M 2.5 0.5 A 1.6 1 0 1 0 2.5 2.5 A 1.6 1 0 1 0 2.5 0.5 Z M 2.5 2.5 A 2 1 0 1 0 2.5 4.5 A 2 1 0 1 0 2.5 2.5 Z",

        ["apple"] = "M 2.5 1.5 C 1.7 0.7 0.5 1.0 0.5 2.5 C 0.5 3.8 1.6 4.7 2.5 4.4 C 3.4 4.7 4.5 3.8 4.5 2.5 C 4.5 1.0 3.3 0.7 2.5 1.5 Z M 2.5 1.5 L 3.0 0.1",
        ["house"] = "M 0.5 4.5 V 2.2 L 2.5 0.5 L 4.5 2.2 V 4.5 Z",
        ["circle"] = "M 4.5 2.5 A 2 2 0 1 0 0.5 2.5 A 2 2 0 1 0 4.5 2.5 Z",
        ["square"] = "M 0.5 0.5 H 4.5 V 4.5 H 0.5 Z",
    };

    // Directional optotypes, drawn with the feature pointing right and rotated as needed.
    private const string LandoltPath = "M 4.949 2 A 2.5 2.5 0 1 0 4.949 3 L 3.914 3 A 1.5 1.5 0 1 1 3.914 2 Z";
    private const string TumblingEPath = "M 0 0 H 5 V 1 H 1 V 2 H 5 V 3 H 1 V 4 H 5 V 5 H 0 Z";
    private const string OpenedSquarePath = "M 5 2 V 0 H 0 V 5 H 5 V 3 H 4 V 4 H 1 V 1 H 4 V 2 Z";

    // Outer outline counter-clockwise, hole clockwise, nub counter-clockwise (nonzero fill).
    private const string HornedSquarePath = "M 0 0 V 5 H 5 V 0 Z M 1 1 H 4 V 4 H 1 Z M 4.9 2 V 3 H 6 V 2 Z";
    private const string HornedCirclePath = "M 5 2.5 A 2.5 2.5 0 1 0 0 2.5 A 2.5 2.5 0 1 0 5 2.5 Z M 4 2.5 A 1.5 1.5 0 1 1 1 2.5 A 1.5 1.5 0 1 1 4 2.5 Z M 4.9 2 V 3 H 6 V 2 Z";

    private static readonly string[] Directions = ["R", "D", "L", "U"];

    /// <summary>Glyphs whose diagonal strokes are drawn past the grid and trimmed by clipping.</summary>
    private static readonly HashSet<string> Clipped = ["K", "N", "R", "V", "Z", "2", "4", "7", "house", "apple"];

    /// <summary>How far a glyph extends beyond its 5×5 grid, as a fraction of its size (horned nubs).</summary>
    public static double Protrusion(Optotype o) => o is Optotype.HornedSquare or Optotype.HornedCircle ? 0.2 : 0;

    public static string[] Symbols(Optotype o) => o switch
    {
        Optotype.Snellen => ["E", "F", "P", "T", "O", "Z", "L", "D", "C"],
        Optotype.Sloan => ["C", "D", "H", "K", "N", "O", "R", "S", "V", "Z"],
        Optotype.Lea => ["apple", "house", "circle", "square"],
        Optotype.Numbers => ["0", "2", "3", "4", "5", "6", "7", "8", "9"],
        _ => Directions,
    };

    public static Glyph Glyph(Optotype o, string id) => o switch
    {
        Optotype.LandoltC => new Glyph(LandoltPath, GlyphKind.Fill, Rotation(id)),
        Optotype.TumblingE => new Glyph(TumblingEPath, GlyphKind.Fill, Rotation(id)),
        Optotype.OpenedSquare => new Glyph(OpenedSquarePath, GlyphKind.Fill, Rotation(id)),
        Optotype.HornedSquare => new Glyph(HornedSquarePath, GlyphKind.Fill, Rotation(id)),
        Optotype.HornedCircle => new Glyph(HornedCirclePath, GlyphKind.Fill, Rotation(id)),
        _ when id == "9" => new Glyph(StrokePaths["6"], GlyphKind.Stroke, 180),
        _ => new Glyph(StrokePaths[id], GlyphKind.Stroke, Clip: Clipped.Contains(id)),
    };

    /// <summary>What the phone cheat sheet shows for a symbol.</summary>
    public static string Label(Optotype o, string id) => IsDirectional(o)
        ? id switch
        {
            "R" => "→",
            "D" => "↓",
            "L" => "←",
            _ => "↑",
        }
        : id switch
        {
            "apple" => "🍎",
        "house" => "🏠",
        "circle" => "⭕",
            "square" => "⬜",
            _ => id,
        };

    public static bool IsDirectional(Optotype o) =>
        o is Optotype.LandoltC or Optotype.TumblingE or Optotype.OpenedSquare or Optotype.HornedSquare or Optotype.HornedCircle;

    private static double Rotation(string direction) => direction switch
    {
        "D" => 90,
        "L" => 180,
        "U" => 270,
        _ => 0,
    };
}
