using System.IO.Compression;
using System.Text.Json;
using System.Text.RegularExpressions;
using Oliver.AndroidSimulator.Helpers;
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
        return Interpret(r);
    }

    private static (bool ok, string message) Interpret(ProcessResult r)
    {
        var text = r.Combined;
        if (r.Success && text.Contains("Success")) return (true, "Installed successfully.");
        var m = Regex.Match(text, @"Failure \[([^\]]+)\]");
        if (m.Success) return (false, "Installation failed: " + m.Groups[1].Value + Hint(m.Groups[1].Value));
        if (text.Contains("no devices/emulators found")) return (false, "No device is connected. Start an emulator first.");
        return (false, string.IsNullOrWhiteSpace(text) ? "Installation failed." : "Installation failed: " + text.Split('\n').Last(l => l.Trim().Length > 0).Trim());
    }

    // ---------- .xapk / .apks / .apkm (split APK bundles, optional OBB expansion files)
    public async Task<(bool ok, string message)> InstallAnyAsync(string? serial, string path, bool replace, bool downgrade, IProgress<SetupProgress>? p, CancellationToken ct)
    {
        if (!File.Exists(path)) return (false, "File not found.");
        var ext = Path.GetExtension(path).ToLowerInvariant();
        if (ext == ".apk") return await InstallApkAsync(serial, path, replace, downgrade, ct);
        if (ext is not (".xapk" or ".apks" or ".apkm")) return (false, "Unsupported file type. Use .apk, .xapk, .apks or .apkm.");

        var tmp = Path.Combine(AppPaths.LocalDir, "tmp", Guid.NewGuid().ToString("N"));
        try
        {
            p?.Report(new SetupProgress(0, "Extracting " + Path.GetFileName(path) + "...", true));
            await Task.Run(() => ZipFile.ExtractToDirectory(path, tmp), ct);

            var apks = Directory.GetFiles(tmp, "*.apk", SearchOption.AllDirectories)
                .Where(f => !f.Replace('\\', '/').Contains("/standalones/")).ToList();
            if (apks.Count == 0) return (false, "No APK files were found inside the package.");
            apks = FilterSplits(apks);
            Hub.Log.Info("ADB", $"Bundle contains {apks.Count} APK file(s): " + string.Join(", ", apks.Select(Path.GetFileName)));

            string? pkg = null;
            var manifest = Path.Combine(tmp, "manifest.json");
            if (File.Exists(manifest))
            {
                try { using var d = JsonDocument.Parse(File.ReadAllText(manifest)); if (d.RootElement.TryGetProperty("package_name", out var pn)) pkg = pn.GetString(); }
                catch { }
            }

            var prefix = new List<string>();
            if (!string.IsNullOrEmpty(serial)) { prefix.Add("-s"); prefix.Add(serial); }

            foreach (var obb in Directory.GetFiles(tmp, "*.obb", SearchOption.AllDirectories))
            {
                var name = Path.GetFileName(obb);
                var owner = pkg ?? Regex.Match(name, @"^(?:main|patch)\.\d+\.(.+)\.obb$").Groups[1].Value;
                if (string.IsNullOrEmpty(owner)) { Hub.Log.Warn("ADB", "Could not determine package for " + name + "; skipping OBB."); continue; }
                p?.Report(new SetupProgress(30, "Copying expansion file " + name + "...", true));
                var dir = "/sdcard/Android/obb/" + owner;
                await RunAsync(prefix.Concat(new[] { "shell", "mkdir", "-p", dir }), true, TimeSpan.FromSeconds(30), ct);
                var push = await RunAsync(prefix.Concat(new[] { "push", obb, dir + "/" + name }), true, TimeSpan.FromMinutes(30), ct);
                if (!push.Success) return (false, "Could not copy the OBB file: " + push.Combined);
            }

            p?.Report(new SetupProgress(60, "Installing " + apks.Count + " APK file(s)...", true));
            var args = new List<string>(prefix);
            if (apks.Count == 1) args.Add("install"); else args.Add("install-multiple");
            if (replace) args.Add("-r");
            if (downgrade) args.Add("-d");
            args.AddRange(apks);
            var r = await RunAsync(args, true, TimeSpan.FromMinutes(15), ct);
            return Interpret(r);
        }
        finally { try { if (Directory.Exists(tmp)) Directory.Delete(tmp, true); } catch { } }
    }

    private static readonly Regex AbiRx = new(@"(?:^|[._])(x86_64|x86|arm64_v8a|armeabi_v7a|armeabi)$", RegexOptions.Compiled);

    private static List<string> FilterSplits(List<string> apks)
    {
        if (apks.Count <= 1) return apks;
        string? Abi(string f) { var m = AbiRx.Match(Path.GetFileNameWithoutExtension(f).ToLowerInvariant().Replace('-', '_')); return m.Success ? m.Groups[1].Value : null; }
        var list = apks.Where(f => !Path.GetFileName(f).Equals("universal.apk", StringComparison.OrdinalIgnoreCase)).ToList();
        if (list.Count == 0) return apks;
        var abis = list.Select(Abi).Where(a => a != null).ToHashSet();
        // The emulator image is x86_64: prefer native splits; otherwise keep ARM ones (Android 11+ images translate ARM).
        string? keep = abis.Contains("x86_64") ? "x86_64" : abis.Contains("x86") ? "x86" : null;
        return keep == null ? list : list.Where(f => Abi(f) == null || Abi(f) == keep).ToList();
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
