using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using ForgeX.Core;

namespace ForgeX.ViewModels;

public sealed partial class PerformanceViewModel : PageViewModel
{
    [ObservableProperty] private string _targetLine = "No player detected";
    [ObservableProperty] private string _graphicsDll = "—";
    [ObservableProperty] private string _graphicsState = "";
    [ObservableProperty] private string _fpsDll = "—";
    [ObservableProperty] private string _fpsState = "";
    [ObservableProperty] private string _qtLine = "—";
    [ObservableProperty] private string _detectionLine = "";
    [ObservableProperty] private string _processLine = "—";
    [ObservableProperty] private bool _graphicsDetected;
    [ObservableProperty] private bool _fpsDetected;

    public PerformanceViewModel(AppState state) : base(state) { }

    protected override Task LoadAsync()
    {
        Refresh();
        return Task.CompletedTask;
    }

    [RelayCommand]
    private async Task RefreshAsync()
    {
        if (State.Install == null) await State.RefreshInstallsAsync();
        Refresh();
    }

    private void Refresh()
    {
        var inst = State.Install;
        if (inst == null)
        {
            TargetLine = "No player detected";
            GraphicsDetected = false;
            FpsDetected = false;
            return;
        }
        TargetLine = $"{inst.Name} — {inst.Exe}";
        GraphicsDetected = !string.IsNullOrEmpty(inst.NativeDll) && File.Exists(inst.NativeDll);
        GraphicsDll = string.IsNullOrEmpty(inst.NativeDll) ? "not reported" : inst.NativeDll;
        GraphicsState = GraphicsDetected
            ? "present · " + NativeMethods.FileVersionOf(inst.NativeDll)
            : "missing";
        FpsDetected = !string.IsNullOrEmpty(inst.FpsDll) && File.Exists(inst.FpsDll);
        FpsDll = string.IsNullOrEmpty(inst.FpsDll) ? "not reported" : inst.FpsDll;
        FpsState = FpsDetected
            ? "present · " + NativeMethods.FileVersionOf(inst.FpsDll)
            : "missing";
        QtLine = inst.QtLabel;
        DetectionLine = inst.FpsDetection;
        State.RefreshPlayerState();
        ProcessLine = State.PlayerRunning ? "Running — close the player before patching" : "Not running";
    }
}
