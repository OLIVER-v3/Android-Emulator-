using System.Text.RegularExpressions;
using Oliver.AndroidSimulator.Models;

namespace Oliver.AndroidSimulator.Services;

public sealed class AdbService
{
    private static readonly Regex Forbidden = new(@"[;&|<>`$^%""'\\\r\n]", RegexOptions.Compiled);
    private static readonly Regex SafeToken = new(@"^[A-Za-z0-9:*._=,/\-]+$", RegexOptions.Compiled);
    private static readonly HashSet<string> SimpleCommands = new() { "devices", "version", "start-server", "kill-server", "get-state", "get-serialno", "reconnect" };
    private static readonly HashSet<string> ShellCommands = new() { "getprop", "dumpsys", "wm", "df", "uname", "date", "uptime", "id", "whoami", "ps", "pm", "settings" };

    public bool IsAvailable => Hub.Env.HasAdb;

    public async Task<ProcessResult> RunAsync(IEnumerable<string> args, bool log = true, TimeSpan? timeout = null, CancellationToken ct = default)
    {
        if (!IsAvailable) throw new FileNotFoundException("ADB was not found. Install Platform-Tools from SDK Setup or set the ADB path in Settings.");
        var list = args.ToList();
        if (log) Hub.Log.Info("ADB", "> adb " + string.Join(" ", list));
        var r = await ProcessRunner.RunAsync(Hub.Env.AdbPath, list, null, Hub.Env.BuildEnv(), null, null, timeout ?? TimeSpan.FromSeconds(60), ct);
        if (log)
        {
            foreach (var l in r.StdOut.Split('\n', StringSplitOptions.RemoveEmptyEntries)) Hub.Log.Info("ADB", l.TrimEnd());
            foreach (var l in r.StdErr.Split('\n', StringSplitOptions.RemoveEmptyEntries)) Hub.Log.Warn("ADB", l.TrimEnd());
            if (r.TimedOut) Hub.Log.Error("ADB", "Command timed out.");
        }
        return r;
    }

    public async Task<List<AdbDevice>> GetDevicesAsync(CancellationToken ct = default)
    {
        var list = new List<AdbDevice>();
        if (!IsAvailable) return list;
        var r = await RunAsync(new[] { "devices", "-l" }, false, TimeSpan.FromSeconds(20), ct);
        foreach (var line in r.StdOut.Split('\n'))
        {
            var t = line.Trim();
            if (t.Length == 0 || t.StartsWith("List of") || t.StartsWith("*")) continue;
            var parts = t.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries);
            if (parts.Length < 2) continue;
            var m = Regex.Match(t, @"model:(\S+)");
            list.Add(new AdbDevice(parts[0], parts[1], m.Success ? m.Groups[1].Value : ""));
        }
        return list;
    }

    public async Task<bool> StartServerAsync() => (await RunAsync(new[] { "start-server" })).Success;
    public async Task<bool> KillServerAsync() => (await RunAsync(new[] { "kill-server" })).Success;
    public async Task<bool> RestartServerAsync() { await KillServerAsync(); return await StartServerAsync(); }

    /// <summary>Runs a whitelisted ADB command (no shell metacharacters, limited subcommands).</summary>
    public async Task<ProcessResult> ExecuteSafeAsync(string? serial, string commandLine, CancellationToken ct = default)
    {
        if (!TryValidate(commandLine, out var tokens, out var error)) throw new InvalidOperationException(error);
        var args = new List<string>();
        if (!string.IsNullOrEmpty(serial)) { args.Add("-s"); args.Add(serial); }
        args.AddRange(tokens);
        return await RunAsync(args, true, TimeSpan.FromSeconds(60), ct);
    }

    public static bool TryValidate(string line, out List<string> tokens, out string error)
    {
        tokens = new(); error = "";
        line = (line ?? "").Trim();
        if (line.StartsWith("adb ", StringComparison.OrdinalIgnoreCase)) line = line[4..].Trim();
        if (line.Length == 0) { error = "Enter a command."; return false; }
        if (Forbidden.IsMatch(line)) { error = "Command contains characters that are not allowed (; & | < > ` $ quotes)."; return false; }
        tokens = line.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries).ToList();
        if (tokens.Any(t => !SafeToken.IsMatch(t))) { error = "Command contains unsupported characters."; return false; }
        var c = tokens[0];
        if (SimpleCommands.Contains(c)) return true;
        if (c == "logcat") { if (tokens.Contains("-d")) return true; error = "logcat is only allowed as a one-shot dump: use 'logcat -d -t 200'."; return false; }
        if (c == "shell")
        {
            if (tokens.Count < 2 || !ShellCommands.Contains(tokens[1])) { error = "Allowed shell commands: " + string.Join(", ", ShellCommands.Order()) + "."; return false; }
            if (tokens[1] == "pm" && !(tokens.Count > 2 && tokens[2] == "list")) { error = "Only 'shell pm list ...' is allowed."; return false; }
            if (tokens[1] == "settings" && !(tokens.Count > 2 && tokens[2] == "get")) { error = "Only 'shell settings get ...' is allowed."; return false; }
            return true;
        }
        error = $"'{c}' is not an allowed command. Allowed: devices, version, start-server, kill-server, get-state, get-serialno, reconnect, logcat -d, shell <safe command>.";
        return false;
    }

    public async Task<(bool ok, string message)> InstallApkAsync(string? serial, string apk, bool replace, bool downgrade, CancellationToken ct)
    {
        if (!File.Exists(apk) || !apk.EndsWith(".apk", StringComparison.OrdinalIgnoreCase)) return (false, "Select a valid .apk file.");
        var args = new List<string>();
        if (!string.IsNullOrEmpty(serial)) { args.Add("-s"); args.Add(serial); }
        args.Add("install");
        if (replace) args.Add("-r");
        if (downgrade) args.Add("-d");
        args.Add(apk);
        var r = await RunAsync(args, true, TimeSpan.FromMinutes(10), ct);
        var text = r.Combined;
        if (r.Success && text.Contains("Success")) return (true, "Installed successfully.");
        var m = Regex.Match(text, @"Failure \[([^\]]+)\]");
        if (m.Success) return (false, "Installation failed: " + m.Groups[1].Value + Hint(m.Groups[1].Value));
        if (text.Contains("no devices/emulators found")) return (false, "No device is connected. Start an emulator first.");
        return (false, string.IsNullOrWhiteSpace(text) ? "Installation failed." : "Installation failed: " + text.Split('\n').Last(l => l.Trim().Length > 0).Trim());
    }

    private static string Hint(string code) => code switch
    {
        var c when c.Contains("INSUFFICIENT_STORAGE") => " (the device is out of storage)",
        var c when c.Contains("VERSION_DOWNGRADE") => " (enable 'Allow downgrade')",
        var c when c.Contains("NO_MATCHING_ABIS") => " (the APK does not support x86_64; use an ARM-compatible image or another build)",
        var c when c.Contains("UPDATE_INCOMPATIBLE") => " (uninstall the existing app signed with another key first)",
        _ => ""
    };
}
