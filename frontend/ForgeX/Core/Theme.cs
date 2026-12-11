using System.Windows;
using System.Windows.Media;

namespace ForgeX.Core;

/// <summary>One selectable UI theme. Palette keys are applied to the app
/// resource dictionary so every DynamicResource brush re-renders.</summary>
public sealed class ThemeOption
{
    public required string Key { get; init; }
    public required string Name { get; init; }
    public required string Tagline { get; init; }
    public required Brush Backdrop { get; init; }
    public required Brush Accent { get; init; }
    public required Brush Glass { get; init; }
}

public static class ThemeService
{
    public const string DefaultKey = "rose";

    public static event Action? ThemeChanged;

    public static string CurrentKey { get; private set; } = DefaultKey;

    private sealed record Palette(
        string Key, string Name, string Tagline,
        string Bg, string Sidebar, string Workspace, string Surface, string SurfaceHigh,
        string Border, string BorderSoft,
        string TextPrimary, string TextSecondary, string TextMuted,
        string Accent, string AccentBright, string AccentDimBg,
        string Success, string Warning, string Error,
        string Ink, string Field,
        string GlassTop, string GlassMid, string GlassBottom,
        string PrimaryTop, string PrimaryMid, string PrimaryBottom,
        string BackdropTop, string BackdropMid, string BackdropBottom,
        string SidebarTint, string LogTint, string Snow,
        bool IsLight = false);

    private static readonly Palette[] s_palettes =
    {
        new("rose", "Rose Noir", "Warm rose glass over ink",
            "#FF0B0709", "#FF130C10", "#FF0E090C", "#E61A1216", "#FF261C22",
            "#FF3A2B32", "#FF241A20",
            "#FFF7EEF2", "#FFC0A9B2", "#FF8C727D",
            "#FFE3BFCB", "#FFF8EDF2", "#1FE8A7B8",
            "#FF7FD6A4", "#FFE8BE86", "#FFF28796",
            "#FF0A0708", "#CC120C0F",
            "#70120A0E", "#4A0D080B", "#380B070A",
            "#FFFBEEF2", "#FFE8CBD5", "#FFD1A8B7",
            "#FF0B0709", "#FF12090D", "#FF090607",
            "#FF140D11", "#FF100A0D", "#FFF3D9E1"),

        new("midnight", "Midnight Snow", "Icy glass under falling snow",
            "#FF070A12", "#FF0C111C", "#FF090D16", "#E60E1420", "#FF1B2534",
            "#FF2A3A4F", "#FF1A2433",
            "#FFEFF4FB", "#FFA8B6C7", "#FF728192",
            "#FFC6DAF0", "#FFEFF6FF", "#1FBFD8F0",
            "#FF70D6A0", "#FFE5B86C", "#FFEF8290",
            "#FF06090F", "#CC0C111A",
            "#70121A28", "#4A0E1520", "#380C121C",
            "#FFEFF6FF", "#FFC9DDF3", "#FFA9C4E2",
            "#FF070A12", "#FF0B0F1A", "#FF060910",
            "#FF0C1119", "#FF0A0E15", "#FFE3EFFF"),

        new("emerald", "Emerald Haze", "Mint light through green glass",
            "#FF070B09", "#FF0B1310", "#FF080E0B", "#E60E1712", "#FF1B2A22",
            "#FF26382F", "#FF18251F",
            "#FFEDF6F1", "#FFA9BDB2", "#FF74877C",
            "#FFBFD9CB", "#FFEDF7F1", "#1F9FD9BC",
            "#FF7FD6A4", "#FFE5C47C", "#FFEF8290",
            "#FF060A08", "#CC0B120F",
            "#70101A15", "#4A0C140F", "#380A100C",
            "#FFEDF7F1", "#FFC6E6D6", "#FFA4CFB9",
            "#FF070B09", "#FF0B120E", "#FF060A08",
            "#FF0B120F", "#FF090F0C", "#FFDDF3E7"),

        new("amethyst", "Amethyst Fog", "Lilac haze on violet glass",
            "#FF0A0812", "#FF100C1A", "#FF0C0914", "#E6140F1E", "#FF251E33",
            "#FF332A45", "#FF211A2D",
            "#FFF2EEFB", "#FFB4A9C8", "#FF82778F",
            "#FFD3C2EE", "#FFF3EFFC", "#1FCBB6F2",
            "#FF7FD6A4", "#FFE5B86C", "#FFEF8290",
            "#FF08060E", "#CC0F0C17",
            "#70120E20", "#4A0E0A18", "#380C0914",
            "#FFF3EFFC", "#FFD5C7F2", "#FFB49CE0",
            "#FF0A0812", "#FF0F0C18", "#FF080610",
            "#FF0F0C17", "#FF0C0A12", "#FFE8DFF8"),

        new("ember", "Ember Dusk", "Amber warmth on charcoal glass",
            "#FF0D0906", "#FF140E0A", "#FF100B08", "#E618120D", "#FF2A2118",
            "#FF3A2E22", "#FF241C14",
            "#FFF8F1E8", "#FFC4B19C", "#FF8E7B67",
            "#FFE4C9A8", "#FFFBF4EA", "#1FF0BE7E",
            "#FF8FD9A9", "#FFE5B86C", "#FFEC8A76",
            "#FF0A0705", "#CC130E0A",
            "#7019120C", "#4A120D09", "#380F0B07",
            "#FFFBF4EA", "#FFEBD4B4", "#FFD7B183",
            "#FF0D0906", "#FF13100B", "#FF090604",
            "#FF130E0A", "#FF100C08", "#FFF8E6CF"),

        new("platinum", "Platinum", "Black glass and polished silver",
            "#FF090A0C", "#FF0D0F13", "#FF0B0D10", "#E614171B", "#FF1C2126",
            "#FF2B3239", "#FF1D2228",
            "#FFF1F3F6", "#FFA9B0BA", "#FF747E89",
            "#FFC3CBD5", "#FFE8ECF2", "#1FC3CBD5",
            "#FF70D6A0", "#FFE5B86C", "#FFEF8290",
            "#FF0A0B0D", "#CC0C0E11",
            "#6B0A0B0D", "#400A0B0D", "#33090A0B",
            "#FFF2F5F9", "#FFD3DAE2", "#FFB4BEC9",
            "#FF090A0C", "#FF0C0E12", "#FF08090B",
            "#FF0D0F13", "#FF0C0E11", "#FFF2F5FA"),

        new("paper", "Paper Light", "Rose ink on warm paper",
            "#FFF6F0EC", "#FFEFE6E1", "#FFF9F4F1", "#F2FFFDFB", "#FFFFFFFF",
            "#FFD8CCC5", "#FFE8DFD9",
            "#FF221A1D", "#FF5E4E55", "#FF8D7B83",
            "#FF9B4D64", "#FFC06B84", "#1F9B4D64",
            "#FF2F8B62", "#FFB27A22", "#FFC2403A",
            "#FFFFFFFF", "#B8FFFFFF",
            "#D9FFFFFF", "#B3FFFFFF", "#99FFFFFF",
            "#FFFFFDFB", "#FFF3E9E4", "#FFE6D8D1",
            "#FFFFFBF8", "#FFF8F0EB", "#FFF1E6E0",
            "#FFF0E8E3", "#FFF8F2EE", "#FFB892A2",
            true),
    };

    public static IReadOnlyList<ThemeOption> Themes { get; } = s_palettes
        .Select(p => new ThemeOption
        {
            Key = p.Key,
            Name = p.Name,
            Tagline = p.Tagline,
            Backdrop = Frozen(Fill(p.BackdropTop)),
            Accent = Frozen(Fill(p.Accent)),
            Glass = Frozen(Fill(p.Surface)),
        })
        .ToList();

    public static string NameOf(string key) =>
        s_palettes.FirstOrDefault(p => p.Key == key)?.Name ?? "Rose Noir";

    public static void Apply(string key, bool animate = true)
    {
        var palette = s_palettes.FirstOrDefault(p => p.Key == key) ?? s_palettes[0];
        var res = Application.Current?.Resources;
        if (res == null) return;

        void Solid(string name, string hex)
        {
            var color = Parse(hex);
            res[$"Color.{name}"] = color;
            res[$"Brush.{name}"] = Frozen(new SolidColorBrush(color));
        }

        Solid("BgApp", palette.Bg);
        Solid("BgSidebar", palette.Sidebar);
        Solid("BgWorkspace", palette.Workspace);
        res["Brush.BgApp"] = Linear(palette.BackdropTop, palette.BackdropMid, palette.BackdropBottom);
        res["Brush.BgSidebar"] = Frozen(new SolidColorBrush(Parse(palette.SidebarTint)));
        res["Brush.BgWorkspace"] = Linear(palette.BackdropTop, palette.BackdropMid, palette.BackdropBottom);

        var surface = Parse(palette.Surface);
        res["Color.Surface"] = surface;
        res["Brush.Surface"] = Frozen(new SolidColorBrush(surface));
        Solid("SurfaceHigh", palette.SurfaceHigh);
        Solid("Border", palette.Border);
        Solid("BorderSoft", palette.BorderSoft);
        Solid("TextPrimary", palette.TextPrimary);
        Solid("TextSecondary", palette.TextSecondary);
        Solid("TextMuted", palette.TextMuted);
        Solid("Silver", palette.Accent);
        Solid("Platinum", palette.AccentBright);
        Solid("Success", palette.Success);
        Solid("Warning", palette.Warning);
        Solid("Error", palette.Error);
        Solid("Ink", palette.Ink);
        var light = palette.IsLight;
        Solid("Hover", light ? "#0F000000" : "#0FFFFFFF");
        Solid("Pressed", light ? "#1A000000" : "#1AFFFFFF");
        Solid("Selection", light ? "#1F000000" : "#1FFFFFFF");
        Solid("Field", palette.Field);
        Solid("SilverDim", WithAlpha(palette.Accent, 0x8B));
        Solid("SilverDimBg", WithAlpha(palette.Accent, 0x1F));
        Solid("SuccessDim", WithAlpha(palette.Success, 0x22));
        Solid("WarningDim", WithAlpha(palette.Warning, 0x22));
        Solid("ErrorDim", WithAlpha(palette.Error, 0x22));
        Solid("BorderGlass", light ? "#17000000" : "#17FFFFFF");
        Solid("BorderHover", light ? "#33000000" : "#33FFFFFF");
        Solid("BorderFocus", WithAlpha(palette.Accent, 0xB3));
        Solid("WindowCloseHover", "#FFC42B1C");

        res["Brush.Glass"] = Linear(palette.GlassTop, palette.GlassMid, palette.GlassBottom, 0, 0, 1, 1);
        res["Brush.GlassHover"] = Linear(
            WithAlpha(palette.GlassTop, 0x82), WithAlpha(palette.GlassMid, 0x56), WithAlpha(palette.GlassBottom, 0x46), 0, 0, 1, 1);
        res["Brush.GlassSheet"] = Linear2(WithAlpha(palette.SidebarTint, 0xD9), WithAlpha(palette.LogTint, 0xB3));
        res["Brush.SilverGrad"] = Linear(palette.PrimaryTop, palette.PrimaryMid, palette.PrimaryBottom, 0, 0, 0, 1);
        res["Brush.Sheen"] = light
            ? Linear("#00FFFFFF", "#66FFFFFF", "#00FFFFFF", 0, 0, 1, 0)
            : Linear("#00FFFFFF", "#7AFFFFFF", "#00FFFFFF", 0, 0, 1, 0);
        res["Brush.ShellBackdrop"] = Linear(palette.BackdropTop, palette.BackdropMid, palette.BackdropBottom, 0, 0, 1, 1);
        res["Brush.Titlebar"] = Linear2(palette.BackdropMid, palette.BackdropTop, 0, 0, 0, 1);
        res["Brush.SidebarTint"] = Frozen(new SolidColorBrush(Parse(palette.SidebarTint)));
        res["Brush.LogTint"] = Frozen(new SolidColorBrush(Parse(palette.LogTint)));
        res["Brush.Snow"] = Frozen(new SolidColorBrush(Parse(palette.Snow)));

        var bandClear = light ? "#00000000" : "#00FFFFFF";
        var bandSoft = light ? "#0A000000" : "#0AFFFFFF";
        var bandFaint = light ? "#08000000" : "#08FFFFFF";
        var band = new LinearGradientBrush { StartPoint = new Point(0, 0), EndPoint = new Point(1, 0) };
        band.GradientStops.Add(new GradientStop(Parse(bandClear), 0));
        band.GradientStops.Add(new GradientStop(Parse(bandSoft), 0.22));
        band.GradientStops.Add(new GradientStop(Parse(WithAlpha(palette.Accent, 0x08)), 0.34));
        band.GradientStops.Add(new GradientStop(Parse(bandClear), 0.46));
        band.GradientStops.Add(new GradientStop(Parse(bandFaint), 0.62));
        band.GradientStops.Add(new GradientStop(Parse(bandClear), 0.72));
        band.GradientStops.Add(new GradientStop(Parse(WithAlpha(palette.Accent, 0x0A)), 0.86));
        band.GradientStops.Add(new GradientStop(Parse(bandClear), 0.97));
        res["Brush.AmbientBand"] = Frozen(band);

        var glow = new RadialGradientBrush();
        glow.GradientStops.Add(new GradientStop(Parse(WithAlpha(palette.Accent, 0x18)), 0));
        glow.GradientStops.Add(new GradientStop(Parse(WithAlpha(palette.Accent, 0x0A)), 0.45));
        glow.GradientStops.Add(new GradientStop(Colors.Transparent, 1));
        res["Brush.AmbientGlowSilver"] = Frozen(glow);

        var glow2 = new RadialGradientBrush();
        glow2.GradientStops.Add(new GradientStop(Parse(WithAlpha(palette.AccentBright, 0x12)), 0));
        glow2.GradientStops.Add(new GradientStop(Parse(WithAlpha(palette.Accent, 0x06)), 0.5));
        glow2.GradientStops.Add(new GradientStop(Colors.Transparent, 1));
        res["Brush.AmbientGlowPlatinum"] = Frozen(glow2);

        CurrentKey = palette.Key;
        ThemeChanged?.Invoke();
    }

    private static Brush Frozen(Brush brush)
    {
        brush.Freeze();
        return brush;
    }

    private static SolidColorBrush Fill(string hex) => new(Parse(hex));

    private static LinearGradientBrush Linear2(string a, string b,
        double ax = 0, double ay = 0, double bx = 1, double by = 1)
    {
        var brush = new LinearGradientBrush { StartPoint = new Point(ax, ay), EndPoint = new Point(bx, by) };
        brush.GradientStops.Add(new GradientStop(Parse(a), 0));
        brush.GradientStops.Add(new GradientStop(Parse(b), 1));
        brush.Freeze();
        return brush;
    }

    private static LinearGradientBrush Linear(string a, string b, string c,
        double ax = 0, double ay = 0, double bx = 1, double by = 1)
    {
        var brush = new LinearGradientBrush { StartPoint = new Point(ax, ay), EndPoint = new Point(bx, by) };
        brush.GradientStops.Add(new GradientStop(Parse(a), 0));
        brush.GradientStops.Add(new GradientStop(Parse(b), 0.55));
        brush.GradientStops.Add(new GradientStop(Parse(c), 1));
        brush.Freeze();
        return brush;
    }

    private static string WithAlpha(string hex, byte alpha)
    {
        var c = Parse(hex);
        return $"#{alpha:X2}{c.R:X2}{c.G:X2}{c.B:X2}";
    }

    private static Color Parse(string hex) => (Color)ColorConverter.ConvertFromString(hex);
}
