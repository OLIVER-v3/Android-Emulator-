using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.RegularExpressions;
using Oliver.AndroidSimulator.Helpers;

namespace Oliver.AndroidSimulator.Services;

/// <summary>
/// Runs while an emulator is open and makes games smoother on a modest PC (e.g. Core i5 7th gen, 16 GB RAM):
/// high-performance power plan, higher emulator priority, hides the Android on-screen keyboard and the
/// mouse cursor over the emulator window. Everything is restored when the last emulator closes.
/// </summary>
public sealed class GameModeService : IDisposable
{
    private const string HighPerfGuid = "8c5e7fda-e8bf-4a96-9a85-a6e23a8c635c";
    private static readonly uint[] CursorIds = { 32512, 32513, 32514, 32515, 32516, 32642, 32643, 32644, 32645, 32646, 32648, 32649, 32650 };

    private readonly object _gate = new();
    private readonly object _cursorLock = new();
    private readonly HashSet<string> _active = new(StringComparer.OrdinalIgnoreCase);
    private System.Threading.Timer? _timer;
    private bool _cursorHidden;
    private string? _prevPower;
    private uint _lastPid;
    private bool _lastIsEmu;

    // ---------- lifecycle
    public Task OnStartedAsync(string avd)
    {
        var s = Hub.Settings.Current;
        if (!s.GameMode) return Task.CompletedTask;
        lock (_gate)
        {
            _active.Add(avd);
            if (s.HideMouseCursor && _timer == null) _timer = new System.Threading.Timer(_ => Tick(), null, 500, 250);
        }
        Hub.Log.Info("App", "Game Mode on for '" + avd + "'.");
        return Task.Run(async () =>
        {
            try
            {
                if (s.HighPerformancePower) await SetHighPerformanceAsync();
                if (s.BoostPriority) { await Task.Delay(6000); BoostPriority(); }
                await ApplyGuestTweaksAsync(avd);
            }
            catch (Exception ex) { Hub.Log.Warn("App", "Game Mode: " + ex.Message); }
        });
    }

    public void OnStopped(string avd)
    {
        bool last;
        lock (_gate)
        {
            if (!_active.Remove(avd)) return;
            last = _active.Count == 0;
            if (last) { _timer?.Dispose(); _timer = null; }
        }
        if (last) RestoreSystem();
    }

    /// <summary>Puts the mouse cursor and power plan back. Safe to call any number of times.</summary>
    public void RestoreSystem() { ShowCursor(); RestorePower(); }

    public void Dispose()
    {
        lock (_gate) { _timer?.Dispose(); _timer = null; _active.Clear(); }
        RestoreSystem();
    }

    // ---------- mouse cursor (only hidden while the emulator window is in front)
    private void Tick()
    {
        try
        {
            bool emu = IsEmulatorForeground();
            if (emu) HideCursor(); else ShowCursor();
        }
        catch { }
    }

    private bool IsEmulatorForeground()
    {
        var h = GetForegroundWindow();
        if (h == IntPtr.Zero) return false;
        GetWindowThreadProcessId(h, out uint pid);
        if (pid != _lastPid)
        {
            _lastPid = pid; _lastIsEmu = false;
            try
            {
                using var p = Process.GetProcessById((int)pid);
                var n = p.ProcessName;
                _lastIsEmu = n.StartsWith("qemu-system", StringComparison.OrdinalIgnoreCase) || n.Equals("emulator", StringComparison.OrdinalIgnoreCase);
            }
            catch { }
        }
        if (!_lastIsEmu) return false;
        var sb = new StringBuilder(256);
        GetWindowText(h, sb, sb.Capacity);
        return sb.ToString().StartsWith("Android Emulator", StringComparison.OrdinalIgnoreCase);
    }

    private void HideCursor()
    {
        lock (_cursorLock)
        {
            if (_cursorHidden) return;
            var andMask = new byte[128]; Array.Fill(andMask, (byte)0xFF);   // AND=1, XOR=0 -> fully transparent
            var xorMask = new byte[128];
            foreach (var id in CursorIds)
            {
                var c = CreateCursor(IntPtr.Zero, 0, 0, 32, 32, andMask, xorMask);
                if (c != IntPtr.Zero) SetSystemCursor(c, id);      // Windows takes ownership of the handle
            }
            _cursorHidden = true;
        }
    }

    private void ShowCursor()
    {
        lock (_cursorLock)
        {
            if (!_cursorHidden) return;
            SystemParametersInfo(0x0057 /* SPI_SETCURSORS */, 0, IntPtr.Zero, 0);
            _cursorHidden = false;
        }
    }

    // ---------- power plan
    private async Task SetHighPerformanceAsync()
    {
        if (_prevPower != null) return;
        var r = await ProcessRunner.RunAsync("powercfg", new[] { "/getactivescheme" }, timeout: TimeSpan.FromSeconds(10));
        var m = Regex.Match(r.StdOut, @"[0-9a-fA-F]{8}(?:-[0-9a-fA-F]{4}){3}-[0-9a-fA-F]{12}");
        if (!m.Success || m.Value.Equals(HighPerfGuid, StringComparison.OrdinalIgnoreCase)) return;
        var set = await ProcessRunner.RunAsync("powercfg", new[] { "/setactive", HighPerfGuid }, timeout: TimeSpan.FromSeconds(10));
        if (set.Success) { _prevPower = m.Value; Hub.Log.Info("App", "Power plan: High performance (restored when the emulator closes)."); }
        else Hub.Log.Warn("App", "Could not switch to the High performance power plan (not available on this PC).");
    }

    private void RestorePower()
    {
        var prev = _prevPower;
        if (prev == null) return;
        _prevPower = null;
        try
        {
            var psi = new ProcessStartInfo("powercfg", "/setactive " + prev) { CreateNoWindow = true, UseShellExecute = false };
            using var p = Process.Start(psi);
            p?.WaitForExit(5000);
        }
        catch { }
    }

    // ---------- process priority
    private static void BoostPriority()
    {
        foreach (var p in Process.GetProcesses())
        {
            try { if (p.ProcessName.StartsWith("qemu-system", StringComparison.OrdinalIgnoreCase)) p.PriorityClass = ProcessPriorityClass.AboveNormal; }
            catch { }
            finally { p.Dispose(); }
        }
    }

    // ---------- inside Android (after boot): hide on-screen keyboard / pointer overlays, faster animations
    private async Task ApplyGuestTweaksAsync(string avd)
    {
        var s = Hub.Settings.Current;
        if (!Hub.Adb.IsAvailable) return;
        var tweaks = new List<string[]>();
        if (s.HideOnScreenKeyboard) tweaks.Add(new[] { "settings", "put", "secure", "show_ime_with_hard_keyboard", "0" });
        if (s.HideMouseCursor)
        {
            tweaks.Add(new[] { "settings", "put", "system", "pointer_location", "0" });
            tweaks.Add(new[] { "settings", "put", "system", "show_touches", "0" });
        }
        if (s.FastAnimations)
            foreach (var k in new[] { "window_animation_scale", "transition_animation_scale", "animator_duration_scale" })
                tweaks.Add(new[] { "settings", "put", "global", k, "0.5" });
        if (tweaks.Count == 0) return;

        string? serial = null;
        var deadline = DateTime.UtcNow.AddMinutes(4);
        while (DateTime.UtcNow < deadline && Hub.Emulator.IsRunning(avd))
        {
            var sr = await FindSerialAsync(avd);
            if (sr != null)
            {
                var r = await Hub.Adb.RunAsync(new[] { "-s", sr, "shell", "getprop", "sys.boot_completed" }, false, TimeSpan.FromSeconds(10));
                if (r.StdOut.Trim() == "1") { serial = sr; break; }
            }
            await Task.Delay(3000);
        }
        if (serial == null) return;

        foreach (var t in tweaks)
        {
            var args = new List<string> { "-s", serial, "shell" };
            args.AddRange(t);
            await Hub.Adb.RunAsync(args, false, TimeSpan.FromSeconds(15));
        }
        Hub.Log.Info("App", $"Game Mode applied to '{avd}' ({tweaks.Count} Android settings).");
    }

    private static async Task<string?> FindSerialAsync(string avd)
    {
        foreach (var d in await Hub.Adb.GetDevicesAsync())
        {
            if (!d.Serial.StartsWith("emulator-") || !d.IsOnline) continue;
            var r = await Hub.Adb.RunAsync(new[] { "-s", d.Serial, "emu", "avd", "name" }, false, TimeSpan.FromSeconds(10));
            var first = r.StdOut.Split('\n').FirstOrDefault()?.Trim();
            if (string.Equals(first, avd, StringComparison.OrdinalIgnoreCase)) return d.Serial;
        }
        return null;
    }

    // ---------- Win32
    [DllImport("user32.dll")] private static extern IntPtr GetForegroundWindow();
    [DllImport("user32.dll")] private static extern uint GetWindowThreadProcessId(IntPtr hWnd, out uint processId);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] private static extern int GetWindowText(IntPtr hWnd, StringBuilder text, int count);
    [DllImport("user32.dll")] private static extern IntPtr CreateCursor(IntPtr hInst, int xHotSpot, int yHotSpot, int width, int height, byte[] andPlane, byte[] xorPlane);
    [DllImport("user32.dll")] private static extern bool SetSystemCursor(IntPtr hcur, uint id);
    [DllImport("user32.dll", SetLastError = true)] private static extern bool SystemParametersInfo(uint action, uint param, IntPtr pvParam, uint winIni);
}
