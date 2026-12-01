using System.Management;

namespace Oliver.AndroidSimulator.Helpers;

/// <summary>Detects the host CPU so the emulator gets a sensible number of cores (never starves Windows).</summary>
public static class HardwareInfo
{
    private static int? _physical;

    public static int PhysicalCores
    {
        get
        {
            if (_physical is int v) return v;
            int n = 0;
            try
            {
                using var s = new ManagementObjectSearcher("SELECT NumberOfCores FROM Win32_Processor");
                foreach (ManagementBaseObject m in s.Get()) n += Convert.ToInt32(m["NumberOfCores"]);
            }
            catch { }
            if (n <= 0) n = Math.Max(1, Environment.ProcessorCount / 2);
            _physical = n;
            return n;
        }
    }

    /// <summary>Core i5 7th gen (4 cores) -> 3 vCPUs for Android, 1 core stays free for Windows + the game window.</summary>
    public static int AutoCores => Math.Clamp(PhysicalCores >= 4 ? PhysicalCores - 1 : PhysicalCores, 2, 6);
}
