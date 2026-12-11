using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using ForgeX.Core;
using ForgeX.Core.Patchers;

namespace ForgeX.ViewModels;

public sealed partial class DebloatOptionItem : ObservableObject
{
    public string Id { get; }
    public string Label { get; }
    public string Hint { get; }
    public string GroupLabel { get; }
    public bool WindowsOnly { get; }

    [ObservableProperty] private bool _isOn;
    [ObservableProperty] private bool _inPlace;

    public DebloatOptionItem(Debloat.Option option)
    {
        Id = option.Id;
        Label = option.Label;
        Hint = option.Hint;
        WindowsOnly = option.WindowsOnly;
        GroupLabel = option.Group switch
        {
            "ads" => "PRIVACY",
            "cloud" => "CLOUD & AI",
            "tuning" => "TUNING",
            "system" => "SYSTEM",
            _ => option.Group.ToUpperInvariant()
        };
    }
}

public sealed partial class DebloatViewModel : PageViewModel
{
    public ObservableCollection<DebloatOptionItem> Options { get; } = new();
    public ObservableCollection<string> Instances { get; } = new();
    public ObservableCollection<string> PreviewLines { get; } = new();
    public ObservableCollection<Debloat.ApplyItem> Cloud { get; } = new();

    [ObservableProperty] private string _confPath = "No bluestacks.conf detected";
    [ObservableProperty] private bool _confFound;
    [ObservableProperty] private string _badge = "NO TARGET";
    [ObservableProperty] private string _selectedInstance = "";
    [ObservableProperty] private string _statusText = "Detect the player to load its bluestacks.conf.";
    [ObservableProperty] private string _detail = "";
    [ObservableProperty] private string _pendingText = "No recorded changes";
    [ObservableProperty] private bool _hostsInstalled;
    [ObservableProperty] private bool _applied;
    [ObservableProperty] private bool _hasPreview;
    [ObservableProperty] private int _selectedCount;
    [ObservableProperty] private string _applyLabel = "APPLY SELECTED";
    [ObservableProperty] private string _elevationNote = "";

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(RefreshCommand))]
    [NotifyCanExecuteChangedFor(nameof(ApplyCommand))]
    [NotifyCanExecuteChangedFor(nameof(PreviewCommand))]
    [NotifyCanExecuteChangedFor(nameof(RestoreCommand))]
    private bool _isBusy;

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(ApplyCommand))]
    [NotifyCanExecuteChangedFor(nameof(PreviewCommand))]
    private bool _supported;

    public DebloatViewModel(AppState state) : base(state)
    {
        foreach (var option in Debloat.Options)
        {
            var item = new DebloatOptionItem(option);
            item.PropertyChanged += (_, e) =>
            {
                if (e.PropertyName == nameof(DebloatOptionItem.IsOn)) RefreshSelection();
            };
            Options.Add(item);
        }

        ElevationNote = NativeOps.IsAdmin
            ? "Running elevated — writes go straight to ProgramData, the hosts file and Program Files."
            : "Windows will ask for administrator rights when a patch is applied " +
              "(ProgramData, the hosts file or Program Files are written).";

        State.PropertyChanged += (_, e) =>
        {
            if (e.PropertyName == nameof(AppState.Install) && Loaded && !IsBusy)
                _ = LoadAsync();
        };
    }

    protected override Task LoadAsync() => RefreshCoreAsync(clearPreview: true);

    private bool CanRefresh() => !IsBusy;

    [RelayCommand(CanExecute = nameof(CanRefresh))]
    private Task RefreshAsync() => RefreshCoreAsync(clearPreview: true);

    private async Task RefreshCoreAsync(bool clearPreview)
    {
        if (State.Install == null) await State.RefreshInstallsAsync();

        var conf = State.Install?.Conf ?? "";
        if (string.IsNullOrEmpty(conf) || !File.Exists(conf))
            conf = ProbeConf() ?? "";

        ConfPath = string.IsNullOrEmpty(conf) ? "No bluestacks.conf detected" : conf;
        ConfFound = !string.IsNullOrEmpty(conf) && File.Exists(conf);
        Badge = State.Install == null ? "NO TARGET" : State.Install.Name.ToUpperInvariant();
        Supported = false;

        if (!ConfFound)
        {
            StatusText = "bluestacks.conf was not found. Start the player once so it writes its configuration.";
            Detail = StatusText;
            PreviewLines.Clear();
            HasPreview = false;
            RestoreCommand.NotifyCanExecuteChanged();
            return;
        }

        IsBusy = true;
        IsLoading = true;
        try
        {
            var status = await Task.Run(() => Debloat.GetStatus(conf));
            Supported = status.Supported;
            Detail = status.Detail;

            var keep = SelectedInstance;
            Instances.Clear();
            foreach (var instance in status.Instances) Instances.Add(instance);
            SelectedInstance = Instances.Contains(keep) ? keep : (status.Instance ?? "");

            foreach (var option in Options)
                option.InPlace = status.Already.Contains(option.Id);

            HostsInstalled = status.HostsInstalled;
            Applied = status.Applied;
            Cloud.Clear();
            foreach (var item in status.Cloud) Cloud.Add(item);

            PendingText = status.PendingChanges == 0
                ? (status.HostsInstalled ? "Hosts block installed" : "No recorded changes")
                : $"{status.PendingChanges} recorded change(s) can be restored";
            StatusText = status.Supported
                ? (status.Applied
                    ? "Debloat changes are recorded for this installation."
                    : "Ready — pick the switches to apply.")
                : status.Detail;

            if (clearPreview)
            {
                PreviewLines.Clear();
                HasPreview = false;
            }
            RefreshSelection();
        }
        finally
        {
            IsBusy = false;
            IsLoading = false;
        }
    }

    private string? ProbeConf()
    {
        foreach (var programData in new[]
                 {
                     Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData),
                     @"C:\ProgramData"
                 }.Distinct())
        {
            foreach (var folder in new[] { "BlueStacks_nxt", "BlueStacks_msi5" })
            {
                var candidate = Path.Combine(programData, folder, "bluestacks.conf");
                if (File.Exists(candidate)) return candidate;
            }
        }
        return null;
    }

    private void RefreshSelection()
    {
        SelectedCount = Options.Count(o => o.IsOn);
        ApplyCommand.NotifyCanExecuteChanged();
        PreviewCommand.NotifyCanExecuteChanged();
        RestoreCommand.NotifyCanExecuteChanged();
    }

    partial void OnSelectedInstanceChanged(string value) => RefreshSelection();

    partial void OnIsBusyChanged(bool value) => ApplyLabel = value ? "WORKING…" : "APPLY SELECTED";

    // -------------------------------------------------------------- preview

    private bool CanPreview() => !IsBusy && Supported && Options.Count(o => o.IsOn) > 0;

    [RelayCommand(CanExecute = nameof(CanPreview))]
    private async Task Preview()
    {
        if (!ConfFound || IsBusy) return;
        IsBusy = true;
        try
        {
            var job = BuildRequest();
            var plan = await Task.Run(() =>
            {
                var bytes = File.ReadAllBytes(ConfPath);
                return Debloat.PlanFor(bytes, job);
            });

            PreviewLines.Clear();
            if (!plan.Ok)
            {
                PreviewLines.Add("Refused: " + plan.Error);
                HasPreview = true;
                StatusText = plan.Error;
                return;
            }

            foreach (var change in plan.Changes)
                PreviewLines.Add($"{change.Key}: {change.Before} -> {change.After}");
            if (plan.Hosts)
                PreviewLines.Add($"hosts: tagged block ({string.Join(", ", Debloat.HostsDomains)})");
            if (plan.Gpu)
                PreviewLines.Add("GPU preference: GpuPreference=2;");
            foreach (var id in plan.CloudIds)
                PreviewLines.Add($"park folder: {(id == "x" ? "BlueStacks X" : "BlueStacks Services")}");
            foreach (var note in plan.Notes) PreviewLines.Add("note: " + note);
            foreach (var skipped in plan.Skipped) PreviewLines.Add("skip: " + skipped);

            if (PreviewLines.Count == 0)
                PreviewLines.Add("Everything selected is already in place.");

            HasPreview = true;
            StatusText = $"Plan: {plan.Changes.Count} setting(s) plus {plan.Notes.Count + plan.Skipped.Count} note(s). Nothing has been written.";
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            StatusText = "Cannot read the configuration: " + ex.Message;
        }
        finally
        {
            IsBusy = false;
        }
    }

    private Debloat.Request BuildRequest() =>
        new(Options.Where(o => o.IsOn).Select(o => o.Id).ToList(), SelectedInstance ?? "");

    // ---------------------------------------------------------------- apply

    private bool CanApply() => !IsBusy && Supported && Options.Count(o => o.IsOn) > 0;

    [RelayCommand(CanExecute = nameof(CanApply))]
    private async Task Apply()
    {
        if (!ConfFound || IsBusy) return;
        if (NativeMethods.IsProcessRunning("HD-Player"))
        {
            StatusText = "Close BlueStacks first: it rewrites bluestacks.conf from memory when it exits.";
            State.Error("Debloat", StatusText);
            return;
        }

        IsBusy = true;
        var count = Options.Count(o => o.IsOn);
        StatusText = NativeOps.IsAdmin
            ? $"Applying {count} switch(es)…"
            : "Waiting for administrator approval…";
        try
        {
            var request = BuildRequest();
            var job = new NativeJob
            {
                Op = "debloat.apply",
                Conf = ConfPath,
                Exe = State.Install?.Exe ?? "",
                Options = request.Options,
                Instance = request.Instance
            };
            var result = await NativeOps.RunAsync(job);
            StatusText = result.Msg;
            if (result.Ok) State.Ok("Debloat", result.Msg);
            else State.Error("Debloat", result.Msg);
        }
        finally
        {
            IsBusy = false;
            await RefreshCoreAsync(clearPreview: false);
        }
    }

    private bool CanRestore() => !IsBusy && (Applied || Options.Any(o => o.InPlace) || HostsInstalled);

    [RelayCommand(CanExecute = nameof(CanRestore))]
    private async Task Restore()
    {
        if (!ConfFound || IsBusy) return;
        if (NativeMethods.IsProcessRunning("HD-Player"))
        {
            StatusText = "Close BlueStacks first: it rewrites bluestacks.conf from memory when it exits.";
            State.Error("Debloat", StatusText);
            return;
        }

        IsBusy = true;
        StatusText = "Restoring recorded values…";
        try
        {
            var result = await NativeOps.RunAsync(new NativeJob
            {
                Op = "debloat.restore",
                Conf = ConfPath,
                Exe = State.Install?.Exe ?? ""
            });
            StatusText = result.Msg;
            if (result.Ok) State.Ok("Debloat", result.Msg);
            else State.Error("Debloat", result.Msg);
        }
        finally
        {
            IsBusy = false;
            await RefreshCoreAsync(clearPreview: false);
        }
    }

    [RelayCommand]
    private void OpenConfFolder()
    {
        if (!ConfFound) return;
        NativeMethods.RevealFile(ConfPath);
    }

    [RelayCommand]
    private void ClearSelection()
    {
        foreach (var option in Options) option.IsOn = false;
        RefreshSelection();
    }
}
