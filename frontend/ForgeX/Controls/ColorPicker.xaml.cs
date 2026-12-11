using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;

namespace ForgeX.Controls;

public partial class ColorPicker : UserControl
{
    public static readonly DependencyProperty SelectedColorProperty = DependencyProperty.Register(
        nameof(SelectedColor), typeof(Color), typeof(ColorPicker),
        new FrameworkPropertyMetadata(Colors.White, FrameworkPropertyMetadataOptions.BindsTwoWayByDefault,
            OnSelectedColorChanged));

    public Color SelectedColor
    {
        get => (Color)GetValue(SelectedColorProperty);
        set => SetValue(SelectedColorProperty, value);
    }

    private double _h;
    private double _s;
    private double _v = 1;
    private byte _a = 255;
    private bool _internal;

    public ColorPicker()
    {
        InitializeComponent();
        Loaded += (_, _) => ApplyFromColor(SelectedColor);
        SizeChanged += (_, _) => UpdateVisuals();
    }

    private static void OnSelectedColorChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
    {
        var picker = (ColorPicker)d;
        if (picker._internal) return;
        if (!picker.IsLoaded) return;
        picker.ApplyFromColor((Color)e.NewValue);
    }

    private void ApplyFromColor(Color c)
    {
        _a = c.A;
        RgbToHsv(c.R, c.G, c.B, out _h, out _s, out _v);
        UpdateVisuals();
    }

    private void Commit()
    {
        var c = FromHsv(_h, _s, _v, _a);
        _internal = true;
        SelectedColor = c;
        _internal = false;
        UpdateVisuals();
    }

    private void UpdateVisuals()
    {
        if (SvGrid == null) return;
        SvHueRect.Fill = new SolidColorBrush(FromHsv(_h, 1, 1, 255));

        double w = SvGrid.ActualWidth, h = SvGrid.ActualHeight;
        if (w > 0 && h > 0)
        {
            Canvas.SetLeft(SvThumb, _s * w - 6);
            Canvas.SetTop(SvThumb, (1 - _v) * h - 6);
        }

        double hw = HueGrid.ActualWidth;
        if (hw > 0)
        {
            Canvas.SetLeft(HueThumb, _h / 360.0 * hw - 7);
            Canvas.SetTop(HueThumb, -1);
        }

        var solid = FromHsv(_h, _s, _v, 255);
        AlphaRect.Fill = new LinearGradientBrush(Color.FromArgb(0, solid.R, solid.G, solid.B), solid, 0);
        double aw = AlphaGrid.ActualWidth;
        if (aw > 0)
        {
            Canvas.SetLeft(AlphaThumb, _a / 255.0 * aw - 7);
            Canvas.SetTop(AlphaThumb, -1);
        }
    }

    private void OnSvDown(object sender, MouseButtonEventArgs e)
    {
        SvGrid.CaptureMouse();
        UpdateSv(e);
        e.Handled = true;
    }

    private void OnSvMove(object sender, MouseEventArgs e)
    {
        if (!SvGrid.IsMouseCaptured || e.LeftButton != MouseButtonState.Pressed) return;
        UpdateSv(e);
    }

    private void OnSvUp(object sender, MouseButtonEventArgs e)
    {
        if (SvGrid.IsMouseCaptured) SvGrid.ReleaseMouseCapture();
    }

    private void UpdateSv(MouseEventArgs e)
    {
        var p = e.GetPosition(SvGrid);
        double w = SvGrid.ActualWidth, h = SvGrid.ActualHeight;
        if (w <= 0 || h <= 0) return;
        _s = Math.Clamp(p.X / w, 0, 1);
        _v = Math.Clamp(1 - p.Y / h, 0, 1);
        Commit();
    }

    private void OnHueDown(object sender, MouseButtonEventArgs e)
    {
        HueGrid.CaptureMouse();
        UpdateHue(e);
        e.Handled = true;
    }

    private void OnHueMove(object sender, MouseEventArgs e)
    {
        if (!HueGrid.IsMouseCaptured || e.LeftButton != MouseButtonState.Pressed) return;
        UpdateHue(e);
    }

    private void OnHueUp(object sender, MouseButtonEventArgs e)
    {
        if (HueGrid.IsMouseCaptured) HueGrid.ReleaseMouseCapture();
    }

    private void UpdateHue(MouseEventArgs e)
    {
        double w = HueGrid.ActualWidth;
        if (w <= 0) return;
        _h = Math.Clamp(e.GetPosition(HueGrid).X / w, 0, 1) * 360;
        if (_h >= 360) _h = 359.999;
        Commit();
    }

    private void OnAlphaDown(object sender, MouseButtonEventArgs e)
    {
        AlphaGrid.CaptureMouse();
        UpdateAlpha(e);
        e.Handled = true;
    }

    private void OnAlphaMove(object sender, MouseEventArgs e)
    {
        if (!AlphaGrid.IsMouseCaptured || e.LeftButton != MouseButtonState.Pressed) return;
        UpdateAlpha(e);
    }

    private void OnAlphaUp(object sender, MouseButtonEventArgs e)
    {
        if (AlphaGrid.IsMouseCaptured) AlphaGrid.ReleaseMouseCapture();
    }

    private void UpdateAlpha(MouseEventArgs e)
    {
        double w = AlphaGrid.ActualWidth;
        if (w <= 0) return;
        _a = (byte)Math.Round(Math.Clamp(e.GetPosition(AlphaGrid).X / w, 0, 1) * 255);
        Commit();
    }

    private static void RgbToHsv(byte r, byte g, byte b, out double h, out double s, out double v)
    {
        double rd = r / 255.0, gd = g / 255.0, bd = b / 255.0;
        double max = Math.Max(rd, Math.Max(gd, bd));
        double min = Math.Min(rd, Math.Min(gd, bd));
        double delta = max - min;
        v = max;
        s = max <= 0 ? 0 : delta / max;
        if (delta <= 0)
        {
            h = 0;
            return;
        }
        if (max == rd) h = 60 * (((gd - bd) / delta) % 6);
        else if (max == gd) h = 60 * ((bd - rd) / delta + 2);
        else h = 60 * ((rd - gd) / delta + 4);
        if (h < 0) h += 360;
    }

    private static Color FromHsv(double hDeg, double s, double v, byte a)
    {
        double hh = ((hDeg % 360) + 360) % 360;
        double c = v * s;
        double x = c * (1 - Math.Abs((hh / 60) % 2 - 1));
        double m = v - c;
        double r = 0, g = 0, b = 0;
        if (hh < 60) { r = c; g = x; }
        else if (hh < 120) { r = x; g = c; }
        else if (hh < 180) { g = c; b = x; }
        else if (hh < 240) { g = x; b = c; }
        else if (hh < 300) { r = x; b = c; }
        else { r = c; b = x; }
        return Color.FromArgb(a,
            (byte)Math.Round((r + m) * 255),
            (byte)Math.Round((g + m) * 255),
            (byte)Math.Round((b + m) * 255));
    }
}
