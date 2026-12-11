using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Globalization;
using System.Windows.Data;
using System.Windows.Media;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using ForgeX.Core;
using ForgeX.Models;

namespace ForgeX.ViewModels;

public sealed partial class TokenRow : ObservableObject
{
    private readonly Action<TokenRow> _stagedChanged;
    public string Name { get; }
    public string Original { get; }
    public string Category { get; }
    public bool IsShared { get; }

    private string _inExe = "";
    public string InExe
    {
        get => _inExe;
        set
        {
            if (SetProperty(ref _inExe, value)) OnPropertyChanged(nameof(DiffersFromExe));
        }
    }

    private string _staged;
    public string Staged
    {
        get => _staged;
        set
        {
            if (SetProperty(ref _staged, value))
            {
                OnPropertyChanged(nameof(IsModified));
                OnPropertyChanged(nameof(Swatch));
                OnPropertyChanged(nameof(StagedLabel));
                _stagedChanged(this);
            }
        }
    }

    public bool IsModified => !ColorStudioViewModel.SameColor(Staged, Original);
    public bool DiffersFromExe => !ColorStudioViewModel.SameColor(Staged, InExe);
    public Color Swatch => ColorStudioViewModel.ToColor(Staged);
    public string StagedLabel => Staged?.ToUpperInvariant() ?? "";

    public TokenRow(TokenRecord rec, string category, bool shared, Action<TokenRow> stagedChanged)
    {
        Name = rec.Name;
        Original = rec.Value;
        InExe = rec.Value;
        Category = category;
        IsShared = shared;
        _staged = rec.Value;
        _stagedChanged = stagedChanged;
    }
}

public sealed record PresetDef(string Name, string Seed);

public sealed partial class ColorStudioViewModel : PageViewModel
{
    private bool _sync;

    public ObservableCollection<TokenRow> Rows { get; } = new();
    public ICollectionView Tokens { get; }
    public ObservableCollection<string> Categories { get; } = new();
    public IReadOnlyList<PresetDef> Presets { get; } = new[]
    {
        new PresetDef("Forge Silver", "#BAC3CE"),
        new PresetDef("Midnight", "#4C7BD9"),
        new PresetDef("Ember", "#D9704E"),
        new PresetDef("Forest", "#4FAF7C"),
        new PresetDef("Amber", "#D6AA69"),
        new PresetDef("Crimson", "#D9455F"),
    };

    [ObservableProperty] private string _search = "";
    [ObservableProperty] private string _activeCategory = "All tokens";
    [ObservableProperty] private TokenRow? _selected;
    [ObservableProperty] private string _hexInput = "";
    [ObservableProperty] private int _alpha = 255;
    [ObservableProperty] private int _red = 186;
    [ObservableProperty] private int _green = 195;
    [ObservableProperty] private int _blue = 206;
    [ObservableProperty] private Color _pickColor = Color.FromRgb(186, 195, 206);
    [ObservableProperty] private string _statusLine = "Load the player palette to begin.";
    [ObservableProperty] private string _modifiedLabel = "No staged changes";
    [ObservableProperty] private string _inExeNote = "";
    [ObservableProperty] private bool _dirty;
    [ObservableProperty] private string _paletteSource = "UiThemeObject.qml";

    public ColorStudioViewModel(AppState state) : base(state)
    {
        Tokens = CollectionViewSource.GetDefaultView(Rows);
        Tokens.Filter = FilterToken;
        Categories.Add("All tokens");
    }

    private bool FilterToken(object obj)
    {
        if (obj is not TokenRow r) return false;
        if (ActiveCategory != "All tokens" && r.Category != ActiveCategory) return false;
        if (string.IsNullOrWhiteSpace(Search)) return true;
        return r.Name.Contains(Search, StringComparison.OrdinalIgnoreCase) ||
               r.Staged.Contains(Search, StringComparison.OrdinalIgnoreCase) ||
               r.InExe.Contains(Search, StringComparison.OrdinalIgnoreCase);
    }

    partial void OnSearchChanged(string value) => Tokens.Refresh();
    partial void OnActiveCategoryChanged(string value) => Tokens.Refresh();

    protected override async Task LoadAsync()
    {
        await ReloadAsync();
    }

    [RelayCommand]
    public async Task ReloadAsync()
    {
        IsLoading = true;
        try
        {
            var theme = await State.ReadThemeAsync();
            if (theme == null)
            {
                StatusLine = State.Install == null
                    ? "No player detected — open the player once, then reload."
                    : "The player palette could not be read. See Logs for the engine error.";
                return;
            }
            LoadTokens(theme);
            StatusLine = $"Loaded {Rows.Count} color properties from {theme.Path}. " +
                         "Changes are staged until you apply them.";
        }
        finally
        {
            IsLoading = false;
            RefreshCounts();
        }
    }

    private void LoadTokens(ThemeReadResult theme)
    {
        var counts = theme.Colors.GroupBy(c => c.Name).ToDictionary(g => g.Key, g => g.Count());
        Rows.Clear();
        foreach (var rec in theme.Colors)
            Rows.Add(new TokenRow(rec, CategoryOf(rec.Name), counts[rec.Name] > 1, OnRowStaged));

        Categories.Clear();
        Categories.Add("All tokens");
        foreach (var cat in Rows.Select(r => r.Category).Distinct().OrderBy(c => c))
            Categories.Add(cat);

        PaletteSource = $"{theme.Path} · {(theme.Compressed ? "compressed" : "stored")}";
        State.TokenCount = theme.Colors.Count;
        SelectCategory("All tokens");
        Selected = Rows.FirstOrDefault();
    }

    private void OnRowStaged(TokenRow row)
    {
        if (_sync) return;
        _sync = true;
        try
        {
            foreach (var r in Rows.Where(r => r.Name == row.Name && !ReferenceEquals(r, row)))
                r.Staged = row.Staged;
            if (ReferenceEquals(Selected, row))
            {
                HexInput = Normalize8(row.Staged);
                var c = ToColor(row.Staged);
                Alpha = c.A; Red = c.R; Green = c.G; Blue = c.B;
                PickColor = c;
            }
            RefreshCounts();
        }
        finally { _sync = false; }
    }

    partial void OnSelectedChanged(TokenRow? value)
    {
        if (value == null) return;
        _sync = true;
        try
        {
            HexInput = Normalize8(value.Staged);
            var c = ToColor(value.Staged);
            Alpha = c.A; Red = c.R; Green = c.G; Blue = c.B;
            PickColor = c;
            InExeNote = value.IsShared
                ? "This name occurs multiple times in UiThemeObject.qml. The engine patches the first occurrence."
                : "";
        }
        finally { _sync = false; }
    }

    partial void OnHexInputChanged(string value)
    {
        if (_sync || Selected == null) return;
        if (!TryParseHex(value, out var c, out var isArgb)) return;
        _sync = true;
        try
        {
            Alpha = c.A; Red = c.R; Green = c.G; Blue = c.B;
            PickColor = c;
            Selected.Staged = Format(c, isArgb);
        }
        finally { _sync = false; }
    }

    partial void OnAlphaChanged(int value) => ComposeFromFields();
    partial void OnRedChanged(int value) => ComposeFromFields();
    partial void OnGreenChanged(int value) => ComposeFromFields();
    partial void OnBlueChanged(int value) => ComposeFromFields();

    partial void OnPickColorChanged(Color value)
    {
        if (_sync || Selected == null) return;
        _sync = true;
        try
        {
            Red = value.R; Green = value.G; Blue = value.B;
            Alpha = value.A;
            var c = Color.FromArgb((byte)Math.Clamp(Alpha, 0, 255), (byte)Math.Clamp(Red, 0, 255),
                (byte)Math.Clamp(Green, 0, 255), (byte)Math.Clamp(Blue, 0, 255));
            Selected.Staged = Format(c, isArgb: Alpha != 255);
            HexInput = Normalize8(Selected.Staged);
        }
        finally { _sync = false; }
    }

    private void ComposeFromFields()
    {
        if (_sync || Selected == null) return;
        _sync = true;
        try
        {
            var c = Color.FromArgb((byte)Math.Clamp(Alpha, 0, 255), (byte)Math.Clamp(Red, 0, 255),
                (byte)Math.Clamp(Green, 0, 255), (byte)Math.Clamp(Blue, 0, 255));
            Selected.Staged = Format(c, isArgb: Alpha != 255);
            HexInput = Normalize8(Selected.Staged);
            PickColor = c;
        }
        finally { _sync = false; }
    }

    [RelayCommand]
    private void SelectCategory(string? category)
    {
        ActiveCategory = category ?? "All tokens";
    }

    [RelayCommand]
    private void ApplyPreset(PresetDef? preset)
    {
        if (preset == null) return;
        if (Rows.Count == 0)
        {
            StatusLine = "Load the palette before applying a preset.";
            return;
        }
        var staged = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
        {
            ["primary80"] = Shade(preset.Seed, -0.88),
            ["primary70"] = Shade(preset.Seed, -0.80),
            ["accentNormal"] = preset.Seed.ToLowerInvariant(),
            ["primary60"] = Shade(preset.Seed, -0.68),
            ["primary10"] = Shade(preset.Seed, 0.86),
        };
        int hit = 0;
        foreach (var row in Rows)
            if (staged.TryGetValue(row.Name, out var v) && row.IsShared == false)
            {
                row.Staged = v;
                hit++;
            }
        var missing = staged.Keys.Where(k => Rows.All(r => !r.Name.Equals(k, StringComparison.OrdinalIgnoreCase))).ToList();
        StatusLine = missing.Count > 0
            ? $"Preset staged on {hit} tokens. Not in this palette: {string.Join(", ", missing)}."
            : $"Preset \"{preset.Name}\" staged on {hit} tokens — dry run or apply when ready.";
        if (Selected != null) OnSelectedChanged(Selected);
    }

    [RelayCommand]
    private void ResetSelected()
    {
        if (Selected == null) return;
        foreach (var r in Rows.Where(r => r.Name == Selected.Name)) r.Staged = r.Original;
        OnSelectedChanged(Selected);
    }

    [RelayCommand]
    private void ResetAll()
    {
        foreach (var r in Rows) r.Staged = r.Original;
        if (Selected != null) OnSelectedChanged(Selected);
        StatusLine = "All staged changes were reset to the values read from the EXE.";
    }

    [RelayCommand]
    private async Task DryRun()
    {
        var edits = StagedEdits();
        if (edits.Count == 0)
        {
            StatusLine = "No staged changes to validate.";
            return;
        }
        var theme = await State.ReadThemeAsync();
        if (theme == null) return;
        var have = new HashSet<string>(theme.Colors.Select(c => c.Name), StringComparer.OrdinalIgnoreCase);
        var missing = edits.Keys.Where(k => !have.Contains(k)).ToList();
        if (missing.Count == 0)
        {
            StatusLine = $"Dry run passed — all {edits.Count} staged tokens exist in the player palette. " +
                         "Nothing has been written yet.";
            State.Ok("Color Studio", $"Dry run passed for {edits.Count} tokens.");
        }
        else
        {
            StatusLine = "Dry run found tokens that are not in this palette: " + string.Join(", ", missing);
            State.Warn("Color Studio", "Dry run: " + string.Join(", ", missing) + " not in palette");
        }
    }

    [RelayCommand]
    private async Task Apply()
    {
        if (State.Install == null)
        {
            StatusLine = "No player detected.";
            return;
        }
        var edits = StagedEdits();
        if (edits.Count == 0)
        {
            StatusLine = "No staged changes — adjust a token first.";
            return;
        }
        IsLoading = true;
        StatusLine = $"Applying {edits.Count} tokens… approve the Windows prompt if it appears.";
        try
        {
            var r = await State.Engine.RunAsync("engine.theme",
                new { op = "apply", exe = State.Install.Exe, colors = edits }, TimeSpan.FromSeconds(300));
            if (!r.Ok)
            {
                StatusLine = r.Err;
                State.Error("Color Studio", r.Err);
                return;
            }
            var applied = NativeEngine.Parse<ThemeApplyResult>(r.Out);
            State.Ok("Color Studio", applied?.Msg ?? $"Theme written ({edits.Count} tokens).");
            await RefreshInExeAsync();
            StatusLine = (applied?.Msg ?? "Theme applied.") + " In-EXE values were re-read from the player.";
        }
        catch (Exception ex)
        {
            StatusLine = ex.Message;
        }
        finally
        {
            IsLoading = false;
            RefreshCounts();
        }
    }

    private async Task RefreshInExeAsync()
    {
        var r = await State.Engine.RunAsync("engine.theme",
            new { op = "read", exe = State.Install!.Exe }, TimeSpan.FromSeconds(180));
        if (!r.Ok) return;
        var theme = NativeEngine.Parse<ThemeReadResult>(r.Out);
        if (theme == null) return;
        if (theme.Colors.Count == Rows.Count)
        {
            for (int i = 0; i < Rows.Count; i++)
                Rows[i].InExe = theme.Colors[i].Value;
        }
        if (Selected != null) OnSelectedChanged(Selected);
    }

    private Dictionary<string, string> StagedEdits()
    {
        var edits = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        foreach (var r in Rows)
        {
            if (!r.IsModified) continue;
            if (edits.ContainsKey(r.Name)) continue;
            edits[r.Name] = r.Staged;
        }
        return edits;
    }

    private void RefreshCounts()
    {
        int modified = Rows.Count(r => r.IsModified);
        Dirty = modified > 0;
        ModifiedLabel = modified == 0
            ? "No staged changes"
            : $"{modified} staged token{(modified == 1 ? "" : "s")}";
    }

    // ---------------------------------------------------------------- color utils
    public static bool SameColor(string a, string b) =>
        string.Equals(Normalize8(a), Normalize8(b), StringComparison.OrdinalIgnoreCase);

    public static string Normalize8(string hex)
    {
        if (!TryParseHex(hex, out var c, out _)) return hex?.ToUpperInvariant() ?? "";
        return $"#{c.A:X2}{c.R:X2}{c.G:X2}{c.B:X2}";
    }

    public static Color ToColor(string hex) =>
        TryParseHex(hex, out var c, out _) ? c : Color.FromRgb(0, 0, 0);

    public static bool TryParseHex(string? text, out Color color, out bool hasAlpha)
    {
        color = Colors.Black;
        hasAlpha = false;
        if (string.IsNullOrWhiteSpace(text)) return false;
        var s = text.Trim().TrimStart('#');
        if (s.Length == 3)
            s = new string(new[] { s[0], s[0], s[1], s[1], s[2], s[2] });
        if (s.Length == 6)
        {
            if (!uint.TryParse(s, NumberStyles.HexNumber, CultureInfo.InvariantCulture, out var v)) return false;
            color = Color.FromRgb((byte)(v >> 16), (byte)(v >> 8), (byte)v);
            return true;
        }
        if (s.Length == 8)
        {
            if (!uint.TryParse(s, NumberStyles.HexNumber, CultureInfo.InvariantCulture, out var v)) return false;
            color = Color.FromArgb((byte)(v >> 24), (byte)(v >> 16), (byte)(v >> 8), (byte)v);
            hasAlpha = true;
            return true;
        }
        return false;
    }

    private static string Format(Color c, bool isArgb) =>
        isArgb ? $"#{c.A:X2}{c.R:X2}{c.G:X2}{c.B:X2}" : $"#{c.R:X2}{c.G:X2}{c.B:X2}";

    public static string Shade(string hex, double p)
    {
        if (!TryParseHex(hex, out var c, out _)) return hex;
        int target = p >= 0 ? 255 : 0;
        double a = Math.Abs(p);
        byte Ch(byte v) => (byte)Math.Round(v + (target - v) * a);
        return $"#{Ch(c.R):X2}{Ch(c.G):X2}{Ch(c.B):X2}";
    }

    private static string CategoryOf(string name)
    {
        var n = name.ToLowerInvariant();
        if (n.StartsWith("primary")) return "Primary ramp";
        if (n.StartsWith("accent")) return "Accent";
        if (n.StartsWith("secondary")) return "Secondary";
        if (n.StartsWith("danger")) return "Danger";
        if (n.StartsWith("alternate")) return "Alternate";
        if (n.StartsWith("overlay") || n.StartsWith("overlay")) return "Overlays";
        if (n.Contains("gradient")) return "Gradients";
        if (n is "background" or "bordercolor" or "textcolor" or "subtextcolor" or "border" or "text")
            return "Structure";
        if (n is "notice" or "success" or "warning" or "error") return "Semantic";
        if (n is "black" or "white" or "transparent") return "Base";
        return "Chrome";
    }
}

public sealed class ThemeApplyResult
{
    [System.Text.Json.Serialization.JsonPropertyName("ok")] public bool Ok { get; set; }
    [System.Text.Json.Serialization.JsonPropertyName("changed")] public int Changed { get; set; }
    [System.Text.Json.Serialization.JsonPropertyName("msg")] public string Msg { get; set; } = "";
}
