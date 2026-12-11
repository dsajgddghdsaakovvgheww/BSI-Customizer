using System.ComponentModel;
using System.Windows;
using System.Windows.Controls;
using ForgeX.Controls;
using ForgeX.ViewModels;
using ICSharpCode.AvalonEdit.Rendering;
using ICSharpCode.AvalonEdit.Search;

namespace ForgeX.Views;

public partial class ResourceExplorerView : UserControl
{
    private ResourceExplorerViewModel? _vm;
    private bool _suppress;
    private bool _searchInstalled;

    public ResourceExplorerView()
    {
        InitializeComponent();
        Loaded += OnLoaded;
        DataContextChanged += (_, _) => Hook(DataContext as ResourceExplorerViewModel);
    }

    private void OnLoaded(object sender, RoutedEventArgs e)
    {
        Editor.Options.ConvertTabsToSpaces = true;
        Editor.Options.IndentationSize = 2;
        Editor.TextArea.TextView.BackgroundRenderers.Add(new CurrentLineRenderer(Editor));
        Editor.TextArea.Caret.PositionChanged += (_, _) =>
            Editor.TextArea.TextView.InvalidateLayer(KnownLayer.Background);

        if (!_searchInstalled)
        {
            SearchPanel.Install(Editor);
            _searchInstalled = true;
        }
        Hook(DataContext as ResourceExplorerViewModel);
        PushText();
    }

    private void Hook(ResourceExplorerViewModel? vm)
    {
        if (ReferenceEquals(_vm, vm)) return;
        if (_vm != null) _vm.PropertyChanged -= OnVmPropertyChanged;
        _vm = vm;
        if (_vm != null) _vm.PropertyChanged += OnVmPropertyChanged;
        PushText();
    }

    private void OnVmPropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(ResourceExplorerViewModel.EditorText)) PushText();
    }

    private void PushText()
    {
        var text = _vm?.EditorText ?? "";
        if (Editor.Text == text) return;
        _suppress = true;
        try
        {
            double offset = Editor.CaretOffset;
            Editor.Text = text;
            Editor.CaretOffset = Math.Min((int)offset, Editor.Document.TextLength);
        }
        finally
        {
            _suppress = false;
        }
    }

    private void OnEditorTextChanged(object sender, EventArgs e)
    {
        if (_suppress || _vm == null) return;
        if (_vm.EditorText != Editor.Text) _vm.EditorText = Editor.Text;
    }
}
