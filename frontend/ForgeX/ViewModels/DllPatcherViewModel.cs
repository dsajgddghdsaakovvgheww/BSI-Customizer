using System.Text.Json;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using ForgeX.Core;
using ForgeX.Core.Patchers;

namespace ForgeX.ViewModels;

public sealed partial class DllPatcherViewModel : PageViewModel
{
    [ObservableProperty] private string _badge = "NO TARGET";
    [ObservableProperty] private string _exePath = "Not detected";
    [ObservableProperty] private string _dllName = "zlag.dll";
    [ObservableProperty] private string _exportName = "zlag_init";
    [ObservableProperty] private bool _riskAcknowledged;
    [ObservableProperty] private string _statusText = "Enter the DLL filename that sits beside HD-Player.exe and inspect.";
    [ObservableProperty] private string _inspectSummary = "Not inspected yet.";
    [ObservableProperty] private string _recordState = "";
    [ObservableProperty] private string _exeSha = "—";
    [ObservableProperty] private string _dllSha = "—";
    [ObservableProperty] private string _outputSha = "—";
    [ObservableProperty] private string _importsText = "—";
    [ObservableProperty] private string _dependencies = "—";
    [ObservableProperty] private string _backup = "";
    [ObservableProperty] private string _applyLabel = "ADD STARTUP IMPORT";
    [ObservableProperty] private bool _hasInspect;
    [ObservableProperty] private bool _canApply;
    [ObservableProperty] private bool _canRestore;
    [ObservableProperty] private bool _alreadyApplied;
    [ObservableProperty] private bool _hasJournal;
    [ObservableProperty] private string _warning = DllStartupPatcher.Warning;
    [ObservableProperty] private string _elevationNote = "";

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(InspectCommand))]
    [NotifyCanExecuteChangedFor(nameof(ApplyCommand))]
    [NotifyCanExecuteChangedFor(nameof(RestoreCommand))]
    private bool _isBusy;

    public DllPatcherViewModel(AppState state) : base(state)
    {
        ElevationNote = NativeOps.IsAdmin
            ? "Running elevated — apply and restore commit the EXE directly."
            : "Windows will ask for administrator rights when the EXE is committed or restored.";
        State.PropertyChanged += (_, e) =>
        {
            if (e.PropertyName == nameof(AppState.Install)) ResetForTarget();
        };
    }

    protected override Task LoadAsync()
    {
        ResetForTarget();
        return Task.CompletedTask;
    }

    private void ResetForTarget()
    {
        HasInspect = false;
        CanApply = false;
        CanRestore = false;
        AlreadyApplied = false;
        HasJournal = false;
        RecordState = "";
        Badge = State.Install == null ? "NO TARGET" : State.Install.Name.ToUpperInvariant();
        ExePath = State.Install?.Exe ?? "Not detected";
        StatusText = State.Install == null
            ? "No player detected. Detect an installation first."
            : "Place the trusted AMD64 DLL beside HD-Player.exe, then inspect.";
        InspectSummary = "Not inspected yet.";
        ApplyCommand.NotifyCanExecuteChanged();
        RestoreCommand.NotifyCanExecuteChanged();
    }

    partial void OnDllNameChanged(string value) => InvalidateInspect();
    partial void OnExportNameChanged(string value) => InvalidateInspect();

    private void InvalidateInspect()
    {
        if (!HasInspect) return;
        HasInspect = false;
        CanApply = false;
        CanRestore = false;
        StatusText = "Inputs changed — inspect again before applying.";
        ApplyCommand.NotifyCanExecuteChanged();
        RestoreCommand.NotifyCanExecuteChanged();
    }

    partial void OnRiskAcknowledgedChanged(bool value) => ApplyCommand.NotifyCanExecuteChanged();

    private bool CanInspect() => !IsBusy && State.Install != null;

    [RelayCommand(CanExecute = nameof(CanInspect))]
    private async Task Inspect()
    {
        if (State.Install == null) return;
        IsBusy = true;
        StatusText = "Reading the EXE, the DLL and the export table…";
        try
        {
            var exe = State.Install.Exe;
            var name = DllName?.Trim() ?? "";
            var export = ExportName?.Trim() ?? "";
            var result = await Task.Run(() => DllStartupPatcher.Inspect(exe, name, export));
            HasInspect = true;
            AlreadyApplied = result.AlreadyApplied;
            HasJournal = result.HasJournal;
            CanApply = result.CanApply;
            CanRestore = result.CanRestore;
            RecordState = result.RecordState ?? (result.HasJournal ? "journal present" : "");
            Backup = result.Backup ?? "";
            ExeSha = result.ExeSha256 ?? "—";
            DllSha = result.DllSha256 ?? "—";
            OutputSha = result.OutputSha256 ?? "—";
            ImportsText = result.Ok ? $"{result.ImportsBefore} → {result.ImportsAfter}" : "—";
            Dependencies = result.DllDirectImports.Count == 0
                ? "none"
                : string.Join(", ", result.DllDirectImports);
            InspectSummary = result.Ok
                ? $"AMD64 import validated · {DllName} · export {ExportName}"
                : "Inspection refused.";
            StatusText = result.Msg;
            ApplyCommand.NotifyCanExecuteChanged();
            RestoreCommand.NotifyCanExecuteChanged();
        }
        finally
        {
            IsBusy = false;
        }
    }

    private bool CanApplyNow() => !IsBusy && CanApply && RiskAcknowledged && State.Install != null;

    [RelayCommand(CanExecute = nameof(CanApplyNow))]
    private async Task Apply()
    {
        if (State.Install == null || !HasInspect) return;
        if (NativeMethods.IsProcessRunning(Path.GetFileNameWithoutExtension(State.Install.ExeName)))
        {
            StatusText = "Close every player instance before changing the EXE.";
            State.Error("DLL", StatusText);
            return;
        }
        IsBusy = true;
        ApplyLabel = "WORKING…";
        StatusText = NativeOps.IsAdmin
            ? "Preparing the recovery material and committing the EXE…"
            : "Waiting for administrator approval…";
        try
        {
            var data = JsonSerializer.Serialize(new
            {
                DllName = DllName?.Trim() ?? "",
                ExpectedExeSha256 = ExeSha,
                ExpectedDllSha256 = DllSha,
                RequiredExport = ExportName?.Trim() ?? "",
                RiskAcknowledged,
            });
            var result = await NativeOps.RunAsync(new NativeJob
            {
                Op = "dll.apply",
                Exe = State.Install.Exe,
                Data = data,
            });
            StatusText = result.Msg;
            if (result.Ok) State.Ok("DLL", result.Msg);
            else State.Error("DLL", result.Msg);
        }
        finally
        {
            ApplyLabel = "ADD STARTUP IMPORT";
            IsBusy = false;
            await InspectCoreAsync(setStatus: false);
        }
    }

    private bool CanRestoreNow() => !IsBusy && CanRestore && State.Install != null;

    [RelayCommand(CanExecute = nameof(CanRestoreNow))]
    private async Task Restore()
    {
        if (State.Install == null) return;
        if (NativeMethods.IsProcessRunning(Path.GetFileNameWithoutExtension(State.Install.ExeName)))
        {
            StatusText = "Close every player instance before restoring the EXE.";
            State.Error("DLL", StatusText);
            return;
        }
        IsBusy = true;
        StatusText = NativeOps.IsAdmin
            ? "Restoring the original EXE…"
            : "Waiting for administrator approval…";
        try
        {
            var result = await NativeOps.RunAsync(new NativeJob
            {
                Op = "dll.restore",
                Exe = State.Install.Exe,
            });
            StatusText = result.Msg;
            if (result.Ok) State.Ok("DLL", result.Msg);
            else State.Error("DLL", result.Msg);
        }
        finally
        {
            IsBusy = false;
            await InspectCoreAsync(setStatus: false);
        }
    }

    private async Task InspectCoreAsync(bool setStatus = true)
    {
        if (State.Install == null) return;
        var result = await Task.Run(() =>
            DllStartupPatcher.Inspect(State.Install!.Exe, DllName?.Trim() ?? "", ExportName?.Trim() ?? ""));
        HasInspect = true;
        AlreadyApplied = result.AlreadyApplied;
        HasJournal = result.HasJournal;
        CanApply = result.CanApply;
        CanRestore = result.CanRestore;
        RecordState = result.RecordState ?? (result.HasJournal ? "journal present" : "");
        Backup = result.Backup ?? "";
        ExeSha = result.ExeSha256 ?? "—";
        DllSha = result.DllSha256 ?? "—";
        OutputSha = result.OutputSha256 ?? "—";
        ImportsText = result.Ok ? $"{result.ImportsBefore} → {result.ImportsAfter}" : "—";
        Dependencies = result.DllDirectImports.Count == 0 ? "none" : string.Join(", ", result.DllDirectImports);
        InspectSummary = result.Ok
            ? $"AMD64 import validated · {DllName} · export {ExportName}"
            : "Inspection refused.";
        if (setStatus) StatusText = result.Msg;
        ApplyCommand.NotifyCanExecuteChanged();
        RestoreCommand.NotifyCanExecuteChanged();
    }

    [RelayCommand]
    private void OpenFolder()
    {
        if (State.Install == null) return;
        NativeMethods.OpenFolder(Path.GetDirectoryName(State.Install.Exe) ?? "");
    }
}
