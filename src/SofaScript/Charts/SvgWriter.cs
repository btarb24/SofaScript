using System.Globalization;
using System.Net;
using System.Text;

namespace SofaScript.Charts;

/// <summary>Small helper for building one full-screen SVG document in CSS pixel coordinates.</summary>
public sealed class SvgWriter
{
    private readonly StringBuilder _sb = new();

    public SvgWriter(double width, double height, string background)
    {
        _sb.Append(CultureInfo.InvariantCulture,
            $"<svg xmlns='http://www.w3.org/2000/svg' width='{N(width)}' height='{N(height)}' viewBox='0 0 {N(width)} {N(height)}'>");
        _sb.Append("<defs><clipPath id='c5'><rect width='5' height='5'/></clipPath></defs>");
        Rect(0, 0, width, height, background);
    }

    public static string N(double v) => v.ToString("0.###", CultureInfo.InvariantCulture);

    public void Raw(string markup) => _sb.Append(markup);

    public void Rect(double x, double y, double w, double h, string fill) =>
        _sb.Append($"<rect x='{N(x)}' y='{N(y)}' width='{N(w)}' height='{N(h)}' fill='{fill}'/>");

    public void Circle(double cx, double cy, double r, string stroke, double strokeWidth) =>
        _sb.Append($"<circle cx='{N(cx)}' cy='{N(cy)}' r='{N(r)}' fill='none' stroke='{stroke}' stroke-width='{N(strokeWidth)}'/>");

    public void Dot(double cx, double cy, double r, string fill) =>
        _sb.Append($"<circle cx='{N(cx)}' cy='{N(cy)}' r='{N(r)}' fill='{fill}'/>");

    public void Line(double x1, double y1, double x2, double y2, string stroke, double strokeWidth) =>
        _sb.Append($"<line x1='{N(x1)}' y1='{N(y1)}' x2='{N(x2)}' y2='{N(y2)}' stroke='{stroke}' stroke-width='{N(strokeWidth)}'/>");

    public void Path(string d, string stroke, double strokeWidth) =>
        _sb.Append($"<path d='{d}' fill='none' stroke='{stroke}' stroke-width='{N(strokeWidth)}' stroke-linejoin='round'/>");

    public void Text(double x, double y, double size, string fill, string text, string anchor = "middle", string baseline = "central") =>
        _sb.Append($"<text x='{N(x)}' y='{N(y)}' font-size='{N(size)}' fill='{fill}' text-anchor='{anchor}' dominant-baseline='{baseline}' font-family='Arial, sans-serif' font-weight='bold'>{WebUtility.HtmlEncode(text)}</text>");

    /// <summary>Draws an optotype whose 5×5 design grid has its top-left at (x, y).</summary>
    public void Glyph(Glyph g, double x, double y, double size, string color)
    {
        var transform = $"translate({N(x)} {N(y)}) scale({(size / 5).ToString("0.#####", CultureInfo.InvariantCulture)})"
            + (g.Rotation != 0 ? $" rotate({N(g.Rotation)} 2.5 2.5)" : string.Empty);

        if (g.Kind == GlyphKind.Stroke)
        {
            var clip = g.Clip ? " clip-path='url(#c5)'" : string.Empty;
            _sb.Append($"<g transform='{transform}'{clip}><path d='{g.Path}' fill='none' stroke='{color}' stroke-width='1' stroke-miterlimit='10'/></g>");
        }
        else
        {
            var rule = g.Kind == GlyphKind.FillEvenOdd ? "evenodd" : "nonzero";
            _sb.Append($"<g transform='{transform}'><path d='{g.Path}' fill='{color}' fill-rule='{rule}'/></g>");
        }
    }

    /// <summary>
    /// Starts a group whose dark marks have the given Weber contrast against whatever is behind them. Browsers
    /// blend in gamma-encoded sRGB, so black at opacity α leaves (1 − α)^2.2 of the background's luminance.
    /// Close it with <see cref="EndGroup"/>.
    /// </summary>
    public void BeginContrast(double contrast) =>
        _sb.Append(contrast < 1 ? $"<g opacity='{OpacityForContrast(contrast).ToString("0.####", CultureInfo.InvariantCulture)}'>" : "<g>");

    public static double OpacityForContrast(double contrast) => 1 - Math.Pow(1 - Math.Clamp(contrast, 0, 1), 1 / 2.2);

    public void BeginGroup(string attributes) => _sb.Append($"<g {attributes}>");

    public void EndGroup() => _sb.Append("</g>");

    public string Finish() => _sb.Append("</svg>").ToString();
}
