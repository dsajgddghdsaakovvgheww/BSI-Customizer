using System.Collections.ObjectModel;
using System.Text.Json;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using ForgeX.Core;
using ForgeX.Core.Patchers;
using ForgeX.Models;

namespace ForgeX.ViewModels;

public sealed partial class AppearanceTokenItem : ObservableObject
{
    public string Resource { get; init; } = "";
    public string Path { get; init; } = "";
    public string Label { get; init; } = "";
    public string Group { get; init; } = "";
    public int Minimum { get; init; }
    public int Maximum { get; init; }

    [ObservableProperty] private int _original;
    [ObservableProperty] private int _value;

    public bool IsDirty => Value != Original;

    partial void OnValueChanged(int value)
    {
        if (value < Minimum) Value = Minimum;
        else if (value > Maximum) Value = Maximum;
        OnPropertyChanged(nameof(IsDirty));
    }

    partial void OnOriginalChanged(int value) => OnPropertyChanged(nameof(IsDirty));
}

public sealed class AppearanceGroup
{
    public string Name { get; init; } = "";
    public ObservableCollection<AppearanceTokenItem> Tokens { get; } = new();
}

public sealed partial class PlayerInterfaceViewModel : PageViewModel
{
    private const string ThemeResourceName = "UiThemeObject.qml";
    private const string PlayerResourceName = "plr.qml";

    public ObservableCollection<AppearanceGroup> Groups { get; } = new();
    public ObservableCollection<string> PreviewLines { get; } = new();

    [ObservableProperty] private string _badge = "NO TARGET";
    [ObservableProperty] private string _statusText = "Detect the player to inspect its QML design tokens.";
    [ObservableProperty] private string _summary = "No resources loaded.";
    [ObservableProperty] private string _themePath = "";
    [ObservableProperty] private string _playerPath = "";
    [ObservableProperty] private bool _hasTokens;
    [ObservableProperty] private bool _hasPreview;
    [ObservableProperty] private int _tokenCount;
    [ObservableProperty] private int _dirtyCount;
    [ObservableProperty] private string _applyLabel = "APPLY INTERFACE TOKENS";
    [ObservableProperty] private string _elevationNote = "";

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(ReloadCommand))]
    [NotifyCanExecuteChangedFor(nameof(PreviewCommand))]
    [NotifyCanExecuteChangedFor(nameof(ApplyCommand))]
    [NotifyCanExecuteChangedFor(nameof(ResetCommand))]
    private bool _isBusy;

    private readonly Dictionary<string, string> _texts = new(StringComparer.Ordinal);
    private readonly List<string> _resourceOrder = new();
    private string? _targetExe;

    public PlayerInterfaceViewModel(AppState state) : base(state)
    {
        ElevationNote = NativeOps.IsAdmin
            ? "Running elevated — the engine reads and rewrites the QML resources directly."
            : "Windows will ask for administrator rights once for the interface write " +
              "(the engine backs up and verifies each QML resource).";
        State.PropertyChanged += (_, e) =>
        {
            if (e.PropertyName != nameof(AppState.Install)) return;
            if (State.Install?.Exe != _targetExe)
            {
                _targetExe = State.Install?.Exe;
                if (Loaded) _ = LoadTokensAsync();
            }
        };
    }

    protected override Task LoadAsync() => LoadTokensAsync();

    private async Task LoadTokensAsync()
    {
        if (State.Install == null)
        {
            Badge = "NO TARGET";
            StatusText = "No player detected. Detect an installation first.";
            return;
        }
        if (!State.Engine.Available)
        {
            StatusText = "forge-shell.exe was not found — interface inspection is unavailable.";
            return;
        }
        var install = State.Install;
        _targetExe = install.Exe;
        Badge = install.Name.ToUpperInvariant();
        IsBusy = true;
        IsLoading = true;
        StatusText = "Scanning RCC pools for the player QML…";
        try
        {
            var scanResult = await State.Engine.RunAsync("engine.resources",
                new { op = "scan", exe = install.Exe }, TimeSpan.FromSeconds(180));
            if (!scanResult.Ok) { StatusText = scanResult.Err; return; }
            var scan = NativeEngine.Parse<ScanResult>(scanResult.Out);
            if (scan == null) { StatusText = "The resource scan could not be parsed."; return; }

            var theme = Pick(scan.Files, ThemeResourceName);
            var player = Pick(scan.Files, PlayerResourceName);
            if (theme == null || player == null)
            {
                StatusText = "The skin QML resources (UiThemeObject.qml / plr.qml) were not found in this EXE.";
                return;
            }
            ThemePath = theme.Path;
            PlayerPath = player.Path;
            _texts.Clear();
            _resourceOrder.Clear();
            foreach (var file in new[] { theme, player })
            {
                var read = await State.Engine.RunAsync("engine.resources",
                    new { op = "read", exe = install.Exe, arg = file.Path }, TimeSpan.FromSeconds(180));
                if (!read.Ok) { StatusText = $"Could not read {file.Path}: {read.Err}"; return; }
                var content = NativeEngine.Parse<ResourceReadResult>(read.Out);
                if (content?.Text == null) { StatusText = "No QML source is exposed for " + file.Path; return; }
                _texts[file.Path] = content.Text;
                _resourceOrder.Add(file.Path);
            }
            BuildGroups();
            StatusText = TokenCount == 0
                ? "No supported literal appearance tokens were found in these resources."
                : "Edit a token and preview; nothing is written until you apply.";
        }
        finally
        {
            IsBusy = false;
            IsLoading = false;
        }
    }

    private static ResourceEntry? Pick(List<ResourceEntry> files, string name) =>
        files.Where(f => f.Name == name)
            .OrderBy(f => f.Path.Count(c => c == '/'))
            .ThenBy(f => f.Path.Length)
            .FirstOrDefault();

    private void BuildGroups()
    {
        Groups.Clear();
        TokenCount = 0;
        DirtyCount = 0;
        var byGroup = new Dictionary<string, AppearanceGroup>(StringComparer.Ordinal);
        foreach (var resource in _resourceOrder)
        {
            if (!_texts.TryGetValue(resource, out var text)) continue;
            var scan = AppearanceCatalog.Scan(text, resource);
            if (!scan.Ok && scan.Tokens.Count == 0)
            {
                StatusText = $"{resource}: {scan.Error}";
                continue;
            }
            foreach (var token in scan.Tokens)
            {
                if (!byGroup.TryGetValue(token.Group, out var group))
                {
                    byGroup[token.Group] = group = new AppearanceGroup { Name = token.Group };
                    Groups.Add(group);
                }
                var item = new AppearanceTokenItem
                {
                    Resource = resource,
                    Path = token.Path,
                    Label = token.Label,
                    Group = token.Group,
                    Minimum = token.Minimum,
                    Maximum = token.Maximum,
                    Original = token.Value,
                    Value = token.Value,
                };
                item.PropertyChanged += (_, e) =>
                {
                    if (e.PropertyName == nameof(AppearanceTokenItem.Value)) RecountDirty();
                };
                group.Tokens.Add(item);
                TokenCount++;
            }
        }
        HasTokens = TokenCount > 0;
        Summary = HasTokens
            ? $"{TokenCount} editable tokens · {Groups.Count} groups · {Path.GetFileName(ThemePath)} + {Path.GetFileName(PlayerPath)}"
            : "No supported tokens were found.";
    }

    private void RecountDirty()
    {
        DirtyCount = Groups.SelectMany(g => g.Tokens).Count(t => t.IsDirty);
        ApplyCommand.NotifyCanExecuteChanged();
        PreviewCommand.NotifyCanExecuteChanged();
    }

    private bool CanReload() => !IsBusy;

    [RelayCommand(CanExecute = nameof(CanReload))]
    private Task Reload() => LoadTokensAsync();

    private List<AppearanceTokenItem> Dirty() =>
        Groups.SelectMany(g => g.Tokens).Where(t => t.IsDirty).ToList();

    private bool CanPreview() => !IsBusy && DirtyCount > 0;

    [RelayCommand(CanExecute = nameof(CanPreview))]
    private void Preview()
    {
        PreviewLines.Clear();
        var dirty = Dirty();
        var errors = new List<string>();
        foreach (var resource in _resourceOrder)
        {
            var edits = dirty.Where(t => t.Resource == resource)
                .Select(t => (t.Path, t.Value)).ToList();
            if (edits.Count == 0) continue;
            if (!_texts.TryGetValue(resource, out var text)) continue;
            var result = AppearanceCatalog.Apply(text, resource, edits, out var error);
            if (result == null) errors.Add($"{resource}: {error}");
        }
        foreach (var item in dirty)
            PreviewLines.Add($"{item.Group} · {item.Label}: {item.Original} → {item.Value}   [{item.Path}]");
        if (errors.Count > 0)
        {
            PreviewLines.Insert(0, "REFUSED — " + string.Join(" | ", errors));
            HasPreview = true;
            StatusText = "Preview refused: " + errors[0];
            return;
        }
        HasPreview = true;
        StatusText = $"Preview: {dirty.Count} token(s) rewrite cleanly and read back. Nothing has been written.";
    }

    private bool CanApply() => !IsBusy && DirtyCount > 0 && State.Install != null;

    [RelayCommand(CanExecute = nameof(CanApply))]
    private async Task Apply()
    {
        if (State.Install == null || IsBusy) return;
        if (NativeMethods.IsProcessRunning(Path.GetFileNameWithoutExtension(State.Install.ExeName)))
        {
            StatusText = "Close the emulator first: its RCC pools are locked while it runs.";
            State.Error("Interface", StatusText);
            return;
        }
        var dirty = Dirty();
        if (dirty.Count == 0) return;

        var items = new List<object>();
        foreach (var resource in _resourceOrder)
        {
            var edits = dirty.Where(t => t.Resource == resource)
                .Select(t => new { path = t.Path, value = t.Value }).ToList();
            if (edits.Count > 0) items.Add(new { resource, edits });
        }
        IsBusy = true;
        ApplyLabel = "WORKING…";
        StatusText = NativeOps.IsAdmin
            ? "Rewriting QML tokens…"
            : "Waiting for administrator approval…";
        try
        {
            var job = new NativeJob
            {
                Op = "appearance.apply",
                Exe = State.Install.Exe,
                Data = JsonSerializer.Serialize(new { items }),
            };
            var result = await NativeOps.RunAsync(job);
            StatusText = result.Msg;
            if (result.Ok)
            {
                State.Ok("Interface", result.Msg);
                PreviewLines.Clear();
                HasPreview = false;
                await LoadTokensAsync();
            }
            else State.Error("Interface", result.Msg);
        }
        finally
        {
            ApplyLabel = "APPLY INTERFACE TOKENS";
            IsBusy = false;
        }
    }

    private bool CanReset() => !IsBusy && DirtyCount > 0;

    [RelayCommand(CanExecute = nameof(CanReset))]
    private void Reset()
    {
        foreach (var item in Groups.SelectMany(g => g.Tokens)) item.Value = item.Original;
        RecountDirty();
        StatusText = "Pending edits cleared.";
    }
}
