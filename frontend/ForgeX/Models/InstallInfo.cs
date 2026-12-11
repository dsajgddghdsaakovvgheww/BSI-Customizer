using System.Text.Json.Serialization;

namespace ForgeX.Models;

public sealed class InstallInfo
{
    [JsonPropertyName("profile")] public string Profile { get; set; } = "";
    [JsonPropertyName("root")] public string Root { get; set; } = "";
    [JsonPropertyName("exe")] public string Exe { get; set; } = "";
    [JsonPropertyName("conf")] public string Conf { get; set; } = "";
    [JsonPropertyName("native_dll")] public string NativeDll { get; set; } = "";
    [JsonPropertyName("fps_dll")] public string FpsDll { get; set; } = "";
    [JsonPropertyName("qt_major")] public int QtMajor { get; set; }
    [JsonPropertyName("fps_detection")] public string FpsDetection { get; set; } = "";

    [JsonIgnore] public string Name => Profile == "MSI5" ? "MSI App Player" : "BlueStacks 5";
    [JsonIgnore] public string QtLabel => QtMajor == 6 ? "Qt 6" : QtMajor == 5 ? "Qt 5" : "Qt not detected";
    [JsonIgnore] public string ExeName => string.IsNullOrEmpty(Exe) ? "HD-Player.exe" : System.IO.Path.GetFileName(Exe);
    [JsonIgnore] public bool HasQt => QtMajor == 6 || QtMajor == 5;
    public override string ToString() => $"{Name} — {Exe}";
}

public sealed class InstallEnvelope
{
    [JsonPropertyName("installs")] public List<InstallInfo> Installs { get; set; } = new();
}

public sealed class PoolInfo
{
    [JsonPropertyName("version")] public int Version { get; set; }
    [JsonPropertyName("files")] public int Files { get; set; }
    [JsonIgnore] public int Index { get; set; }
    [JsonIgnore] public string Label => $"Pool {Index + 1}";
    [JsonIgnore] public string Summary => $"rcc v{Version} · {Files} files";
}

public sealed class ScanResult
{
    [JsonPropertyName("ok")] public bool Ok { get; set; }
    [JsonPropertyName("total")] public int Total { get; set; }
    [JsonPropertyName("pools")] public List<PoolInfo> Pools { get; set; } = new();
    [JsonPropertyName("files")] public List<ResourceEntry> Files { get; set; } = new();
}
