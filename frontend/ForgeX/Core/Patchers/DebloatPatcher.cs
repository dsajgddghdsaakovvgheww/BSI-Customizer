using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using Microsoft.Win32;

namespace ForgeX.Core.Patchers;

/// <summary>
/// Port of the legacy Debloat engine: flips existing bluestacks.conf boolean
/// keys, adds one tagged hosts block, parks the BlueStacks X / Services
/// companions with a rename, and sets the Windows per-app GPU preference.
/// Every write records the values it replaced so Restore puts them back.
/// </summary>
public static class Debloat
{
    public sealed record Option(
        string Id, string Group, string Label, string Hint,
        bool NeedsInstance = false, bool WindowsOnly = false);

    public sealed record Request(List<string> Options, string Instance);

    public sealed record Change(string Key, string Before, string After);

    public sealed class Plan
    {
        public bool Ok { get; set; }
        public string Error { get; set; } = "";
        public List<Change> Changes { get; } = new();
        public List<string> Notes { get; } = new();
        public List<string> Skipped { get; } = new();
        public bool Hosts { get; set; }
        public List<string> CloudIds { get; } = new();
        public bool Gpu { get; set; }
    }

    public sealed record CloudProduct(string Id, string Name, string Path, bool Moved);

    public sealed record Result(bool Ok, string Message, int Changes = 0);

    public static readonly IReadOnlyList<Option> Options = new[]
    {
        new Option("ads", "ads", "Block in-app ads and promotions",
            "Turns off programmatic ads, the boot banner, the promotion grid and the Google Play ad flags on this installation."),
        new Option("telemetry", "ads", "Stop usage and statistics reporting",
            "Turns off the usage, notification, offer and advertising statistics the player sends."),
        new Option("downloads", "ads", "Disable Smart Downloads",
            "Stops the player from downloading promoted apps in the background."),
        new Option("cloud", "cloud", "Disable cloud, nowBux and AI features",
            "Turns off BlueStacks X integration, cloud instances, nowBux rewards, cloud recording uploads and the AI buttons the sidebar would show."),
        new Option("quiet", "tuning", "Silence Android notifications",
            "Sets the two notification flags of the selected instance to off.", true),
        new Option("highfps", "tuning", "High frame-rate mode (up to 240 FPS)",
            "Enables the player's own high-FPS mode, raises its limit to 240 and turns emulator VSync off. " +
            "The game and the GPU still decide what is actually drawn.", true),
        new Option("adb", "tuning", "Enable Android debugging (ADB)",
            "Lets this tool (and scrcpy, and your own scripts) talk to a running instance. Remote ADB access stays off."),
        new Option("gpu", "tuning", "Prefer the dedicated GPU",
            "Asks Windows to run the player on the high-performance GPU.", false, true),
        new Option("hosts", "system", "Block BlueStacks ad domains",
            "Adds one tagged block to the Windows hosts file with the two BlueStacks advertising domains. " +
            "Everything else in that file is left exactly as it is; rewarded in-game ads can stop working.", false, true),
        new Option("removex", "system", "Remove BlueStacks X / Store",
            "Moves the cloud player folder aside on its own drive. The local player, its disks and every instance stay where they are.", false, true),
        new Option("removeservices", "system", "Remove BlueStacks Services",
            "Moves the separate cloud services companion aside the same way.", false, true),
    };

    public static readonly string[] AdKeys =
    {
        "bst.enable_programmatic_ads",
        "bst.enable_boot_banner",
        "bst.enable_android_ads_test_app",
        "bst.feature.programmatic_ads",
        "bst.feature.enable_boot_promotion_grid",
        "bst.feature.show_gp_ads"
    };

    public static readonly string[] TelemetryKeys =
    {
        "bst.feature.android_ads_stats",
        "bst.feature.app_install_stats",
        "bst.feature.send_auto_record_stats",
        "bst.feature.send_internal_notification_stats",
        "bst.feature.send_notification_stats",
        "bst.feature.send_nowbux_login_boot_stats",
        "bst.feature.send_offer_stats",
        "bst.feature.send_programmatic_ads_boot_stats",
        "bst.feature.send_programmatic_ads_click_stats",
        "bst.feature.send_programmatic_ads_fill_stats",
        "bst.feature.send_usage_state_stats",
        "bst.feature.usage_stats"
    };

    public static readonly string[] DownloadKeys =
    {
        "bst.enable_smart_downloads",
        "bst.feature.smart_downloads"
    };

    public static readonly string[] CloudKeys =
    {
        "bst.feature.bluestacksX",
        "bst.enable_bsx_app_shortcuts",
        "bst.launch_store_on_boot",
        "bst.feature.show_cloud_instance",
        "bst.feature.nowgg_cloud_upload_enabled",
        "bst.feature.auto_upload_nowgg_recording",
        "bst.feature.auto_upload_nowgg_moments",
        "bst.enable_auto_upload_recording",
        "bst.feature.nowgg_login_popup",
        "bst.feature.nowbux",
        "bst.show_nowbux_rewards_red_dot_onboarding",
        "bst.feature.show_moments",
        "bst.enable_ai_highlights",
        "bst.feature.show_ai_highlights",
        "bst.ai.enabled",
        "bst.feature.blueai",
        "bst.feature.ai_chat",
        "bst.feature.popout_ai_chat",
        "bst.feature.creator_studio",
        "bst.feature.live_stream"
    };

    public const string GpuPreferenceValue = "GpuPreference=2;";
    public const string HostsStartMarker = "# BEGIN BSI CUSTOMIZER DEBLOAT";
    public const string HostsEndMarker = "# END BSI CUSTOMIZER DEBLOAT";

    public static readonly string[] HostsDomains =
    {
        "ads.bluestacks.com",
        "adsdk.bluestacks.com"
    };

    // ---- plan (pure) ------------------------------------------------------

    public static Plan PlanFor(byte[] configBytes, Request request)
    {
        var plan = new Plan();
        var config = ConfFile.Parse(configBytes);
        if (!config.IsValid)
        {
            plan.Error = config.Error;
            return plan;
        }

        var wanted = new Dictionary<string, string>(StringComparer.Ordinal);

        void FlipAll(string[] keys)
        {
            foreach (var key in keys)
            {
                if (!config.Contains(key))
                {
                    plan.Skipped.Add($"{key}: not declared by this player");
                    continue;
                }
                var current = config.Value(key);
                if (IsOff(current)) continue;
                if (TryOffValue(current, out var off)) wanted[key] = off;
                else plan.Skipped.Add($"{key}: unexpected value \"{current}\"");
            }
        }

        void SetTo(string key, string value)
        {
            if (!config.Contains(key))
            {
                plan.Skipped.Add($"{key}: not declared by this player");
                return;
            }
            if (config.Value(key) != value) wanted[key] = value;
        }

        var instance = request.Instance;
        var hasInstance = !string.IsNullOrEmpty(instance) && config.Instances().Contains(instance);
        string InstanceKey(string name) => $"bst.instance.{instance}.{name}";

        if (request.Options.Contains("ads"))
        {
            FlipAll(AdKeys);
            if (hasInstance) SetTo(InstanceKey("split_ad_enabled"), "0");
        }
        if (request.Options.Contains("telemetry")) FlipAll(TelemetryKeys);
        if (request.Options.Contains("downloads")) FlipAll(DownloadKeys);
        if (request.Options.Contains("cloud"))
        {
            FlipAll(CloudKeys);
            plan.Notes.Add("Disabling the AI flags also removes the Ana AI and live-stream buttons from the sidebar and from the top-bar row.");
        }
        if (request.Options.Contains("quiet"))
        {
            if (hasInstance)
            {
                SetTo(InstanceKey("enable_notifications"), "0");
                SetTo(InstanceKey("enable_mobile_notifications"), "0");
            }
            else plan.Notes.Add("Read and silence notifications: choose an instance first.");
        }
        if (request.Options.Contains("highfps"))
        {
            if (hasInstance)
            {
                SetTo(InstanceKey("enable_high_fps"), "1");
                SetTo(InstanceKey("max_fps"), "240");
                SetTo(InstanceKey("enable_vsync"), "0");
                plan.Notes.Add("High frame-rate mode is the player's own setting; the game and the GPU still decide what is actually drawn.");
            }
            else plan.Notes.Add("High frame-rate mode needs an instance; choose one first.");
        }
        if (request.Options.Contains("adb"))
        {
            SetTo("bst.enable_adb_access", "1");
            SetTo("bst.enable_adb_remote_access", "0");
        }
        if (request.Options.Contains("gpu")) plan.Gpu = true;
        if (request.Options.Contains("hosts")) plan.Hosts = true;
        if (request.Options.Contains("removex")) plan.CloudIds.Add("x");
        if (request.Options.Contains("removeservices")) plan.CloudIds.Add("services");

        foreach (var (key, value) in wanted)
            plan.Changes.Add(new Change(key, config.Value(key), value));

        plan.Ok = true;
        return plan;
    }

    private static bool IsOff(string value) => value is "0" or "false";

    private static bool TryOffValue(string current, out string value)
    {
        switch (current)
        {
            case "1": value = "0"; return true;
            case "true": value = "false"; return true;
            default: value = ""; return false;
        }
    }

    // ---- hosts file (pure) ------------------------------------------------

    public static bool HostsEdits(byte[] input, bool install, out byte[] output, out string error)
    {
        output = input;
        error = "";

        if (input.Length >= 2 && ((input[0] == 0xFF && input[1] == 0xFE) || (input[0] == 0xFE && input[1] == 0xFF)))
        {
            error = "The hosts file is not UTF-8/ASCII; it was left untouched.";
            return false;
        }
        foreach (var c in input)
            if (c < 32 && c != '\r' && c != '\n' && c != '\t')
            {
                error = "The hosts file contains control bytes; it was left untouched.";
                return false;
            }

        var (lines, newlines) = SplitLines(input);
        var eol = newlines.FirstOrDefault(n => n.Length > 0) ?? new byte[] { (byte)'\r', (byte)'\n' };

        int start = -1, end = -1;
        for (int i = 0; i < lines.Count; i++)
        {
            var trimmed = Encoding.UTF8.GetString(lines[i]).Trim();
            if (trimmed == HostsStartMarker)
            {
                if (start >= 0)
                {
                    error = "The hosts file has two begin markers; it was left untouched.";
                    return false;
                }
                start = i;
            }
            else if (trimmed == HostsEndMarker)
            {
                if (end >= 0)
                {
                    error = "The hosts file has two end markers; it was left untouched.";
                    return false;
                }
                end = i;
            }
        }
        if ((start >= 0) != (end >= 0) || (start >= 0 && end < start))
        {
            error = "The debloat block in the hosts file is incomplete; fix or delete it by hand first.";
            return false;
        }

        var block = new List<string> { HostsStartMarker };
        foreach (var domain in HostsDomains) block.Add("0.0.0.0 " + domain);
        block.Add(HostsEndMarker);

        using var result = new MemoryStream(input.Length + 256);
        void Append(byte[] line, int index, bool last)
        {
            result.Write(line);
            if (!last) result.Write(index < newlines.Count ? newlines[index] : eol);
        }

        if (install)
        {
            for (int i = 0; i < lines.Count; i++)
            {
                if (start >= 0 && i >= start && i <= end)
                {
                    if (i == start)
                        foreach (var line in block)
                        {
                            result.Write(Encoding.UTF8.GetBytes(line));
                            result.Write(eol);
                        }
                    continue;
                }
                Append(lines[i], i, i == lines.Count - 1);
            }
            if (start < 0)
            {
                if (result.Length > 0 && result.GetBuffer()[result.Length - 1] != (byte)'\n')
                    result.Write(eol);
                foreach (var line in block)
                {
                    result.Write(Encoding.UTF8.GetBytes(line));
                    result.Write(eol);
                }
            }
        }
        else
        {
            if (start < 0)
            {
                output = input;
                return true;
            }
            for (int i = 0; i < lines.Count; i++)
            {
                if (i >= start && i <= end) continue;
                Append(lines[i], i, i == lines.Count - 1);
            }
        }

        output = result.ToArray();
        return true;
    }

    private static (List<byte[]> Lines, List<byte[]> Newlines) SplitLines(byte[] input)
    {
        var lines = new List<byte[]>();
        var ends = new List<byte[]>();
        int offset = 0;
        while (offset < input.Length)
        {
            int next = Array.IndexOf(input, (byte)'\n', offset);
            if (next < 0)
            {
                lines.Add(input[offset..]);
                ends.Add(Array.Empty<byte>());
                break;
            }
            int bodyEnd = next > offset && input[next - 1] == '\r' ? next - 1 : next;
            lines.Add(input[offset..bodyEnd]);
            ends.Add(bodyEnd == next ? new byte[] { (byte)'\n' } : new byte[] { (byte)'\r', (byte)'\n' });
            offset = next + 1;
        }
        return (lines, ends);
    }

    // ---- cloud companions -------------------------------------------------

    public static string CloudParkedPath(string path) => path + ".bsi-disabled";

    private sealed record CloudDefinition(string Id, string Name, string[] Roots, string Subfolder, string Marker);

    private static readonly CloudDefinition[] CloudDefinitions =
    {
        new("x", "BlueStacks X / Store", new[] { "ProgramFiles(x86)", "ProgramFiles" },
            "BlueStacks X", "BlueStacks X.exe"),
        new("services", "BlueStacks Services", new[] { "LOCALAPPDATA" },
            Path.Combine("Programs", "bluestacks-services"), "BlueStacksServices.exe"),
    };

    public static List<CloudProduct> CloudProducts()
    {
        var roots = new List<string>();
        foreach (var definition in CloudDefinitions)
            foreach (var variable in definition.Roots)
            {
                var value = Environment.GetEnvironmentVariable(variable) ?? "";
                if (value.Length > 0 && !roots.Contains(value, StringComparer.OrdinalIgnoreCase)) roots.Add(value);
            }
        return CloudProductsAt(roots);
    }

    public static List<CloudProduct> CloudProductsAt(IEnumerable<string> roots)
    {
        var found = new List<CloudProduct>();
        foreach (var definition in CloudDefinitions)
        {
            foreach (var root in roots)
            {
                var basePath = Path.GetFullPath(Path.Combine(root, definition.Subfolder));
                var parked = CloudParkedPath(basePath);
                CloudProduct product;
                if (File.Exists(Path.Combine(basePath, definition.Marker)))
                    product = new CloudProduct(definition.Id, definition.Name, basePath, false);
                else if (File.Exists(Path.Combine(parked, definition.Marker)))
                    product = new CloudProduct(definition.Id, definition.Name, parked, true);
                else
                    continue;
                if (found.Any(p => p.Id == product.Id && p.Moved == product.Moved)) continue;
                found.Add(product);
            }
        }
        return found;
    }

    // ---- state ------------------------------------------------------------

    public static string BackupFolder => Path.Combine(StateDir, "backups");

    private static string StateDir =>
        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "ForgeX", "debloat");

    private static string StatePath => Path.Combine(StateDir, "state.json");

    private sealed class StoredConfig
    {
        public string Path { get; set; } = "";
        public List<Change> Changes { get; set; } = new();
    }

    private sealed record StoredCloud(string Name, string From, string To);

    private sealed class GpuState
    {
        public bool Set { get; set; }
        public string Path { get; set; } = "";
        public string Before { get; set; } = "";
    }

    private sealed class StateRecord
    {
        public int Version { get; set; } = 1;
        public List<StoredConfig> Configs { get; set; } = new();
        public bool Hosts { get; set; }
        public List<StoredCloud> Cloud { get; set; } = new();
        public GpuState? Gpu { get; set; }
    }

    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        WriteIndented = true
    };

    private static StateRecord LoadRecord()
    {
        try
        {
            if (!File.Exists(StatePath)) return new StateRecord();
            var record = JsonSerializer.Deserialize<StateRecord>(File.ReadAllText(StatePath), JsonOptions)
                         ?? new StateRecord();
            record.Configs.RemoveAll(c => string.IsNullOrEmpty(c.Path) || c.Changes.Count == 0);
            record.Cloud.RemoveAll(c => string.IsNullOrEmpty(c.From) || string.IsNullOrEmpty(c.To));
            return record;
        }
        catch
        {
            return new StateRecord();
        }
    }

    private static bool SaveRecord(StateRecord record)
    {
        try
        {
            Directory.CreateDirectory(StateDir);
            WriteAtomic(StatePath, Encoding.UTF8.GetBytes(JsonSerializer.Serialize(record, JsonOptions)), out _);
            return true;
        }
        catch
        {
            return false;
        }
    }

    private static bool SamePath(string a, string b)
    {
        try { return string.Equals(Path.GetFullPath(a), Path.GetFullPath(b), StringComparison.OrdinalIgnoreCase); }
        catch { return string.Equals(a, b, StringComparison.OrdinalIgnoreCase); }
    }

    private static List<Change> ConfigChanges(StateRecord record, string confPath) =>
        record.Configs.FirstOrDefault(c => SamePath(c.Path, confPath))?.Changes.ToList() ?? new List<Change>();

    private static void SetConfigChanges(StateRecord record, string confPath, List<Change> changes)
    {
        record.Configs.RemoveAll(c => SamePath(c.Path, confPath));
        if (changes.Count > 0)
            record.Configs.Add(new StoredConfig { Path = confPath, Changes = changes });
    }

    public static bool HasAnyRecord(string confPath)
    {
        var record = LoadRecord();
        return record.Hosts || record.Cloud.Count > 0 || ConfigChanges(record, confPath).Count > 0;
    }

    public static int PendingChanges(string confPath)
    {
        var record = LoadRecord();
        return ConfigChanges(record, confPath).Count + (record.Hosts ? 1 : 0);
    }

    // ---- helpers ----------------------------------------------------------

    private static string HostsPath =>
        System.IO.Path.Combine(Environment.GetEnvironmentVariable("SystemRoot") ?? @"C:\Windows",
            "System32", "drivers", "etc", "hosts");

    private static bool WriteAtomic(string path, byte[] bytes, out string error)
    {
        error = "";
        try
        {
            var dir = System.IO.Path.GetDirectoryName(path) ?? ".";
            var temp = System.IO.Path.Combine(dir, "." + System.IO.Path.GetFileName(path) + ".forge.tmp");
            File.WriteAllBytes(temp, bytes);
            if (File.Exists(path)) File.Replace(temp, path, null);
            else File.Move(temp, path);
            return true;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            error = $"Cannot write {path}: {ex.Message}";
            return false;
        }
    }

    private static void KeepBackupOf(string sourcePath, string prefix)
    {
        try
        {
            if (!File.Exists(sourcePath)) return;
            var bytes = File.ReadAllBytes(sourcePath);
            if (bytes.Length == 0) return;
            Directory.CreateDirectory(BackupFolder);
            var stamp = DateTime.Now.ToString("yyyyMMdd-HHmmss-fff");
            WriteAtomic(System.IO.Path.Combine(BackupFolder, $"{prefix}-{stamp}.conf"), bytes, out _);
            var files = Directory.GetFiles(BackupFolder, prefix + "-*.conf").OrderBy(f => f).ToList();
            while (files.Count > 3)
            {
                File.Delete(files[0]);
                files.RemoveAt(0);
            }
        }
        catch
        {
            // Backups are best-effort; the per-key undo record is authoritative.
        }
    }

    private const string GpuKey =
        @"Software\Microsoft\DirectX\UserGpuPreferences";

    private static string? ReadGpuPreference(string exePath)
    {
        using var key = Registry.CurrentUser.OpenSubKey(GpuKey);
        return key?.GetValue(exePath) as string;
    }

    private static bool SetGpuPreference(string exePath, out string before)
    {
        before = ReadGpuPreference(exePath) ?? "";
        using var key = Registry.CurrentUser.CreateSubKey(GpuKey, writable: true);
        if (key == null) return false;
        key.SetValue(exePath, GpuPreferenceValue, RegistryValueKind.String);
        return true;
    }

    private static string Native(string path) => path.Replace('/', '\\');

    // ---- status -----------------------------------------------------------

    public sealed record ApplyItem(string Id, string Name, string Path, bool Moved);

    public sealed class StatusInfo
    {
        public bool Supported { get; init; }
        public string Conf { get; init; } = "";
        public string Detail { get; init; } = "";
        public List<string> Instances { get; init; } = new();
        public string Instance { get; init; } = "";
        public List<string> Already { get; init; } = new();
        public bool HostsInstalled { get; init; }
        public List<ApplyItem> Cloud { get; init; } = new();
        public bool Applied { get; init; }
        public bool AnyRecord { get; init; }
        public int PendingChanges { get; init; }
    }

    public static StatusInfo GetStatus(string confPath)
    {
        if (string.IsNullOrEmpty(confPath) || !File.Exists(confPath))
            return new StatusInfo { Conf = confPath, Detail = "Select the bluestacks.conf of your installation first." };

        byte[] bytes;
        try { bytes = File.ReadAllBytes(confPath); }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            return new StatusInfo { Conf = confPath, Detail = ex.Message };
        }

        var config = ConfFile.Parse(bytes);
        if (!config.IsValid)
            return new StatusInfo { Conf = confPath, Detail = config.Error };

        var instances = config.Instances();
        var record = LoadRecord();
        var configChanges = ConfigChanges(record, confPath);
        var already = new List<string>();

        foreach (var option in Options)
        {
            var request = new Request(new List<string> { option.Id }, instances.FirstOrDefault() ?? "");
            var check = PlanFor(bytes, request);
            if (check.Ok && check.Changes.Count == 0 && check.CloudIds.Count == 0 && !check.Hosts && !check.Gpu)
                already.Add(option.Id);
        }

        var cloud = new List<ApplyItem>();
        foreach (var product in CloudProducts())
        {
            cloud.Add(new ApplyItem(product.Id, product.Name, Native(product.Path), product.Moved));
            if (!product.Moved) continue;
            var id = product.Id == "x" ? "removex" : "removeservices";
            if (!already.Contains(id)) already.Add(id);
        }
        if (record.Hosts && !already.Contains("hosts")) already.Add("hosts");

        var anyCloudMoved = cloud.Any(c => c.Moved);
        return new StatusInfo
        {
            Supported = true,
            Conf = confPath,
            Instances = instances,
            Instance = instances.FirstOrDefault() ?? "",
            Already = already,
            HostsInstalled = record.Hosts,
            Cloud = cloud,
            Applied = configChanges.Count > 0 || record.Hosts || anyCloudMoved,
            AnyRecord = record.Hosts || anyCloudMoved || configChanges.Count > 0,
            PendingChanges = configChanges.Count + (record.Hosts ? 1 : 0),
            Detail = configChanges.Count > 0 || record.Hosts || anyCloudMoved
                ? "Debloat changes are recorded for this installation."
                : "Ready."
        };
    }

    // ---- apply ------------------------------------------------------------

    public static Result Apply(string confPath, string exePath, Request request)
    {
        static Result Refuse(string message) => new(false, message);

        if (NativeMethods.IsProcessRunning("HD-Player"))
            return Refuse("Close BlueStacks first: it rewrites bluestacks.conf from memory when it exits, so a change made while it runs is lost.");
        if (string.IsNullOrEmpty(confPath) || !File.Exists(confPath))
            return Refuse("Select the bluestacks.conf of your installation first.");

        byte[] original;
        try { original = File.ReadAllBytes(confPath); }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            return Refuse("Cannot read bluestacks.conf: " + ex.Message);
        }

        var plan = PlanFor(original, request);
        if (!plan.Ok) return Refuse(plan.Error);

        byte[]? confAfter = null;
        if (plan.Changes.Count > 0)
        {
            var config = ConfFile.Parse(original);
            var changes = plan.Changes.ToDictionary(c => c.Key, c => c.After, StringComparer.Ordinal);
            if (!config.ApplyEdits(changes, out var edited, out var error)) return Refuse(error);
            confAfter = edited;
        }

        var moves = new List<(string Name, string From, string To)>();
        foreach (var product in CloudProducts())
        {
            if (product.Moved || !plan.CloudIds.Contains(product.Id)) continue;
            var attrs = File.GetAttributes(product.Path);
            if ((attrs & FileAttributes.ReparsePoint) != 0)
                return Refuse($"{Native(product.Path)} is a link; it is not removed automatically.");
            if ((attrs & FileAttributes.Directory) == 0)
                return Refuse($"{Native(product.Path)} is not a folder.");
            var parked = CloudParkedPath(product.Path);
            if (Directory.Exists(parked) || File.Exists(parked))
                return Refuse($"{Native(parked)} already exists; move it away first.");
            moves.Add((product.Name, product.Path, parked));
        }

        var hostsPath = HostsPath;
        byte[] hostsBefore = Array.Empty<byte>();
        byte[]? hostsAfter = null;
        bool hostsChanged = false;
        if (plan.Hosts)
        {
            if (File.Exists(hostsPath))
            {
                try { hostsBefore = File.ReadAllBytes(hostsPath); }
                catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
                {
                    return Refuse("Cannot read the hosts file: " + ex.Message);
                }
            }
            if (!HostsEdits(hostsBefore, true, out var edited, out var error)) return Refuse(error);
            hostsAfter = edited;
            hostsChanged = !edited.AsSpan().SequenceEqual(hostsBefore);
        }

        if (confAfter != null)
        {
            KeepBackupOf(confPath, "bluestacks");
            if (!WriteAtomic(confPath, confAfter, out var error)) return Refuse(error);
        }

        var movedNames = new List<string>();
        foreach (var (name, from, to) in moves)
        {
            try { Directory.Move(from, to); }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                return Refuse($"{Native(from)} could not be moved aside ({ex.Message}). The settings " +
                              "were already written and can be restored from the Debloat page.");
            }
            movedNames.Add(name);
        }

        if (hostsChanged && hostsAfter != null)
        {
            KeepBackupOf(hostsPath, "hosts");
            if (!WriteAtomic(hostsPath, hostsAfter, out var error)) return Refuse(error);
        }

        bool gpuSet = false;
        var gpuBefore = "";
        if (plan.Gpu && !string.IsNullOrEmpty(exePath))
        {
            try { gpuSet = SetGpuPreference(exePath, out gpuBefore); }
            catch { gpuSet = false; }
        }

        var record = LoadRecord();
        if (plan.Changes.Count > 0)
        {
            var merged = plan.Changes.ToList();
            foreach (var previous in ConfigChanges(record, confPath))
                if (merged.All(c => c.Key != previous.Key)) merged.Add(previous);
            SetConfigChanges(record, confPath, merged);
        }
        if (hostsChanged) record.Hosts = true;
        foreach (var (name, from, to) in moves) record.Cloud.Add(new StoredCloud(name, from, to));
        if (gpuSet && (record.Gpu == null || !record.Gpu.Set))
            record.Gpu = new GpuState { Set = true, Path = exePath, Before = gpuBefore };

        if (!SaveRecord(record))
            return Refuse($"The change was written, but its undo record could not be saved. Use a backup from {Native(BackupFolder)} to restore by hand.");

        var parts = new List<string>();
        if (plan.Changes.Count > 0) parts.Add($"{plan.Changes.Count} setting(s)");
        if (hostsChanged) parts.Add("the hosts block");
        if (movedNames.Count > 0) parts.Add(string.Join(", ", movedNames));
        if (gpuSet) parts.Add("the GPU preference");

        var message = parts.Count == 0
            ? "Everything selected was already in place."
            : $"Applied: {string.Join(", ", parts)}.";
        if (plan.Skipped.Count > 0)
            message += $" {plan.Skipped.Count} setting(s) this build does not declare were left alone.";
        foreach (var note in plan.Notes) message += " " + note;
        if (plan.Changes.Count > 0)
            message += " Start BlueStacks to see the effect; the undo record is kept.";

        return new Result(true, message, plan.Changes.Count);
    }

    // ---- restore ----------------------------------------------------------

    public static Result Restore(string confPath)
    {
        static Result Refuse(string message) => new(false, message);

        var record = LoadRecord();
        var stored = ConfigChanges(record, confPath);
        var reverted = new List<string>();
        var kept = new List<string>();
        byte[]? confBytes = null;
        bool confChanged = false;

        if (stored.Count > 0)
        {
            try { confBytes = File.ReadAllBytes(confPath); }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                return Refuse("Cannot read bluestacks.conf: " + ex.Message);
            }
            var config = ConfFile.Parse(confBytes);
            if (!config.IsValid) return Refuse(config.Error);

            var changes = new Dictionary<string, string>(StringComparer.Ordinal);
            foreach (var change in stored)
            {
                if (!config.Contains(change.Key)) continue;
                var current = config.Value(change.Key);
                // Only a value this tool wrote is put back; a setting the user
                // changed again since then keeps their value.
                if (current == change.After)
                {
                    changes[change.Key] = change.Before;
                    reverted.Add(change.Key);
                }
                else if (current != change.Before)
                {
                    kept.Add(change.Key);
                }
                else
                {
                    reverted.Add(change.Key);
                }
            }
            if (changes.Count > 0)
            {
                if (!config.ApplyEdits(changes, out var edited, out var error)) return Refuse(error);
                confBytes = edited;
                confChanged = true;
            }
        }

        var hostsPath = HostsPath;
        bool hostsRestored = false;
        if (record.Hosts && File.Exists(hostsPath))
        {
            try
            {
                var before = File.ReadAllBytes(hostsPath);
                if (!HostsEdits(before, false, out var after, out _))
                    kept.Add("hosts");
                else if (!after.AsSpan().SequenceEqual(before))
                {
                    KeepBackupOf(hostsPath, "hosts");
                    if (!WriteAtomic(hostsPath, after, out var error)) return Refuse(error);
                    hostsRestored = true;
                }
                else hostsRestored = true;
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                return Refuse("Cannot restore the hosts file: " + ex.Message);
            }
        }

        var restoredCloud = new List<string>();
        foreach (var move in record.Cloud)
        {
            if (!Directory.Exists(move.To)) continue;
            if (Directory.Exists(move.From)) continue;
            try
            {
                Directory.Move(move.To, move.From);
                restoredCloud.Add(move.Name);
            }
            catch { }
        }

        if (record.Gpu is { Set: true } gpu && !string.IsNullOrEmpty(gpu.Path))
        {
            try
            {
                using var key = Registry.CurrentUser.CreateSubKey(GpuKey, writable: true);
                if (key != null)
                {
                    if (string.IsNullOrEmpty(gpu.Before)) key.DeleteValue(gpu.Path, throwOnMissingValue: false);
                    else key.SetValue(gpu.Path, gpu.Before, RegistryValueKind.String);
                }
            }
            catch { }
        }

        if (confChanged && confBytes != null)
        {
            if (!WriteAtomic(confPath, confBytes, out var error)) return Refuse(error);
        }

        SetConfigChanges(record, confPath, new List<Change>());
        if (hostsRestored) record.Hosts = false;
        record.Cloud.Clear();
        record.Gpu = null;
        SaveRecord(record);

        var parts = new List<string>();
        if (reverted.Count > 0) parts.Add($"{reverted.Count} setting(s)");
        if (hostsRestored) parts.Add("the hosts block");
        if (restoredCloud.Count > 0) parts.Add(string.Join(", ", restoredCloud));
        if (parts.Count == 0 && kept.Count == 0)
            return new Result(true, "Nothing to restore for this installation.");

        var message = parts.Count == 0
            ? "Nothing was put back."
            : $"Restored: {string.Join(", ", parts)}.";
        if (kept.Count > 0)
            message += $" {kept.Count} value(s) were changed after this tool wrote them and were left as they are ({string.Join(", ", kept)}).";
        return new Result(true, message);
    }
}
