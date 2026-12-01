using System.Text.RegularExpressions;
using Oliver.AndroidSimulator.Models;

namespace Oliver.AndroidSimulator.Services;

public sealed class AvdService
{
    public static readonly string[] FallbackProfiles = { "pixel_8", "pixel_7", "pixel_6", "pixel_5", "pixel_4", "pixel_3", "pixel_2" };

    public static string AvdHome
    {
        get
        {
            var h = Environment.GetEnvironmentVariable("ANDROID_AVD_HOME");
            if (!string.IsNullOrWhiteSpace(h)) return h;
            var ud = Environment.GetEnvironmentVariable("ANDROID_USER_HOME");
            var baseDir = !string.IsNullOrWhiteSpace(ud) ? ud : Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), ".android");
            return Path.Combine(baseDir, "avd");
        }
    }

    public async Task<List<string>> GetDeviceProfilesAsync(CancellationToken ct = default)
    {
        try
        {
            var am = Hub.Env.AvdManagerPath;
            if (am != null && await Hub.Java.FindAsync(ct) != null)
            {
                var r = await ProcessRunner.RunAsync(am, new[] { "list", "device", "-c" }, env: Hub.Env.BuildEnv(), timeout: TimeSpan.FromSeconds(60), ct: ct);
                var ids = r.StdOut.Split('\n').Select(s => s.Trim()).Where(s => Regex.IsMatch(s, @"^pixel(_\w+)?$")).OrderByDescending(s => s).ToList();
                if (ids.Count > 0) return ids;
            }
        }
        catch (Exception ex) when (ex is not OperationCanceledException) { }
        return FallbackProfiles.ToList();
    }

    public Task<List<AvdInfo>> ListAsync() => Task.Run(() =>
    {
        var list = new List<AvdInfo>();
        var home = AvdHome;
        if (!Directory.Exists(home)) return list;
        foreach (var ini in Directory.GetFiles(home, "*.ini"))
        {
            var name = Path.GetFileNameWithoutExtension(ini);
            var dir = ReadIni(ini).GetValueOrDefault("path") ?? Path.Combine(home, name + ".avd");
            if (!Directory.Exists(dir)) dir = Path.Combine(home, name + ".avd");
            var cfgFile = Path.Combine(dir, "config.ini");
            if (!File.Exists(cfgFile)) continue;
            var c = ReadIni(cfgFile);
            var sys = c.GetValueOrDefault("image.sysdir.1") ?? "";
            var m = Regex.Match(sys, @"android-(\w+)");
            list.Add(new AvdInfo
            {
                Name = name, Path = dir,
                Api = m.Success ? "API " + m.Groups[1].Value : "Unknown API",
                Device = c.GetValueOrDefault("hw.device.name") ?? "custom",
                RamText = (c.GetValueOrDefault("hw.ramSize") ?? "?") + " MB",
                StorageText = c.GetValueOrDefault("disk.dataPartition.size") ?? "?",
                Resolution = $"{c.GetValueOrDefault("hw.lcd.width") ?? "?"}x{c.GetValueOrDefault("hw.lcd.height") ?? "?"}"
            });
        }
        return list.OrderBy(a => a.Name).ToList();
    });

    public async Task<bool> CreateAsync(CreateAvdRequest r, CancellationToken ct)
    {
        if (!Regex.IsMatch(r.Name, @"^[A-Za-z0-9_.\-]+$")) throw new InvalidOperationException("Device name may only contain letters, numbers, '_', '-' and '.'.");
        var am = Hub.Env.AvdManagerPath ?? throw new InvalidOperationException("Android command-line tools are not installed. Open SDK Setup first.");
        await Hub.Java.EnsureAsync(null, ct);
        Hub.Log.Info("SDK", $"Creating virtual device '{r.Name}' ({r.ImageId}, {r.DeviceProfile})...");
        var res = await ProcessRunner.RunAsync(am, new[] { "create", "avd", "-n", r.Name, "-k", r.ImageId, "-d", r.DeviceProfile, "--force" },
            l => Hub.Log.Info("SDK", l), Hub.Env.BuildEnv(), "no\n", null, TimeSpan.FromMinutes(3), ct);
        if (!res.Success) { Hub.Log.Error("SDK", "avdmanager failed: " + res.Combined); return false; }

        var cfg = Path.Combine(AvdHome, r.Name + ".avd", "config.ini");
        if (!File.Exists(cfg)) { Hub.Log.Error("SDK", "AVD was created but config.ini was not found."); return false; }
        PatchConfig(cfg, new Dictionary<string, string>
        {
            ["hw.ramSize"] = r.RamMb.ToString(), ["disk.dataPartition.size"] = r.StorageMb + "M",
            ["hw.lcd.width"] = r.Resolution.Width.ToString(), ["hw.lcd.height"] = r.Resolution.Height.ToString(), ["hw.lcd.density"] = r.Resolution.Density.ToString()
        });
        Hub.Log.Info("SDK", $"Virtual device '{r.Name}' created.");
        return true;
    }

    public async Task<bool> DeleteAsync(string name, CancellationToken ct)
    {
        var am = Hub.Env.AvdManagerPath;
        if (am != null && await Hub.Java.FindAsync(ct) != null)
        {
            var r = await ProcessRunner.RunAsync(am, new[] { "delete", "avd", "-n", name }, l => Hub.Log.Info("SDK", l), Hub.Env.BuildEnv(), null, null, TimeSpan.FromMinutes(1), ct);
            if (r.Success) return true;
        }
        try
        {
            var ini = Path.Combine(AvdHome, name + ".ini"); var dir = Path.Combine(AvdHome, name + ".avd");
            if (File.Exists(ini)) File.Delete(ini);
            if (Directory.Exists(dir)) Directory.Delete(dir, true);
            return true;
        }
        catch (Exception ex) { Hub.Log.Error("SDK", "Delete failed: " + ex.Message); return false; }
    }

    private static Dictionary<string, string> ReadIni(string file)
    {
        var d = new Dictionary<string, string>();
        foreach (var l in File.ReadAllLines(file)) { var i = l.IndexOf('='); if (i > 0) d[l[..i].Trim()] = l[(i + 1)..].Trim(); }
        return d;
    }

    private static void PatchConfig(string file, Dictionary<string, string> values)
    {
        var lines = File.ReadAllLines(file).ToList();
        foreach (var kv in values)
        {
            int idx = lines.FindIndex(l => l.StartsWith(kv.Key + "=") || l.StartsWith(kv.Key + " ="));
            if (idx >= 0) lines[idx] = $"{kv.Key}={kv.Value}"; else lines.Add($"{kv.Key}={kv.Value}");
        }
        File.WriteAllLines(file, lines);
    }
}
