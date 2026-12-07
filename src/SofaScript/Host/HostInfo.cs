namespace SofaScript.Host;

/// <summary>Facts about the laptop gathered once at startup.</summary>
/// <param name="AdminUrl">The phone admin URL encoded in the QR code.</param>
/// <param name="OtherUrls">Alternative admin URLs (other network adapters), shown as text.</param>
/// <param name="QrSvg">SVG markup of the QR code for <paramref name="AdminUrl"/>.</param>
/// <param name="PanelSizesMm">Physical sizes of the attached display panels, read from EDID.</param>
public sealed record HostInfo(
    string AdminUrl,
    IReadOnlyList<string> OtherUrls,
    string QrSvg,
    IReadOnlyList<PanelSize> PanelSizesMm);

public readonly record struct PanelSize(double Width, double Height);
