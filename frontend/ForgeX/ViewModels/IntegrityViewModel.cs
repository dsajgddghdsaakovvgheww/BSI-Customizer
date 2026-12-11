using System.Text;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using ForgeX.Core;
using ForgeX.Core.Patchers;

namespace ForgeX.ViewModels;

public sealed partial class IntegrityViewModel : PageViewModel
{
    [ObservableProperty] private string _exePath = "No player detected";
    [ObservableProperty] private bool _exeFound;
    [ObservableProperty] private string _badge = "NO TARGET";
    [ObservableProperty] private string _stateShort = "NOT ANALYZED";
    [ObservableProperty] private string _detail = "Analyze the player's EXE to see whether the disk-integrity check can be found.";
    [ObservableProperty] private string _siteText = "—";
    [ObservableProperty] private string _howText = "—";
    [ObservableProperty] private string _candidatesText = "—";
    [ObservableProperty] private string _statusText = "Ready — analyze the detected player.";
    [ObservableProperty] private string _busyLabel = "APPLY PATCH";
    [ObservableProperty] private bool _hasAnalysis;
    [ObservableProperty] private bool _clean;
    [ObservableProperty] private bool _patched;
    [ObservableProperty] private bool _restoreAvailable;
    [ObservableProperty] private string _elevationNote = "";

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(AnalyzeCommand))]
    [NotifyCanExecuteChangedFor(nameof(PatchCommand))]
    [NotifyCanExecuteChangedFor(nameof(DryRunCommand))]
    [NotifyCanExecuteChangedFor(nameof(RestoreCommand))]
    private bool _isBusy;

    private string? _exe;

    public IntegrityViewModel(AppState state) : base(state)
    {
        ElevationNote = NativeOps.IsAdmin
            ? "Running elevated — writes go straight to Program Files."
            : "Windows will ask for administrator rights when the patch writes HD-Player.exe.";

        State.PropertyChanged += (_, e) =>
        {
            if (e.PropertyName == nameof(AppState.Install) && Loaded && _exe == null && !IsBusy)
                _ = RefreshTargetAsync();
        };
    }

    protected override Task LoadAsync() => RefreshTargetAsync();

    private async Task RefreshTargetAsync()
    {
        if (State.Install == null) await State.RefreshInstallsAsync();
        _exe = State.Install?.Exe;
        ExeFound = _exe != null && File.Exists(_exe);
        ExePath = ExeFound ? _exe! : "No player detected";
        Badge = State.Install == null ? "NO TARGET" : State.Install.Name.ToUpperInvariant();
        RestoreAvailable = ExeFound && File.Exists(_exe + ".bak");
        if (ExeFound) await AnalyzeCoreAsync();
    }

    private bool CanAnalyze() => !IsBusy && ExeFound;

    [RelayCommand(CanExecute = nameof(CanAnalyze))]
    private async Task AnalyzeAsync()
    {
        if (State.Install == null) await State.RefreshInstallsAsync();
        _exe = State.Install?.Exe;
        ExeFound = _exe != null && File.Exists(_exe);
        ExePath = ExeFound ? _exe! : "No player detected";
        RestoreAvailable = ExeFound && File.Exists(_exe + ".bak");
        if (!ExeFound)
        {
            StatusText = "No HD-Player.exe detected — open the player once, then re-detect.";
            State.Warn("Integrity", StatusText);
            return;
        }
        await AnalyzeCoreAsync();
    }

    private async Task AnalyzeCoreAsync()
    {
        var exe = _exe;
        if (exe == null) return;
        IsBusy = true;
        IsLoading = true;
        StatusText = "Reading HD-Player.exe…";
        try
        {
            var analysis = await Task.Run(() => IntegrityPatcher.Analyze(exe));
            ApplyAnalysis(analysis);
        }
        catch (Exception ex)
        {
            StatusText = $"Analysis failed: {ex.GetType().Name}: {ex.Message}";
            State.Error("Integrity", StatusText);
        }
        finally
        {
            IsBusy = false;
            IsLoading = false;
        }
    }

    private void ApplyAnalysis(IntegrityPatcher.Analysis analysis)
    {
        HasAnalysis = analysis.Ok;
        Patched = analysis.Ok && analysis.State == "patched";
        Clean = analysis.Ok && analysis.State == "clean";
        StateShort = analysis.State switch
        {
            "clean" => "CLEAN · CHECK PRESENT",
            "patched" => "PATCHED",
            "ambig" => "AMBIGUOUS · NO WRITE",
            "notfound" => "NOT FOUND · NO WRITE",
            "nofile" => "NO PLAYER",
            _ => "UNREADABLE"
        };
        Detail = analysis.Message;
        SiteText = analysis.Site >= 0 ? $"0x{analysis.Site + 2:X}" : "—";
        HowText = string.IsNullOrEmpty(analysis.How) ? "—" : analysis.How;
        CandidatesText = analysis.Ok ? analysis.Candidates.ToString() : "—";
        StatusText = analysis.Message;

        if (analysis.Ok)
            State.Info("Integrity", $"Analyzed: {analysis.State} ({analysis.How}).");
        else
            State.Warn("Integrity", analysis.Message);
    }

    private bool CanPatch() => !IsBusy && HasAnalysis && Clean;

    [RelayCommand(CanExecute = nameof(CanPatch))]
    private async Task Patch()
    {
        var exe = _exe;
        if (exe == null || IsBusy) return;
        if (NativeMethods.IsProcessRunning("HD-Player"))
        {
            StatusText = "Close BlueStacks first — the EXE cannot be written while it runs.";
            State.Error("Integrity", StatusText);
            return;
        }

        IsBusy = true;
        StatusText = NativeOps.IsAdmin ? "Patching HD-Player.exe…" : "Waiting for administrator approval…";
        try
        {
            var result = await NativeOps.RunAsync(new NativeJob { Op = "integrity.patch", Exe = exe });
            if (result.Ok) State.Ok("Integrity", result.Msg);
            else State.Error("Integrity", result.Msg);
            StatusText = result.Msg;
            RestoreAvailable = File.Exists(exe + ".bak");
            await AnalyzeCoreAsync();
        }
        finally
        {
            IsBusy = false;
        }
    }

    private bool CanDryRun() => !IsBusy && HasAnalysis && Clean;

    [RelayCommand(CanExecute = nameof(CanDryRun))]
    private async Task DryRun()
    {
        var exe = _exe;
        if (exe == null) return;
        IsBusy = true;
        try
        {
            var result = await Task.Run(() => IntegrityPatcher.Patch(exe, dryRun: true));
            StatusText = result.Message;
            if (result.Ok) State.Ok("Integrity", result.Message);
            else State.Error("Integrity", result.Message);
        }
        finally
        {
            IsBusy = false;
        }
    }

    private bool CanRestore() => !IsBusy && RestoreAvailable;

    [RelayCommand(CanExecute = nameof(CanRestore))]
    private async Task Restore()
    {
        var exe = _exe;
        if (exe == null || IsBusy) return;
        if (NativeMethods.IsProcessRunning("HD-Player"))
        {
            StatusText = "Close BlueStacks first — the EXE cannot be written while it runs.";
            State.Error("Integrity", StatusText);
            return;
        }

        IsBusy = true;
        StatusText = NativeOps.IsAdmin ? "Restoring the original EXE…" : "Waiting for administrator approval…";
        try
        {
            var result = await NativeOps.RunAsync(new NativeJob { Op = "integrity.restore", Exe = exe });
            if (result.Ok) State.Ok("Integrity", result.Msg);
            else State.Error("Integrity", result.Msg);
            StatusText = result.Msg;
            RestoreAvailable = File.Exists(exe + ".bak");
            if (ExeFound) await AnalyzeCoreAsync();
        }
        finally
        {
            IsBusy = false;
        }
    }

    [RelayCommand]
    private void OpenFolder()
    {
        if (_exe == null) return;
        NativeMethods.RevealFile(_exe);
    }
}
