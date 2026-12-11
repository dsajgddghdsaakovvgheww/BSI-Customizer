using CommunityToolkit.Mvvm.ComponentModel;
using ForgeX.Core;

namespace ForgeX.ViewModels;

public interface IActivatable
{
    Task ActivateAsync();
}

public abstract partial class PageViewModel : ObservableObject, IActivatable
{
    protected readonly AppState State;
    private bool _loaded;

    [ObservableProperty] private bool _isLoading;
    [ObservableProperty] private string _loadNote = "";

    protected PageViewModel(AppState state) => State = state;

    public bool Loaded => _loaded;

    public async Task ActivateAsync()
    {
        if (_loaded) return;
        _loaded = true;
        await LoadAsync();
    }

    protected virtual Task LoadAsync() => Task.CompletedTask;
}
