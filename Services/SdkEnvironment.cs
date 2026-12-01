using Oliver.AndroidSimulator.Models;

namespace Oliver.AndroidSimulator.Services;

/// <summary>Resolves SDK locations and tool paths (settings override > auto-detection > default).</summary>
public sealed class SdkEnvironment
{
    private readonly SettingsService _s;
    private readonly JavaService _java;
    public SdkEnvironment(SettingsService s, JavaService java) { _s = s; _java = java; }

    public string DefaultSdkRoot => Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Android", "Sdk");

    public string SdkRoot => !string.IsNullOrWhiteSpace(_s.Current.SdkPath) ? _s.Current.SdkPath : DetectSdkRoot() ?? DefaultSdkRoot;
    public bool IsSdkPresent => LooksLikeSdk(SdkRoot);

    public string? DetectSdkRoot()
    {
        foreach (var c in new[]
        {
            _s.Current.SdkPath, Environment.GetEnvironmentVariable("ANDROID_SDK_ROOT"), Environment.GetEnvironmentVariable("ANDROID_HOME"),
            DefaultSdkRoot, @"C:\Android\Sdk", @"C:\Android"
        })
            if (!string.IsNullOrWhiteSpace(c) && LooksLikeSdk(c)) return c;
        return null;
    }

    private static bool LooksLikeSdk(string p) => Directory.Exists(p) &&
        (Directory.Exists(Path.Combine(p, "platform-tools")) || Directory.Exists(Path.Combine(p, "cmdline-tools")) || Directory.Exists(Path.Combine(p, "emulator")));

    public string AdbPath => Pick(_s.Current.AdbPath, Path.Combine(SdkRoot, "platform-tools", "adb.exe"));
    public string EmulatorPath => Pick(_s.Current.EmulatorPath, Path.Combine(SdkRoot, "emulator", "emulator.exe"));
    public bool HasAdb => File.Exists(AdbPath);
    public bool HasEmulator => File.Exists(EmulatorPath);

    public string? SdkManagerPath => FindCmdlineTool("sdkmanager.bat");
    public string? AvdManagerPath => FindCmdlineTool("avdmanager.bat");

    private static string Pick(string custom, string def) => !string.IsNullOrWhiteSpace(custom) && File.Exists(custom) ? custom : def;

    private string? FindCmdlineTool(string exe)
    {
        var ct = Path.Combine(SdkRoot, "cmdline-tools");
        var latest = Path.Combine(ct, "latest", "bin", exe);
        if (File.Exists(latest)) return latest;
        if (Directory.Exists(ct))
            foreach (var d in Directory.GetDirectories(ct).OrderByDescending(x => x))
            {
                var f = Path.Combine(d, "bin", exe);
                if (File.Exists(f)) return f;
            }
        return null;
    }

    public Dictionary<string, string> BuildEnv()
    {
        var d = new Dictionary<string, string> { ["ANDROID_SDK_ROOT"] = SdkRoot, ["ANDROID_HOME"] = SdkRoot };
        if (_java.JavaHome != null)
        {
            d["JAVA_HOME"] = _java.JavaHome;
            d["PATH"] = Path.Combine(_java.JavaHome, "bin") + ";" + Environment.GetEnvironmentVariable("PATH");
        }
        return d;
    }

    public List<SystemImageInfo> InstalledImages()
    {
        var list = new List<SystemImageInfo>();
        var root = Path.Combine(SdkRoot, "system-images");
        if (!Directory.Exists(root)) return list;
        foreach (var api in Directory.GetDirectories(root))
            foreach (var tag in Directory.GetDirectories(api))
                foreach (var abi in Directory.GetDirectories(tag))
                    if (File.Exists(Path.Combine(abi, "source.properties")) || Directory.GetFiles(abi, "*.img").Length > 0)
                        list.Add(SystemImageInfo.FromId($"system-images;{Path.GetFileName(api)};{Path.GetFileName(tag)};{Path.GetFileName(abi)}", installed: true));
        return list.OrderByDescending(i => i.Api).ToList();
    }
}
