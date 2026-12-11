using System.Text;

namespace ForgeX.Core.Patchers;

/// <summary>
/// Byte-preserving reader/writer for BlueStacks' `bluestacks.conf` — port of
/// the legacy DebloatConfig. Only the bytes of a value that actually changes
/// are replaced; key order, quoting, spacing, comments and line endings are
/// preserved, which is what makes Restore exact. Keys the file does not
/// declare are never created.
/// </summary>
public sealed class ConfFile
{
    public readonly record struct Span(int Begin, int Length, bool Quoted);

    private readonly byte[] _bytes;
    private readonly Dictionary<string, Span> _spans = new(StringComparer.Ordinal);
    private readonly List<string> _order = new();

    public bool IsValid { get; }
    public string Error { get; }
    public byte[] Bytes => _bytes;
    public IReadOnlyList<string> Keys => _order;

    private ConfFile(byte[] bytes, string error, bool valid)
    {
        _bytes = bytes;
        Error = error;
        IsValid = valid;
    }

    public static ConfFile Parse(byte[] bytes)
    {
        var file = new ConfFile(bytes, "", true);
        if (Array.IndexOf(bytes, (byte)0) >= 0)
            return new ConfFile(bytes, "The configuration contains NUL bytes; nothing was read.", false);

        int offset = 0;
        int size = bytes.Length;
        while (offset < size)
        {
            int lineEnd = Array.IndexOf(bytes, (byte)'\n', offset);
            if (lineEnd < 0) lineEnd = size;
            int bodyEnd = lineEnd;
            if (bodyEnd > offset && bytes[bodyEnd - 1] == (byte)'\r') bodyEnd--;

            int lineStart = offset;
            if (lineStart == 0 && size >= 3 && bytes[0] == 0xEF && bytes[1] == 0xBB && bytes[2] == 0xBF)
                lineStart += 3;

            int equals = Array.IndexOf(bytes, (byte)'=', lineStart);
            if (equals >= 0 && equals < bodyEnd)
            {
                var left = Encoding.UTF8.GetString(bytes, lineStart, equals - lineStart).Trim();
                if (left.Length > 0 && !left.StartsWith('#'))
                {
                    int valueBegin = equals + 1;
                    while (valueBegin < bodyEnd && IsSpace(bytes[valueBegin])) valueBegin++;
                    int valueEnd = bodyEnd;
                    while (valueEnd > valueBegin && IsSpace(bytes[valueEnd - 1])) valueEnd--;

                    Span span;
                    if (valueEnd - valueBegin >= 2 && bytes[valueBegin] == (byte)'"')
                    {
                        if (bytes[valueEnd - 1] != (byte)'"')
                            return new ConfFile(bytes, $"Unterminated quoted value for {left}; nothing was read.", false);
                        span = new Span(valueBegin + 1, valueEnd - valueBegin - 2, true);
                    }
                    else
                    {
                        span = new Span(valueBegin, valueEnd - valueBegin, false);
                    }

                    var value = Encoding.UTF8.GetString(bytes, span.Begin, span.Length);
                    if (value.Contains('"'))
                        return new ConfFile(bytes, $"Malformed value for {left}; nothing was read.", false);
                    if (file._spans.ContainsKey(left))
                        return new ConfFile(bytes, $"Duplicate setting {left}; nothing was read.", false);
                    file._spans[left] = span;
                    file._order.Add(left);
                }
            }
            offset = lineEnd + 1;
        }
        return file;
    }

    private static bool IsSpace(byte c) => c is (byte)' ' or (byte)'\t' or (byte)'\v' or (byte)'\f';

    public bool Contains(string key) => _spans.ContainsKey(key);

    public string Value(string key) =>
        _spans.TryGetValue(key, out var span)
            ? Encoding.UTF8.GetString(_bytes, span.Begin, span.Length)
            : "";

    public bool IsQuoted(string key) => _spans.TryGetValue(key, out var span) && span.Quoted;

    /// <summary>Instance names of `bst.instance.&lt;name&gt;.&lt;setting&gt;` keys, as declared.</summary>
    public List<string> Instances()
    {
        var names = new List<string>();
        const string prefix = "bst.instance.";
        foreach (var key in _order)
        {
            if (!key.StartsWith(prefix, StringComparison.Ordinal)) continue;
            var rest = key[prefix.Length..];
            int dot = rest.IndexOf('.');
            if (dot <= 0) continue;
            var name = rest[..dot];
            if (!names.Contains(name)) names.Add(name);
        }
        return names;
    }

    /// <summary>
    /// Replace the value of existing keys only. `result` receives a copy of the
    /// original bytes with those spans replaced; every other byte is untouched.
    /// </summary>
    public bool ApplyEdits(IReadOnlyDictionary<string, string> changes, out byte[] result, out string error)
    {
        result = _bytes;
        error = "";
        if (!IsValid)
        {
            error = Error;
            return false;
        }

        var replacements = new List<(int Begin, int Length, byte[] Value)>();
        foreach (var (key, wanted) in changes)
        {
            if (!_spans.TryGetValue(key, out var span))
            {
                error = $"This player does not declare {key}; no setting was written.";
                return false;
            }
            if (wanted.Contains('"') || wanted.Contains('\n') || wanted.Contains('\r') || wanted.Contains('\0'))
            {
                error = $"Unsupported value for {key}.";
                return false;
            }
            if (Value(key) == wanted) continue;
            replacements.Add((span.Begin, span.Length, Encoding.UTF8.GetBytes(wanted)));
        }

        replacements.Sort((a, b) => b.Begin.CompareTo(a.Begin));

        // Splice from the end so earlier offsets stay valid.
        var copy = (byte[])_bytes.Clone();
        foreach (var r in replacements)
        {
            var spliced = new byte[copy.Length - r.Length + r.Value.Length];
            Buffer.BlockCopy(copy, 0, spliced, 0, r.Begin);
            Buffer.BlockCopy(r.Value, 0, spliced, r.Begin, r.Value.Length);
            Buffer.BlockCopy(copy, r.Begin + r.Length, spliced, r.Begin + r.Value.Length, copy.Length - r.Begin - r.Length);
            copy = spliced;
        }
        result = copy;
        return true;
    }
}
