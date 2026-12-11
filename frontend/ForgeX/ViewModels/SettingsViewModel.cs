using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using ForgeX.Auth;
using ForgeX.Core;

namespace ForgeX.ViewModels;

public sealed partial class SettingsViewModel : PageViewModel
{
    private readonly DiscordAuthService _auth;
    private readonly SettingsStore _settings;

    public SettingsViewModel(AppState state, DiscordAuthService auth, SettingsStore settings) : base(state)
    {
        _auth = auth;
        _settings = settings;
    }

    public string EngineLocation => State.Engine.Location;
    public string AuthSource => _auth.Config.SourceFile;
    public string RedirectUri => _auth.Config.RedirectUri;
    public string SessionPath => System.IO.Path.Combine(NativeMethods.LocalAppData, "BSICustomizer", "forge-session.bin");
    public string DataFolder => System.IO.Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "ForgeX");
    public string UserLine => _auth.Authed ? $"{_auth.UserName} · {_auth.UserTier}" : "Signed out";

    public bool DecorativeMotion
    {
        get => _settings.Current.DecorativeMotion;
        set
        {
            if (_settings.Current.DecorativeMotion == value) return;
            _settings.Current.DecorativeMotion = value;
            _settings.Save();
            OnPropertyChanged();
            OnPropertyChanged(nameof(SnowfallHint));
            Motion.NotifyPreferencesChanged();
        }
    }

    public IReadOnlyList<ThemeOption> Themes => ThemeService.Themes;

    public ThemeOption CurrentTheme
    {
        get => ThemeService.Themes.FirstOrDefault(t => t.Key == ThemeService.CurrentKey) ?? ThemeService.Themes[0];
        set
        {
            if (value == null || value.Key == ThemeService.CurrentKey) return;
            _settings.Current.Theme = value.Key;
            _settings.Save();
            ThemeService.Apply(value.Key);
            OnPropertyChanged();
            OnPropertyChanged(nameof(ThemeName));
        }
    }

    public string ThemeName => ThemeService.NameOf(ThemeService.CurrentKey);

    public bool Snowfall
    {
        get => _settings.Current.Snowfall;
        set
        {
            if (_settings.Current.Snowfall == value) return;
            _settings.Current.Snowfall = value;
            _settings.Save();
            OnPropertyChanged();
            OnPropertyChanged(nameof(SnowfallHint));
            Motion.NotifyPreferencesChanged();
        }
    }

    public string SnowfallHint => Motion.Snowfall
        ? "Snow drifts behind the glass in the active theme's tint. Turn off to keep the backdrop still."
        : "Snowfall is off or decorative motion is disabled (Windows reduced-motion or the switch above).";

    public string MotionHint => Motion.SystemAllows
        ? "Ambient bands, entrance transitions and page motion. Short hover and press feedback stays for affordance."
        : "Windows reduced-motion is active — decorative animation stays disabled regardless of this switch.";

    [ObservableProperty] private string _statusLine = "";

    [RelayCommand]
    private void OpenEngineFolder()
    {
        var dir = State.Engine.ExePath != null ? System.IO.Path.GetDirectoryName(State.Engine.ExePath) : null;
        if (dir != null) NativeMethods.OpenFolder(dir);
    }

    [RelayCommand]
    private void OpenDataFolder() => NativeMethods.OpenFolder(DataFolder);

    [RelayCommand]
    private void OpenBackups() =>
        NativeMethods.OpenFolder(System.IO.Path.Combine(NativeMethods.LocalAppData, "BSICustomizer", "backups"));

    [RelayCommand]
    private void CopyRedirect()
    {
        try { System.Windows.Clipboard.SetText(RedirectUri); StatusLine = "Redirect URI copied."; }
        catch { }
    }

    [RelayCommand]
    private void ForgetSession()
    {
        _auth.Forget();
        StatusLine = "Saved Discord session removed from this machine.";
        OnPropertyChanged(nameof(UserLine));
    }

    [RelayCommand]
    private void SignOut()
    {
        _auth.SignOut();
        StatusLine = "Signed out.";
        OnPropertyChanged(nameof(UserLine));
    }
}
