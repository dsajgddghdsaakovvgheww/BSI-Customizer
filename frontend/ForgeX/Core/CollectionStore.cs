using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using ForgeX.Core.Patchers;

namespace ForgeX.Core;

public sealed class SavedSkin
{
    public string Id { get; set; } = "";
    public string Name { get; set; } = "";
    public string Path { get; set; } = "";
    public bool BuiltIn { get; set; }
    public string Base { get; set; } = "";
    public string Accent { get; set; } = "";
    public SkinProfile Profile { get; set; } = new();

    public string Summary => $"{Base} · R{Profile.Radius} H{Profile.Height} P{Profile.Padding}";
    public bool Removable => !BuiltIn;
}

/// <summary>
/// Skin library under %APPDATA%\ForgeX\skins. Built-in packs are generated
/// profiles; user packs are validated JSON documents that can be imported,
/// exported and deleted without touching the player.
/// </summary>
public sealed class CollectionStore
{
    private static readonly JsonSerializerOptions s_json = new()
    {
        WriteIndented = true,
    };

    private static readonly (string Id, string Preset, int Radius, int Height, int Padding, string Accent,
        string Surface)[] s_builtIns =
    {
        ("carbon", "oled_neutral", 8, 32, 12, "#d8faec", "#0f0f11"),
        ("amethyst", "amethyst", 12, 36, 18, "#c9a7ff", "#17111f"),
        ("arctic", "dark_blue", 8, 34, 16, "#9fd2ff", "#0f1620"),
        ("ember", "red_dark", 6, 32, 12, "#ff9b8a", "#1a0f0e"),
        ("matrix", "green_matrix", 4, 30, 10, "#8dffb1", "#0b130d"),
        ("nord", "nord", 10, 38, 20, "#a9c3de", "#121820"),
    };

    public string Root { get; }
    public string? LastError { get; private set; }

    public CollectionStore(string? root = null)
    {
        Root = root ?? System.IO.Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "ForgeX", "skins");
    }

    public List<SavedSkin> List()
    {
        LastError = null;
        var items = new List<SavedSkin>();
        foreach (var b in s_builtIns)
        {
            items.Add(new SavedSkin
            {
                Id = "builtin:" + b.Id,
                Name = char.ToUpperInvariant(b.Id[0]) + b.Id[1..] + " (built-in)",
                BuiltIn = true,
                Base = b.Id,
                Accent = b.Accent,
                Profile = new SkinProfile
                {
                    Name = char.ToUpperInvariant(b.Id[0]) + b.Id[1..],
                    Base = b.Id,
                    Accent = b.Accent,
                    Surface = b.Surface,
                    Radius = b.Radius,
                    Height = b.Height,
                    Padding = b.Padding,
                    Palette = BuiltInPalette(b.Preset),
                },
            });
        }
        if (!Directory.Exists(Root)) return items;
        foreach (var file in Directory.EnumerateFiles(Root, "*.bsi-skin.json").OrderBy(f => f))
        {
            try
            {
                var profile = JsonSerializer.Deserialize<SkinProfile>(File.ReadAllText(file));
                if (profile == null) continue;
                var valid = SkinEngine.Validate(profile);
                if (!valid.Ok)
                {
                    LastError = $"{System.IO.Path.GetFileName(file)}: {valid.Msg}";
                    continue;
                }
                items.Add(new SavedSkin
                {
                    Id = "user:" + System.IO.Path.GetFileName(file),
                    Name = profile.Name,
                    Path = file,
                    Base = profile.Base,
                    Accent = profile.Accent,
                    Profile = profile,
                });
            }
            catch (Exception ex) when (ex is IOException or JsonException)
            {
                LastError = $"{System.IO.Path.GetFileName(file)}: {ex.Message}";
            }
        }
        return items;
    }

    private static Dictionary<string, string> BuiltInPalette(string preset) => preset switch
    {
        "oled_neutral" => new() { ["background"] = "#0a0a0b", ["surface"] = "#141416", ["accent"] = "#d8faec" },
        "amethyst" => new() { ["background"] = "#120d1a", ["surface"] = "#1d1429", ["accent"] = "#c9a7ff" },
        "dark_blue" => new() { ["background"] = "#0b1118", ["surface"] = "#12202f", ["accent"] = "#9fd2ff" },
        "red_dark" => new() { ["background"] = "#140b0a", ["surface"] = "#241311", ["accent"] = "#ff9b8a" },
        "green_matrix" => new() { ["background"] = "#070d09", ["surface"] = "#0f1a12", ["accent"] = "#8dffb1" },
        "nord" => new() { ["background"] = "#0e141b", ["surface"] = "#1a2430", ["accent"] = "#a9c3de" },
        _ => new(),
    };

    public bool Save(SkinProfile profile, out string message)
    {
        var valid = SkinEngine.Validate(profile);
        if (!valid.Ok) { message = valid.Msg; return false; }
        try
        {
            Directory.CreateDirectory(Root);
            var file = System.IO.Path.Combine(Root, Slug(profile.Name) + ".bsi-skin.json");
            File.WriteAllText(file, JsonSerializer.Serialize(profile, s_json));
            message = $"Saved “{profile.Name}” to the collection library.";
            return true;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            message = "Could not save the skin: " + ex.Message;
            return false;
        }
    }

    public SkinProfile? Load(SavedSkin skin, out string message)
    {
        message = "";
        if (skin.BuiltIn) return skin.Profile.Clone();
        try
        {
            var profile = JsonSerializer.Deserialize<SkinProfile>(File.ReadAllText(skin.Path));
            if (profile == null) { message = "The skin file is not a valid profile."; return null; }
            var valid = SkinEngine.Validate(profile);
            if (!valid.Ok) { message = valid.Msg; return null; }
            return profile;
        }
        catch (Exception ex) when (ex is IOException or JsonException)
        {
            message = "Could not load the skin: " + ex.Message;
            return null;
        }
    }

    public SkinProfile? Import(string text, out string message)
    {
        message = "";
        try
        {
            var profile = JsonSerializer.Deserialize<SkinProfile>(text);
            if (profile == null) { message = "The skin document is empty."; return null; }
            var valid = SkinEngine.Validate(profile);
            if (!valid.Ok) { message = valid.Msg; return null; }
            if (!Save(profile, out message)) return null;
            message = "Imported and saved “" + profile.Name + "”.";
            return profile;
        }
        catch (JsonException ex)
        {
            message = "The skin document is not valid JSON: " + ex.Message;
            return null;
        }
    }

    public string? Export(SavedSkin skin, string targetPath, out string message)
    {
        message = "";
        var profile = Load(skin, out var loadError);
        if (profile == null) { message = loadError; return null; }
        try
        {
            File.WriteAllText(targetPath, JsonSerializer.Serialize(profile, s_json), new UTF8Encoding(false));
            message = "Exported “" + profile.Name + "”.";
            return targetPath;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            message = "Could not export the skin: " + ex.Message;
            return null;
        }
    }

    public bool Delete(SavedSkin skin, out string message)
    {
        message = "";
        if (skin.BuiltIn) { message = "Built-in packs cannot be deleted."; return false; }
        try
        {
            var full = System.IO.Path.GetFullPath(skin.Path);
            if (!full.StartsWith(System.IO.Path.GetFullPath(Root) + System.IO.Path.DirectorySeparatorChar,
                    StringComparison.OrdinalIgnoreCase))
            {
                message = "Refusing to delete a file outside the collection library.";
                return false;
            }
            File.Delete(full);
            message = "Deleted “" + skin.Name + "”.";
            return true;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            message = "Could not delete the skin: " + ex.Message;
            return false;
        }
    }

    private static string Slug(string name)
    {
        var slug = Regex.Replace(name.Trim().ToLowerInvariant(), "[^a-z0-9]+", "-").Trim('-');
        if (slug.Length == 0) slug = "skin";
        return slug.Length > 48 ? slug[..48] : slug;
    }
}
