using System.Collections.ObjectModel;
using System.Text.Json;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using ForgeX.Core;
using ForgeX.Core.Patchers;

namespace ForgeX.ViewModels;

public sealed partial class SkinsViewModel : PageViewModel
{
    public ObservableCollection<string> Bases { get; } = new(SkinEngine.AddonBase);
    public ObservableCollection<string> Motions { get; } = new(new[] { "none", "fade", "rise", "slide", "scale" });
    public ObservableCollection<string> IconStyles { get; } = new(new[] { "line", "rounded", "bold" });
    public ObservableCollection<string> PlanRows { get; } = new();
    public ObservableCollection<string> Missing { get; } = new();

    [ObservableProperty] private string _badge = "NO TARGET";
    [ObservableProperty] private string _statusText = "Detect the player to plan a skin.";
    [ObservableProperty] private string _packName = "Custom skin";
    [ObservableProperty] private string _base = "carbon";
    [ObservableProperty] private string _accent = "#d8faec";
    [ObservableProperty] private string _surface = "#101012";
    [ObservableProperty] private int _radius = 8;
    [ObservableProperty] private int _height = 32;
    [ObservableProperty] private int _padding = 12;
    [ObservableProperty] private string _motion = "fade";
    [ObservableProperty] private int _duration = 240;
    [ObservableProperty] private string _iconStyle = "line";
    [ObservableProperty] private bool _playerUi = true;
    [ObservableProperty] private string _coverageText = "Not planned yet.";
    [ObservableProperty] private string _missingText = "";
    [ObservableProperty] private string _opsText = "0 operations";
    [ObservableProperty] private bool _planOk;
    [ObservableProperty] private bool _hasPlan;
    [ObservableProperty] private string _applyLabel = "APPLY SKIN";
    [ObservableProperty] private string _elevationNote = "";

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(PreviewCommand))]
    [NotifyCanExecuteChangedFor(nameof(ApplyCommand))]
    [NotifyCanExecuteChangedFor(nameof(SaveCommand))]
    private bool _isBusy;

    public SkinsViewModel(AppState state) : base(state)
    {
        ElevationNote = NativeOps.IsAdmin
            ? "Running elevated — the engine writes every resource directly."
            : "Windows will ask for administrator rights once for the whole skin transaction " +
              "(the engine backs up and verifies each resource).";
        State.PropertyChanged += (_, e) =>
        {
            if (e.PropertyName == nameof(AppState.Install)) InvalidatePlan();
        };
    }

    protected override Task LoadAsync()
    {
        Badge = State.Install == null ? "NO TARGET" : State.Install.Name.ToUpperInvariant();
        StatusText = State.Install == null
            ? "No player detected. Detect an installation first."
            : "Pick geometry, motion and icon style, then plan the pack.";
        return Task.CompletedTask;
    }

    private SkinProfile BuildProfile() => new()
    {
        Name = PackName?.Trim() ?? "",
        Base = Base,
        Accent = Accent,
        Surface = Surface,
        Radius = Radius,
        Height = Height,
        Padding = Padding,
        Motion = Motion,
        Duration = Duration,
        IconStyle = IconStyle,
        PlayerUi = PlayerUi,
        Palette = new Dictionary<string, string>(),
        Tokens = new Dictionary<string, long>(),
        Icons = new List<SkinIcon>(),
    };

    public void LoadProfile(SkinProfile profile)
    {
        PackName = profile.Name;
        Base = SkinEngine.AddonBase.Contains(profile.Base) ? profile.Base : "carbon";
        Accent = profile.Accent;
        Surface = profile.Surface;
        Radius = profile.Radius;
        Height = profile.Height;
        Padding = profile.Padding;
        Motion = Motions.Contains(profile.Motion) ? profile.Motion : "fade";
        Duration = profile.Duration;
        IconStyle = IconStyles.Contains(profile.IconStyle) ? profile.IconStyle : "line";
        PlayerUi = profile.PlayerUi;
        InvalidatePlan();
        StatusText = $"Loaded “{profile.Name}”. Plan it to refresh coverage.";
    }

    private void InvalidatePlan()
    {
        HasPlan = false;
        PlanOk = false;
        PlanRows.Clear();
        Missing.Clear();
        OpsText = "0 operations";
        CoverageText = "Not planned yet.";
        MissingText = "";
    }

    private bool CanWork() => !IsBusy;

    [RelayCommand(CanExecute = nameof(CanWork))]
    private async Task Preview()
    {
        if (State.Install == null)
        {
            StatusText = "No player detected — nothing can be planned.";
            return;
        }
        IsBusy = true;
        StatusText = "Scanning RCC pools and compiling the pack…";
        try
        {
            var profile = BuildProfile();
            var valid = SkinEngine.Validate(profile);
            if (!valid.Ok)
            {
                StatusText = valid.Msg;
                InvalidatePlan();
                return;
            }
            var plan = await SkinEngine.BuildAsync(State.Engine, State.Install.Exe, profile);
            PlanRows.Clear();
            Missing.Clear();
            foreach (var row in plan.Rows) PlanRows.Add(row);
            foreach (var missing in plan.Missing) Missing.Add(missing);
            MissingText = plan.Missing.Count == 0
                ? "All required player components and core glyphs are present in this EXE."
                : "Missing: " + string.Join(", ", plan.Missing);
            PlanOk = plan.Ok;
            HasPlan = true;
            OpsText = $"{plan.Ops.Count} operations";
            CoverageText = plan.Ok
                ? $"{plan.Ops.Count} resources prepared for this EXE."
                : "Plan refused — no writes are possible from this pack.";
            StatusText = plan.Msg;
        }
        finally
        {
            IsBusy = false;
        }
    }

    private bool CanSave() => !IsBusy && !string.IsNullOrWhiteSpace(PackName);

    [RelayCommand(CanExecute = nameof(CanSave))]
    private void Save()
    {
        var profile = BuildProfile();
        var store = new CollectionStore();
        var saved = store.Save(profile, out var message);
        StatusText = message;
        if (saved) State.Ok("Skins", message);
        else State.Error("Skins", message);
    }

    private bool CanApply() => !IsBusy && State.Install != null;

    [RelayCommand(CanExecute = nameof(CanApply))]
    private async Task Apply()
    {
        if (State.Install == null) return;
        if (NativeMethods.IsProcessRunning(Path.GetFileNameWithoutExtension(State.Install.ExeName)))
        {
            StatusText = "Close the emulator first: its RCC pools are locked while it runs.";
            State.Error("Skins", StatusText);
            return;
        }
        var profile = BuildProfile();
        var valid = SkinEngine.Validate(profile);
        if (!valid.Ok) { StatusText = valid.Msg; return; }
        IsBusy = true;
        ApplyLabel = "WORKING…";
        StatusText = NativeOps.IsAdmin
            ? "Compiling and writing resources…"
            : "Waiting for administrator approval (single prompt for the whole skin)…";
        try
        {
            var job = new NativeJob
            {
                Op = "skin.apply",
                Exe = State.Install.Exe,
                Data = JsonSerializer.Serialize(profile),
            };
            var result = await NativeOps.RunAsync(job);
            StatusText = result.Msg;
            if (result.Ok) State.Ok("Skins", result.Msg);
            else State.Error("Skins", result.Msg);
            if (result.Ok) InvalidatePlan();
        }
        finally
        {
            ApplyLabel = "APPLY SKIN";
            IsBusy = false;
        }
    }

    [RelayCommand]
    private void Reset()
    {
        PackName = "Custom skin";
        Base = "carbon";
        Accent = "#d8faec";
        Surface = "#101012";
        Radius = 8;
        Height = 32;
        Padding = 12;
        Motion = "fade";
        Duration = 240;
        IconStyle = "line";
        PlayerUi = true;
        InvalidatePlan();
        StatusText = "Pack reset to the Carbon defaults.";
    }
}
