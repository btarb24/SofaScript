using SofaScript.State;

namespace SofaScript.Charts;

/// <summary>Binocular tests for use with red/green filters or a Maddox rod, plus fixation targets.</summary>
public static class BinoCharts
{
    public static string Render(ChartState s)
    {
        var v = s.Viewing;
        double cx = v.W / 2, cy = v.H / 2;

        switch (s.BinoChart)
        {
            case BinoChart.Worth4Dot:
            {
                var w = new SvgWriter(v.W, v.H, "#000000");
                double extent = s.WorthLarge ? v.H * 0.8 : Math.Min(v.ArcMin(75), v.H * 0.9); // 1.25° at distance
                double dot = 0.28 * extent;
                double offset = (extent - dot) / 2;
                w.Dot(cx, cy - offset, dot / 2, Colors.FilterRed);
                w.Dot(cx - offset, cy, dot / 2, Colors.FilterGreen);
                w.Dot(cx + offset, cy, dot / 2, Colors.FilterGreen);
                w.Dot(cx, cy + offset, dot / 2, "#FFFFFF");
                return w.Finish();
            }

            case BinoChart.Schober:
            {
                var w = new SvgWriter(v.W, v.H, "#000000");
                double sw = v.H * 0.025;
                w.Circle(cx, cy, v.H * 0.42, Colors.FilterGreen, sw);
                w.Circle(cx, cy, v.H * 0.22, Colors.FilterGreen, sw);
                double arm = v.H * 0.14;
                w.Rect(cx - arm, cy - (sw / 2), 2 * arm, sw, Colors.FilterRed);
                w.Rect(cx - (sw / 2), cy - arm, sw, 2 * arm, Colors.FilterRed);
                return w.Finish();
            }

            case BinoChart.MaddoxTangent:
                return MaddoxTangent(s, v, cx, cy);

            case BinoChart.FixationDot:
            {
                var w = new SvgWriter(v.W, v.H, "#FFFFFF");
                w.Dot(cx, cy, v.ArcMin(15) / 2, "#000000");
                return w.Finish();
            }

            case BinoChart.FixationCross:
            {
                var w = new SvgWriter(v.W, v.H, "#FFFFFF");
                double arm = v.ArcMin(30), thick = v.ArcMin(6);
                w.Rect(cx - arm, cy - (thick / 2), 2 * arm, thick, "#000000");
                w.Rect(cx - (thick / 2), cy - arm, thick, 2 * arm, "#000000");
                return w.Finish();
            }

            default:
            {
                var w = new SvgWriter(v.W, v.H, "#FFFFFF");
                double r = v.ArcMin(20);
                string origin = $"style='transform-origin:{SvgWriter.N(cx)}px {SvgWriter.N(cy)}px'";
                w.BeginGroup($"class='pulse' {origin}");
                w.Circle(cx, cy, r, "#D00000", r * 0.15);
                w.EndGroup();
                w.BeginGroup($"class='spin slow cw' {origin}");
                for (int k = 0; k < 4; k++)
                {
                    double a = k * Math.PI / 4;
                    w.Line(cx - (r * 0.7 * Math.Cos(a)), cy - (r * 0.7 * Math.Sin(a)), cx + (r * 0.7 * Math.Cos(a)), cy + (r * 0.7 * Math.Sin(a)), "#000000", r * 0.08);
                }

                w.EndGroup();
                w.Dot(cx, cy, r * 0.12, "#000000");
                return w.Finish();
            }
        }
    }

    /// <summary>White point light with horizontal and vertical scales in prism dioptres (1Δ = 1 cm per metre).</summary>
    private static string MaddoxTangent(ChartState s, Viewing v, double cx, double cy)
    {
        var w = new SvgWriter(v.W, v.H, "#000000");
        double pxPerPrism = v.PxPerMm * v.DistanceMm / 100;
        const string label = "#FFD000";
        double font = 36;

        w.Line(0, cy, v.W, cy, "#555555", 2);
        w.Line(cx, 0, cx, v.H, "#555555", 2);

        int maxX = (int)Math.Floor((v.W / 2) / (pxPerPrism / 4));
        for (int q = -maxX; q <= maxX; q++)
        {
            double x = cx + (q * pxPerPrism / 4);
            bool major = q % 4 == 0;
            double tick = major ? 30 : 12;
            w.Line(x, cy - tick, x, cy + tick, "#FFFFFF", major ? 4 : 2);
            if (major && q != 0)
            {
                w.Text(x, cy + 70, font, label, Math.Abs(q / 4).ToString());
            }
        }

        int maxY = (int)Math.Floor((v.H / 2) / (pxPerPrism / 4));
        for (int q = -maxY; q <= maxY; q++)
        {
            double y = cy + (q * pxPerPrism / 4);
            bool major = q % 4 == 0;
            double tick = major ? 30 : 12;
            w.Line(cx - tick, y, cx + tick, y, "#FFFFFF", major ? 4 : 2);
            if (major && q != 0)
            {
                w.Text(cx - 70, y, font, label, Math.Abs(q / 4).ToString());
            }
        }

        w.Dot(cx, cy, Math.Max(8, v.ArcMin(3) / 2), "#FFFFFF");
        return w.Finish();
    }
}
