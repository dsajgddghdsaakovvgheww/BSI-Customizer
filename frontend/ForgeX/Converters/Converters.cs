using System.Globalization;
using System.Windows;
using System.Windows.Data;
using System.Windows.Media;
using ForgeX.Models;

namespace ForgeX.Converters;

public sealed class BoolToVis : IValueConverter
{
    public object Convert(object value, Type t, object p, CultureInfo c) =>
        value is true ? Visibility.Visible : Visibility.Collapsed;
    public object ConvertBack(object value, Type t, object p, CultureInfo c) =>
        value is Visibility.Visible;
}

public sealed class InvBoolToVis : IValueConverter
{
    public object Convert(object value, Type t, object p, CultureInfo c) =>
        value is true ? Visibility.Collapsed : Visibility.Visible;
    public object ConvertBack(object value, Type t, object p, CultureInfo c) =>
        value is Visibility.Collapsed;
}

public sealed class NullToVis : IValueConverter
{
    public object Convert(object? value, Type t, object p, CultureInfo c) =>
        value == null ? Visibility.Collapsed : Visibility.Visible;
    public object ConvertBack(object value, Type t, object p, CultureInfo c) =>
        Binding.DoNothing;
}

public sealed class EmptyVis : IValueConverter
{
    public object Convert(object? value, Type t, object p, CultureInfo c) =>
        string.IsNullOrWhiteSpace(value as string) ? Visibility.Collapsed : Visibility.Visible;
    public object ConvertBack(object value, Type t, object p, CultureInfo c) =>
        Binding.DoNothing;
}

public sealed class FirstChar : IValueConverter
{
    public object Convert(object? value, Type t, object p, CultureInfo c)
    {
        var s = value as string;
        return string.IsNullOrWhiteSpace(s) ? "?" : s.Trim()[..1].ToUpperInvariant();
    }
    public object ConvertBack(object value, Type t, object p, CultureInfo c) =>
        Binding.DoNothing;
}

public sealed class ToneBrush : IValueConverter
{
    public object Convert(object? value, Type t, object p, CultureInfo c)
    {
        var key = value as string;
        return key switch
        {
            "ok" => new SolidColorBrush(Color.FromRgb(0x70, 0xB5, 0x8C)),
            "warn" => new SolidColorBrush(Color.FromRgb(0xD6, 0xAA, 0x69)),
            "bad" => new SolidColorBrush(Color.FromRgb(0xD4, 0x7C, 0x7C)),
            _ => new SolidColorBrush(Color.FromRgb(0x73, 0x7D, 0x89)),
        };
    }
    public object ConvertBack(object value, Type t, object p, CultureInfo c) =>
        Binding.DoNothing;
}

public sealed class LevelBrush : IValueConverter
{
    public object Convert(object? value, Type t, object p, CultureInfo c)
    {
        return value switch
        {
            LogLevel.Ok => new SolidColorBrush(Color.FromRgb(0x70, 0xB5, 0x8C)),
            LogLevel.Warn => new SolidColorBrush(Color.FromRgb(0xD6, 0xAA, 0x69)),
            LogLevel.Error => new SolidColorBrush(Color.FromRgb(0xD4, 0x7C, 0x7C)),
            _ => new SolidColorBrush(Color.FromRgb(0x73, 0x7D, 0x89)),
        };
    }
    public object ConvertBack(object value, Type t, object p, CultureInfo c) =>
        Binding.DoNothing;
}

public sealed class SidebarWidth : IValueConverter
{
    public object Convert(object? value, Type t, object p, CultureInfo c) =>
        new GridLength(value is true ? 56 : 224);
    public object ConvertBack(object value, Type t, object p, CultureInfo c) =>
        Binding.DoNothing;
}

public sealed class InverseBool : IValueConverter
{
    public object Convert(object? value, Type t, object p, CultureInfo c) => value is not true;
    public object ConvertBack(object? value, Type t, object p, CultureInfo c) => value is not true;
}

public sealed class ColorBrush : IValueConverter
{
    public object Convert(object? value, Type t, object p, CultureInfo c)
    {
        if (value is Color col) return new SolidColorBrush(col);
        if (value is string s && TryParseHex(s, out var parsed)) return new SolidColorBrush(parsed);
        return Brushes.Transparent;
    }

    public object ConvertBack(object value, Type t, object p, CultureInfo c) =>
        Binding.DoNothing;

    private static bool TryParseHex(string text, out Color color)
    {
        color = Colors.Black;
        var s = text.Trim().TrimStart('#');
        if (s.Length == 3) s = new string(new[] { s[0], s[0], s[1], s[1], s[2], s[2] });
        if (s.Length != 6 && s.Length != 8) return false;
        if (!uint.TryParse(s, NumberStyles.HexNumber, CultureInfo.InvariantCulture, out var v)) return false;
        color = s.Length == 6
            ? Color.FromRgb((byte)(v >> 16), (byte)(v >> 8), (byte)v)
            : Color.FromArgb((byte)(v >> 24), (byte)(v >> 16), (byte)(v >> 8), (byte)v);
        return true;
    }
}
