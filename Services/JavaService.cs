using System.Text.RegularExpressions;
using Oliver.AndroidSimulator.Helpers;
using Oliver.AndroidSimulator.Models;

namespace Oliver.AndroidSimulator.Services;

/// <summary>sdkmanager/avdmanager need JDK 17+. Uses an installed JDK when found, otherwise downloads Microsoft OpenJDK 17 into %LocalAppData%\OLIVER\jdk.</summary>
public sealed class JavaService
{
    private const string JdkUrl = "https://aka.ms/download-jdk/microsoft-jdk-17-windows-x64.zip";
    public string? JavaHome { get; private set; }

    public async Task<string?> FindAsync(CancellationToken ct = default)
    {
        foreach (var home in Candidates())
        {
            var java = Path.Combine(home, "bin", "java.exe");
            if (!File.Exists(java)) continue;
            var r = await ProcessRunner.RunAsync(java, new[] { "-version" }, timeout: TimeSpan.FromSeconds(15), ct: ct);
            var m = Regex.Match(r.Combined, "version \"(\\d+)(?:\\.(\\d+))?");
            if (!m.Success) continue;
            int major = int.Parse(m.Groups[1].Value);
            if (major == 1 && m.Groups[2].Success) major = int.Parse(m.Groups[2].Value);
            if (major >= 17) { JavaHome = home; return home; }
        }
        return null;
    }

    public async Task<string> EnsureAsync(IProgress<SetupProgress>? p, CancellationToken ct)
    {
        if (JavaHome != null && File.Exists(Path.Combine(JavaHome, "bin", "java.exe"))) return JavaHome;
        p?.Report(new SetupProgress(0, "Looking for Java (JDK 17+)...", true));
        var found = await FindAsync(ct);
        if (found != null) { Hub.Log.Info("SDK", "Using Java at " + found); return found; }

        Hub.Log.Info("SDK", "No JDK 17+ found. Downloading Microsoft OpenJDK 17 (required by the Android command-line tools).");
        var zip = Path.Combine(AppPaths.DownloadDir, "openjdk17.zip");
        await Hub.Downloads.DownloadAsync(JdkUrl, zip, "OpenJDK 17", p, ct);
        p?.Report(new SetupProgress(100, "Extracting OpenJDK...", true));
        await Task.Run(() =>
        {
            if (Directory.Exists(AppPaths.JdkDir)) Directory.Delete(AppPaths.JdkDir, true);
            System.IO.Compression.ZipFile.ExtractToDirectory(zip, AppPaths.JdkDir, true);
        }, ct);
        found = await FindAsync(ct) ?? throw new InvalidOperationException("OpenJDK was extracted but java.exe could not be verified.");
        Hub.Log.Info("SDK", "OpenJDK ready at " + found);
        return found;
    }

    private IEnumerable<string> Candidates()
    {
        var jh = Environment.GetEnvironmentVariable("JAVA_HOME");
        if (!string.IsNullOrWhiteSpace(jh)) yield return jh;
        if (Directory.Exists(AppPaths.JdkDir))
            foreach (var j in Directory.EnumerateFiles(AppPaths.JdkDir, "java.exe", SearchOption.AllDirectories))
                yield return Path.GetDirectoryName(Path.GetDirectoryName(j))!;
        foreach (var dir in (Environment.GetEnvironmentVariable("PATH") ?? "").Split(';', StringSplitOptions.RemoveEmptyEntries))
            if (File.Exists(Path.Combine(dir.Trim(), "java.exe"))) yield return Path.GetDirectoryName(dir.Trim().TrimEnd('\\'))!;
        var pf = Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles);
        yield return Path.Combine(pf, "Android", "Android Studio", "jbr");
    }
}
