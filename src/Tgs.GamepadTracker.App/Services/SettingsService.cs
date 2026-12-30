using System.IO;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace Tgs.GamepadTracker.Services;

public sealed class TrackerSettings
{
    public string Theme { get; set; } = "TGS Neon";
    public string DisplayMode { get; set; } = "All";
    public string? SelectedDeviceId { get; set; }
    public bool AlwaysOnTop { get; set; } = true;
    public bool Borderless { get; set; } = true;
    public bool TransparentBackground { get; set; } = true;
    public double OverlayOpacity { get; set; } = 0.90;
    public double OverlayWidth { get; set; } = 760;
    public double OverlayHeight { get; set; } = 430;
    public double OverlayLeft { get; set; } = 100;
    public double OverlayTop { get; set; } = 100;
    public string? BackgroundImagePath { get; set; }
    public string BackgroundColor { get; set; } = "#101318";
}

public sealed class SettingsService
{
    private static readonly JsonSerializerOptions Options = new() { WriteIndented = true, Converters = { new JsonStringEnumConverter() } };
    private readonly string _path = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "TGS", "GamepadTracker", "settings.json");

    public async Task<TrackerSettings> LoadAsync(CancellationToken cancellationToken = default)
    {
        try
        {
            if (!File.Exists(_path)) return new TrackerSettings();
            await using var stream = File.OpenRead(_path);
            return await JsonSerializer.DeserializeAsync<TrackerSettings>(stream, Options, cancellationToken) ?? new TrackerSettings();
        }
        catch (JsonException) { return new TrackerSettings(); }
        catch (IOException) { return new TrackerSettings(); }
    }

    public async Task SaveAsync(TrackerSettings settings, CancellationToken cancellationToken = default)
    {
        var directory = Path.GetDirectoryName(_path)!;
        Directory.CreateDirectory(directory);
        var temporary = _path + ".tmp";
        await using (var stream = File.Create(temporary))
            await JsonSerializer.SerializeAsync(stream, settings, Options, cancellationToken);
        File.Move(temporary, _path, true);
    }
}
