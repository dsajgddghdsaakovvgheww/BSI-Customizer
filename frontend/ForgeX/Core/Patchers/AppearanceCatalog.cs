using System.Globalization;
using System.Text;

namespace ForgeX.Core.Patchers;

public sealed class AppearanceToken
{
    public string Path { get; set; } = "";
    public string Property { get; set; } = "";
    public string Label { get; set; } = "";
    public string Group { get; set; } = "";
    public int Value { get; set; }
    public int Minimum { get; set; }
    public int Maximum { get; set; }
    public int Begin { get; set; }
    public int End { get; set; }
}

public sealed class AppearanceScan
{
    public bool Ok { get; set; }
    public string Error { get; set; } = "";
    public List<AppearanceToken> Tokens { get; set; } = new();
    public List<string> Ambiguous { get; set; } = new();
}

/// <summary>
/// C# port of PlayerAppearanceScan: a literal-only QtQuick design-token catalog.
/// Comments are masked, string contents cannot invent structure, and only bare
/// integer literals inside known token paths are editable.
/// </summary>
public static class AppearanceCatalog
{
    private sealed class Binding
    {
        public string Name = "", Type = "";
        public int Begin, Value, End, Owner = -1;
    }

    private sealed class Obj
    {
        public string Type = "", Path = "", Id = "";
        public int Begin, Body, End, Parent = -1;
    }

    private sealed class Document
    {
        public string Mask = "";
        public List<Obj> Objects = new();
        public List<Binding> Bindings = new();
    }

    private sealed record Rule(int Minimum, int Maximum, string Group, string Label);

    private static readonly Dictionary<string, Rule> s_themeRules = new()
    {
        ["height"] = new(16, 96, "Buttons", "Height"),
        ["radius"] = new(0, 32, "Buttons", "Corner radius"),
        ["horizontalPadding"] = new(0, 64, "Buttons", "Horizontal padding"),
        ["spacing"] = new(0, 32, "Buttons", "Spacing"),
        ["iconWidth"] = new(8, 64, "Buttons", "Icon width"),
        ["iconHeight"] = new(8, 64, "Buttons", "Icon height"),
    };

    private static readonly Dictionary<string, Rule> s_controlRules = new()
    {
        ["height"] = new(16, 96, "Controls", "Height"),
        ["horizontalPadding"] = new(0, 64, "Controls", "Horizontal padding"),
        ["spacing"] = new(0, 32, "Controls", "Spacing"),
        ["iconWidth"] = new(8, 64, "Controls", "Icon width"),
        ["iconHeight"] = new(8, 64, "Controls", "Icon height"),
        ["indicatorWidth"] = new(8, 64, "Controls", "Indicator width"),
        ["indicatorImageWidth"] = new(8, 64, "Controls", "Indicator image width"),
        ["indicatorImageHeight"] = new(8, 64, "Controls", "Indicator image height"),
        ["maxDropDownHeight"] = new(80, 600, "Controls", "Maximum dropdown height"),
        ["handleWidth"] = new(8, 48, "Controls", "Slider handle width"),
        ["handleHeight"] = new(8, 48, "Controls", "Slider handle height"),
        ["sliderHeight"] = new(1, 16, "Controls", "Slider track height"),
    };

    private static bool Space(char c) => c is ' ' or '\t' or '\r' or '\n' or '\f' or '\v';
    private static bool IdentStart(char c) => char.IsAsciiLetter(c) || c == '_';
    private static bool Ident(char c) => char.IsAsciiLetterOrDigit(c) || c == '_';

    private static string MaskCode(string s)
    {
        var outChars = s.ToCharArray();
        for (int i = 0; i < s.Length;)
        {
            var c = s[i];
            var n = i + 1 < s.Length ? s[i + 1] : '\0';
            if (c == '/' && n == '/')
            {
                while (i < s.Length && s[i] != '\n') outChars[i++] = ' ';
            }
            else if (c == '/' && n == '*')
            {
                outChars[i++] = ' ';
                if (i < s.Length) outChars[i++] = ' ';
                while (i < s.Length)
                {
                    if (s[i] == '*' && i + 1 < s.Length && s[i + 1] == '/')
                    {
                        outChars[i++] = ' ';
                        if (i < s.Length) outChars[i++] = ' ';
                        break;
                    }
                    if (s[i] != '\n') outChars[i] = ' ';
                    ++i;
                }
            }
            else if (c is '"' or '\'' or '`')
            {
                var quote = c;
                outChars[i++] = '@';
                var escaped = false;
                while (i < s.Length)
                {
                    var d = s[i];
                    outChars[i++] = '@';
                    if (escaped) { escaped = false; continue; }
                    if (d == '\\') { escaped = true; continue; }
                    if (d == quote) break;
                    if (d == '\n' && quote != '`') break;
                }
            }
            else ++i;
        }
        return new string(outChars);
    }

    private static int SkipSpace(string m, int i, int end)
    {
        while (i < end && Space(m[i])) ++i;
        return i;
    }

    private static string ReadIdent(string m, ref int i, int end)
    {
        i = SkipSpace(m, i, end);
        if (i >= end || !IdentStart(m[i])) return "";
        var start = i++;
        while (i < end && (Ident(m[i]) || m[i] == '.')) ++i;
        return m[start..i];
    }

    private static int ExpressionEnd(string m, int start, int end)
    {
        var depth = 0;
        var previous = '\0';
        var ternaries = 0;
        for (int i = start; i < end; ++i)
        {
            var c = m[i];
            if (c is '(' or '[' or '{') ++depth;
            else if (c is ')' or ']' or '}')
            {
                if (depth == 0) return i;
                --depth;
            }
            else if (depth == 0 && c == '?') ++ternaries;
            else if (depth == 0 && c == ':' && ternaries > 0) --ternaries;
            else if (depth == 0 && c == ';') return i;
            else if (depth == 0 && (c == '\n' || c == '\r'))
            {
                var next = i + 1;
                while (next < end && Space(m[next])) ++next;
                const string continuation = "?:,+-*/&|=.";
                const string nextContinuation = "?:.&|";
                if (ternaries == 0 && continuation.IndexOf(previous) < 0 &&
                    (next == end || nextContinuation.IndexOf(m[next]) < 0)) return i;
            }
            if (!Space(c)) previous = c;
        }
        return end;
    }

    private static bool Parse(string qml, out Document doc)
    {
        doc = new Document { Mask = MaskCode(qml) };
        var m = doc.Mask;
        var quick = false;
        for (int i = 0; i < m.Length;)
        {
            i = m.IndexOf("import", i, StringComparison.Ordinal);
            if (i < 0) break;
            if ((i == 0 || Space(m[i - 1])) && m.AsSpan(i).StartsWith("import"))
            {
                var p = i + 6;
                var name = ReadIdent(m, ref p, m.Length);
                if (name == "QtQuick") { quick = true; break; }
            }
            i += 6;
        }
        if (!quick) return false;

        var ends = new Dictionary<int, int>();
        var depths = new int[m.Length + 1];
        {
            var stack = new Stack<int>();
            for (int i = 0; i < m.Length; ++i)
            {
                depths[i] = stack.Count;
                if (m[i] == '{') stack.Push(i);
                else if (m[i] == '}')
                {
                    if (stack.Count == 0) return false;
                    ends[stack.Pop()] = i + 1;
                }
            }
            if (stack.Count != 0) return false;
        }

        var parents = new List<int>();
        for (int i = 0; i < m.Length; ++i)
        {
            if (m[i] != '{') continue;
            var p = i;
            while (p > 0 && Space(m[p - 1])) --p;
            var typeEnd = p;
            while (p > 0 && (Ident(m[p - 1]) || m[p - 1] == '.')) --p;
            if (p == typeEnd) continue;
            var type = m[p..typeEnd];
            var dot = type.LastIndexOf('.');
            var leaf = dot < 0 ? type : type[(dot + 1)..];
            if (leaf.Length == 0 || !char.IsAsciiLetterUpper(leaf[0])) continue;
            if (!ends.TryGetValue(i, out var end)) return false;
            while (parents.Count > 0 && doc.Objects[parents[^1]].End <= p) parents.RemoveAt(parents.Count - 1);
            var obj = new Obj
            {
                Type = leaf, Begin = p, Body = i + 1, End = end,
                Parent = parents.Count == 0 ? -1 : parents[^1]
            };
            parents.Add(doc.Objects.Count);
            doc.Objects.Add(obj);
        }
        if (doc.Objects.Count == 0) return false;

        var previousEnd = new Dictionary<int, int>();
        for (int i = 0; i < m.Length; ++i)
        {
            if (!IdentStart(m[i]) || (i > 0 && (Ident(m[i - 1]) || m[i - 1] == '.'))) continue;
            var p = i;
            var first = ReadIdent(m, ref p, m.Length);
            string type = "", name;
            if (first is "property" or "readonly")
            {
                if (first == "readonly")
                {
                    var next = ReadIdent(m, ref p, m.Length);
                    if (next != "property") { i = p > i ? p - 1 : i; continue; }
                }
                type = ReadIdent(m, ref p, m.Length);
                name = ReadIdent(m, ref p, m.Length);
                if (type.Length == 0 || name.Length == 0) { i = p > i ? p - 1 : i; continue; }
            }
            else name = first;
            p = SkipSpace(m, p, m.Length);
            if (p >= m.Length || m[p] != ':' || (p + 1 < m.Length && m[p + 1] == '='))
            {
                i = p > i ? p - 1 : i;
                continue;
            }
            var owner = -1;
            for (int o = 0; o < doc.Objects.Count; ++o)
            {
                var obj = doc.Objects[o];
                if (obj.Body <= i && obj.End > p && depths[i] == depths[obj.Body]) owner = o;
            }
            if (owner < 0) { i = p > i ? p - 1 : i; continue; }
            if (previousEnd.TryGetValue(owner, out var prev) && i < prev)
            {
                i = p > i ? p - 1 : i;
                continue;
            }
            var start = SkipSpace(m, p + 1, doc.Objects[owner].End);
            var end = ExpressionEnd(m, start, doc.Objects[owner].End - 1);
            foreach (var obj in doc.Objects)
            {
                if (obj.Parent != owner || obj.Begin < start) continue;
                var onlySpace = true;
                for (int k = start; k < obj.Begin; ++k)
                    if (!Space(m[k])) { onlySpace = false; break; }
                if (onlySpace) { end = obj.End; break; }
            }
            while (end > start && Space(m[end - 1])) --end;
            if (end <= start) { i = p > i ? p - 1 : i; continue; }
            previousEnd[owner] = end;
            doc.Bindings.Add(new Binding { Name = name, Type = type, Begin = i, Value = start, End = end, Owner = owner });
            i = p;
        }

        for (int i = 0; i < doc.Objects.Count; ++i)
        {
            var obj = doc.Objects[i];
            foreach (var b in doc.Bindings)
            {
                if (b.Owner != i || b.Name != "id") continue;
                var value = m[b.Value..b.End];
                if (value.Length > 0 && value.All(Ident)) obj.Id = value;
            }
            if (obj.Parent < 0) { obj.Path = "root"; continue; }
            var name = "";
            foreach (var b in doc.Bindings)
            {
                if (b.Owner != obj.Parent || b.Value > obj.Begin || b.End < obj.End) continue;
                var onlySpace = true;
                for (int k = b.Value; k < obj.Begin; ++k)
                    if (!Space(m[k])) { onlySpace = false; break; }
                if (onlySpace) { name = b.Name; break; }
            }
            if (name.Length == 0) name = obj.Id;
            if (name.Length == 0)
            {
                var ordinal = 0;
                for (int j = 0; j < i; ++j)
                    if (doc.Objects[j].Parent == obj.Parent && doc.Objects[j].Type == obj.Type) ++ordinal;
                name = obj.Type + "[" + ordinal + "]";
            }
            obj.Path = doc.Objects[obj.Parent].Path + "." + name;
        }
        return true;
    }

    private static bool IntegerLiteral(string m, int begin, int end, out int value)
    {
        value = 0;
        if (begin >= end || end > m.Length) return false;
        var text = m[begin..end];
        var i = 0;
        if (text[i] is '-' or '+') ++i;
        if (i == text.Length) return false;
        for (; i < text.Length; ++i)
            if (!char.IsAsciiDigit(text[i])) return false;
        if (!long.TryParse(text, NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture, out var parsed)) return false;
        if (parsed is < -1000000 or > 1000000) return false;
        value = (int)parsed;
        return true;
    }

    private static string LeafName(string resource)
    {
        var slash = resource.LastIndexOfAny(new[] { '/', '\\' });
        return slash < 0 ? resource : resource[(slash + 1)..];
    }

    private static void AddToken(AppearanceScan output, string path, string property, Rule rule, int value,
        int begin, int end, string suffix = "")
    {
        var label = rule.Label;
        if (suffix.Length > 0) label += " · " + suffix;
        output.Tokens.Add(new AppearanceToken
        {
            Path = path, Property = property, Label = label, Group = rule.Group,
            Value = value, Minimum = rule.Minimum, Maximum = rule.Maximum, Begin = begin, End = end
        });
    }

    private static bool FontPixelSize(string qml, Document doc, Binding binding,
        out int begin, out int end, out int value)
    {
        begin = end = value = 0;
        var m = doc.Mask;
        var p = SkipSpace(m, binding.Value, binding.End);
        var call = p;
        while (call < binding.End && (Ident(m[call]) || m[call] == '.')) ++call;
        var callee = m[p..call];
        if (callee != "Qt.font" && !(callee.Length > 5 && callee.EndsWith(".font", StringComparison.Ordinal))) return false;
        p = SkipSpace(m, call, binding.End);
        if (p >= binding.End || m[p] != '(') return false;
        p = SkipSpace(m, p + 1, binding.End);
        if (p >= binding.End || m[p] != '{') return false;
        var open = p++;
        var depth = 1;
        var close = open;
        for (; p < binding.End; ++p)
        {
            if (m[p] == '{') ++depth;
            else if (m[p] == '}')
            {
                if (--depth == 0) { close = p; break; }
            }
        }
        if (depth != 0) return false;

        const string needle = "\"pixelSize\"";
        var at = open + 1;
        var found = -1;
        var maskedNeedle = new string('@', needle.Length);
        while ((at = qml.IndexOf(needle, at, StringComparison.Ordinal)) >= 0 && at < close)
        {
            if (at + needle.Length > m.Length || at + needle.Length > close ||
                m.Substring(at, needle.Length) != maskedNeedle) { at += needle.Length; continue; }
            if (found >= 0) return false;
            found = at;
            at += needle.Length;
        }
        if (found < 0) return false;
        p = SkipSpace(m, found + needle.Length, close);
        if (p >= close || m[p] != ':') return false;
        var start = SkipSpace(m, p + 1, close);
        var stop = start;
        while (stop < close && (char.IsAsciiDigit(m[stop]) || m[stop] == '-' || m[stop] == '+')) ++stop;
        if (!IntegerLiteral(m, start, stop, out value)) return false;
        var after = SkipSpace(m, stop, close);
        if (after < close && m[after] != ',' && m[after] != '}') return false;
        begin = start;
        end = stop;
        return true;
    }

    public static AppearanceScan Scan(string qml, string resource)
    {
        var output = new AppearanceScan();
        if (qml.Length == 0 || qml.Length > 8 * 1024 * 1024)
        {
            output.Error = "QML source is empty or too large.";
            return output;
        }
        if (!Parse(qml, out var doc))
        {
            output.Error = "The resource is not a structurally readable QtQuick document.";
            return output;
        }
        var leaf = LeafName(resource);
        var seen = new HashSet<string>(StringComparer.Ordinal);
        void Add(string path, string property, Rule rule, int value, int begin, int end, string suffix = "")
        {
            if (!seen.Add(path))
            {
                if (!output.Ambiguous.Contains(path)) output.Ambiguous.Add(path);
                output.Tokens.RemoveAll(t => t.Path == path);
                return;
            }
            if (output.Ambiguous.Contains(path)) return;
            AddToken(output, path, property, rule, value, begin, end, suffix);
        }

        if (leaf == "UiThemeObject.qml")
        {
            foreach (var binding in doc.Bindings)
            {
                if (binding.Owner < 0) continue;
                var owner = doc.Objects[binding.Owner];
                if (owner.Path == "root.fonts" && binding.Type == "font")
                {
                    if (FontPixelSize(qml, doc, binding, out var begin, out var end, out var value))
                        Add(owner.Path + "." + binding.Name + ".pixelSize", "pixelSize",
                            new Rule(6, 72, "Typography", "Font size"), value, begin, end, binding.Name);
                    continue;
                }
                if (owner.Path.StartsWith("root.buttons.sizes.", StringComparison.Ordinal) &&
                    owner.Path.IndexOf('.', 19) < 0)
                {
                    if (s_themeRules.TryGetValue(binding.Name, out var rule) &&
                        IntegerLiteral(doc.Mask, binding.Value, binding.End, out var value))
                        Add(owner.Path + "." + binding.Name, binding.Name, rule, value, binding.Value, binding.End,
                            owner.Path[19..]);
                }
                else if ((owner.Path.StartsWith("root.sliders.sizes.", StringComparison.Ordinal) ||
                          owner.Path.StartsWith("root.toggleButtons.sizes.", StringComparison.Ordinal) ||
                          owner.Path.StartsWith("root.checkBoxes.sizes.", StringComparison.Ordinal) ||
                          owner.Path.StartsWith("root.radioButtons.sizes.", StringComparison.Ordinal) ||
                          owner.Path.StartsWith("root.comboBoxes.sizes.", StringComparison.Ordinal) ||
                          owner.Path.StartsWith("root.textFields.sizes.", StringComparison.Ordinal)) &&
                         owner.Path.IndexOf('.', owner.Path.LastIndexOf("sizes.", StringComparison.Ordinal) + 6) < 0)
                {
                    if (s_controlRules.TryGetValue(binding.Name, out var rule) &&
                        IntegerLiteral(doc.Mask, binding.Value, binding.End, out var value))
                        Add(owner.Path + "." + binding.Name, binding.Name, rule, value, binding.Value, binding.End,
                            owner.Path[(owner.Path.LastIndexOf('.') + 1)..]);
                }
            }
        }
        else if (leaf == "plr.qml")
        {
            foreach (var binding in doc.Bindings)
            {
                if (binding.Owner < 0 || doc.Objects[binding.Owner].Path != "root" ||
                    doc.Objects[binding.Owner].Type != "ApplicationWindow") continue;
                if (!IntegerLiteral(doc.Mask, binding.Value, binding.End, out var value)) continue;
                if (binding.Name == "pSidebarWidth")
                    Add("root.pSidebarWidth", binding.Name, new Rule(24, 96, "Player chrome", "Sidebar width"),
                        value, binding.Value, binding.End);
                else if (binding.Name == "pBorderWidth")
                    Add("root.pBorderWidth", binding.Name, new Rule(0, 8, "Player chrome", "Window border width"),
                        value, binding.Value, binding.End);
            }
        }
        else
        {
            output.Error = "This resource is outside the Player Appearance Studio catalog.";
            return output;
        }

        output.Tokens.Sort((a, b) => string.CompareOrdinal(a.Path, b.Path));
        output.Ok = true;
        if (output.Tokens.Count == 0)
            output.Error = "No supported literal appearance tokens were found in this resource.";
        return output;
    }

    public static bool InRange(AppearanceToken token, int value) => value >= token.Minimum && value <= token.Maximum;

    public static string? Apply(string qml, string resource, IReadOnlyList<(string Path, int Value)> edits,
        out string error)
    {
        error = "";
        if (edits.Count == 0) { error = "No appearance edits were supplied."; return null; }
        if (edits.Count > 512) { error = "Too many appearance edits in one operation."; return null; }
        var before = Scan(qml, resource);
        if (!before.Ok || before.Ambiguous.Count > 0)
        {
            error = before.Error.Length > 0 ? before.Error : "Ambiguous appearance token paths.";
            return null;
        }
        var byPath = before.Tokens.ToDictionary(t => t.Path, t => t);
        var paths = new HashSet<string>(StringComparer.Ordinal);
        var located = new List<(int Begin, string Path, int Value)>();
        foreach (var (path, value) in edits)
        {
            if (!paths.Add(path)) { error = "Duplicate appearance token: " + path; return null; }
            if (!byPath.TryGetValue(path, out var token))
            {
                error = "Unknown or unsupported appearance token: " + path;
                return null;
            }
            if (!InRange(token, value)) { error = "Value out of range for " + path; return null; }
            located.Add((token.Begin, path, value));
        }
        located.Sort((a, b) => b.Begin.CompareTo(a.Begin));
        var changed = new StringBuilder(qml);
        foreach (var item in located)
        {
            var token = byPath[item.Path];
            changed.Remove(token.Begin, token.End - token.Begin);
            changed.Insert(token.Begin, item.Value.ToString(CultureInfo.InvariantCulture));
        }
        var afterText = changed.ToString();
        var after = Scan(afterText, resource);
        if (!after.Ok || after.Ambiguous.Count > 0 || after.Tokens.Count != before.Tokens.Count)
        {
            error = "The appearance rewrite did not preserve the document structure.";
            return null;
        }
        foreach (var (path, value) in edits)
        {
            var found = after.Tokens.FirstOrDefault(t => t.Path == path);
            if (found == null || found.Value != value)
            {
                error = "The appearance rewrite did not read back correctly.";
                return null;
            }
            var old = byPath[path];
            if (found.Minimum != old.Minimum || found.Maximum != old.Maximum)
            {
                error = "The appearance token catalog changed during verification.";
                return null;
            }
        }
        return afterText;
    }
}
