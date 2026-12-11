using System.Collections.ObjectModel;
using System.ComponentModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using ForgeX.Auth;
using ForgeX.Core;

namespace ForgeX.ViewModels;

public sealed partial class MainViewModel : ObservableObject
{
    public AppState State { get; }
    public DiscordAuthService Auth { get; }
    public SettingsStore Settings { get; }
    public GateViewModel Gate { get; }

    public ObservableCollection<NavSection> Sections { get; } = new();

    [ObservableProperty] private NavItem? _currentNav;
    [ObservableProperty] private object? _currentPage;
    [ObservableProperty] private bool _sidebarCollapsed;
    [ObservableProperty] private bool _logOpen;
    [ObservableProperty] private string _breadcrumbSection = "Workspace";

    public OverviewViewModel OverviewPage { get; }
    public ColorStudioViewModel ColorPage { get; }
    public ResourceExplorerViewModel ResourcePage { get; }

    private readonly Dictionary<string, NavItem> _byKey = new();

    public MainViewModel(AppState state, DiscordAuthService auth, SettingsStore settings)
    {
        State = state;
        Auth = auth;
        Settings = settings;
        Gate = new GateViewModel(auth, state);

        OverviewPage = new OverviewViewModel(state, NavigateTo, auth);
        ColorPage = new ColorStudioViewModel(state);
        ResourcePage = new ResourceExplorerViewModel(state);
        var presence = new PresenceViewModel(state);
        var boot = new BootExperienceViewModel(state);
        var recovery = new RecoveryViewModel(state);
        var performance = new PerformanceViewModel(state);
        var settingsPage = new SettingsViewModel(state, auth, settings);
        var logsPage = new LogsViewModel(state);
        var aboutPage = new AboutViewModel(state, auth);
        var integrityPage = new IntegrityViewModel(state);
        var debloatPage = new DebloatViewModel(state);

        var workspace = new NavSection { Title = "WORKSPACE" };
        Add(workspace, "overview", "Overview", "Target, engine status and recent operations at a glance.", "\uE80F", OverviewPage);
        Add(workspace, "colors", "Color Studio", "Edit the player's UiThemeObject.qml palette with ARGB precision.", "\uE790", ColorPage);
        Add(workspace, "resources", "Resource Explorer", "Browse, read and patch the RCC resource pools inside HD-Player.exe.", "\uE8B7", ResourcePage);

        var patching = new NavSection { Title = "PATCHING" };
        Add(patching, "performance", "Performance", "Detected player binaries and graphics DLLs.", "\uE9D9", performance);
        Add(patching, "player", "Player Interface", "Interface-level patching.", "\uE7FC",
            new PlaceholderViewModel("Player Interface",
                "Layout and widget-level player interface patches.",
                "The current native engine exposes resource editing (Phase: Resource Explorer) which can already " +
                "adjust QML used by the interface. No dedicated interface patch operation exists yet.",
                new[] { "Theme palette patching (real, available in Color Studio)" },
                new[] { "Widget layout presets", "Icon and branding replacement", "Interface density presets" }));
        Add(patching, "boot", "Boot Experience", "Sleep screen wallpaper, live boot video and ad removal.", "\uE7E8", boot);
        Add(patching, "dll", "DLL Patcher", "Native DLL patch tooling.", "\uE943",
            new PlaceholderViewModel("DLL Patcher",
                "Binary patching for the player's native DLLs.",
                "DLL patch definitions are not wired into this engine build. FPS DLL detection is available on the " +
                "Performance page.",
                new[] { "Detected graphics/FPS DLLs (Performance page)" },
                new[] { "Named patch library", "Signature scanning", "Patch rollback" }));
        Add(patching, "presence", "Discord Presence", "Rewrite the player's Discord app ID (RPC ID).", "\uE8BD", presence);

        var tools = new NavSection { Title = "TOOLS" };
        Add(tools, "integrity", "Integrity", "Verify and bypass the player's disk-integrity check.", "\uE72E", integrityPage);
        Add(tools, "debloat", "Debloat & Android", "Ads, telemetry, cloud, ADB, high-FPS, hosts and GPU switches.", "\uE74D", debloatPage);
        Add(tools, "skins", "Skins", "Publish and install player skins.", "\uE771",
            new PlaceholderViewModel("Skins",
                "Skin packages that bundle palette and resource patches.",
                "Skin packaging is designed but not implemented in the native engine yet.",
                new[] { "Palette presets (Color Studio)" },
                new[] { "Skin bundle format", "Import / export", "Community gallery" }));
        Add(tools, "collection", "Collection", "Saved patches and presets.", "\uE8F1",
            new PlaceholderViewModel("Collection",
                "Saved theme presets and patch sets.",
                "Presets live in Color Studio today. A standalone collection library is planned.",
                new[] { "Theme presets (Color Studio)" },
                new[] { "Named collections", "Import / export", "Sharing" }));
        Add(tools, "recovery", "Recovery", "Backups and restore points.", "\uE777", recovery);

        var system = new NavSection { Title = "SYSTEM" };
        Add(system, "settings", "Settings", "Engine location, session and workspace preferences.", "\uE713", settingsPage);
        Add(system, "logs", "Logs", "Every operation this session, straight from the engine.", "\uE7C3", logsPage);
        Add(system, "about", "About", "Build information and backend contract.", "\uE946", aboutPage);

        Sections.Add(workspace);
        Sections.Add(patching);
        Sections.Add(tools);
        Sections.Add(system);

        SidebarCollapsed = settings.Current.SidebarCollapsed;
        var start = _byKey.TryGetValue(settings.Current.LastPage, out var saved) ? saved : _byKey["overview"];
        Navigate(start);

        Auth.PropertyChanged += OnAuthChanged;
        State.PropertyChanged += OnStateChanged;
    }

    private void OnStateChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName != nameof(AppState.Install)) return;
        OnPropertyChanged(nameof(HasTarget));
        OnPropertyChanged(nameof(TargetShort));
    }

    private void Add(NavSection section, string key, string title, string desc, string icon, object page, string? badge = null)
    {
        var item = new NavItem { Key = key, Title = title, Description = desc, Icon = icon, Page = page, Badge = badge };
        section.Items.Add(item);
        _byKey[key] = item;
    }

    private void NavigateTo(string key)
    {
        if (_byKey.TryGetValue(key, out var item)) Navigate(item);
    }

    [RelayCommand]
    private void Navigate(NavItem? item)
    {
        if (item == null) return;
        foreach (var s in Sections)
            foreach (var i in s.Items)
                i.IsSelected = ReferenceEquals(i, item);
        CurrentNav = item;
        CurrentPage = item.Page;
        BreadcrumbSection = Sections.First(s => s.Items.Contains(item)).Title;
        Settings.Current.LastPage = item.Key;
        if (item.Page is IActivatable a) _ = a.ActivateAsync();
    }

    [RelayCommand]
    private void ToggleSidebar()
    {
        SidebarCollapsed = !SidebarCollapsed;
        Settings.Current.SidebarCollapsed = SidebarCollapsed;
        Settings.Save();
    }

    [RelayCommand]
    private void ToggleLog() => LogOpen = !LogOpen;

    private async void OnAuthChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName != nameof(DiscordAuthService.Authed)) return;
        if (Auth.Authed)
        {
            await State.RefreshInstallsAsync();
            if (CurrentNav == null) Navigate(_byKey["overview"]);
        }
    }

    public bool PreviewAllowed { get; set; }

    public bool EngineOnline => State.Engine.Available;
    public string EngineShort => EngineOnline ? "ENGINE ONLINE" : "ENGINE OFFLINE";
    public bool HasTarget => State.Install != null;
    public string TargetShort => State.Install == null ? "NO TARGET" : State.Install.Name.ToUpperInvariant();
    public string WindowTitle => "FORGE X — BSI CUSTOMIZER";
}
