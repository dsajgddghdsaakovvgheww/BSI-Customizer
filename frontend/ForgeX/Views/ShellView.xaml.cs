using System.ComponentModel;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Threading;
using ForgeX.Core;
using ForgeX.ViewModels;

namespace ForgeX.Views;

public partial class ShellView : UserControl
{
    private MainViewModel? _wired;
    private bool _entranceDone;
    private bool _motionHooked;
    private bool _themeHooked;

    private sealed class Flake
    {
        public required TextBlock View { get; init; }
        public double BaseX;
        public double Y;
        public double Size;
        public double Speed;
        public double Sway;
        public double Phase;
        public double Alpha;
    }

    private readonly List<Flake> _flakes = new();
    private readonly Random _rng = new();
    private DispatcherTimer? _snowTimer;
    private double _snowClock;

    public ShellView()
    {
        InitializeComponent();
        Loaded += OnLoaded;
        Unloaded += OnUnloaded;
        DataContextChanged += OnDataContextChanged;
        IsVisibleChanged += OnIsVisibleChanged;
        SnowLayer.SizeChanged += (_, _) => { if (_snowTimer != null) BuildSnow(); };
    }

    private MainViewModel? Vm => DataContext as MainViewModel;

    // ------------------------------------------------------------ lifecycle
    private void OnLoaded(object sender, RoutedEventArgs e)
    {
        if (!_motionHooked)
        {
            Motion.PreferencesChanged += OnMotionPreferencesChanged;
            _motionHooked = true;
        }
        if (!_themeHooked)
        {
            ThemeService.ThemeChanged += OnThemeChanged;
            _themeHooked = true;
        }
        Wire(Vm);
        if (!_entranceDone && IsVisible)
        {
            _entranceDone = true;
            RunEntrance();
        }
        UpdateAmbient();
        UpdateBusyAnimation();
        UpdateSnow();
    }

    private void OnUnloaded(object sender, RoutedEventArgs e)
    {
        if (_motionHooked)
        {
            Motion.PreferencesChanged -= OnMotionPreferencesChanged;
            _motionHooked = false;
        }
        if (_themeHooked)
        {
            ThemeService.ThemeChanged -= OnThemeChanged;
            _themeHooked = false;
        }
        StopSnow();
        Unwire();
    }

    private void OnIsVisibleChanged(object sender, DependencyPropertyChangedEventArgs e)
    {
        if (!IsVisible || _entranceDone) return;
        _entranceDone = true;
        RunEntrance();
    }

    private void OnDataContextChanged(object sender, DependencyPropertyChangedEventArgs e)
    {
        Wire(Vm);
        UpdateBusyAnimation();
    }

    private void Wire(MainViewModel? vm)
    {
        if (ReferenceEquals(_wired, vm)) return;
        Unwire();
        _wired = vm;
        if (vm == null) return;
        vm.PropertyChanged += OnVmChanged;
        vm.State.PropertyChanged += OnStateChanged;
    }

    private void Unwire()
    {
        if (_wired == null) return;
        _wired.PropertyChanged -= OnVmChanged;
        _wired.State.PropertyChanged -= OnStateChanged;
        _wired = null;
    }

    private void OnVmChanged(object? sender, PropertyChangedEventArgs e)
    {
        switch (e.PropertyName)
        {
            case nameof(MainViewModel.CurrentPage):
                Motion.Enter(PageHost, 14, 280);
                break;
            case nameof(MainViewModel.LogOpen):
                if (_wired?.LogOpen == true)
                    Dispatcher.BeginInvoke(() => Motion.Enter(LogDrawer, 10, 220),
                        DispatcherPriority.Loaded);
                break;
        }
    }

    private void OnStateChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(AppState.Busy)) UpdateBusyAnimation();
    }

    private void OnMotionPreferencesChanged()
    {
        UpdateAmbient();
        UpdateBusyAnimation();
        UpdateSnow();
    }

    private void OnThemeChanged()
    {
        Motion.Fade(ShellRoot, 260);
        if (_snowTimer != null) BuildSnow();
    }

    // ------------------------------------------------------------ snowfall
    private void UpdateSnow()
    {
        if (Motion.Snowfall)
        {
            if (_snowTimer == null)
            {
                BuildSnow();
                _snowTimer = new DispatcherTimer(DispatcherPriority.Background)
                {
                    Interval = TimeSpan.FromMilliseconds(33)
                };
                _snowTimer.Tick += OnSnowTick;
                _snowTimer.Start();
            }
        }
        else
        {
            StopSnow();
        }
    }

    private void StopSnow()
    {
        if (_snowTimer != null)
        {
            _snowTimer.Stop();
            _snowTimer.Tick -= OnSnowTick;
            _snowTimer = null;
        }
        SnowLayer.Children.Clear();
        _flakes.Clear();
    }

    private void BuildSnow()
    {
        SnowLayer.Children.Clear();
        _flakes.Clear();
        var w = SnowLayer.ActualWidth > 0 ? SnowLayer.ActualWidth : 1440;
        var h = SnowLayer.ActualHeight > 0 ? SnowLayer.ActualHeight : 900;
        var tint = Application.Current?.TryFindResource("Brush.Snow") as Brush ?? Brushes.White;
        int count = (int)Math.Clamp(w * h / 26000.0, 30, 90);

        for (int i = 0; i < count; i++)
        {
            var size = 5 + _rng.NextDouble() * 11;
            var flake = new Flake
            {
                View = new TextBlock
                {
                    Text = _rng.Next(6) == 0 ? "\u2745" : _rng.Next(4) == 0 ? "\u2746" : "\u2744",
                    FontFamily = new FontFamily("Segoe UI Symbol"),
                    FontSize = size,
                    Foreground = tint,
                    Opacity = 0.10 + _rng.NextDouble() * 0.45,
                    IsHitTestVisible = false,
                    CacheMode = new BitmapCache()
                },
                BaseX = _rng.NextDouble() * w,
                Y = _rng.NextDouble() * h,
                Size = size,
                Speed = 14 + _rng.NextDouble() * 34,
                Sway = 8 + _rng.NextDouble() * 22,
                Phase = _rng.NextDouble() * Math.PI * 2,
                Alpha = 0
            };
            Canvas.SetLeft(flake.View, flake.BaseX);
            Canvas.SetTop(flake.View, flake.Y);
            SnowLayer.Children.Add(flake.View);
            _flakes.Add(flake);
        }
    }

    private void OnSnowTick(object? sender, EventArgs e)
    {
        var w = SnowLayer.ActualWidth > 0 ? SnowLayer.ActualWidth : 1440;
        var h = SnowLayer.ActualHeight > 0 ? SnowLayer.ActualHeight : 900;
        _snowClock += 0.033;
        foreach (var flake in _flakes)
        {
            flake.Y += flake.Speed * 0.033;
            if (flake.Y > h + 20)
            {
                flake.Y = -20;
                flake.BaseX = _rng.NextDouble() * w;
            }
            var drift = Math.Sin(_snowClock * 0.55 + flake.Phase) * flake.Sway;
            Canvas.SetLeft(flake.View, flake.BaseX + drift);
            Canvas.SetTop(flake.View, flake.Y);
        }
    }

    // ------------------------------------------------------------ motion
    private void RunEntrance()
    {
        if (!Motion.Decorations) return;
        Motion.Fade(ShellRoot, 300);
        Motion.Enter(SidebarRoot, 16, 420);
        Motion.Enter(HeaderHost, 12, 380, 50);
        Motion.Enter(PageHost, 18, 460, 110);
    }

    private void UpdateAmbient()
    {
        if (Motion.Decorations)
        {
            var drift = new DoubleAnimation(-240, 240, TimeSpan.FromSeconds(46))
            {
                AutoReverse = true,
                RepeatBehavior = RepeatBehavior.Forever,
                EasingFunction = new SineEase { EasingMode = EasingMode.EaseInOut }
            };
            BandShift.BeginAnimation(TranslateTransform.XProperty, drift);
        }
        else
        {
            BandShift.BeginAnimation(TranslateTransform.XProperty, null);
            BandShift.X = -240;
        }
    }

    private void UpdateBusyAnimation()
    {
        var busy = _wired?.State.Busy == true;
        if (!busy || !Motion.Decorations)
        {
            BusyShift.BeginAnimation(TranslateTransform.XProperty, null);
            BusyShift.X = -260;
            return;
        }
        var width = BusyLine.ActualWidth > 0 ? BusyLine.ActualWidth : 1600;
        var sweep = new DoubleAnimation(-260, width + 40, TimeSpan.FromSeconds(1.35))
        {
            RepeatBehavior = RepeatBehavior.Forever,
            EasingFunction = new SineEase { EasingMode = EasingMode.EaseInOut }
        };
        BusyShift.BeginAnimation(TranslateTransform.XProperty, sweep);
    }

    // ------------------------------------------------------------ log buttons
    private void CopyLog_Click(object sender, RoutedEventArgs e)
    {
        try
        {
            System.Windows.Clipboard.SetText(
                string.Join(Environment.NewLine,
                    Vm?.State.Log.Reverse().Select(x => $"{x.Time:HH:mm:ss} [{x.LevelLabel}] {x.Source}: {x.Message}")
                    ?? Array.Empty<string>()));
        }
        catch { }
    }

    private void ClearLog_Click(object sender, RoutedEventArgs e) => Vm?.State.Log.Clear();

    private void CloseLog_Click(object sender, RoutedEventArgs e)
    {
        if (Vm != null) Vm.LogOpen = false;
    }
}
