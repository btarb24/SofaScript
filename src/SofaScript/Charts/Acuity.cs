using System.Globalization;

namespace SofaScript.Charts;

public static class Acuity
{
    /// <summary>Snellen denominators (20/x) for chart rows, largest first.</summary>
    public static readonly int[] Rows = [400, 300, 200, 150, 100, 80, 70, 60, 50, 40, 30, 25, 20, 15, 10];

    /// <summary>Snellen denominators offered for the DYOP ring sizes, largest first.</summary>
    public static readonly int[] DyopRows = [200, 150, 100, 80, 70, 60, 50, 40, 30, 25, 20, 15, 10];

    public static int IndexOf(int denominator) => Array.IndexOf(Rows, denominator);
}

/// <summary>Converts visual angles to CSS pixels for the current screen and distance.</summary>
public readonly record struct Viewing(double W, double H, double PxPerMm, double DistanceMm)
{
    /// <summary>Size in px that subtends <paramref name="arcMinutes"/> at the viewing distance.</summary>
    public double ArcMin(double arcMinutes) =>
        2 * DistanceMm * Math.Tan(arcMinutes / 60 * Math.PI / 180 / 2) * PxPerMm;

    /// <summary>Optotype height in px for 20/<paramref name="denominator"/> (5′ at 20/20).</summary>
    public double LetterPx(int denominator) => ArcMin(5.0 * denominator / 20);
}

public static class Axis
{
    /// <summary>
    /// Rule of 30: the minus-cylinder axis for a line pointing at the given clock angle
    /// (0° = 12:00, clockwise). 12:00/6:00 → 180, 3:00/9:00 → 90, 2:00 → 60.
    /// </summary>
    public static int Label(int clockDegrees)
    {
        int a = ((clockDegrees % 180) + 180) % 180;
        return a == 0 ? 180 : a;
    }
}

public static class Colors
{
    public const string DuoRed = "#E00000";
    public const string DuoGreen = "#00A800";
    public const string FilterRed = "#FF0000";
    public const string FilterGreen = "#00FF00";

    /// <summary>Gray with the given linear luminance (0 = black, 1 = white), sRGB-encoded.</summary>
    public static string Gray(double linear)
    {
        linear = Math.Clamp(linear, 0, 1);
        double c = linear <= 0.0031308 ? 12.92 * linear : (1.055 * Math.Pow(linear, 1 / 2.4)) - 0.055;
        int b = (int)Math.Round(c * 255);
        return string.Create(CultureInfo.InvariantCulture, $"#{b:X2}{b:X2}{b:X2}");
    }
}
