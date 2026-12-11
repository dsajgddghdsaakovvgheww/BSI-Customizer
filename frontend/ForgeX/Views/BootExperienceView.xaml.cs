using System.Collections.Specialized;
using System.Windows.Controls;
using ForgeX.ViewModels;

namespace ForgeX.Views;

public partial class BootExperienceView : UserControl
{
    private INotifyCollectionChanged? _observed;

    public BootExperienceView()
    {
        InitializeComponent();
        Loaded += (_, _) => Observe(DataContext as BootExperienceViewModel);
        DataContextChanged += (_, e) => Observe(e.NewValue as BootExperienceViewModel);
        Unloaded += (_, _) => Observe(null);
    }

    private void Observe(BootExperienceViewModel? vm)
    {
        if (ReferenceEquals(vm?.Logs, _observed)) return;
        if (_observed != null) _observed.CollectionChanged -= OnLogsChanged;
        _observed = vm?.Logs;
        if (_observed != null) _observed.CollectionChanged += OnLogsChanged;
    }

    private void OnLogsChanged(object? sender, NotifyCollectionChangedEventArgs e)
    {
        if (e.Action != NotifyCollectionChangedAction.Add) return;
        // Never scroll synchronously here: doing layout while the collection is still
        // raising its notification makes the virtualizing generator inconsistent.
        Dispatcher.BeginInvoke(() =>
        {
            if (LogList.Items.Count > 0) LogList.ScrollIntoView(LogList.Items[^1]);
        }, System.Windows.Threading.DispatcherPriority.Background);
    }
}
