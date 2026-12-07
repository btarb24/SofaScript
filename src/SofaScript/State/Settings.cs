using System.IO;
using System.Text.Json;

namespace SofaScript.State;

public static class AppPaths
{
    public static string DataDir { get; } = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "SofaScript");
}

/// <summary>Settings that survive a restart.</summary>
/// <param name="CssPxPerMm">Calibrated scale; null until the card calibration is used.</param>
public sealed record Settings(double DistanceFt = 20, bool Mirror = false, double? CssPxPerMm = null, double Brightness = 1.0);

public sealed class SettingsStore
{
    private static readonly JsonSerializerOptions Options = new() { WriteIndented = true };
    private readonly string _path;

    public SettingsStore()
        : this(Path.Combine(AppPaths.DataDir, "settings.json"))
    {
    }

    public SettingsStore(string path) => _path = path;

    public Settings Load()
    {
        try
        {
            if (File.Exists(_path))
            {
                return JsonSerializer.Deserialize<Settings>(File.ReadAllText(_path)) ?? new Settings();
            }
        }
        catch (Exception ex) when (ex is IOException or JsonException or UnauthorizedAccessException)
        {
        }

        return new Settings();
    }

    public void Save(Settings settings)
    {
        try
        {
            Directory.CreateDirectory(AppPaths.DataDir);
            File.WriteAllText(_path, JsonSerializer.Serialize(settings, Options));
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
        }
    }
}
