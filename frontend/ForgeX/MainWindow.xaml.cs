using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using ForgeX.Core;
using ForgeX.ViewModels;

namespace ForgeX;

public partial class MainWindow : Window
{
    private readonly MainViewModel _vm;
    private readonly SettingsStore _settings;

    public MainWindow(MainViewModel vm, SettingsStore settings)
    {
        InitializeComponent();
        _vm = vm;
        _settings = settings;
        DataContext = vm;

        Width = Math.Max(1120, settings.Current.WindowWidth);
        Height = Math.Max(700, settings.Current.WindowHeight);

        SourceInitialized += (_, _) =>
        {
            var hwnd = new System.Windows.Interop.WindowInteropHelper(this).Handle;
            NativeMethods.ApplyDarkChrome(hwnd);
        };
        Loaded += (_, _) =>
        {
            if (settings.Current.Maximized) WindowState = WindowState.Maximized;
            UpdateMaxGlyph();
            if (Motion.Decorations)
            {
                RootGrid.Opacity = 0;
                RootGrid.BeginAnimation(UIElement.OpacityProperty,
                    new System.Windows.Media.Animation.DoubleAnimation(0, 1, TimeSpan.FromMilliseconds(320))
                    {
                        EasingFunction = new System.Windows.Media.Animation.CubicEase
                        { EasingMode = System.Windows.Media.Animation.EasingMode.EaseOut }
                    });
            }
        };
        StateChanged += (_, _) => UpdateMaxGlyph();
        Closing += (_, _) => SaveGeometry();
    }

    private void SaveGeometry()
    {
        _settings.Current.Maximized = WindowState == WindowState.Maximized;
        if (WindowState == WindowState.Normal)
        {
            _settings.Current.WindowWidth = Width;
            _settings.Current.WindowHeight = Height;
        }
        _settings.Save();
    }

    private void UpdateMaxGlyph() =>
        MaxGlyph.Text = WindowState == WindowState.Maximized ? "\uE923" : "\uE922";

    private void Minimize_Click(object sender, RoutedEventArgs e) => WindowState = WindowState.Minimized;

    private void Maximize_Click(object sender, RoutedEventArgs e) =>
        WindowState = WindowState == WindowState.Maximized ? WindowState.Normal : WindowState.Maximized;

    private void Close_Click(object sender, RoutedEventArgs e) => Close();

    private void ToggleLog_Click(object sender, RoutedEventArgs e) => _vm.ToggleLogCommand.Execute(null);

    // ------------------------------------------------------------ capture
    public async Task RunCaptureAsync(string dir)
    {
        Directory.CreateDirectory(dir);
        WindowState = WindowState.Normal;
        Width = 1440;
        Height = 900;
        await SettleAsync(800);

        _vm.Auth.SignOut();
        await SettleAsync(600);
        Capture(Path.Combine(dir, "00-gate.png"));

        _vm.Auth.EnterPreview();
        _vm.LogOpen = true;
        await SettleAsync(600);

        int index = 1;
        foreach (var section in _vm.Sections)
        {
            foreach (var item in section.Items)
            {
                _vm.NavigateCommand.Execute(item);
                if (item.Page is IActivatable activatable)
                    await activatable.ActivateAsync();
                await WaitIdleAsync(item.Page, TimeSpan.FromSeconds(25));
                await SettleAsync(600);
                Capture(Path.Combine(dir, $"{index:00}-{item.Key}.png"));
                index++;
            }
        }
        Close();
    }

    private async Task WaitIdleAsync(object page, TimeSpan timeout)
    {
        var deadline = DateTime.UtcNow + timeout;
        while (DateTime.UtcNow < deadline)
        {
            var loading = page is PageViewModel p && p.IsLoading;
            if (!_vm.State.Busy && !loading) return;
            await Task.Delay(150);
        }
    }

    private async Task SettleAsync(int ms)
    {
        await Dispatcher.InvokeAsync(() => { }, DispatcherPriority.ApplicationIdle);
        await Task.Delay(ms);
        await Dispatcher.InvokeAsync(() => { }, DispatcherPriority.Render);
    }

    private void Capture(string path)
    {
        RootGrid.UpdateLayout();
        var dpi = VisualTreeHelper.GetDpi(this);
        int w = (int)Math.Ceiling(RootGrid.ActualWidth * dpi.DpiScaleX);
        int h = (int)Math.Ceiling(RootGrid.ActualHeight * dpi.DpiScaleY);
        if (w <= 0 || h <= 0) return;
        var bmp = new RenderTargetBitmap(w, h, 96 * dpi.DpiScaleX, 96 * dpi.DpiScaleY, PixelFormats.Pbgra32);
        bmp.Render(RootGrid);
        var enc = new PngBitmapEncoder();
        enc.Frames.Add(BitmapFrame.Create(bmp));
        using var fs = File.Create(path);
        enc.Save(fs);
    }
}
