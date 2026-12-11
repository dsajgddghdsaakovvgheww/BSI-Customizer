using System.Collections.Concurrent;
using System.Net;
using System.Net.Http;
using System.Net.Sockets;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using CommunityToolkit.Mvvm.ComponentModel;

namespace ForgeX.Auth;

public sealed record SavedSession(string Name, string Id, string Tier, string Token);

/// <summary>
/// Discord OAuth2 + PKCE with the same policy, config precedence and DPAPI
/// session file as the native AuthManager. Sign-in is never simulated: the
/// authenticated state only flips after a real token exchange and role gate.
/// </summary>
public sealed partial class DiscordAuthService : ObservableObject
{
    private static readonly HttpClient s_http = new() { Timeout = TimeSpan.FromSeconds(30) };
    private const string TokenUrl = "https://discord.com/api/oauth2/token";
    private const string MeUrl = "https://discord.com/api/users/@me";

    private readonly AuthConfig _cfg;
    private string _verifier = "";
    private string _expectedState = "";
    private int _listenerGen;

    public AuthConfig Config => _cfg;

    [ObservableProperty] private bool _authed;
    [ObservableProperty] private bool _preview;
    [ObservableProperty] private string _userName = "";
    [ObservableProperty] private string _userTier = "";
    [ObservableProperty] private bool _busy;
    [ObservableProperty] private bool _hasSaved;
    [ObservableProperty] private string _savedName = "";
    [ObservableProperty] private string _savedTier = "";
    [ObservableProperty] private double _progress;
    [ObservableProperty] private string _stage = "Sign in with Discord to continue.";
    [ObservableProperty] private string _error = "";

    public event Action<string, string>? Note; // (kind, message)

    public DiscordAuthService()
    {
        _cfg = AuthConfig.Load();
        LoadSavedSummary();
    }

    private static string SessionPath
    {
        get
        {
            var dir = Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "BSICustomizer");
            Directory.CreateDirectory(dir);
            return Path.Combine(dir, "forge-session.bin");
        }
    }

    private void LoadSavedSummary()
    {
        var s = LoadSaved();
        HasSaved = s != null;
        SavedName = s?.Name ?? "";
        SavedTier = s?.Tier ?? "";
    }

    private static SavedSession? LoadSaved()
    {
        try
        {
            var path = SessionPath;
            if (!File.Exists(path)) return null;
            var cipher = File.ReadAllBytes(path);
            if (cipher.Length == 0) return null;
            var plain = ProtectedData.Unprotect(cipher, null, DataProtectionScope.CurrentUser);
            using var doc = JsonDocument.Parse(plain);
            var r = doc.RootElement;
            string S(string k) => r.TryGetProperty(k, out var v) && v.ValueKind == JsonValueKind.String
                ? v.GetString() ?? "" : "";
            var name = S("name");
            if (name.Length == 0) return null;
            return new SavedSession(name, S("id"), S("tier"), S("token"));
        }
        catch { return null; }
    }

    private static void SaveSession(SavedSession s)
    {
        try
        {
            var plain = JsonSerializer.Serialize(new
            {
                name = s.Name, id = s.Id, tier = s.Tier, token = s.Token,
            });
            var cipher = ProtectedData.Protect(Encoding.UTF8.GetBytes(plain), null,
                DataProtectionScope.CurrentUser);
            File.WriteAllBytes(SessionPath, cipher);
        }
        catch { }
    }

    private void EmitNote(string kind, string msg) => Note?.Invoke(kind, msg);

    private static string B64Url(byte[] data) =>
        Convert.ToBase64String(data).TrimEnd('=').Replace('+', '-').Replace('/', '_');

    private static string UrlEncode(string s) => Uri.EscapeDataString(s);

    private static string QueryParam(string url, string key)
    {
        var q = url.IndexOf('?');
        var qs = q < 0 ? url : url[(q + 1)..];
        foreach (var kv in qs.Split('&'))
        {
            var eq = kv.IndexOf('=');
            if (eq <= 0) continue;
            if (kv[..eq] != key) continue;
            return Uri.UnescapeDataString(kv[(eq + 1)..].Replace('+', ' '));
        }
        return "";
    }

    public async Task StartAsync()
    {
        if (!_cfg.Configured)
        {
            Error = _cfg.SetupHint;
            EmitNote("warn", _cfg.SetupHint);
            return;
        }
        if (Busy)
        {
            EmitNote("info", "Sign-in is already in progress.");
            return;
        }

        Busy = true;
        Error = "";
        Progress = 0.05;
        Stage = "Waiting for Discord approval…";
        _verifier = B64Url(RandomNumberGenerator.GetBytes(32));
        _expectedState = B64Url(RandomNumberGenerator.GetBytes(16));
        var challenge = B64Url(SHA256.HashData(Encoding.ASCII.GetBytes(_verifier)));

        var url = "https://discord.com/oauth2/authorize?client_id=" + UrlEncode(_cfg.ClientId) +
                  "&redirect_uri=" + UrlEncode(_cfg.RedirectUri) +
                  "&response_type=code&scope=" + UrlEncode(_cfg.Scope) +
                  "&state=" + UrlEncode(_expectedState) +
                  "&code_challenge=" + UrlEncode(challenge) +
                  "&code_challenge_method=S256&prompt=consent";

        Core.NativeMethods.OpenUrl(url);
        EmitNote("info", "Opening Discord in your browser. Approve access, then come back here.");

        var gen = ++_listenerGen;
        var (code, state, listenerErr) = await ListenForCallbackAsync(gen, TimeSpan.FromSeconds(180));
        if (gen != _listenerGen) return;
        if (listenerErr.Length > 0)
        {
            Busy = false;
            Progress = 0;
            Stage = "Port unavailable.";
            Error = listenerErr;
            EmitNote("danger", listenerErr);
            return;
        }
        if (code.Length == 0)
        {
            Busy = false;
            Progress = 0;
            Stage = "Sign-in timed out.";
            Error = "Timed out waiting for Discord. Try again, or paste the redirect link.";
            EmitNote("warn", Error);
            return;
        }
        await ExchangeAsync(code, state);
    }

    private async Task<(string code, string state, string err)> ListenForCallbackAsync(int gen, TimeSpan timeout)
    {
        return await Task.Run(async () =>
        {
            TcpListener? listener;
            try
            {
                listener = new TcpListener(IPAddress.Loopback, _cfg.RedirectPort);
                listener.Start();
            }
            catch
            {
                return ("", "",
                    $"Port {_cfg.RedirectPort} is busy. Close the other app instance, or paste the redirect link below.");
            }

            using var cts = new CancellationTokenSource(timeout);
            try
            {
                while (!cts.IsCancellationRequested && gen == _listenerGen)
                {
                    TcpClient client;
                    try
                    {
                        client = await listener.AcceptTcpClientAsync(cts.Token);
                    }
                    catch (OperationCanceledException) { break; }

                    using (client)
                    {
                        var stream = client.GetStream();
                        var buffer = new byte[8192];
                        var read = await stream.ReadAsync(buffer, cts.Token);
                        var request = Encoding.ASCII.GetString(buffer, 0, read);
                        var page = Encoding.UTF8.GetBytes(CallbackPage);
                        var head = $"HTTP/1.1 200 OK\r\nContent-Type: text/html; charset=utf-8\r\n" +
                                   $"Content-Length: {page.Length}\r\nConnection: close\r\n\r\n";
                        await stream.WriteAsync(Encoding.ASCII.GetBytes(head), cts.Token);
                        await stream.WriteAsync(page, cts.Token);
                        await stream.FlushAsync(cts.Token);

                        var parts = request.Split(' ');
                        if (parts.Length < 2) continue;
                        var target = parts[1];
                        var code = QueryParam(target, "code");
                        var state = QueryParam(target, "state");
                        return (code, state, "");
                    }
                }
            }
            catch { }
            finally
            {
                try { listener.Stop(); } catch { }
            }
            return ("", "", "");
        });
    }

    public async Task ManualAsync(string input)
    {
        var s = input.Trim();
        if (s.Length == 0)
        {
            EmitNote("warn", "Paste the full redirect link (or the code) first.");
            return;
        }
        var code = s.Contains("code=") ? QueryParam(s, "code") : s;
        var state = s.Contains("state=") ? QueryParam(s, "state") : _expectedState;
        if (code.Length == 0)
        {
            EmitNote("warn", "No code found in that link.");
            return;
        }
        if (Busy)
        {
            EmitNote("info", "Sign-in is already in progress.");
            return;
        }
        Busy = true;
        Error = "";
        Progress = 0.3;
        ++_listenerGen;
        await ExchangeAsync(code, state);
    }

    private async Task ExchangeAsync(string code, string state)
    {
        void Fail(string msg)
        {
            Busy = false;
            Progress = 0;
            Stage = "Sign-in failed.";
            Error = msg;
            EmitNote("danger", msg);
        }

        if (_expectedState.Length > 0 && state.Length > 0 && state != _expectedState)
        {
            Fail("State mismatch — the link belongs to a different sign-in attempt. Start again.");
            return;
        }

        Progress = 0.35;
        Stage = "Exchanging the code with Discord…";
        var form = "grant_type=authorization_code&client_id=" + UrlEncode(_cfg.ClientId) +
                   "&code=" + UrlEncode(code) +
                   "&redirect_uri=" + UrlEncode(_cfg.RedirectUri) +
                   "&code_verifier=" + UrlEncode(_verifier);
        if (_cfg.ClientSecret.Length > 0) form += "&client_secret=" + UrlEncode(_cfg.ClientSecret);

        string token = "";
        try
        {
            using var content = new StringContent(form, Encoding.UTF8, "application/x-www-form-urlencoded");
            using var resp = await s_http.PostAsync(TokenUrl, content);
            var body = await resp.Content.ReadAsStringAsync();
            using var doc = JsonDocument.Parse(body);
            if (doc.RootElement.TryGetProperty("access_token", out var at) &&
                at.ValueKind == JsonValueKind.String)
                token = at.GetString() ?? "";
            if (!resp.IsSuccessStatusCode || token.Length == 0)
            {
                string desc = "";
                if (doc.RootElement.TryGetProperty("error_description", out var ed))
                    desc = ed.GetString() ?? "";
                if (desc.Length == 0 && doc.RootElement.TryGetProperty("error", out var e))
                    desc = e.GetString() ?? "";
                if (desc.Length == 0) desc = "HTTP " + (int)resp.StatusCode;
                if (desc.Contains("redirect"))
                    desc += " — register exactly this redirect in the Discord portal: " + _cfg.RedirectUri;
                Fail("Discord rejected the sign-in: " + desc);
                return;
            }
        }
        catch (Exception ex)
        {
            Fail("Network error: " + ex.Message);
            return;
        }

        Progress = 0.6;
        Stage = "Fetching your Discord profile…";
        string id, name;
        try
        {
            using var req = new HttpRequestMessage(HttpMethod.Get, MeUrl);
            req.Headers.Authorization = new System.Net.Http.Headers.AuthenticationHeaderValue("Bearer", token);
            using var resp = await s_http.SendAsync(req);
            var body = await resp.Content.ReadAsStringAsync();
            if (!resp.IsSuccessStatusCode)
            {
                Fail($"Could not fetch your profile (HTTP {(int)resp.StatusCode}).");
                return;
            }
            using var doc = JsonDocument.Parse(body);
            string S(string k) => doc.RootElement.TryGetProperty(k, out var v) &&
                                  v.ValueKind == JsonValueKind.String ? v.GetString() ?? "" : "";
            id = S("id");
            name = S("global_name");
            if (name.Length == 0) name = S("username");
        }
        catch (Exception ex)
        {
            Fail("Could not read your profile: " + ex.Message);
            return;
        }

        Progress = 0.8;
        Stage = "Checking access policy…";
        var (allowed, tier, gateErr) = await GateCheckAsync(token, id);
        if (!allowed)
        {
            Fail(gateErr);
            return;
        }

        Progress = 1;
        SaveSession(new SavedSession(name, id, tier, token));
        Authed = true;
        Preview = false;
        UserName = name;
        UserTier = tier;
        Busy = false;
        Stage = "Signed in as " + name;
        LoadSavedSummary();
        EmitNote("ok", $"Signed in as {name} ({tier}).");
    }

    private async Task<(bool ok, string tier, string err)> GateCheckAsync(string token, string userId)
    {
        if (_cfg.RoleGate)
        {
            try
            {
                using var req = new HttpRequestMessage(HttpMethod.Get,
                    $"https://discord.com/api/users/@me/guilds/{_cfg.GuildId}/member");
                req.Headers.Authorization = new System.Net.Http.Headers.AuthenticationHeaderValue("Bearer", token);
                using var resp = await s_http.SendAsync(req);
                if (!resp.IsSuccessStatusCode)
                    return (false, "",
                        $"Could not read your server roles (HTTP {(int)resp.StatusCode}). " +
                        "The token needs the guilds.members.read scope.");
                var body = await resp.Content.ReadAsStringAsync();
                using var doc = JsonDocument.Parse(body);
                var held = new List<string>();
                if (doc.RootElement.TryGetProperty("roles", out var roles) &&
                    roles.ValueKind == JsonValueKind.Array)
                    foreach (var r in roles.EnumerateArray())
                        if (r.ValueKind == JsonValueKind.String) held.Add(r.GetString() ?? "");
                foreach (var role in _cfg.Roles)
                {
                    if (!held.Contains(role.Key)) continue;
                    if (_cfg.RequiredTier.Length > 0 && role.Value.Length > 0 &&
                        !string.Equals(role.Value, _cfg.RequiredTier, StringComparison.OrdinalIgnoreCase))
                        continue;
                    var tier = role.Value.Length > 0 ? role.Value
                        : _cfg.RequiredTier.Length > 0 ? _cfg.RequiredTier : "member";
                    return (true, tier, "");
                }
                return (false, "",
                    "Your Discord roles on this server do not grant access. Ask for the required role, then sign in again.");
            }
            catch (Exception ex)
            {
                return (false, "", "Role check failed: " + ex.Message);
            }
        }

        if (_cfg.AllowUsers.Count > 0)
        {
            return _cfg.AllowUsers.Contains(userId)
                ? (true, "member", "")
                : (false, "", "This Discord account is not on the access list. Ask the owner to add your user ID.");
        }
        return (true, "member", "");
    }

    public Task ContinueSavedAsync()
    {
        var s = LoadSaved();
        if (s == null)
        {
            EmitNote("warn", "No saved session on this machine.");
            return Task.CompletedTask;
        }
        Authed = true;
        Preview = false;
        UserName = s.Name;
        UserTier = s.Tier;
        Stage = "Welcome back, " + s.Name;
        EmitNote("ok", $"Restored the saved session for {s.Name}.");
        return Task.CompletedTask;
    }

    public void Forget()
    {
        try { File.Delete(SessionPath); } catch { }
        HasSaved = false;
        SavedName = "";
        SavedTier = "";
        EmitNote("info", "Saved session removed from this machine.");
    }

    public void SignOut()
    {
        Authed = false;
        Preview = false;
        UserName = "";
        UserTier = "";
        Progress = 0;
        Error = "";
        Stage = "Sign in with Discord to continue.";
        LoadSavedSummary();
    }

    public void EnterPreview()
    {
        Authed = true;
        Preview = true;
        UserName = "Preview";
        UserTier = "preview";
        Stage = "Preview session (development capture)";
    }

    private const string CallbackPage =
        "<!DOCTYPE html><html><head><meta charset='utf-8'><title>FORGE X — BSI Customizer</title>" +
        "<style>body{margin:0;height:100vh;display:grid;place-items:center;background:#101215;" +
        "color:#EDF0F4;font:14px/1.6 'Segoe UI',system-ui}div{text-align:center;border:1px solid #323941;" +
        "background:#191D22;padding:40px 56px;border-radius:10px}b{color:#BAC3CE;font-size:18px;" +
        "letter-spacing:0.02em}p{color:#AAB2BC}</style></head><body><div><b>Sign-in complete</b>" +
        "<p>You can close this tab and return to BSI Customizer.</p></div></body></html>";
}
