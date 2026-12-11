using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Windows.Data;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using ForgeX.Core;
using ForgeX.Models;

namespace ForgeX.ViewModels;

public sealed partial class LogsViewModel : PageViewModel
{
    public ICollectionView View { get; }
    [ObservableProperty] private string _search = "";

    public LogsViewModel(AppState state) : base(state)
    {
        View = CollectionViewSource.GetDefaultView(state.Log);
        View.Filter = o => o is LogEntry e &&
            (string.IsNullOrWhiteSpace(Search) ||
             e.Message.Contains(Search, StringComparison.OrdinalIgnoreCase) ||
             e.Source.Contains(Search, StringComparison.OrdinalIgnoreCase));
    }

    protected override Task LoadAsync() => Task.CompletedTask;

    partial void OnSearchChanged(string value) => View.Refresh();

    [RelayCommand]
    private void CopyAll()
    {
        try
        {
            var text = string.Join(Environment.NewLine,
                State.Log.Reverse().Select(e => $"{e.Time:HH:mm:ss} [{e.LevelLabel}] {e.Source}: {e.Message}"));
            System.Windows.Clipboard.SetText(text);
        }
        catch { }
    }

    [RelayCommand]
    private void Clear()
    {
        State.Log.Clear();
        View.Refresh();
    }
}
