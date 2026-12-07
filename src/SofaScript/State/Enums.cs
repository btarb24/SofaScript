namespace SofaScript.State;

public enum AppScreen { Launch, Testing }

public enum Mode { Core, Duo, Asti, Dyop, Bino, More }

public enum Optotype { Snellen, Sloan, LandoltC, TumblingE, OpenedSquare, HornedSquare, HornedCircle, Lea, Numbers }

public enum ChartBackground { White, Black, Duochrome }

public enum DuoChart { Targets, CirclesOfDots, LogCircles, Letters, Crosses, Combo }

/// <summary>Vertical: red left, green right. Horizontal: red top, green bottom.</summary>
public enum DuoSplit { Vertical, Horizontal }

public enum AstiChart { ConcentricCircles, ClockDial, AxisDial, Lines, ConcentricDots, CrossGrid, FanAndBlocks, RotatingArrow, CrossCylinderDots }

/// <summary>How the spinning ring is animated: the GPU rotating a cached picture, or a canvas redrawn every frame.</summary>

public enum DyopColors { BlackWhiteOnGray, BlackOnWhite, WhiteOnBlack, RedGreenOnGray, BlueYellowOnGray }

public enum BinoChart { Worth4Dot, Schober, MaddoxTangent, FixationDot, FixationCross, FixationAnimated }

public enum MoreChart { Amsler, ColorPlates }

public enum ColorDeficiency { Protan, Deutan, Tritan }

public static class Names
{
    public static string Of(Mode m) => m == Mode.Dyop ? "DYOP" : m.ToString();

    public static string Of(Optotype o) => o switch
    {
        Optotype.LandoltC => "Landolt C",
        Optotype.TumblingE => "Tumbling E",
        Optotype.OpenedSquare => "Opened Square",
        Optotype.HornedSquare => "Horned Square",
        Optotype.HornedCircle => "Horned Circle",
        Optotype.Lea => "LEA Symbols",
        _ => o.ToString(),
    };

    public static string Of(ChartBackground b) => b.ToString();

    public static string Of(DuoChart d) => d switch
    {
        DuoChart.Targets => "Targets",
        DuoChart.CirclesOfDots => "Circles of dots",
        DuoChart.LogCircles => "Log circles",
        DuoChart.Letters => "Letters (current optotype)",
        DuoChart.Crosses => "Crosses & lines",
        _ => "Combo",
    };

    public static string Of(DuoSplit d) => d == DuoSplit.Vertical ? "Vertical split" : "Horizontal split";

    public static string Of(AstiChart a) => a switch
    {
        AstiChart.ConcentricCircles => "Concentric circles",
        AstiChart.ClockDial => "Clock dial",
        AstiChart.AxisDial => "Axis dial (5°)",
        AstiChart.Lines => "Lines (180/90/45/135)",
        AstiChart.ConcentricDots => "Concentric dots",
        AstiChart.CrossGrid => "Cross grid",
        AstiChart.FanAndBlocks => "Fan & blocks",
        AstiChart.RotatingArrow => "Rotating arrow",
        _ => "Cross-cylinder dots",
    };

    public static string Of(DyopColors c) => c switch
    {
        DyopColors.BlackWhiteOnGray => "Black/white on gray",
        DyopColors.BlackOnWhite => "Black on white",
        DyopColors.WhiteOnBlack => "White on black",
        DyopColors.RedGreenOnGray => "Red/green on gray",
        _ => "Blue/yellow on gray",
    };


    public static string Of(BinoChart b) => b switch
    {
        BinoChart.Worth4Dot => "Worth 4-dot",
        BinoChart.Schober => "Schober",
        BinoChart.MaddoxTangent => "Maddox tangent scale",
        BinoChart.FixationDot => "Fixation dot",
        BinoChart.FixationCross => "Fixation cross",
        _ => "Fixation (animated)",
    };

    public static string Of(ColorDeficiency d) => d switch
    {
        ColorDeficiency.Protan => "Protan (red)",
        ColorDeficiency.Deutan => "Deutan (green)",
        _ => "Tritan (blue)",
    };

    public static string Of(MoreChart m) => m == MoreChart.Amsler ? "Amsler grid" : "Color plates";
}
