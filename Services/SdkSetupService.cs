using System.IO.Compression;
using System.Text.RegularExpressions;
using Oliver.AndroidSimulator.Helpers;
using Oliver.AndroidSimulator.Models;

namespace Oliver.AndroidSimulator.Services;

public sealed class SdkSetupService
{
    private const string RepoXml = "https://dl.google.com/android/repository/repository2-3.xml";
    private const string FallbackBuild = "11076708";
    private static readonly string[] CompatibleTags = { "google_apis", "google_apis_playstore", "default" };

    private sealed class ScaledProgress : IProgress<SetupProgress>
    {
        private readonly IProgress<SetupProgress> _i; private readonly double _f, _t;
        public ScaledProgress(IProgress<SetupProgress> i, double f, double t) { _i = i; _f = f; _t = t; }
        public void Report(SetupProgress v) => _i.Report(v with { Percent = _f + (_t - _f) * v.Percent / 100.0 });
    }

    // ---------- Full guided setup
    public async Task<bool> RunFullSetupAsync(IProgress<SetupProgress> p, CancellationToken ct)
    {
        var env = Hub.Env;
        Hub.Log.Info("SDK", "=== OLIVER guided setup started === SDK folder: " + env.SdkRoot);
        Directory.CreateDirectory(env.SdkRoot);

        await Hub.Java.EnsureAsync(new ScaledProgress(p, 0, 15), ct);
        if (env.SdkManagerPath == null) await InstallCmdlineToolsAsync(new ScaledProgress(p, 15, 35), ct);
        else p.Report(new SetupProgress(35, "Command-line tools already installed."));

        var ids = new List<string>();
        if (!env.HasAdb) ids.Add("platform-tools");
        if (!env.HasEmulator) ids.Add("emulator");
        if (ids.Count > 0)
        {
            if (!await InstallPackagesAsync(ids, new ScaledProgress(p, 35, 70), ct)) return false;
        }

        string imageId = $"system-images;android-{Hub.Settings.Current.AndroidApiLevel};google_apis;x86_64";
        try
        {
            p.Report(new SetupProgress(70, "Finding a compatible system image...", true));
            var list = await ListSystemImagesAsync(ct);
            var pick = PickRecommended(list, Hub.Settings.Current.AndroidApiLevel);
            if (pick != null) imageId = pick.Id;
        }
        catch (Exception ex) when (ex is not OperationCanceledException) { Hub.Log.Warn("SDK", "Could not list images, using default: " + ex.Message); }

        if (!env.InstalledImages().Any(i => i.IsPhoneCompatible))
        {
            Hub.Log.Info("SDK", "Selected system image: " + imageId);
            if (!await InstallPackagesAsync(new[] { imageId }, new ScaledProgress(p, 72, 100), ct)) return false;
        }
        p.Report(new SetupProgress(100, "Setup complete."));
        Hub.Log.Info("SDK", "=== Setup finished ===");
        return true;
    }

    // ---------- Command-line tools
    public async Task InstallCmdlineToolsAsync(IProgress<SetupProgress> p, CancellationToken ct)
    {
        var root = Hub.Env.SdkRoot;
        Directory.CreateDirectory(root);
        string build = FallbackBuild;
        try
        {
            var xml = await DownloadService.GetStringAsync(RepoXml, ct);
            var nums = Regex.Matches(xml, @"commandlinetools-win-(\d+)_latest\.zip").Select(m => long.Parse(m.Groups[1].Value)).ToList();
            if (nums.Count > 0) build = nums.Max().ToString();
        }
        catch (Exception ex) when (ex is not OperationCanceledException) { Hub.Log.Warn("SDK", "Could not read repository index, using fallback build: " + ex.Message); }

        var zip = Path.Combine(AppPaths.DownloadDir, $"commandlinetools-win-{build}.zip");
        await Hub.Downloads.DownloadAsync($"https://dl.google.com/android/repository/commandlinetools-win-{build}_latest.zip", zip, "Android command-line tools", p, ct);

        p.Report(new SetupProgress(100, "Extracting command-line tools...", true));
        await Task.Run(() =>
        {
            var ctDir = Path.Combine(root, "cmdline-tools");
            var tmp = Path.Combine(ctDir, "_tmp");
            if (Directory.Exists(tmp)) Directory.Delete(tmp, true);
            Directory.CreateDirectory(tmp);
            ZipFile.ExtractToDirectory(zip, tmp, true);
            var latest = Path.Combine(ctDir, "latest");
            if (Directory.Exists(latest)) Directory.Delete(latest, true);
            Directory.Move(Path.Combine(tmp, "cmdline-tools"), latest);
            Directory.Delete(tmp, true);
        }, ct);
        if (Hub.Env.SdkManagerPath == null) throw new InvalidOperationException("sdkmanager.bat not found after extraction.");
        Hub.Log.Info("SDK", "Command-line tools installed.");
    }

    // ---------- sdkmanager operations
    private async Task<ProcessResult> RunSdkManagerAsync(IEnumerable<string> args, string? stdIn, IProgress<SetupProgress>? p, CancellationToken ct, TimeSpan? timeout = null)
    {
        await Hub.Java.EnsureAsync(null, ct);
        var sm = Hub.Env.SdkManagerPath ?? throw new InvalidOperationException("Android command-line tools are not installed. Use SDK Setup > Install Command-line Tools.");
        var all = new List<string> { "--sdk_root=" + Hub.Env.SdkRoot };
        all.AddRange(args);
        int lastLogged = -1;
        return await ProcessRunner.RunAsync(sm, all, line =>
        {
            var m = Regex.Match(line, @"(\d{1,3})%\s*(.*)$");
            if (m.Success)
            {
                int pct = int.Parse(m.Groups[1].Value);
                p?.Report(new SetupProgress(Math.Min(pct, 100), string.IsNullOrWhiteSpace(m.Groups[2].Value) ? $"{pct}%" : m.Groups[2].Value.Trim()));
                if (pct / 10 != lastLogged) { lastLogged = pct / 10; Hub.Log.Info("SDK", $"{pct}% {m.Groups[2].Value}".Trim()); }
            }
            else Hub.Log.Info("SDK", line);
        }, Hub.Env.BuildEnv(), stdIn, null, timeout ?? TimeSpan.FromHours(2), ct);
    }

    public async Task<bool> AcceptLicensesAsync(CancellationToken ct)
    {
        Hub.Log.Info("SDK", "Accepting SDK licenses...");
        var r = await RunSdkManagerAsync(new[] { "--licenses" }, string.Concat(Enumerable.Repeat("y\n", 60)), null, ct, TimeSpan.FromMinutes(5));
        return r.Success;
    }

    public async Task<bool> InstallPackagesAsync(IReadOnlyList<string> ids, IProgress<SetupProgress> p, CancellationToken ct)
    {
        await Hub.Java.EnsureAsync(p, ct);
        await AcceptLicensesAsync(ct);
        Hub.Log.Info("SDK", "Installing: " + string.Join(", ", ids));
        p.Report(new SetupProgress(0, "Installing " + string.Join(", ", ids) + "...", true));
        var r = await RunSdkManagerAsync(ids, null, p, ct);
        if (!r.Success)
        {
            Hub.Log.Error("SDK", $"sdkmanager failed (exit {r.ExitCode}{(r.TimedOut ? ", timed out" : "")}). Check your connection and use Retry.");
            return false;
        }
        p.Report(new SetupProgress(100, "Installed " + string.Join(", ", ids)));
        return true;
    }

    public async Task<List<SystemImageInfo>> ListSystemImagesAsync(CancellationToken ct)
    {
        var r = await RunSdkManagerAsync(new[] { "--list" }, null, null, ct, TimeSpan.FromMinutes(5));
        if (!r.Success) throw new InvalidOperationException("Could not list packages. Check your internet connection.");
        var result = new List<SystemImageInfo>();
        bool installedSection = false, availableSection = false;
        foreach (var raw in r.StdOut.Split('\n'))
        {
            var line = raw.TrimEnd('\r');
            if (line.StartsWith("Installed packages", StringComparison.OrdinalIgnoreCase)) { installedSection = true; availableSection = false; continue; }
            if (line.StartsWith("Available Packages", StringComparison.OrdinalIgnoreCase)) { installedSection = false; availableSection = true; continue; }
            if (line.StartsWith("Available Updates", StringComparison.OrdinalIgnoreCase)) { installedSection = availableSection = false; continue; }
            if (!(installedSection || availableSection) || !line.Contains('|')) continue;
            var parts = line.Split('|');
            var id = parts[0].Trim();
            if (!id.StartsWith("system-images;") || !id.EndsWith(";x86_64")) continue;
            if (result.Any(x => x.Id == id)) continue;
            result.Add(SystemImageInfo.FromId(id, parts.Length > 2 ? parts[2].Trim() : "", parts.Length > 1 ? parts[1].Trim() : "", installedSection));
        }
        return result.OrderByDescending(i => i.Api).ThenBy(i => i.Tag).ToList();
    }

    public static SystemImageInfo? PickRecommended(IEnumerable<SystemImageInfo> images, int preferredApi)
    {
        return images.Where(i => i.IsPhoneCompatible && i.Api != null && !i.IsExtension)
            .OrderBy(i => Math.Abs(i.Api!.Value - preferredApi))
            .ThenBy(i => Array.IndexOf(CompatibleTags, i.Tag)).FirstOrDefault();
    }

    // ---------- Verification
    public async Task<List<SdkComponent>> VerifyAsync(CancellationToken ct = default)
    {
        var env = Hub.Env;
        var list = new List<SdkComponent>();
        var java = Hub.Java.JavaHome ?? await Hub.Java.FindAsync(ct);
        list.Add(new SdkComponent { Name = "Java runtime (JDK 17+)", IsInstalled = java != null, Detail = java ?? "Will be downloaded automatically" });
        list.Add(new SdkComponent { Name = "Command-line tools", IsInstalled = env.SdkManagerPath != null, Detail = env.SdkManagerPath ?? "Not installed" });

        string adbDetail = env.AdbPath; bool adbOk = env.HasAdb;
        if (adbOk)
        {
            var r = await ProcessRunner.RunAsync(env.AdbPath, new[] { "version" }, timeout: TimeSpan.FromSeconds(15), ct: ct);
            adbOk = r.Success; adbDetail = adbOk ? r.StdOut.Split('\n')[0].Trim() : "adb.exe failed to run";
        }
        list.Add(new SdkComponent { Name = "SDK Platform-Tools (ADB)", IsInstalled = adbOk, Detail = adbDetail });

        string emuDetail = env.EmulatorPath; bool emuOk = env.HasEmulator;
        if (emuOk)
        {
            var r = await ProcessRunner.RunAsync(env.EmulatorPath, new[] { "-version" }, timeout: TimeSpan.FromSeconds(20), ct: ct);
            var m = Regex.Match(r.Combined, @"Android emulator version [\d\.]+");
            emuOk = m.Success || r.Success; emuDetail = m.Success ? m.Value : "emulator.exe failed to run";
        }
        list.Add(new SdkComponent { Name = "Android Emulator", IsInstalled = emuOk, Detail = emuDetail });

        var imgs = env.InstalledImages();
        list.Add(new SdkComponent { Name = "System image (x86_64)", IsInstalled = imgs.Count > 0, Detail = imgs.Count > 0 ? string.Join(", ", imgs.Select(i => i.AndroidName).Distinct()) : "None installed" });
        return list;
    }
}
