using System.Text.Json;

namespace ForgeX.Auth;

public sealed class AuthConfig
{
    public string ClientId { get; set; } = "";
    public string ClientSecret { get; set; } = "";
    public string Scope { get; set; } = "identify";
    public int RedirectPort { get; set; } = 43713;
    public string GuildId { get; set; } = "";
    public string RequiredTier { get; set; } = "";
    public List<KeyValuePair<string, string>> Roles { get; } = new();
    public List<string> AllowUsers { get; } = new();
    public string Invite { get; set; } = "";
    public string SourceFile { get; set; } = "built-in policy";
    public bool Configured => !string.IsNullOrWhiteSpace(ClientId);
    public string SetupHint { get; set; } = "";

    public bool RoleGate => !string.IsNullOrWhiteSpace(GuildId) && Roles.Count > 0;
    public string RedirectUri => $"http://127.0.0.1:{RedirectPort}/auth/discord/callback";

    // Release policy from docs/AUTH.md — public PKCE client with a role gate on
    // the official server. Local auth.json / env overrides still win, matching
    // the native AuthManager's config order; without them sign-in works as-is.
    private const string BuiltinPolicy = """
    {"discord":{
      "clientId":"1561651354953453628",
      "clientSecret":"",
      "scope":"identify",
      "redirectPort":43713,
      "guildId":"1380048834876674108",
      "requiredTier":"Dev",
      "roles":{"1488215210010611932":{"tier":"Dev","label":"Dev"}},
      "inviteUrl":"https://discord.gg/5qkKPRZkWa"}}
    """;

    public static AuthConfig Load()
    {
        var c = new AuthConfig();
        string blob = BuiltinPolicy;
        bool haveFile = false;

        string exeAuth = Path.Combine(AppContext.BaseDirectory, "auth.json");
        if (File.Exists(exeAuth))
        {
            blob = File.ReadAllText(exeAuth);
            c.SourceFile = exeAuth;
            haveFile = true;
        }
        if (!haveFile)
        {
            var envFile = Environment.GetEnvironmentVariable("BSIC_AUTH_FILE");
            if (!string.IsNullOrEmpty(envFile) && File.Exists(envFile))
            {
                blob = File.ReadAllText(envFile);
                c.SourceFile = envFile;
                haveFile = true;
            }
        }
        if (!haveFile)
        {
            var envBlob = Environment.GetEnvironmentVariable("BSIC_AUTH_JSON");
            if (string.IsNullOrEmpty(envBlob)) envBlob = Environment.GetEnvironmentVariable("ZLP_AUTH_JSON");
            if (!string.IsNullOrEmpty(envBlob))
            {
                blob = envBlob;
                c.SourceFile = "environment";
            }
        }

        string EnvOr(string name, string fallback)
        {
            var v = Environment.GetEnvironmentVariable(name);
            return string.IsNullOrWhiteSpace(v) ? fallback : v.Trim();
        }

        try
        {
            using var doc = JsonDocument.Parse(blob);
            if (!doc.RootElement.TryGetProperty("discord", out var d)) d = default;

            string Str(string key) =>
                d.ValueKind == JsonValueKind.Object && d.TryGetProperty(key, out var v) &&
                v.ValueKind == JsonValueKind.String ? v.GetString() ?? "" : "";

            c.ClientId = EnvOr("BSIC_DISCORD_CLIENT_ID", Str("clientId"));
            c.ClientSecret = EnvOr("BSIC_DISCORD_CLIENT_SECRET", Str("clientSecret"));
            c.Scope = EnvOr("BSIC_DISCORD_SCOPE", Str("scope"));
            if (c.Scope.Length == 0) c.Scope = "identify";
            c.GuildId = EnvOr("BSIC_DISCORD_GUILD_ID", Str("guildId"));
            c.RequiredTier = EnvOr("BSIC_DISCORD_REQUIRED_TIER", Str("requiredTier"));
            c.Invite = EnvOr("BSIC_DISCORD_INVITE", Str("inviteUrl"));

            int port = 43713;
            if (d.ValueKind == JsonValueKind.Object && d.TryGetProperty("redirectPort", out var pv) &&
                pv.ValueKind == JsonValueKind.Number) port = pv.GetInt32();
            var portEnv = Environment.GetEnvironmentVariable("BSIC_DISCORD_REDIRECT_PORT");
            if (!string.IsNullOrEmpty(portEnv) && int.TryParse(portEnv, out var penv)) port = penv;
            if (port is > 0 and < 65536) c.RedirectPort = port;

            var allowEnv = Environment.GetEnvironmentVariable("BSIC_DISCORD_ALLOW_USERS");
            if (!string.IsNullOrWhiteSpace(allowEnv))
            {
                foreach (var id in allowEnv.Split(new[] { ',', ';', ' ', '\n' },
                             StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
                    c.AllowUsers.Add(id);
            }
            else if (d.ValueKind == JsonValueKind.Object &&
                     d.TryGetProperty("allowUsers", out var allow) && allow.ValueKind == JsonValueKind.Array)
            {
                foreach (var u in allow.EnumerateArray())
                {
                    if (u.ValueKind != JsonValueKind.String) continue;
                    var id = u.GetString()?.Trim() ?? "";
                    if (id.Length > 0 && !id.Contains("PUT_YOUR")) c.AllowUsers.Add(id);
                }
            }

            if (d.ValueKind == JsonValueKind.Object && d.TryGetProperty("roles", out var roles))
            {
                if (roles.ValueKind == JsonValueKind.Object)
                {
                    foreach (var prop in roles.EnumerateObject())
                    {
                        if (prop.Name.Length == 0 || prop.Name.Contains("PUT_A_ROLE")) continue;
                        string tier = "";
                        if (prop.Value.ValueKind == JsonValueKind.Object &&
                            prop.Value.TryGetProperty("tier", out var t) && t.ValueKind == JsonValueKind.String)
                            tier = t.GetString() ?? "";
                        else if (prop.Value.ValueKind == JsonValueKind.String)
                            tier = prop.Value.GetString() ?? "";
                        c.Roles.Add(new(prop.Name.Trim(), tier.Trim()));
                    }
                }
                else if (roles.ValueKind == JsonValueKind.Array)
                {
                    foreach (var r in roles.EnumerateArray())
                    {
                        if (r.ValueKind != JsonValueKind.Object) continue;
                        var id = r.TryGetProperty("id", out var i) ? i.GetString()?.Trim() ?? "" : "";
                        var tier = r.TryGetProperty("tier", out var t) ? t.GetString()?.Trim() ?? "" : "";
                        if (id.Length > 0) c.Roles.Add(new(id, tier));
                    }
                }
            }
        }
        catch
        {
            c.ClientId = "";
        }

        if (c.RoleGate && !c.Scope.Contains("guilds.members.read"))
            c.Scope += " guilds.members.read";

        if (!c.Configured)
            c.SetupHint = "Discord sign-in is not configured. Copy auth.example.json to auth.json next " +
                          "to the EXE and set discord.clientId, or set BSIC_AUTH_FILE / BSIC_AUTH_JSON. " +
                          "Register this redirect in the Discord portal: " + c.RedirectUri + ".";
        else if (!c.RoleGate && c.AllowUsers.Count == 0)
            c.SetupHint = $"Sign-in config: {c.SourceFile} (open: any Discord account)";
        else
            c.SetupHint = $"Sign-in config: {c.SourceFile} " +
                          (c.RoleGate ? "(server role gate)" : "(allowlist)");
        return c;
    }
}
