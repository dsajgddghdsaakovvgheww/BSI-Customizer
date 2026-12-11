using System.Text.Json;

namespace ForgeX.Core;

public sealed class UserSettings
{
    public string? EnginePath { get; set; }
    public double WindowWidth { get; set; } = 1320;
    public double WindowHeight { get; set; } = 820;
    public bool Maximized { get; set; }
    public string LastPage { get; set; } = "overview";
    public bool SidebarCollapsed { get; set; }
    public bool DecorativeMotion { get; set; } = true;
    public string Theme { get; set; } = ThemeService.DefaultKey;
    public bool Snowfall { get; set; } = true;
    public double LogPanelHeight { get; set; } = 150;
}

public sealed class SettingsStore
{
    private static readonly JsonSerializerOptions s_json = new() { WriteIndented = true };
    private readonly string _path;
    public UserSettings Current { get; private set; } = new();

    public SettingsStore()
    {
        var dir = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "ForgeX");
        Directory.CreateDirectory(dir);
        _path = Path.Combine(dir, "settings.json");
        try
        {
            if (File.Exists(_path))
                Current = JsonSerializer.Deserialize<UserSettings>(File.ReadAllText(_path), s_json) ?? new();
        }
        catch { Current = new(); }
    }

    public void Save()
    {
        try { File.WriteAllText(_path, JsonSerializer.Serialize(Current, s_json)); }
        catch { }
    }
}
