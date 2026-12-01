using System.Management;
using Oliver.AndroidSimulator.Models;

namespace Oliver.AndroidSimulator.Services;

/// <summary>Read-only virtualization diagnostics. Never changes BIOS or system settings.</summary>
public sealed class VirtualizationService
{
    public VirtualizationStatus Last { get; private set; } = new();

    public async Task<VirtualizationStatus> CheckAsync(bool includeAccelCheck = true, CancellationToken ct = default)
    {
        var st = new VirtualizationStatus { Checked = true };
        await Task.Run(() =>
        {
            try
            {
                using var s = new ManagementObjectSearcher("SELECT Name, Manufacturer, VirtualizationFirmwareEnabled FROM Win32_Processor");
                foreach (ManagementBaseObject m in s.Get())
                {
                    st.CpuName = (m["Name"] as string)?.Trim() ?? st.CpuName;
                    st.Vendor = (m["Manufacturer"] as string)?.Trim() ?? "";
                    st.FirmwareEnabled = m["VirtualizationFirmwareEnabled"] as bool?;
                    break;
                }
            }
            catch (Exception ex) { Hub.Log.Warn("App", "CPU query failed: " + ex.Message); }
            try
            {
                using var s = new ManagementObjectSearcher("SELECT HypervisorPresent FROM Win32_ComputerSystem");
                foreach (ManagementBaseObject m in s.Get()) { st.HypervisorPresent = m["HypervisorPresent"] as bool? ?? false; break; }
            }
            catch (Exception ex) { Hub.Log.Warn("App", "Hypervisor query failed: " + ex.Message); }
        }, ct);

        if (includeAccelCheck && Hub.Env.HasEmulator)
        {
            try
            {
                var r = await ProcessRunner.RunAsync(Hub.Env.EmulatorPath, new[] { "-accel-check" }, env: Hub.Env.BuildEnv(), timeout: TimeSpan.FromSeconds(30), ct: ct);
                st.AccelOutput = r.Combined; st.AccelOk = r.Success;
            }
            catch (Exception ex) when (ex is not OperationCanceledException) { st.AccelOutput = ex.Message; }
        }
        Last = st;
        Hub.Log.Info("App", $"Virtualization: CPU flag={st.FirmwareEnabled?.ToString() ?? "unknown"}, hypervisor={st.HypervisorPresent}, accel={st.AccelOk?.ToString() ?? "not checked"}");
        return st;
    }
}
