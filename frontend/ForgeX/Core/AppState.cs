using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using ForgeX.Models;

namespace ForgeX.Core;

public sealed partial class AppState : ObservableObject
{
    public NativeEngine Engine { get; }
    public ObservableCollection<LogEntry> Log { get; } = new();
    public ObservableCollection<InstallInfo> Installs { get; } = new();

    [ObservableProperty] private InstallInfo? _install;
    [ObservableProperty] private bool _busy;
    [ObservableProperty] private string _busyText = "";
    [ObservableProperty] private bool _playerRunning;
    [ObservableProperty] private int _resourceTotal;
    [ObservableProperty] private int _tokenCount;
    [ObservableProperty] private string _statusText = "Ready";

    public event EventHandler<LogEntry>? Logged;

    public AppState(NativeEngine engine)
    {
        Engine = engine;
    }

    public void AddLog(LogLevel level, string source, string message)
    {
        var entry = new LogEntry { Level = level, Source = source, Message = message };
        Log.Insert(0, entry);
        while (Log.Count > 500) Log.RemoveAt(Log.Count - 1);
        StatusText = message;
        Logged?.Invoke(this, entry);
    }

    public void Info(string source, string msg) => AddLog(LogLevel.Info, source, msg);
    public void Ok(string source, string msg) => AddLog(LogLevel.Ok, source, msg);
    public void Warn(string source, string msg) => AddLog(LogLevel.Warn, source, msg);
    public void Error(string source, string msg) => AddLog(LogLevel.Error, source, msg);

    public bool HasInstall => Install is { Exe.Length: > 0 };

    public async Task RefreshInstallsAsync()
    {
        if (!Engine.Available)
        {
            Error("Engine", "forge-shell.exe not found — engine features are unavailable.");
            return;
        }
        var r = await Engine.RunAsync("engine.installs", new { });
        if (!r.Ok)
        {
            Error("Detection", r.Err);
            return;
        }
        var env = NativeEngine.Parse<InstallEnvelope>(r.Out);
        Installs.Clear();
        if (env != null)
            foreach (var i in env.Installs) Installs.Add(i);

        var current = Install?.Exe;
        Install = Installs.FirstOrDefault(i => i.Exe == current) ?? Installs.FirstOrDefault();
        PlayerRunning = Install != null && NativeMethods.IsProcessRunning(
            Path.GetFileNameWithoutExtension(Install.ExeName));
        if (Install != null)
            Info("Detection", $"{Install.Name} detected — {Install.Exe} · {Install.QtLabel}");
        else
            Warn("Detection", "No BlueStacks 5 / MSI App Player installation was detected.");
    }

    public void RefreshPlayerState()
    {
        PlayerRunning = Install != null && NativeMethods.IsProcessRunning(
            Path.GetFileNameWithoutExtension(Install.ExeName));
    }

    public async Task<Models.ScanResult?> ScanResourcesAsync()
    {
        if (Install == null) return null;
        Busy = true;
        BusyText = "Scanning embedded resources…";
        try
        {
            var r = await Engine.RunAsync("engine.resources",
                new { op = "scan", exe = Install.Exe }, TimeSpan.FromSeconds(180));
            if (!r.Ok)
            {
                Error("Scan", r.Err);
                return null;
            }
            var scan = NativeEngine.Parse<Models.ScanResult>(r.Out);
            if (scan == null)
            {
                Error("Scan", "The scan result could not be parsed.");
                return null;
            }
            ResourceTotal = scan.Total;
            for (int i = 0; i < scan.Pools.Count; i++) scan.Pools[i].Index = i;
            var pools = string.Join(" · ", scan.Pools.Select((p, i) => $"P{i + 1}: {p.Files}"));
            Ok("Scan", $"Scanned {scan.Total} resources across {scan.Pools.Count} RCC pools ({pools}).");
            return scan;
        }
        finally
        {
            Busy = false;
        }
    }

    public async Task<Models.ThemeReadResult?> ReadThemeAsync()
    {
        if (Install == null) return null;
        Busy = true;
        BusyText = "Reading UiThemeObject.qml…";
        try
        {
            var r = await Engine.RunAsync("engine.theme",
                new { op = "read", exe = Install.Exe }, TimeSpan.FromSeconds(180));
            if (!r.Ok)
            {
                Error("Theme", r.Err);
                return null;
            }
            var theme = NativeEngine.Parse<Models.ThemeReadResult>(r.Out);
            if (theme == null)
            {
                Error("Theme", "The theme palette could not be parsed.");
                return null;
            }
            TokenCount = theme.Colors.Count;
            Ok("Theme", $"Loaded {theme.Colors.Count} color tokens from {theme.Path}.");
            return theme;
        }
        finally
        {
            Busy = false;
        }
    }
}
