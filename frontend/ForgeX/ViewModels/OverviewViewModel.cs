using System.Collections.ObjectModel;
using System.Security.Principal;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using ForgeX.Auth;
using ForgeX.Core;
using ForgeX.Models;

namespace ForgeX.ViewModels;

public sealed record StatusRow(string Name, string Detail, string Tone);

public sealed partial class OverviewViewModel : PageViewModel
{
    private readonly Action<string> _navigate;
    private readonly DiscordAuthService _auth;

    [ObservableProperty] private bool _hasTarget;
    [ObservableProperty] private string _targetName = "No player detected";
    [ObservableProperty] private string _targetPath = "Scan for BlueStacks 5 / MSI App Player installations.";
    [ObservableProperty] private string _targetVersion = "—";
    [ObservableProperty] private string _targetQt = "—";
    [ObservableProperty] private string _targetProcess = "—";
    [ObservableProperty] private string _resourceCountLabel = "—";
    [ObservableProperty] private string _poolSummary = "Not scanned in this session.";
    [ObservableProperty] private string _tokenCountLabel = "—";
    [ObservableProperty] private string _authLabel = "Not authenticated";
    [ObservableProperty] private string _elevationLabel = "Standard user";

    public ObservableCollection<StatusRow> EngineStatuses { get; } = new();
    public ObservableCollection<LogEntry> Recent { get; } = new();

    public OverviewViewModel(AppState state, Action<string> navigate, DiscordAuthService auth) : base(state)
    {
        _navigate = navigate;
        _auth = auth;
    }

    public bool IsAdmin
    {
        get
        {
            try
            {
                using var id = WindowsIdentity.GetCurrent();
                return new WindowsPrincipal(id).IsInRole(WindowsBuiltInRole.Administrator);
            }
            catch { return false; }
        }
    }

    protected override async Task LoadAsync()
    {
        if (!State.Installs.Any()) await State.RefreshInstallsAsync();
        Refresh();
    }

    public void Refresh()
    {
        var inst = State.Install;
        HasTarget = inst != null;
        if (inst != null)
        {
            TargetName = inst.Name;
            TargetPath = inst.Exe;
            TargetVersion = NativeMethods.FileVersionOf(inst.Exe) is { Length: > 0 } v ? "v" + v : "version unavailable";
            TargetQt = inst.QtLabel;
            State.RefreshPlayerState();
            TargetProcess = State.PlayerRunning ? "Running" : "Not running";
        }
        else
        {
            TargetName = "No player detected";
            TargetPath = "BlueStacks 5 and MSI App Player are probed through the native engine.";
            TargetVersion = "—";
            TargetQt = "—";
            TargetProcess = "—";
        }

        ResourceCountLabel = State.ResourceTotal > 0 ? State.ResourceTotal.ToString() : "—";
        TokenCountLabel = State.TokenCount > 0 ? State.TokenCount.ToString() : "—";
        AuthLabel = _auth.Authed ? $"{_auth.UserName} · {_auth.UserTier}" : "Not authenticated";
        ElevationLabel = IsAdmin ? "Elevated" : "Standard user · UAC on demand";

        EngineStatuses.Clear();
        EngineStatuses.Add(new("RCC engine", State.Engine.Available ? "forge-shell.exe ready" : "engine host not found",
            State.Engine.Available ? "ok" : "bad"));
        EngineStatuses.Add(new("Theme engine", State.Engine.Available ? "UiThemeObject.qml reader/writer" : "unavailable",
            State.Engine.Available ? "ok" : "bad"));
        EngineStatuses.Add(new("Patching engine", inst != null ? "target writable through UAC" : "waiting for a target",
            inst != null ? "ok" : "warn"));
        EngineStatuses.Add(new("Authentication", _auth.Authed ? $"{_auth.UserTier} session" : "signed out",
            _auth.Authed ? "ok" : "warn"));
        EngineStatuses.Add(new("Elevation", IsAdmin ? "administrator" : "per-operation UAC", "muted"));

        Recent.Clear();
        foreach (var e in State.Log.Take(8)) Recent.Add(e);
        OnPropertyChanged(nameof(IsAdmin));
    }

    [RelayCommand]
    private async Task Scan()
    {
        var scan = await State.ScanResourcesAsync();
        if (scan != null)
        {
            ResourceCountLabel = scan.Total.ToString();
            PoolSummary = string.Join("  ·  ",
                scan.Pools.Select((p, i) => $"Pool {i + 1}: {p.Files} files (rcc v{p.Version})"));
        }
        Refresh();
    }

    [RelayCommand]
    private async Task Verify()
    {
        IsLoading = true;
        try
        {
            await State.RefreshInstallsAsync();
            var inst = State.Install;
            if (inst == null)
            {
                State.Warn("Verify", "No player installation to verify.");
                return;
            }
            var missing = new List<string>();
            if (!File.Exists(inst.Exe)) missing.Add("HD-Player.exe");
            if (!string.IsNullOrEmpty(inst.NativeDll) && !File.Exists(inst.NativeDll)) missing.Add("HD-Opengl-Native.dll");
            if (!string.IsNullOrEmpty(inst.Conf) && !File.Exists(inst.Conf)) missing.Add("bluestacks.conf");
            if (missing.Count == 0)
                State.Ok("Verify", $"Installation looks intact — {inst.Name}, {NativeMethods.FileVersionOf(inst.Exe)}.");
            else
                State.Error("Verify", "Missing files: " + string.Join(", ", missing));
        }
        finally
        {
            IsLoading = false;
            Refresh();
        }
    }

    [RelayCommand]
    private void OpenColorStudio() => _navigate("colors");

    [RelayCommand]
    private void OpenResources() => _navigate("resources");
}
