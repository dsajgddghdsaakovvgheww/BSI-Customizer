using System.Collections.ObjectModel;
using System.Text.Json;
using System.Windows;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using ForgeX.Boot;
using ForgeX.Core;
using Microsoft.Win32;

namespace ForgeX.ViewModels;

public sealed partial class BootProfileChip : ObservableObject
{
    public string Key { get; }
    public string Label { get; }

    [ObservableProperty] private bool _isOn;

    public BootProfileChip(string key, string label)
    {
        Key = key;
        Label = label;
    }
}

public sealed class BootLogLine
{
    public string Time { get; init; } = "";
    public string Level { get; init; } = "info";
    public string Text { get; init; } = "";
}

public sealed partial class BootExperienceViewModel : PageViewModel
{
    [ObservableProperty] private string _badge = "MSI";
    [ObservableProperty] private string _exePath = "Not detected";
    [ObservableProperty] private bool _exeFound;
    [ObservableProperty] private string _versionText = "—";
    [ObservableProperty] private string _modeText = "Detect the player to see which boot screen it uses.";
    [ObservableProperty] private string _modeShort = "NO TARGET";
    [ObservableProperty] private string _profileName = "MSI App Player";
    [ObservableProperty] private string _adsLabel = "BOOT ADS: KEPT";
    [ObservableProperty] private string _statusText = "Choose a wallpaper option, then press PATCH.";
    [ObservableProperty] private bool _useImage;
    [ObservableProperty] private string _imagePath = "";
    [ObservableProperty] private string _imageName = "No file selected";
    [ObservableProperty] private bool _useVideo;
    [ObservableProperty] private string _videoPath = "";
    [ObservableProperty] private string _videoName = "No file selected";
    [ObservableProperty] private bool _hasResult;
    [ObservableProperty] private string _busyLabel = "PATCH BOOT SCREEN";
    [ObservableProperty] private string _elevationNote = "";

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(PatchCommand))]
    [NotifyCanExecuteChangedFor(nameof(RestoreCommand))]
    private bool _isBusy;

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(RestoreCommand))]
    private bool _restoreAvailable;

    public ObservableCollection<BootLogLine> Logs { get; } = new();
    public ObservableCollection<BootProfileChip> Profiles { get; } = new();
    public ObservableCollection<string> ResultChips { get; } = new();

    private sealed class BootConfig
    {
        public string? Profile { get; set; }
        public string? ExeMsi { get; set; }
        public string? ExeNxt { get; set; }
    }

    private BootConfig _cfg = new();
    private string _profileKey = "msi";
    private string? _sessionExe;
    private string? _resolvedExe;
    private readonly Dictionary<string, (long Length, DateTime Stamp, (int, int, int, int)? Ver, string Mode)> _versionCache = new();

    public BootExperienceViewModel(AppState state) : base(state)
    {
        _cfg = LoadConfig();
        _profileKey = BootPatcher.Profile(_cfg.Profile ?? "")?.Key ?? "msi";

        Profiles.Add(new BootProfileChip("msi", "MSI"));
        Profiles.Add(new BootProfileChip("nxt", "BlueStacks"));
        ApplyProfileVisuals();
        ElevationNote = BootElevation.IsAdmin
            ? "Running elevated — writes go straight to Program Files."
            : "Windows will ask for administrator rights when PATCH writes to Program Files.";

        Log("Choose a wallpaper option, then press PATCH.", "dim");
        Log("Backend: native exe patcher — same qrc/QML edits, .bak baseline and cache clearing as the script.", "dim");

        State.PropertyChanged += (_, e) =>
        {
            if (e.PropertyName == nameof(AppState.Install) && Loaded && !ExeFound && !IsBusy)
                _ = DetectAsync();
        };
    }

    protected override Task LoadAsync() => DetectAsync();

    private BootProfile CurrentProfile => BootPatcher.Profile(_profileKey) ?? BootPatcher.Msi;

    // --------------------------------------------------------------- detect

    [RelayCommand]
    public async Task DetectAsync()
    {
        if (IsBusy) return;
        IsLoading = true;
        try
        {
            _cfg = LoadConfig();
            if (BootPatcher.Profile(_cfg.Profile ?? "") is { } configured)
                _profileKey = configured.Key;
            else
                _profileKey = FirstInstalledKey();
            ApplyProfileVisuals();

            var exe = ResolveExe(CurrentProfile);
            if (exe == null)
            {
                _resolvedExe = null;
                ExeFound = false;
                ExePath = "Not detected";
                VersionText = "—";
                ModeShort = "NO TARGET";
                ModeText = $"HD-Player.exe was not found for the {CurrentProfile.Name} profile.";
                Badge = CurrentProfile.Short;
                RestoreAvailable = false;
                StatusText = "Select HD-Player.exe (Program Files\\" + CurrentProfile.Dirs[0] + ") to continue.";
                Log($"{CurrentProfile.Name}: HD-Player.exe not found in Program Files\\{CurrentProfile.Dirs[0]} " +
                    "(you can select it on PATCH).", "dim");
                return;
            }

            _resolvedExe = exe;
            ExeFound = true;
            ExePath = exe;
            RestoreAvailable = File.Exists(exe + ".bak");
            StatusText = "Ready — choose your wallpaper options.";
            Log($"{CurrentProfile.Name}: {exe}", "ok");

            var (ver, mode) = await Task.Run(() => ReadVersionMode(exe));
            VersionText = BootPatcher.FormatVersion(ver);
            if (ver is { } v)
                Badge = $"{CurrentProfile.Short} {v.Item1}.{v.Item2}.{v.Item3}";
            else
                Badge = CurrentProfile.Short;

            ModeShort = mode == "modern" ? "QT6 · LIVE" : "QT5 · CLASSIC";
            if (ver == null)
            {
                ModeText = mode == "modern"
                    ? "Version resource not readable — detected as 5.22+ (no precompiled boot unit in the EXE)."
                    : "Version resource not readable — detected as classic (Qt 5.15 qv4cdata units present).";
                Log("Version not readable — mode detected from the EXE.", "warn");
            }
            else if (mode == "modern")
            {
                ModeText = "5.22+ Qt 6 boot screen — live wallpaper is supported and the boot item is rebuilt from the checked template.";
                Log($"Version {VersionText}  ->  live wallpaper function available (5.22+)", "ok");
            }
            else
            {
                ModeText = "Below 5.22 — classic Qt 5.15 boot screen. The overlay and the precompiled unit are patched in place.";
                Log($"Version {VersionText}  ->  classic profile (below 5.22)", "ok");
            }
        }
        catch (Exception ex)
        {
            Log($"Detection failed: {ex.GetType().Name}: {ex.Message}", "err");
            StatusText = "Detection failed.";
        }
        finally
        {
            IsLoading = false;
        }
    }

    private ((int, int, int, int)? Ver, string Mode) ReadVersionMode(string exe)
    {
        try
        {
            var info = new FileInfo(exe);
            if (_versionCache.TryGetValue(exe, out var cached) &&
                cached.Length == info.Length && cached.Stamp == info.LastWriteTimeUtc)
                return (cached.Ver, cached.Mode);

            var bytes = File.ReadAllBytes(exe);
            var ver = BootPatcher.VersionFromBytes(bytes);
            var mode = BootPatcher.DetectMode(bytes, ver);
            _versionCache[exe] = (info.Length, info.LastWriteTimeUtc, ver, mode);
            return (ver, mode);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            return (null, "modern");
        }
    }

    private string FirstInstalledKey()
    {
        foreach (var p in BootPatcher.ProfileOrder)
        {
            if (ResolveExe(p, probeOnly: true) != null) return p.Key;
        }
        return "msi";
    }

    private string? ResolveExe(BootProfile profile, bool probeOnly = false)
    {
        if (!probeOnly && !string.IsNullOrEmpty(_sessionExe) && File.Exists(_sessionExe))
            return _sessionExe;
        var saved = profile.Key == "msi" ? _cfg.ExeMsi : _cfg.ExeNxt;
        if (!string.IsNullOrEmpty(saved) && File.Exists(saved)) return saved;
        var engine = State.Install?.Exe;
        if (!string.IsNullOrEmpty(engine) && File.Exists(engine) && MatchesProfile(engine, profile))
            return engine;
        foreach (var candidate in BootPatcher.ProgramFilesCandidates(profile))
            if (File.Exists(candidate)) return candidate;
        return null;
    }

    private static bool MatchesProfile(string exe, BootProfile profile)
    {
        var dir = Path.GetFileName(Path.GetDirectoryName(exe) ?? "");
        return profile.Dirs.Any(d => string.Equals(dir, d, StringComparison.OrdinalIgnoreCase));
    }

    private void ApplyProfileVisuals()
    {
        var p = CurrentProfile;
        ProfileName = p.Name;
        AdsLabel = p.Ads ? "BOOT ADS: REMOVED" : "BOOT ADS: KEPT";
        foreach (var chip in Profiles) chip.IsOn = chip.Key == p.Key;
    }

    // -------------------------------------------------------------- profile

    [RelayCommand]
    private async Task SwitchProfile(string? key)
    {
        if (IsBusy || string.IsNullOrEmpty(key)) return;
        var profile = BootPatcher.Profile(key);
        if (profile == null || profile.Key == _profileKey) return;
        _profileKey = profile.Key;
        _sessionExe = null;
        _cfg.Profile = profile.Key;
        SaveConfig();
        ApplyProfileVisuals();
        Log("Profile: " + profile.Name, "dim");
        await DetectAsync();
    }

    // --------------------------------------------------------------- browse

    [RelayCommand]
    private void BrowseImage()
    {
        var all = string.Join(";", BootPatcher.ImageExts.Select(e => "*" + e));
        var dlg = new OpenFileDialog
        {
            Title = "Choose the boot wallpaper image",
            Filter = $"Images ({all})|{all}|All files (*.*)|*.*"
        };
        if (dlg.ShowDialog() == true)
        {
            ImagePath = dlg.FileName;
            ImageName = Path.GetFileName(dlg.FileName);
            UseImage = true;
            StatusText = "Wallpaper image selected.";
        }
    }

    [RelayCommand]
    private void BrowseVideo()
    {
        var all = string.Join(";", BootPatcher.VideoExts.Select(e => "*" + e));
        var dlg = new OpenFileDialog
        {
            Title = "Choose the live wallpaper video",
            Filter = $"Videos ({all})|{all}|All files (*.*)|*.*"
        };
        if (dlg.ShowDialog() == true)
        {
            VideoPath = dlg.FileName;
            VideoName = Path.GetFileName(dlg.FileName);
            UseVideo = true;
            StatusText = "Live wallpaper video selected.";
        }
    }

    [RelayCommand]
    private async Task SelectExe()
    {
        if (IsBusy) return;
        var dlg = new OpenFileDialog
        {
            Title = "Select HD-Player.exe",
            Filter = "HD-Player.exe|HD-Player.exe|Executables (*.exe)|*.exe|All files (*.*)|*.*"
        };
        if (dlg.ShowDialog() != true) return;
        _sessionExe = dlg.FileName;
        if (CurrentProfile.Key == "msi") _cfg.ExeMsi = dlg.FileName;
        else _cfg.ExeNxt = dlg.FileName;
        SaveConfig();
        await DetectAsync();
    }

    [RelayCommand]
    private void OpenFolder()
    {
        if (_resolvedExe == null) return;
        NativeMethods.OpenFolder(Path.GetDirectoryName(_resolvedExe) ?? NativeMethods.LocalAppData);
    }

    // ---------------------------------------------------------------- patch

    private bool CanPatch() => !IsBusy;

    [RelayCommand(CanExecute = nameof(CanPatch))]
    private async Task Patch()
    {
        if (IsBusy) return;
        if (!UseImage && !UseVideo)
        {
            Log("Tick 'Static wallpaper image' and/or 'Live wallpaper'.", "warn");
            StatusText = "Tick at least one option.";
            return;
        }
        if (UseImage && string.IsNullOrEmpty(ImagePath))
        {
            Log("Choose the wallpaper image file first.", "warn");
            StatusText = "Choose the wallpaper image first.";
            return;
        }
        if (UseVideo && string.IsNullOrEmpty(VideoPath))
        {
            Log("Choose the live wallpaper file first.", "warn");
            StatusText = "Choose the live wallpaper first.";
            return;
        }
        if (UseImage && !File.Exists(ImagePath))
        {
            Log("Wallpaper image not found:\n" + ImagePath, "err");
            StatusText = "Wallpaper image not found.";
            return;
        }
        if (UseVideo && !File.Exists(VideoPath))
        {
            Log("Live wallpaper file not found:\n" + VideoPath, "err");
            StatusText = "Live wallpaper not found.";
            return;
        }
        if (UseVideo && !BootPatcher.VideoExts.Contains(Path.GetExtension(VideoPath)))
        {
            var ext = Path.GetExtension(VideoPath).ToLowerInvariant();
            Log($"Unsupported video type '{ext}' (use mp4 / mkv / avi / wmv / webm / mov).", "err");
            StatusText = "Unsupported video type.";
            return;
        }

        var exe = _resolvedExe is { } r && File.Exists(r) ? r : ResolveExe(CurrentProfile);
        if (exe == null)
        {
            Log("HD-Player.exe not found automatically - select it.", "warn");
            await SelectExe();
            exe = _sessionExe is { } s && File.Exists(s) ? s : ResolveExe(CurrentProfile);
            if (exe == null) return;
        }
        if (BootPatcher.IsPlayerRunning())
        {
            Log("HD-Player.exe is running.\nClose BlueStacks / MSI App Player completely and try again.", "err");
            StatusText = "Close the player before patching.";
            return;
        }

        IsBusy = true;
        HasResult = false;
        ResultChips.Clear();
        StatusText = BootElevation.IsAdmin ? "Patching the boot screen…" : "Waiting for administrator approval…";
        Log($"PATCH → {exe}", "dim");

        var profile = CurrentProfile;
        var job = new BootJob
        {
            Op = "patch",
            Exe = exe,
            Image = UseImage ? ImagePath : null,
            Video = UseVideo ? VideoPath : null,
            Cache = profile.Cache,
            Ads = profile.Ads
        };

        try
        {
            var ok = false;
            if (BootElevation.IsAdmin)
            {
                try
                {
                    await RunStaAsync(() =>
                    {
                        BootPatcher.ApplyPatch(job.Exe, job.Image, job.Video, Log, job.Cache, job.Ads);
                        return true;
                    });
                    ok = true;
                }
                catch (PatchException ex)
                {
                    LogLines(ex.Message, "err");
                    StatusText = FirstLine(ex.Message);
                }
            }
            else
            {
                Log("Windows will ask for administrator rights (Program Files write).", "dim");
                var result = await BootElevation.RunElevatedAsync(job);
                foreach (var line in result.Logs) Log(line.Text, line.Level);
                ok = result.Ok;
                if (!ok && !string.IsNullOrEmpty(result.Error)) StatusText = FirstLine(result.Error);
            }

            if (ok)
            {
                HasResult = true;
                StatusText = "Patch applied — start the player to see the new boot screen.";
                BuildResultChips();
                State.Ok("Boot", $"Boot screen patched ({Describe().ToLowerInvariant()}).");
                RestoreAvailable = File.Exists(exe + ".bak");
            }
            else
            {
                State.Error("Boot", StatusText);
            }
        }
        catch (UnauthorizedAccessException)
        {
            const string msg = "Permission denied. Close BlueStacks and run the tool as administrator.";
            Log(msg, "err");
            StatusText = msg;
            State.Error("Boot", msg);
        }
        catch (Exception ex)
        {
            var msg = $"Unexpected error: {ex.GetType().Name}: {ex.Message}";
            Log(msg, "err");
            StatusText = "The patch failed.";
            State.Error("Boot", msg);
        }
        finally
        {
            IsBusy = false;
        }
    }

    private string Describe() =>
        UseVideo && UseImage ? "Live wallpaper + image fallback"
        : UseVideo ? "Live wallpaper"
        : "Static wallpaper image";

    private void BuildResultChips()
    {
        ResultChips.Add("PROFILE · " + CurrentProfile.Name);
        ResultChips.Add("MODE · " + ModeShort);
        if (UseImage) ResultChips.Add("IMAGE · " + ImageName);
        if (UseVideo) ResultChips.Add("VIDEO · " + VideoName);
        ResultChips.Add(CurrentProfile.Ads ? "ADS · REMOVED" : "ADS · KEPT");
    }

    private bool CanRestore() => !IsBusy && RestoreAvailable;

    [RelayCommand(CanExecute = nameof(CanRestore))]
    private async Task Restore()
    {
        if (IsBusy) return;
        var exe = _resolvedExe;
        if (exe == null || !File.Exists(exe + ".bak"))
        {
            RestoreAvailable = false;
            Log("No HD-Player.exe.bak backup exists for this EXE.", "warn");
            return;
        }
        if (BootPatcher.IsPlayerRunning())
        {
            Log("HD-Player.exe is running.\nClose BlueStacks / MSI App Player completely and try again.", "err");
            StatusText = "Close the player before restoring.";
            return;
        }

        IsBusy = true;
        StatusText = "Restoring the original boot screen…";
        try
        {
            var ok = false;
            if (BootElevation.IsAdmin)
            {
                try
                {
                    await RunStaAsync(() =>
                    {
                        BootPatcher.RestoreOriginal(exe, Log);
                        return true;
                    });
                    ok = true;
                }
                catch (PatchException ex)
                {
                    LogLines(ex.Message, "err");
                    StatusText = FirstLine(ex.Message);
                }
            }
            else
            {
                var result = await BootElevation.RunElevatedAsync(new BootJob { Op = "restore", Exe = exe });
                foreach (var line in result.Logs) Log(line.Text, line.Level);
                ok = result.Ok;
                if (!ok && !string.IsNullOrEmpty(result.Error)) StatusText = FirstLine(result.Error);
            }

            if (ok)
            {
                HasResult = false;
                ResultChips.Clear();
                StatusText = "Original boot screen restored.";
                State.Ok("Boot", "Original HD-Player.exe restored from the .bak backup.");
                RestoreAvailable = false;
            }
            else
            {
                State.Error("Boot", StatusText);
            }
        }
        catch (UnauthorizedAccessException)
        {
            const string msg = "Permission denied. Close BlueStacks and run the tool as administrator.";
            Log(msg, "err");
            StatusText = msg;
            State.Error("Boot", msg);
        }
        catch (Exception ex)
        {
            var msg = $"Unexpected error: {ex.GetType().Name}: {ex.Message}";
            Log(msg, "err");
            StatusText = "The restore failed.";
            State.Error("Boot", msg);
        }
        finally
        {
            IsBusy = false;
        }
    }

    // ---------------------------------------------------------------- utils

    partial void OnIsBusyChanged(bool value) => BusyLabel = value ? "PATCHING…" : "PATCH BOOT SCREEN";

    private static Task<T> RunStaAsync<T>(Func<T> work)
    {
        var tcs = new TaskCompletionSource<T>(TaskCreationOptions.RunContinuationsAsynchronously);
        var thread = new Thread(() =>
        {
            try { tcs.SetResult(work()); }
            catch (Exception ex) { tcs.SetException(ex); }
        }) { IsBackground = true };
        thread.SetApartmentState(ApartmentState.STA);
        thread.Start();
        return tcs.Task;
    }

    private void Log(string text, string level = "info")
    {
        var stamp = DateTime.Now.ToString("HH:mm:ss");
        void Add()
        {
            foreach (var line in text.Replace("\r\n", "\n").Split('\n'))
                Logs.Add(new BootLogLine { Time = stamp, Level = level, Text = line });
            while (Logs.Count > 400) Logs.RemoveAt(0);
        }
        if (Application.Current?.Dispatcher is { } dispatcher && !dispatcher.CheckAccess())
            dispatcher.Invoke(Add);
        else
            Add();
    }

    private void LogLines(string text, string level)
    {
        foreach (var line in text.Replace("\r\n", "\n").Split('\n'))
            if (!string.IsNullOrWhiteSpace(line)) Log(line, level);
    }

    private static string FirstLine(string text) =>
        text.Split('\n')[0].TrimEnd('\r');

    private static string ConfigPath =>
        Path.Combine(NativeMethods.LocalAppData, "ForgeX", "boot.json");

    private static string LegacyConfigPath =>
        Path.Combine(NativeMethods.LocalAppData, "BootWallpaperPatcher", "config.json");

    private BootConfig LoadConfig()
    {
        try
        {
            if (File.Exists(ConfigPath))
                return JsonSerializer.Deserialize<BootConfig>(File.ReadAllText(ConfigPath)) ?? new BootConfig();
        }
        catch (Exception ex) when (ex is IOException or JsonException or UnauthorizedAccessException) { }

        // Adopt the script's saved profile / manually chosen exe the first time.
        try
        {
            if (File.Exists(LegacyConfigPath))
            {
                using var doc = JsonDocument.Parse(File.ReadAllText(LegacyConfigPath));
                var root = doc.RootElement;
                var cfg = new BootConfig();
                if (root.TryGetProperty("profile", out var p) && p.ValueKind == JsonValueKind.String)
                    cfg.Profile = p.GetString();
                if (root.TryGetProperty("exe_msi", out var m) && m.ValueKind == JsonValueKind.String)
                    cfg.ExeMsi = m.GetString();
                if (root.TryGetProperty("exe_nxt", out var n) && n.ValueKind == JsonValueKind.String)
                    cfg.ExeNxt = n.GetString();
                return cfg;
            }
        }
        catch (Exception ex) when (ex is IOException or JsonException or UnauthorizedAccessException) { }
        return new BootConfig();
    }

    private void SaveConfig()
    {
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(ConfigPath)!);
            File.WriteAllText(ConfigPath, JsonSerializer.Serialize(_cfg));
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { }
    }
}
