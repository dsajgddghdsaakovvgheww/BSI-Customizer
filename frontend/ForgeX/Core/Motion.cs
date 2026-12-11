using System.Runtime.CompilerServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Documents;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Shapes;

namespace ForgeX.Core;

/// <summary>
/// Central switch for decorative motion. System reduced-motion always wins.
/// Functional feedback (busy indicator, page transitions) also respects it.
/// </summary>
public static class Motion
{
    private static SettingsStore? _settings;

    public static event Action? PreferencesChanged;

    public static void Attach(SettingsStore settings) => _settings = settings;

    public static bool SystemAllows => SystemParameters.ClientAreaAnimation;

    public static bool Decorations => SystemAllows && (_settings?.Current.DecorativeMotion ?? true);

    public static bool Snowfall => Decorations && (_settings?.Current.Snowfall ?? true);

    public static void NotifyPreferencesChanged() => PreferencesChanged?.Invoke();

    public static IEasingFunction Ease => new CubicEase { EasingMode = EasingMode.EaseOut };

    public static void Enter(FrameworkElement el, double fromY = 12, double ms = 260, double delayMs = 0)
    {
        if (!Decorations) return;
        var slide = new TranslateTransform(0, fromY);
        el.RenderTransform = slide;
        el.Opacity = 0;

        var duration = TimeSpan.FromMilliseconds(ms);
        var ease = Ease;
        var fade = new DoubleAnimation(0, 1, duration) { EasingFunction = ease };
        var move = new DoubleAnimation(fromY, 0, duration) { EasingFunction = ease };
        if (delayMs > 0)
        {
            var begin = TimeSpan.FromMilliseconds(delayMs);
            fade.BeginTime = begin;
            move.BeginTime = begin;
            el.Opacity = 0;
        }
        el.BeginAnimation(UIElement.OpacityProperty, fade);
        slide.BeginAnimation(TranslateTransform.YProperty, move);
    }

    public static void Fade(FrameworkElement el, double ms = 220, double delayMs = 0)
    {
        if (!Decorations) return;
        var fade = new DoubleAnimation(0, 1, TimeSpan.FromMilliseconds(ms)) { EasingFunction = Ease };
        if (delayMs > 0) fade.BeginTime = TimeSpan.FromMilliseconds(delayMs);
        el.Opacity = 0;
        el.BeginAnimation(UIElement.OpacityProperty, fade);
    }

    // ---------------------------------------------------------- error shake
    private static readonly DependencyProperty ShakeKeyProperty =
        DependencyProperty.RegisterAttached("ShakeKey", typeof(object), typeof(Motion),
            new PropertyMetadata(null, OnShakeKeyChanged));

    public static void SetShakeKey(DependencyObject obj, object value) => obj.SetValue(ShakeKeyProperty, value);
    public static object? GetShakeKey(DependencyObject obj) => obj.GetValue(ShakeKeyProperty);

    private static void OnShakeKeyChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
    {
        if (d is not FrameworkElement el) return;
        if (e.NewValue == null || string.IsNullOrWhiteSpace(e.NewValue.ToString())) return;
        if (!Decorations) return;

        var slide = el.RenderTransform as TranslateTransform
                    ?? new TranslateTransform();
        el.RenderTransform = slide;
        var shake = new DoubleAnimationUsingKeyFrames { Duration = TimeSpan.FromMilliseconds(380) };
        foreach (var (value, ms) in new[] { (-5.0, 0), (5.0, 60), (-4.0, 120), (3.0, 180), (-2.0, 240), (0.0, 300) })
            shake.KeyFrames.Add(new LinearDoubleKeyFrame(value, KeyTime.FromTimeSpan(TimeSpan.FromMilliseconds(ms))));
        slide.BeginAnimation(TranslateTransform.XProperty, shake);
    }

    // ---------------------------------------------------------- success pop
    private static readonly DependencyProperty PopKeyProperty =
        DependencyProperty.RegisterAttached("PopKey", typeof(object), typeof(Motion),
            new PropertyMetadata(null, OnPopKeyChanged));

    public static void SetPopKey(DependencyObject obj, object value) => obj.SetValue(PopKeyProperty, value);
    public static object? GetPopKey(DependencyObject obj) => obj.GetValue(PopKeyProperty);

    private static void OnPopKeyChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
    {
        if (d is not FrameworkElement el || !Decorations) return;
        var truthy = e.NewValue switch { null => false, bool b => b, string s => s.Length > 0, _ => true };
        if (!truthy) return;

        el.RenderTransformOrigin = new Point(0.5, 0.5);
        var scale = new ScaleTransform(0.96, 0.96);
        el.RenderTransform = scale;
        el.Opacity = 0;
        var duration = TimeSpan.FromMilliseconds(320);
        el.BeginAnimation(UIElement.OpacityProperty, new DoubleAnimation(0, 1, duration) { EasingFunction = Ease });
        var pop = new DoubleAnimation(0.96, 1, duration) { EasingFunction = new BackEase { EasingMode = EasingMode.EaseOut, Amplitude = 0.35 } };
        scale.BeginAnimation(ScaleTransform.ScaleXProperty, pop);
        scale.BeginAnimation(ScaleTransform.ScaleYProperty, pop);
    }

    // ---------------------------------------------------------- button ripple
    private static readonly DependencyProperty RippleProperty =
        DependencyProperty.RegisterAttached("Ripple", typeof(bool), typeof(Motion),
            new PropertyMetadata(false, OnRippleChanged));

    public static void SetRipple(DependencyObject obj, bool value) => obj.SetValue(RippleProperty, value);
    public static bool GetRipple(DependencyObject obj) => (bool)obj.GetValue(RippleProperty);

    private static void OnRippleChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
    {
        if (d is not Button button) return;
        if (e.NewValue is true)
            button.PreviewMouseLeftButtonDown += OnRippleDown;
        else
            button.PreviewMouseLeftButtonDown -= OnRippleDown;
    }

    private static void OnRippleDown(object sender, MouseButtonEventArgs e)
    {
        if (sender is not Button button || !Decorations) return;
        var layer = AdornerLayer.GetAdornerLayer(button);
        if (layer == null) return;

        var point = e.GetPosition(button);
        var w = button.ActualWidth;
        var h = button.ActualHeight;
        if (w <= 0 || h <= 0) return;
        var dx = Math.Max(point.X, w - point.X);
        var dy = Math.Max(point.Y, h - point.Y);
        var target = Math.Max(1.0, Math.Sqrt(dx * dx + dy * dy) * 2.0 / 64.0);

        var ripple = new RippleAdorner(button, point, target);
        layer.Add(ripple);
        ripple.Begin(() => layer.Remove(ripple));
    }

    // ---------------------------------------------------------- card spotlight
    private static readonly ConditionalWeakTable<FrameworkElement, CardSpotlightAdorner> Spotlights = new();

    private static readonly DependencyProperty SpotlightProperty =
        DependencyProperty.RegisterAttached("Spotlight", typeof(bool), typeof(Motion),
            new PropertyMetadata(false, OnSpotlightChanged));

    public static void SetSpotlight(DependencyObject obj, bool value) => obj.SetValue(SpotlightProperty, value);
    public static bool GetSpotlight(DependencyObject obj) => (bool)obj.GetValue(SpotlightProperty);

    private static void OnSpotlightChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
    {
        if (d is not FrameworkElement el) return;
        if (e.NewValue is true)
        {
            el.MouseEnter += OnSpotlightEnter;
            el.MouseMove += OnSpotlightMove;
            el.MouseLeave += OnSpotlightLeave;
            el.Unloaded += OnSpotlightUnloaded;
        }
        else
        {
            el.MouseEnter -= OnSpotlightEnter;
            el.MouseMove -= OnSpotlightMove;
            el.MouseLeave -= OnSpotlightLeave;
            el.Unloaded -= OnSpotlightUnloaded;
            HideSpotlight(el);
        }
    }

    private static void OnSpotlightEnter(object sender, MouseEventArgs e)
    {
        if (sender is not FrameworkElement el || !Decorations) return;
        var layer = AdornerLayer.GetAdornerLayer(el);
        if (layer == null) return;
        var glow = Spotlights.GetValue(el, key => new CardSpotlightAdorner(key));
        glow.Show(layer);
        glow.Move(e.GetPosition(el));
    }

    private static void OnSpotlightMove(object sender, MouseEventArgs e)
    {
        if (!Decorations || sender is not FrameworkElement el) return;
        if (Spotlights.TryGetValue(el, out var glow)) glow.Move(e.GetPosition(el));
    }

    private static void OnSpotlightLeave(object sender, MouseEventArgs e)
    {
        if (sender is FrameworkElement el) HideSpotlight(el);
    }

    private static void OnSpotlightUnloaded(object sender, RoutedEventArgs e)
    {
        if (sender is FrameworkElement el) HideSpotlight(el);
    }

    private static void HideSpotlight(FrameworkElement el)
    {
        if (Spotlights.TryGetValue(el, out var glow)) glow.Hide();
    }

    // ---------------------------------------------------------- log lines
    private static readonly DependencyProperty LineInProperty =
        DependencyProperty.RegisterAttached("LineIn", typeof(bool), typeof(Motion),
            new PropertyMetadata(false, OnLineInChanged));

    public static void SetLineIn(DependencyObject obj, bool value) => obj.SetValue(LineInProperty, value);
    public static bool GetLineIn(DependencyObject obj) => (bool)obj.GetValue(LineInProperty);

    private static void OnLineInChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
    {
        if (d is not FrameworkElement el || e.NewValue is not true) return;
        el.Loaded += (_, _) => AnimateLine(el);
    }

    private static void AnimateLine(FrameworkElement el)
    {
        if (!Decorations) return;
        var slide = new TranslateTransform(18, 0);
        el.RenderTransform = slide;
        el.Opacity = 0;
        el.BeginAnimation(UIElement.OpacityProperty,
            new DoubleAnimation(0, 1, TimeSpan.FromMilliseconds(220)) { EasingFunction = Ease });
        slide.BeginAnimation(TranslateTransform.XProperty,
            new DoubleAnimation(18, 0, TimeSpan.FromMilliseconds(260)) { EasingFunction = Ease });
    }
}

/// <summary>Mouse-down ripple drawn above a button and removed when it fades.</summary>
internal sealed class RippleAdorner : Adorner
{
    private const double Diameter = 64;
    private readonly Ellipse _ring;
    private readonly ScaleTransform _scale = new(0.25, 0.25);
    private readonly Point _origin;
    private readonly double _targetScale;

    public RippleAdorner(UIElement adorned, Point origin, double targetScale) : base(adorned)
    {
        IsHitTestVisible = false;
        _origin = origin;
        _targetScale = targetScale;
        _ring = new Ellipse
        {
            Width = Diameter,
            Height = Diameter,
            Fill = new RadialGradientBrush(Color.FromArgb(70, 255, 255, 255), Color.FromArgb(0, 255, 255, 255)),
            RenderTransform = _scale,
            RenderTransformOrigin = new Point(0.5, 0.5)
        };
        AddVisualChild(_ring);
        AddLogicalChild(_ring);
    }

    public void Begin(Action finished)
    {
        Dispatcher.BeginInvoke(() =>
        {
            var duration = TimeSpan.FromMilliseconds(460);
            var ease = new CubicEase { EasingMode = EasingMode.EaseOut };
            _scale.BeginAnimation(ScaleTransform.ScaleXProperty,
                new DoubleAnimation(0.25, _targetScale, duration) { EasingFunction = ease });
            _scale.BeginAnimation(ScaleTransform.ScaleYProperty,
                new DoubleAnimation(0.25, _targetScale, duration) { EasingFunction = ease });
            var fade = new DoubleAnimation(0.85, 0, duration) { EasingFunction = ease };
            fade.Completed += (_, _) => finished();
            _ring.BeginAnimation(OpacityProperty, fade);
        }, System.Windows.Threading.DispatcherPriority.Loaded);
    }

    protected override int VisualChildrenCount => 1;
    protected override Visual GetVisualChild(int index) => _ring;

    protected override Size MeasureOverride(Size constraint)
    {
        _ring.Measure(new Size(Diameter, Diameter));
        return AdornedElement.RenderSize;
    }

    protected override Size ArrangeOverride(Size finalSize)
    {
        _ring.Arrange(new Rect(_origin.X - Diameter / 2, _origin.Y - Diameter / 2, Diameter, Diameter));
        Clip = new RectangleGeometry(new Rect(0, 0, finalSize.Width, finalSize.Height), 6, 6);
        return finalSize;
    }
}

/// <summary>Soft radial light that follows the pointer across a card.</summary>
internal sealed class CardSpotlightAdorner : Adorner
{
    private readonly Border _glow;
    private readonly RadialGradientBrush _brush;
    private bool _active;

    public CardSpotlightAdorner(UIElement adorned) : base(adorned)
    {
        IsHitTestVisible = false;
        _brush = new RadialGradientBrush
        {
            MappingMode = BrushMappingMode.RelativeToBoundingBox,
            RadiusX = 0.45,
            RadiusY = 0.6
        };
        _brush.GradientStops.Add(new GradientStop(Color.FromArgb(0, 255, 255, 255), 0));
        _brush.GradientStops.Add(new GradientStop(Color.FromArgb(9, 255, 255, 255), 0.5));
        _brush.GradientStops.Add(new GradientStop(Color.FromArgb(0, 255, 255, 255), 1));
        _glow = new Border { Background = _brush, IsHitTestVisible = false };
        AddVisualChild(_glow);
        AddLogicalChild(_glow);
    }

    public void Show(AdornerLayer layer)
    {
        if (_active) return;
        layer.Add(this);
        _active = true;
    }

    public void Hide()
    {
        if (!_active) return;
        if (Parent is AdornerLayer layer) layer.Remove(this);
        _active = false;
    }

    public void Move(Point point)
    {
        var size = AdornedElement.RenderSize;
        if (size.Width <= 0 || size.Height <= 0) return;
        var center = new Point(point.X / size.Width, point.Y / size.Height);
        _brush.Center = center;
        _brush.GradientOrigin = center;
    }

    protected override int VisualChildrenCount => 1;
    protected override Visual GetVisualChild(int index) => _glow;

    protected override Size MeasureOverride(Size constraint)
    {
        _glow.Measure(AdornedElement.RenderSize);
        return AdornedElement.RenderSize;
    }

    protected override Size ArrangeOverride(Size finalSize)
    {
        _glow.Arrange(new Rect(finalSize));
        Clip = new RectangleGeometry(new Rect(0, 0, finalSize.Width, finalSize.Height), 8, 8);
        return finalSize;
    }
}
