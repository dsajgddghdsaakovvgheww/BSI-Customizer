using System.Text;
using System.Text.Json.Serialization;
using System.Text.RegularExpressions;
using System.Xml;
using ForgeX.Models;

namespace ForgeX.Core.Patchers;

public sealed class SkinIcon
{
    [JsonPropertyName("path")] public string Path { get; set; } = "";
    [JsonPropertyName("glyph")] public string? Glyph { get; set; }
    [JsonPropertyName("svg")] public string? Svg { get; set; }
}

public sealed class SkinProfile
{
    [JsonPropertyName("schema")] public string Schema { get; set; } = "bsi.skin";
    [JsonPropertyName("version")] public int Version { get; set; } = 1;
    [JsonPropertyName("name")] public string Name { get; set; } = "Custom skin";
    [JsonPropertyName("base")] public string Base { get; set; } = "carbon";
    [JsonPropertyName("accent")] public string Accent { get; set; } = "#d8faec";
    [JsonPropertyName("surface")] public string Surface { get; set; } = "#101012";
    [JsonPropertyName("radius")] public int Radius { get; set; } = 8;
    [JsonPropertyName("height")] public int Height { get; set; } = 32;
    [JsonPropertyName("padding")] public int Padding { get; set; } = 12;
    [JsonPropertyName("motion")] public string Motion { get; set; } = "fade";
    [JsonPropertyName("duration")] public int Duration { get; set; } = 240;
    [JsonPropertyName("iconStyle")] public string IconStyle { get; set; } = "line";
    [JsonPropertyName("playerUi")] public bool PlayerUi { get; set; } = true;
    [JsonPropertyName("palette")] public Dictionary<string, string> Palette { get; set; } = new();
    [JsonPropertyName("tokens")] public Dictionary<string, long> Tokens { get; set; } = new();
    [JsonPropertyName("icons")] public List<SkinIcon> Icons { get; set; } = new();

    public SkinProfile Clone()
    {
        var json = System.Text.Json.JsonSerializer.Serialize(this);
        return System.Text.Json.JsonSerializer.Deserialize<SkinProfile>(json)!;
    }
}

public sealed record SkinOp(string Kind, string Path, string Data);

public sealed class SkinPlan
{
    public bool Ok { get; set; }
    public string Msg { get; set; } = "";
    public List<SkinOp> Ops { get; set; } = new();
    public List<string> Rows { get; set; } = new();
    public List<string> Missing { get; set; } = new();
}

/// <summary>
/// C# port of the native PlayerSkinCompiler: generates rounded, animated player
/// QML components from a fixed known-shape catalog and maps icon glyphs to SVG,
/// then deploys each resource through the engine's verified RCC writer.
/// </summary>
public static class SkinEngine
{
    public const string Begin = "/* BSI_PLAYER_SKIN_V1_BEGIN */";
    public const string End = "/* BSI_PLAYER_SKIN_V1_END */";

    public static readonly string[] ComponentNames =
    {
        "UiButton.qml", "UiImageButton.qml", "UiTextField.qml", "UiComboBox.qml",
        "UiSlider.qml", "UiToggleButton.qml", "UiDialog.qml", "UiSettingsWindow.qml",
        "UiShadowContainer.qml", "UiToolTip.qml", "UiToast.qml", "PlrSidebar.qml", "PlrTopbar.qml"
    };

    private static readonly Dictionary<string, string[]> s_identifiers = new()
    {
        ["UiButton.qml"] = new[] { "pSubText", "pExtraWidthAvailable", "gradientBorderComp" },
        ["UiImageButton.qml"] = new[] { "pImageAnimationRunning", "pDisableClickAndHoveredState", "pUseImgSourceSize" },
        ["UiTextField.qml"] = new[] { "pInputValidationState", "pErrorTemplateContent", "fGetCurrentScreen" },
        ["UiComboBox.qml"] = new[] { "pMaxDropDownHeight", "pVisibilityRole", "pContentRightPadding" },
        ["UiSlider.qml"] = new[] { "pRecommendedValueText", "pRangeValueVisibility", "contentHeader" },
        ["UiToggleButton.qml"] = new[] { "pUseShortcutTooltip", "iIndicatorMouseArea" },
        ["UiDialog.qml"] = new[] { "pDialogHeaderImageSource", "pDialogImageHeadingText", "iDialogCheckBox" },
        ["UiSettingsWindow.qml"] = new[] { "iSettingsWindowShadowContainer", "fChangeSelectedSetting" },
        ["UiShadowContainer.qml"] = new[] { "containerContentRect", "shadowEffectContainer", "shadowThickness" },
        ["UiToolTip.qml"] = new[] { "toolTipShadowContainer", "toolTipRect", "pDisableWrapping" },
        ["UiToast.qml"] = new[] { "iToastRow", "pDefaultTime", "iCloseAnimation" },
        ["PlrSidebar.qml"] = new[] { "fGetMacroBtnEnabled", "fHandleInstallApkBtnClicked" },
        ["PlrTopbar.qml"] = new[] { "fOpenHamburgerPopup", "fReloadTopbarElements" },
    };

    private static readonly Dictionary<string, string> s_glyphs = new()
    {
        ["home"] = "<path d='m3 10 9-7 9 7v11h-6v-7H9v7H3z'/>",
        ["close"] = "<path d='m6 6 12 12M6 18 18 6'/>",
        ["minimize"] = "<path d='M4 16h16'/>",
        ["maximize"] = "<rect x='4' y='4' width='16' height='16' rx='2'/>",
        ["menu"] = "<path d='M4 6h16M4 12h16M4 18h16'/>",
        ["chat"] = "<path d='M3 3h18v14H9l-6 4z'/><path d='M7 8h10M7 12h6'/>",
        ["help"] = "<circle cx='12' cy='12' r='9'/><path d='M9 8a3 3 0 0 1 6 1c0 2-3 2-3 5m0 3h.01'/>",
        ["gallery"] = "<rect x='3' y='4' width='18' height='16' rx='2'/><circle cx='8' cy='9' r='1'/><path d='m3 17 6-5 4 3 4-6 4 6'/>",
        ["record"] = "<circle cx='12' cy='12' r='8'/><circle cx='12' cy='12' r='3'/>",
        ["stop"] = "<rect x='5' y='5' width='14' height='14' rx='2'/>",
        ["rotate"] = "<path d='M20 8a9 9 0 1 0 1 7M20 3v5h-5'/>",
        ["shake"] = "<rect x='8' y='3' width='8' height='18' rx='2'/><path d='m4 6-2 4 2 4-2 4m18-12 2 4-2 4 2 4'/>",
        ["location"] = "<path d='M19 10c0 5-7 12-7 12S5 15 5 10a7 7 0 1 1 14 0z'/><circle cx='12' cy='10' r='2'/>",
        ["apk"] = "<path d='M4 8h16v13H4zM4 8l8-5 8 5M12 3v18M8 11l4 3 4-3'/>",
        ["instances"] = "<rect x='2' y='8' width='14' height='13' rx='2'/><path d='M7 8V3h14v13h-5'/>",
        ["macro"] = "<circle cx='12' cy='12' r='9'/><path d='M12 6v6l4 2'/>",
        ["memory"] = "<rect x='6' y='6' width='12' height='12' rx='2'/><path d='M9 2v4m6-4v4M9 18v4m6-4v4M2 9h4m12 0h4M2 15h4m12 0h4'/>",
        ["pin"] = "<path d='m8 3 8 0-1 7 4 3H5l4-3zM12 13v9'/>",
        ["account"] = "<circle cx='12' cy='8' r='4'/><path d='M4 21a8 8 0 0 1 16 0'/>",
        ["volume-muted"] = "<path d='M3 9h4l5-5v16l-5-5H3zM16 9l6 6m-6 0 6-6'/>",
        ["sidepanel"] = "<rect x='3' y='3' width='18' height='18' rx='2'/><path d='M15 3v18'/>",
        ["play"] = "<path d='m7 4 14 8-14 8z'/>",
        ["settings"] = "<circle cx='12' cy='12' r='4'/><path d='M12 2v3m0 14v3M2 12h3m14 0h3M5 5l2 2m10 10 2 2M5 19l2-2M17 7l2-2'/>",
        ["volume"] = "<path d='M3 9h4l5-5v16l-5-5H3zM16 8a6 6 0 0 1 0 8m3-11a10 10 0 0 1 0 14'/>",
        ["controls"] = "<rect x='2' y='6' width='20' height='14' rx='4'/><path d='M6 10v6m-3-3h6M16 11h1m1 4h1'/>",
        ["capture"] = "<path d='M3 7h4l2-3h6l2 3h4v14H3z'/><circle cx='12' cy='13' r='4'/>",
        ["fullscreen"] = "<path d='M3 9V3h6m6 0h6v6M3 15v6h6m6 0h6v-6'/>",
        ["back"] = "<path d='m12 4-8 8 8 8M4 12h17'/>",
        ["apps"] = "<rect x='3' y='3' width='7' height='7' rx='1'/><rect x='14' y='3' width='7' height='7' rx='1'/><rect x='3' y='14' width='7' height='7' rx='1'/><rect x='14' y='14' width='7' height='7' rx='1'/>",
    };

    private static readonly Dictionary<string, string> s_iconFamilies = new()
    {
        ["SidebarHome"] = "home", ["SidebarBack"] = "back", ["SidebarRecents"] = "apps",
        ["SidebarSettings"] = "settings", ["SidebarFullScreen"] = "fullscreen", ["FullScreen"] = "fullscreen",
        ["SidebarScreenshot"] = "capture", ["Screenshot"] = "capture", ["Volume"] = "volume",
        ["SidebarVolume"] = "volume", ["VolumeMute"] = "volume-muted", ["Keyboard"] = "controls",
        ["SidebarGameControls"] = "controls", ["SidebarControls"] = "controls", ["SidebarChat"] = "chat",
        ["SidebarInstallApk"] = "apk", ["SidebarInstanceManager"] = "instances", ["SidebarLocation"] = "location",
        ["SidebarMacro"] = "macro", ["SidebarMediaFolder"] = "gallery", ["SidebarMemoryTrim"] = "memory",
        ["SidebarRotate"] = "rotate", ["SidebarShake"] = "shake", ["SidebarSidePanel"] = "sidepanel",
        ["MediaGallery"] = "gallery", ["RecordingIcon"] = "record", ["StopRecordingBright"] = "stop",
        ["StopSmall"] = "stop", ["TitlebarClose"] = "close", ["CloseIcon"] = "close", ["CloseSmall"] = "close",
        ["TitlebarMinimize"] = "minimize", ["TitlebarMaximize"] = "maximize", ["TitlebarMenu"] = "menu",
        ["TitlebarHelp"] = "help", ["MenuHelp"] = "help", ["TitlebarDisablePinTop"] = "pin",
        ["AccountLoggedIn"] = "account", ["Play"] = "play",
    };

    public static IReadOnlyList<string> CoreGlyphs { get; } = new[] { "home", "back", "settings", "controls", "volume" };

    public static (bool Ok, string Msg) Validate(SkinProfile p)
    {
        if (p.Icons.Count > 24) return Fail("A pack supports at most 24 explicitly mapped SVG replacements.");
        if (p.Schema != "bsi.skin" || p.Version != 1) return Fail("Unsupported skin schema/version.");
        var name = p.Name?.Trim() ?? "";
        if (name.Length is 0 or > 80 || name.Contains('\0')) return Fail("Choose a pack name (1–80 characters).");
        if (!AddonBase.Contains(p.Base)) return Fail("Unknown base collection.");
        if (!Color(p.Accent) || !Color(p.Surface)) return Fail("Colors must be #RRGGBB.");
        if (p.Radius is < 0 or > 32 || p.Height is < 16 or > 96 || p.Padding is < 0 or > 64 ||
            p.Duration is < 0 or > 1200) return Fail("Invalid geometry or preview duration.");
        if (!new[] { "none", "fade", "rise", "slide", "scale" }.Contains(p.Motion) ||
            !new[] { "line", "rounded", "bold" }.Contains(p.IconStyle))
            return Fail("Unknown motion or icon style.");
        if (p.Palette.Count > 1024) return Fail("Too many palette entries.");
        foreach (var (key, value) in p.Palette)
            if (!Regex.IsMatch(key, "^[A-Za-z_][A-Za-z0-9_]{0,127}$") || !Color(value))
                return Fail("Invalid palette override.");
        if (p.Tokens.Count > 512) return Fail("Too many design tokens.");
        foreach (var (key, value) in p.Tokens)
        {
            if (!Regex.IsMatch(key, "^[^#\\s]{1,512}#root\\.[A-Za-z0-9_.]+$") || key.Contains("..") ||
                value is < 0 or > 1000000) return Fail("Invalid design token: " + key);
        }
        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var icon in p.Icons)
        {
            var path = icon.Path ?? "";
            if ((string.IsNullOrEmpty(icon.Glyph) == string.IsNullOrEmpty(icon.Svg)) ||
                path.Length == 0 || path.Length > 1024 || path.Contains("..") ||
                !path.EndsWith(".svg", StringComparison.OrdinalIgnoreCase) || !seen.Add(path))
                return Fail("Invalid or duplicate SVG mapping.");
            if (!string.IsNullOrEmpty(icon.Glyph) && !s_glyphs.ContainsKey(icon.Glyph!))
                return Fail("Unknown icon glyph: " + icon.Glyph);
            if (!string.IsNullOrEmpty(icon.Svg) && !SafeSvg(icon.Svg))
                return Fail("SVG refused: use static vector shapes without scripts, links or embedded images.");
        }
        return (true, "Skin profile validated.");
    }

    public static readonly string[] AddonBase = { "carbon", "amethyst", "arctic", "ember", "matrix", "nord" };

    public static string Icon(string glyph, string style, string tint)
    {
        if (!s_glyphs.TryGetValue(glyph, out var body) || !Color(tint) ||
            style is not ("line" or "rounded" or "bold")) return "";
        var weight = style == "bold" ? "2.8" : "1.7";
        var cap = style == "line" ? "square" : "round";
        return $"<svg xmlns='http://www.w3.org/2000/svg' width='24' height='24' viewBox='0 0 24 24' fill='none' stroke='{tint}' stroke-width='{weight}' stroke-linecap='{cap}' stroke-linejoin='{cap}'>{body}</svg>";
    }

    private static bool Color(string? v) => v != null && Regex.IsMatch(v, "^#[0-9A-Fa-f]{6}$");

    private static (bool, string) Fail(string msg) => (false, msg);

    private static bool SafeSvg(string base64Text)
    {
        byte[] bytes;
        try
        {
            bytes = Convert.FromBase64String(base64Text);
        }
        catch { return false; }
        if (bytes.Length is 0 or > 32768) return false;
        try
        {
            var settings = new XmlReaderSettings { DtdProcessing = DtdProcessing.Prohibit, XmlResolver = null };
            using var reader = XmlReader.Create(new MemoryStream(bytes), settings);
            var allowedTags = new HashSet<string>(StringComparer.Ordinal)
            {
                "svg","g","path","rect","circle","ellipse","line","polyline","polygon","defs",
                "linearGradient","radialGradient","stop","clipPath"
            };
            var allowedAttrs = new HashSet<string>(StringComparer.Ordinal)
            {
                "xmlns","width","height","viewBox","fill","fill-rule","fill-opacity","stroke",
                "stroke-width","stroke-linecap","stroke-linejoin","stroke-opacity","opacity","d","x","y",
                "x1","x2","y1","y2","cx","cy","r","rx","ry","points","transform","id","clip-path",
                "offset","stop-color","stop-opacity","gradientUnits","gradientTransform","spreadMethod","fx","fy"
            };
            int count = 0;
            while (reader.Read())
            {
                if (reader.NodeType != XmlNodeType.Element) continue;
                var tag = reader.LocalName;
                if (++count > 2048 || !allowedTags.Contains(tag) || (count == 1 && tag != "svg")) return false;
                if (reader.MoveToFirstAttribute())
                {
                    do
                    {
                        var value = reader.Value;
                        if (!allowedAttrs.Contains(reader.LocalName) || value.Length > 16384 ||
                            value.Contains("://") || value.Contains("data:", StringComparison.OrdinalIgnoreCase) ||
                            (value.Contains("url", StringComparison.OrdinalIgnoreCase) &&
                             !Regex.IsMatch(value, "^url\\(#[A-Za-z0-9_-]+\\)$")))
                            return false;
                    } while (reader.MoveToNextAttribute());
                    reader.MoveToElement();
                }
            }
            return count > 0;
        }
        catch { return false; }
    }

    private static string SettingsBlock(SkinProfile p)
    {
        var duration = p.Motion == "none" ? 0 : p.Duration;
        return Begin + "\n    readonly property int bsiSkinRadius: " + p.Radius +
               "\n    readonly property int bsiSkinDuration: " + duration +
               "\n    readonly property color bsiSkinAccent: '" + p.Accent +
               "'\n    readonly property color bsiSkinSurface: '" + p.Surface + "'\n    " + End;
    }

    private static string Behavior(string property, string type = "ColorAnimation") =>
        $"\n        Behavior on {property} {{ {type} {{ duration: bsiSkinDuration; easing.type: Easing.OutCubic }} }}";

    private static string Transitions() =>
        "\n    enter: Transition { NumberAnimation { property: 'opacity'; from: 0; to: 1; duration: bsiSkinDuration } }" +
        "\n    exit: Transition { NumberAnimation { property: 'opacity'; to: 0; duration: bsiSkinDuration } }\n";

    public static string? Compile(string leaf, string source, SkinProfile p, out string message)
    {
        message = "";
        var valid = Validate(p);
        if (!valid.Ok) { message = valid.Msg; return null; }
        if (!s_identifiers.ContainsKey(leaf) || source.Length == 0 || source.Length > 2 * 1024 * 1024)
        { message = "Unsupported or oversized player component."; return null; }
        var s = source.Replace("\r\n", "\n");
        if (s.Contains(Begin))
        {
            if (s.Split(Begin).Length != 2 || s.Split(End).Length != 2 ||
                s.IndexOf(End, StringComparison.Ordinal) < s.IndexOf(Begin, StringComparison.Ordinal))
            { message = "Ambiguous existing player-skin settings."; return null; }
            var a = s.IndexOf(Begin, StringComparison.Ordinal);
            var b = s.IndexOf(End, StringComparison.Ordinal) + End.Length;
            s = s[..a] + SettingsBlock(p) + s[b..];
            message = "Existing component skin settings updated.";
            return s;
        }
        foreach (var id in s_identifiers[leaf])
            if (!s.Contains(id)) { message = $"Player component contract differs: {leaf} / {id}"; return null; }

        var ok = true;
        var mismatch = "";
        void Replace(string from, string to, int expected = 1)
        {
            var count = Count(s, from);
            if (count != expected)
            {
                ok = false;
                mismatch = $"Expected {expected} occurrence(s), found {count}: {from[..Math.Min(90, from.Length)]}";
                return;
            }
            s = s.Replace(from, to);
        }

        switch (leaf)
        {
            case "UiButton.qml":
                Replace("radius: iControl.pSize.radius", "radius: bsiSkinRadius", 3);
                Replace("color: iControl.pColorState.background",
                    "color: iControl.pColorState.background" + Behavior("color"), 2);
                break;
            case "UiImageButton.qml":
                Replace("background: Rectangle {\n        color: \"transparent\"",
                    "background: Rectangle {\n        radius: bsiSkinRadius\n        color: iControl.hovered ? Qt.rgba(bsiSkinAccent.r,bsiSkinAccent.g,bsiSkinAccent.b,0.14) : 'transparent'" +
                    Behavior("color"));
                break;
            case "UiTextField.qml":
            case "UiComboBox.qml":
                Replace("color: iControl.pColorState.background",
                    "radius: bsiSkinRadius\n        color: iControl.pColorState.background" + Behavior("color") + Behavior("border.color"));
                if (leaf == "UiComboBox.qml")
                {
                    Replace("popup: Popup {", "popup: Popup {" + Transitions());
                    Replace("color: iControl.pColor.normal.background",
                        "radius: bsiSkinRadius\n            color: iControl.pColor.normal.background");
                }
                break;
            case "UiSlider.qml":
                Replace("border.color: iControl.pColor.handleBorder",
                    "border.color: iControl.pColor.handleBorder" + Behavior("color") + Behavior("border.color"));
                Replace("implicitHeight: iControl.pSize.sliderHeight",
                    "implicitHeight: iControl.pSize.sliderHeight\n                radius: height / 2");
                break;
            case "UiToggleButton.qml":
                Replace("indicator: UiImage {", "indicator: Rectangle {");
                var image = new Regex("        pImageWidth: iControl\\.pSize\\.iconWidth\\n        pImageHeight: iControl\\.pSize\\.iconHeight\\n        asset: [^\\n]+\\n");
                if (image.Matches(s).Count != 1) { ok = false; break; }
                s = image.Replace(s,
                    "        implicitWidth: 42; implicitHeight: 24\n        width: implicitWidth; height: implicitHeight; radius: height / 2\n" +
                    "        color: iControl.checked ? bsiSkinAccent : '#38383f'\n" +
                    "        Rectangle { width: 18; height: 18; radius: 9; y: 3\n" +
                    "            x: iControl.checked ? parent.width - width - 3 : 3\n" +
                    "            color: '#f2f2f5'\n" +
                    "            Behavior on x { NumberAnimation { duration: bsiSkinDuration; easing.type: Easing.OutCubic } }\n" +
                    "        }\n" + Behavior("color") + "\n", 1);
                break;
            case "UiDialog.qml":
                if (s.Contains("enter:") || s.Contains("exit:")) { ok = false; break; }
                Replace("background: Rectangle {\n        color: iControl.pColor.background",
                    "background: Rectangle {\n        radius: bsiSkinRadius\n        color: iControl.pColor.background");
                Replace("id: iControl\n", "id: iControl\n" + Transitions());
                break;
            case "UiSettingsWindow.qml":
                Replace("color: UiTheme.colors.primary80", "radius: bsiSkinRadius\n            color: bsiSkinSurface");
                break;
            case "UiShadowContainer.qml":
                Replace("cornerRadius: 10", "cornerRadius: bsiSkinRadius");
                Replace("id: containerContentRect", "id: containerContentRect\n        radius: bsiSkinRadius");
                break;
            case "UiToolTip.qml":
                Replace("cornerRadius: 4", "cornerRadius: bsiSkinRadius");
                Replace("id: toolTipRect", "id: toolTipRect\n            radius: bsiSkinRadius");
                break;
            case "UiToast.qml":
                Replace("readonly property real pFadeTime: 300", "readonly property real pFadeTime: bsiSkinDuration");
                Replace("id: iToastRow", "id: iToastRow\n    radius: bsiSkinRadius");
                break;
            default:
            {
                var id = leaf == "PlrSidebar.qml" ? "iSidebar" : "iRoot";
                if (Regex.IsMatch(s, "\\n    radius\\s*:")) { ok = false; break; }
                Replace("id: " + id, "id: " + id + "\n    radius: bsiSkinRadius");
                break;
            }
        }
        if (!ok)
        {
            message = "Unrecognized/modified component shape: " + leaf + ". No replacement generated. " + mismatch;
            return null;
        }
        var root = Regex.Match(s, "^(Button|TextField|ComboBox|Slider|Switch|Dialog|Window|Item|Rectangle|UiRowLayout)\\s*\\{",
            RegexOptions.Multiline);
        if (!root.Success) { message = "Unsupported component root: " + leaf; return null; }
        s = s.Insert(root.Index + root.Length, "\n    " + SettingsBlock(p) + "\n");
        message = "Generated rounded player component with interaction motion: " + leaf;
        return s;
    }

    private static int Count(string haystack, string needle)
    {
        int count = 0, at = 0;
        while ((at = haystack.IndexOf(needle, at, StringComparison.Ordinal)) >= 0) { count++; at += needle.Length; }
        return count;
    }

    public static string GlyphFor(string fileName)
    {
        var stem = Path.GetFileNameWithoutExtension(fileName);
        stem = Regex.Replace(stem, "_(hover|click|disabled)$", "");
        return s_iconFamilies.TryGetValue(stem, out var glyph) ? glyph : "";
    }

    public static async Task<SkinPlan> BuildAsync(NativeEngine engine, string exe, SkinProfile profile)
    {
        var plan = new SkinPlan();
        var valid = Validate(profile);
        if (!valid.Ok) { plan.Msg = valid.Msg; return plan; }

        var scanResult = await engine.RunAsync("engine.resources", new { op = "scan", exe },
            TimeSpan.FromSeconds(180));
        if (!scanResult.Ok) { plan.Msg = scanResult.Err; return plan; }
        var scan = NativeEngine.Parse<ScanResult>(scanResult.Out);
        if (scan == null) { plan.Msg = "The resource scan could not be parsed."; return plan; }

        var byName = new Dictionary<string, List<ResourceEntry>>(StringComparer.Ordinal);
        foreach (var f in scan.Files)
        {
            if (!byName.TryGetValue(f.Name, out var list)) byName[f.Name] = list = new();
            list.Add(f);
        }

        var foundComponents = new HashSet<string>(StringComparer.Ordinal);
        var foundGlyphs = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var seenPaths = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var overrides = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        foreach (var icon in profile.Icons)
            if (!string.IsNullOrEmpty(icon.Svg))
                overrides[icon.Path] = Encoding.UTF8.GetString(Convert.FromBase64String(icon.Svg));

        if (profile.PlayerUi)
        {
            foreach (var leaf in ComponentNames)
            {
                if (!byName.TryGetValue(leaf, out var files)) continue;
                if (files.Count != 1) { plan.Msg = "Duplicate player component: " + leaf; return plan; }
                var file = files[0];
                if (!seenPaths.Add(file.Path)) { plan.Msg = "Aliased player-skin resources need separate build support: " + file.Path; return plan; }
                var read = await engine.RunAsync("engine.resources", new { op = "read", exe, arg = file.Path },
                    TimeSpan.FromSeconds(180));
                if (!read.Ok) { plan.Msg = $"Could not read {file.Path}: {read.Err}"; return plan; }
                var content = NativeEngine.Parse<ResourceReadResult>(read.Out);
                if (content?.Text == null) { plan.Msg = "No QML source is exposed for " + file.Path; return plan; }
                var compiled = Compile(leaf, content.Text, profile, out var msg);
                if (compiled == null) { plan.Msg = msg; return plan; }
                plan.Ops.Add(new SkinOp("player-qml", file.Path, compiled));
                plan.Rows.Add($"{file.Path} — corners / controls / motion");
                foundComponents.Add(leaf);
            }
        }

        foreach (var file in scan.Files)
        {
            if (!file.Name.EndsWith(".svg", StringComparison.OrdinalIgnoreCase)) continue;
            var glyph = GlyphFor(file.Name);
            overrides.TryGetValue(file.Path, out var svg);
            svg ??= overrides.TryGetValue(file.Name, out var byFileName) ? byFileName : null;
            if (svg == null)
            {
                if (glyph.Length == 0) continue;
                var tint = profile.Accent;
                if (file.Name.Contains("_hover") || file.Name.Contains("_click"))
                    tint = glyph == "close" ? "#f18b8b" : "#f2f2f5";
                if (file.Name.Contains("_disabled")) tint = "#656570";
                svg = Icon(glyph, profile.IconStyle, tint);
                if (svg.Length == 0) { plan.Msg = "Could not render icon " + glyph; return plan; }
            }
            if (!seenPaths.Add(file.Path)) { plan.Msg = "Aliased player-skin resources need separate build support: " + file.Path; return plan; }
            plan.Ops.Add(new SkinOp("resource", file.Path, svg));
            plan.Rows.Add($"{file.Path} — {(overrides.ContainsKey(file.Path) || overrides.ContainsKey(file.Name) ? "custom SVG" : "icon / " + glyph)}");
            if (glyph.Length > 0) foundGlyphs.Add(glyph);
        }

        if (profile.PlayerUi)
        {
            foreach (var leaf in ComponentNames)
                if (!foundComponents.Contains(leaf)) plan.Missing.Add(leaf);
            foreach (var glyph in CoreGlyphs)
                if (!foundGlyphs.Contains(glyph)) plan.Missing.Add("icon:" + glyph);
            if (plan.Missing.Count > 0)
            {
                plan.Msg = "Full GUI pack refused: required resources are not in this EXE: " +
                           string.Join(", ", plan.Missing) +
                           ". They may be compiled-only or stored in companion UI DLLs/RCCs. No palette-only success was staged.";
                return plan;
            }
        }
        if (plan.Ops.Count == 0) { plan.Msg = "No player component or mapped icon resources were found in this EXE."; return plan; }
        if (plan.Ops.Count > 126) { plan.Msg = "Player GUI pack exceeds the 128-operation transaction limit."; return plan; }
        plan.Ok = true;
        plan.Msg = $"{foundComponents.Count} player QML components and {foundGlyphs.Count} icon families prepared. " +
                   "Native/Android surfaces, raster artwork, external DLL/RCC sources and boot are not modified.";
        return plan;
    }

    public static async Task<(bool Ok, string Msg, int Written, int Total)> ApplyAsync(
        NativeEngine engine, string exe, SkinProfile profile)
    {
        var plan = await BuildAsync(engine, exe, profile);
        if (!plan.Ok) return (false, plan.Msg, 0, plan.Ops.Count);
        int written = 0;
        foreach (var op in plan.Ops)
        {
            var write = await engine.RunAsync("engine.resources",
                new { op = "write", exe, arg = op.Path, text = op.Data }, TimeSpan.FromMinutes(5));
            if (!write.Ok)
                return (false,
                    $"Skin apply stopped after {written} of {plan.Ops.Count} resources — {op.Path}: {write.Err}. " +
                    "Resources already written have engine backups; re-run Apply to finish the rest.",
                    written, plan.Ops.Count);
            var result = NativeEngine.Parse<ResourceWriteResult>(write.Out);
            if (result is { Ok: false })
                return (false, $"Skin apply stopped after {written} of {plan.Ops.Count} resources — {op.Path}: {result.Msg}",
                    written, plan.Ops.Count);
            written++;
        }
        return (true,
            $"Skin applied: {written} resources written and verified by the engine. " +
            "Launch the player to verify; engine backups cover each write.", written, plan.Ops.Count);
    }
}
