using System.Text.Json.Serialization;

namespace ForgeX.Models;

public sealed class ResourceEntry
{
    [JsonPropertyName("name")] public string Name { get; set; } = "";
    [JsonPropertyName("path")] public string Path { get; set; } = "";
    [JsonPropertyName("kind")] public string Kind { get; set; } = "";
    [JsonPropertyName("folder")] public string Folder { get; set; } = "";
    [JsonPropertyName("size")] public string Size { get; set; } = "";
    [JsonPropertyName("bytes")] public long Bytes { get; set; }
    [JsonPropertyName("slot")] public long Slot { get; set; }
    [JsonPropertyName("stored")] public long Stored { get; set; }
    [JsonPropertyName("budget")] public int Budget { get; set; }
    [JsonPropertyName("flags")] public int Flags { get; set; }
    [JsonPropertyName("pool")] public int Pool { get; set; } = -1;

    [JsonIgnore] public string PoolLabel => Pool >= 0 ? $"Pool {Pool + 1}" : "—";
    [JsonIgnore] public string ResourcePath => ":/" + Path;
    [JsonIgnore] public string LocationLabel => string.IsNullOrEmpty(Folder) ? Path : Folder.TrimEnd('/') + "/" + Name;
    [JsonIgnore] public string SlotLabel => Slot > 0 ? Format(Slot) : "—";
    [JsonIgnore]
    public bool Editable => Kind is "Text-code" or "SVG" or "Shaders" or "Translations";

    public static string Format(long b) =>
        b >= 1048576 ? (b / 1048576.0).ToString("0.0") + " MB"
        : b >= 1024 ? (b / 1024.0).ToString("0.0") + " KB"
        : b + " B";
}

public sealed class ResourceReadResult
{
    [JsonPropertyName("ok")] public bool Ok { get; set; }
    [JsonPropertyName("path")] public string Path { get; set; } = "";
    [JsonPropertyName("text")] public string? Text { get; set; }
    [JsonPropertyName("b64")] public string? B64 { get; set; }
}

public sealed class ResourceWriteResult
{
    [JsonPropertyName("ok")] public bool Ok { get; set; }
    [JsonPropertyName("size")] public long Size { get; set; }
    [JsonPropertyName("relocated")] public bool Relocated { get; set; }
    [JsonPropertyName("caches")] public int Caches { get; set; }
    [JsonPropertyName("backup")] public string Backup { get; set; } = "";
    [JsonPropertyName("msg")] public string Msg { get; set; } = "";
}
