using System.Collections.ObjectModel;
using System.Text.Json;
using System.Windows;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using ForgeX.Core;
using ForgeX.Core.Patchers;
using Microsoft.Win32;

namespace ForgeX.ViewModels;

public sealed partial class CollectionViewModel : PageViewModel
{
    public ObservableCollection<SavedSkin> Skins { get; } = new();
    public CollectionStore Store { get; } = new();

    [ObservableProperty] private SavedSkin? _selected;
    [ObservableProperty] private string _badge = "LIBRARY";
    [ObservableProperty] private string _statusText = "Skins saved here live in %APPDATA%\\ForgeX\\skins.";
    [ObservableProperty] private string _detail = "";
    [ObservableProperty] private string _applyLabel = "APPLY SELECTED";
    [ObservableProperty] private bool _isBusy;

    public event Action<SkinProfile>? EditRequested;

    public CollectionViewModel(AppState state) : base(state)
    {
    }

    protected override Task LoadAsync()
    {
        Refresh();
        return Task.CompletedTask;
    }

    [RelayCommand]
    private void Refresh()
    {
        var keep = Selected?.Id;
        Skins.Clear();
        foreach (var skin in Store.List()) Skins.Add(skin);
        Selected = Skins.FirstOrDefault(s => s.Id == keep)
                   ?? Skins.FirstOrDefault(s => !s.BuiltIn)
                   ?? Skins.FirstOrDefault();
        if (Store.LastError != null)
            StatusText = "Some files were skipped — " + Store.LastError;
        else if (StatusText.StartsWith("Some files", StringComparison.Ordinal))
            StatusText = "Skins saved here live in %APPDATA%\\ForgeX\\skins.";
    }

    partial void OnSelectedChanged(SavedSkin? value)
    {
        Detail = value == null
            ? ""
            : $"{value.Summary} · base {value.Base} · accent {value.Accent}" +
              (value.BuiltIn ? " · built-in profile" : " · " + value.Path);
        ApplyCommand.NotifyCanExecuteChanged();
        ExportCommand.NotifyCanExecuteChanged();
        DeleteCommand.NotifyCanExecuteChanged();
        EditCommand.NotifyCanExecuteChanged();
    }

    private bool HasSelection() => Selected != null;

    [RelayCommand(CanExecute = nameof(HasSelection))]
    private void Edit()
    {
        if (Selected == null) return;
        var profile = Store.Load(Selected, out var message);
        if (profile == null) { StatusText = message; return; }
        EditRequested?.Invoke(profile);
    }

    private bool CanApply() => Selected != null && !IsBusy;

    [RelayCommand(CanExecute = nameof(CanApply))]
    private async Task Apply()
    {
        if (Selected == null) return;
        if (State.Install == null)
        {
            StatusText = "No player detected — apply requires a target EXE.";
            return;
        }
        if (NativeMethods.IsProcessRunning(Path.GetFileNameWithoutExtension(State.Install.ExeName)))
        {
            StatusText = "Close the emulator first: its RCC pools are locked while it runs.";
            State.Error("Collection", StatusText);
            return;
        }
        var profile = Store.Load(Selected, out var message);
        if (profile == null) { StatusText = message; return; }
        IsBusy = true;
        ApplyLabel = "WORKING…";
        StatusText = NativeOps.IsAdmin
            ? "Writing the selected skin…"
            : "Waiting for administrator approval…";
        try
        {
            var result = await NativeOps.RunAsync(new NativeJob
            {
                Op = "skin.apply",
                Exe = State.Install.Exe,
                Data = JsonSerializer.Serialize(profile),
            });
            StatusText = result.Msg;
            if (result.Ok) State.Ok("Collection", result.Msg);
            else State.Error("Collection", result.Msg);
        }
        finally
        {
            ApplyLabel = "APPLY SELECTED";
            IsBusy = false;
        }
    }

    [RelayCommand]
    private void Import()
    {
        var dlg = new OpenFileDialog
        {
            Title = "Import a FORGE X skin",
            Filter = "FORGE X skin (*.json)|*.json|All files (*.*)|*.*",
        };
        if (dlg.ShowDialog() != true) return;
        try
        {
            var text = File.ReadAllText(dlg.FileName);
            var profile = Store.Import(text, out var message);
            StatusText = message;
            if (profile == null) { State.Error("Collection", message); return; }
            State.Ok("Collection", message);
            Refresh();
            Selected = Skins.FirstOrDefault(s => !s.BuiltIn && s.Name == profile.Name) ?? Selected;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            StatusText = "Could not read the skin file: " + ex.Message;
        }
    }

    [RelayCommand(CanExecute = nameof(HasSelection))]
    private void Export()
    {
        if (Selected == null) return;
        var dlg = new SaveFileDialog
        {
            Title = "Export skin",
            Filter = "FORGE X skin (*.json)|*.json",
            FileName = Selected.Name.Replace(' ', '-') + ".bsi-skin.json",
        };
        if (dlg.ShowDialog() != true) return;
        var path = Store.Export(Selected, dlg.FileName, out var message);
        StatusText = message;
        if (path != null) State.Ok("Collection", message + " → " + path);
        else State.Error("Collection", message);
    }

    [RelayCommand(CanExecute = nameof(HasSelection))]
    private void Delete()
    {
        if (Selected == null) return;
        if (Selected.BuiltIn) { StatusText = "Built-in packs cannot be deleted."; return; }
        var answer = MessageBox.Show(
            $"Delete “{Selected.Name}” from the collection library?\n\n{Selected.Path}",
            "FORGE X — Collection", MessageBoxButton.YesNo, MessageBoxImage.Question);
        if (answer != MessageBoxResult.Yes) return;
        var deleted = Store.Delete(Selected, out var message);
        StatusText = message;
        if (deleted) { State.Ok("Collection", message); Refresh(); }
        else State.Error("Collection", message);
    }

    [RelayCommand(CanExecute = nameof(HasSelection))]
    private void Duplicate()
    {
        if (Selected == null) return;
        var profile = Store.Load(Selected, out var message);
        if (profile == null) { StatusText = message; return; }
        profile.Name = (profile.Name.Length > 60 ? profile.Name[..60] : profile.Name) + " copy";
        var saved = Store.Save(profile, out message);
        StatusText = message;
        if (saved) { State.Ok("Collection", message); Refresh(); }
        else State.Error("Collection", message);
    }

    [RelayCommand]
    private void OpenFolder()
    {
        Directory.CreateDirectory(Store.Root);
        NativeMethods.OpenFolder(Store.Root);
    }
}
