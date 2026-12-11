using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using ForgeX.Core;

namespace ForgeX.ViewModels;

public sealed class BackupEntry
{
    public string Dir { get; init; } = "";
    public string Name { get; init; } = "";
    public string When { get; init; } = "";
    public int Files { get; init; }
    public string Summary => $"{Files} file{(Files == 1 ? "" : "s")} · {When}";
}

public sealed partial class RecoveryViewModel : PageViewModel
{
    public ObservableCollection<BackupEntry> Backups { get; } = new();

    [ObservableProperty] private string _statusLine = "Backups are created automatically before every patch.";
    [ObservableProperty] private BackupEntry? _selected;

    public string BackupsRoot => Path.Combine(NativeMethods.LocalAppData, "BSICustomizer", "backups");

    public RecoveryViewModel(AppState state) : base(state) { }

    protected override Task LoadAsync()
    {
        RefreshList();
        return Task.CompletedTask;
    }

    [RelayCommand]
    public void RefreshList()
    {
        Backups.Clear();
        try
        {
            if (Directory.Exists(BackupsRoot))
            {
                foreach (var dir in Directory.GetDirectories(BackupsRoot).OrderByDescending(d => d))
                {
                    var info = new DirectoryInfo(dir);
                    Backups.Add(new BackupEntry
                    {
                        Dir = dir,
                        Name = info.Name,
                        When = info.LastWriteTime.ToString("yyyy-MM-dd HH:mm"),
                        Files = info.GetFiles().Length,
                    });
                }
            }
        }
        catch (Exception ex)
        {
            StatusLine = "Could not list backups: " + ex.Message;
        }
        StatusLine = Backups.Count == 0
            ? "No backups yet — the first patch will create one here."
            : $"{Backups.Count} backup{(Backups.Count == 1 ? "" : "s")} in {BackupsRoot}";
    }

    [RelayCommand]
    private async Task CreateBackup()
    {
        if (State.Install == null) return;
        IsLoading = true;
        try
        {
            var r = await State.Engine.RunAsync("engine.backup",
                new { exe = State.Install.Exe, conf = State.Install.Conf }, TimeSpan.FromSeconds(180));
            if (!r.Ok) { StatusLine = r.Err; State.Error("Recovery", r.Err); return; }
            var d = NativeEngine.Parse<BackupResult>(r.Out);
            StatusLine = d != null
                ? $"Backup created ({d.Files} files) → {d.Dest}"
                : "Backup created.";
            State.Ok("Recovery", StatusLine);
            RefreshList();
        }
        finally { IsLoading = false; }
    }

    [RelayCommand]
    private async Task Restore()
    {
        if (Selected == null) return;
        if (State.PlayerRunning)
        {
            StatusLine = "Close the player before restoring.";
            return;
        }
        var ok = System.Windows.MessageBox.Show(
            $"Restore {Selected.Name}?\n\nHD-Player.exe, the graphics DLL and bluestacks.conf will be overwritten from the backup.",
            "Restore backup", System.Windows.MessageBoxButton.OKCancel, System.Windows.MessageBoxImage.Warning);
        if (ok != System.Windows.MessageBoxResult.OK) return;
        IsLoading = true;
        try
        {
            var r = await State.Engine.RunAsync("engine.backupRestore",
                new { dir = Selected.Dir }, TimeSpan.FromSeconds(180));
            if (!r.Ok) { StatusLine = r.Err; State.Error("Recovery", r.Err); return; }
            var d = NativeEngine.Parse<RestoreResult>(r.Out);
            StatusLine = d != null ? $"Restored {d.Restored} files from {Selected.Name}." : "Restored.";
            State.Ok("Recovery", StatusLine);
        }
        finally { IsLoading = false; }
    }

    [RelayCommand]
    private void Reveal()
    {
        if (Selected != null) NativeMethods.OpenFolder(Selected.Dir);
        else NativeMethods.OpenFolder(BackupsRoot);
    }

    [RelayCommand]
    private void OpenRoot() => NativeMethods.OpenFolder(BackupsRoot);
}

public sealed class BackupResult
{
    [System.Text.Json.Serialization.JsonPropertyName("dest")] public string Dest { get; set; } = "";
    [System.Text.Json.Serialization.JsonPropertyName("files")] public int Files { get; set; }
}

public sealed class RestoreResult
{
    [System.Text.Json.Serialization.JsonPropertyName("restored")] public int Restored { get; set; }
}
