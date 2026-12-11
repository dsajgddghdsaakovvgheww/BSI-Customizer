using System.Text.Json.Serialization;

namespace ForgeX.Models;

public sealed class TokenRecord
{
    [JsonPropertyName("name")] public string Name { get; set; } = "";
    [JsonPropertyName("value")] public string Value { get; set; } = "";
}

public sealed class ThemeReadResult
{
    [JsonPropertyName("ok")] public bool Ok { get; set; }
    [JsonPropertyName("path")] public string Path { get; set; } = "";
    [JsonPropertyName("compressed")] public bool Compressed { get; set; }
    [JsonPropertyName("colors")] public List<TokenRecord> Colors { get; set; } = new();
}

public sealed class AppliedColor
{
    public string Name { get; init; } = "";
    public string Original { get; init; } = "";
    public string Staged { get; set; } = "";
}
