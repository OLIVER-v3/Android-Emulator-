using System.Collections.Concurrent;
using System.Diagnostics;
using System.Windows;
using Oliver.AndroidSimulator.Helpers;

namespace Oliver.AndroidSimulator.Services;

/// <summary>Launches and controls the official Android Emulator (emulator.exe).</summary>
public sealed class EmulatorService : IDisposable
{
    private readonly ConcurrentDictionary<string, Process> _procs = new(StringComparer.OrdinalIgnoreCase);
    public event Action? Changed;

    public bool IsInstalled => Hub.Env.HasEmulator;
    public bool IsRunning(string name) => _procs.TryGetValue(name, out var p) && !SafeExited(p);
    public int RunningCount => _procs.Count(kv => !SafeExited(kv.Value));

    public async Task<bool> StartAsync(string avdName, CancellationToken ct = default)
    {
        if (!IsInstalled) throw new FileNotFoundException("Android Emulator is not installed. Install it from SDK Setup or set the emulator path in Settings.");
        if (IsRunning(avdName)) { Hub.Log.Warn("Emulator", $"'{avdName}' is already running."); return true; }

        var psi = new ProcessStartInfo
        {
            FileName = Hub.Env.EmulatorPath, UseShellExecute = false, CreateNoWindow = true,
            RedirectStandardOutput = true, RedirectStandardError = true
        };
        foreach (var a in BuildArgs(avdName)) psi.ArgumentList.Add(a);
        foreach (var kv in Hub.Env.BuildEnv()) psi.Environment[kv.Key] = kv.Value;

        var p = new Process { StartInfo = psi, EnableRaisingEvents = true };
        p.OutputDataReceived += (_, e) => Handle(e.Data, false);
        p.ErrorDataReceived += (_, e) => Handle(e.Data, true);
        p.Exited += (_, _) =>
        {
            _procs.TryRemove(avdName, out Process? _);
            Hub.GameMode?.OnStopped(avdName);
            Hub.Log.Info("Emulator", $"'{avdName}' exited (code {SafeCode(p)}).");
            RaiseChanged();
        };
        Hub.Log.Info("Emulator", $"Starting '{avdName}'...");
        p.Start(); p.BeginOutputReadLine(); p.BeginErrorReadLine();
        _procs[avdName] = p;
        RaiseChanged();

        await Task.Delay(3000, ct);
        if (SafeExited(p))
        {
            Hub.Log.Error("Emulator", $"Emulator stopped immediately (exit code {SafeCode(p)}). See the log above. If it mentions virtualization/WHPX, open the Virtualization page.");
            return false;
        }
        _ = Hub.GameMode.OnStartedAsync(avdName);
        return true;
    }

    private static List<string> BuildArgs(string avdName)
    {
        var s = Hub.Settings.Current;
        var a = new List<string> { "-avd", avdName, "-netdelay", "none", "-netspeed", "full", "-accel", "on" };
        // "host" uses the real GPU through OpenGL (much smoother than software rendering).
        if (!string.IsNullOrWhiteSpace(s.GpuMode) && s.GpuMode != "auto") { a.Add("-gpu"); a.Add(s.GpuMode); }
        // Old Intel drivers lack the required Vulkan level; skip Vulkan so the emulator does not fall back to a slow software path.
        a.Add("-feature"); a.Add("-Vulkan");
        int cores = s.CpuCores > 0 ? s.CpuCores : HardwareInfo.AutoCores;
        a.Add("-cores"); a.Add(cores.ToString());
        if (s.DisableBootAnimation) a.Add("-no-boot-anim");
        if (s.NoAudio) a.Add("-no-audio");
        if (s.ColdBoot) a.Add("-no-snapshot-load");
        if (s.NoSnapshotSave) a.Add("-no-snapshot-save");
        // Cameras are never needed for games and cost CPU.
        a.Add("-camera-back"); a.Add("none"); a.Add("-camera-front"); a.Add("none");
        return a;
    }

    public async Task StopAsync(string avdName, CancellationToken ct = default)
    {
        Hub.Log.Info("Emulator", $"Stopping '{avdName}'...");
        try
        {
            if (Hub.Adb.IsAvailable)
                foreach (var d in (await Hub.Adb.GetDevicesAsync(ct)).Where(d => d.Serial.StartsWith("emulator-")))
                {
                    var r = await Hub.Adb.RunAsync(new[] { "-s", d.Serial, "emu", "avd", "name" }, false, TimeSpan.FromSeconds(10), ct);
                    var first = r.StdOut.Split('\n').FirstOrDefault()?.Trim();
                    if (string.Equals(first, avdName, StringComparison.OrdinalIgnoreCase))
                        await Hub.Adb.RunAsync(new[] { "-s", d.Serial, "emu", "kill" }, true, TimeSpan.FromSeconds(20), ct);
                }
        }
        catch (Exception ex) when (ex is not OperationCanceledException) { Hub.Log.Warn("Emulator", "Graceful stop failed: " + ex.Message); }

        if (_procs.TryGetValue(avdName, out var p))
        {
            for (int i = 0; i < 20 && !SafeExited(p); i++) await Task.Delay(500, ct);
            if (!SafeExited(p)) { try { p.Kill(true); } catch { } }
        }
        RaiseChanged();
    }

    public async Task<bool> RestartAsync(string avdName, CancellationToken ct = default)
    {
        await StopAsync(avdName, ct);
        await Task.Delay(1500, ct);
        return await StartAsync(avdName, ct);
    }

    private void Handle(string? line, bool isErr)
    {
        if (string.IsNullOrWhiteSpace(line)) return;
        bool bad = line.Contains("ERROR", StringComparison.OrdinalIgnoreCase) || line.Contains("PANIC", StringComparison.OrdinalIgnoreCase) ||
                   line.Contains("FATAL", StringComparison.OrdinalIgnoreCase) || line.Contains("Failed to", StringComparison.OrdinalIgnoreCase);
        if (bad) Hub.Log.Error("Emulator", line + Hint(line)); else Hub.Log.Info("Emulator", line);
    }

    private static string Hint(string l)
    {
        if (l.Contains("WHPX", StringComparison.OrdinalIgnoreCase) || l.Contains("VT-x") || l.Contains("AMD-V") || l.Contains("hypervisor", StringComparison.OrdinalIgnoreCase) || l.Contains("HAXM", StringComparison.OrdinalIgnoreCase))
            return "  → Hardware acceleration problem: open the Virtualization page.";
        if (l.Contains("Unknown AVD name", StringComparison.OrdinalIgnoreCase)) return "  → The virtual device no longer exists. Refresh the device list.";
        if (l.Contains("disk space", StringComparison.OrdinalIgnoreCase)) return "  → Free disk space or reduce device storage.";
        return "";
    }

    private static bool SafeExited(Process p) { try { return p.HasExited; } catch { return true; } }
    private static int SafeCode(Process p) { try { return p.ExitCode; } catch { return -1; } }
    private void RaiseChanged() => Application.Current?.Dispatcher.InvokeAsync(() => Changed?.Invoke());

    public void Dispose()
    {
        foreach (var p in _procs.Values) { try { if (!p.HasExited) p.Kill(true); } catch { } }
        Hub.GameMode?.Dispose();
    }
}
