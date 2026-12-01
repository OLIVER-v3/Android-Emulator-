using Oliver.AndroidSimulator.Helpers;

namespace Oliver.AndroidSimulator.Models;

public enum LogLevel { Info, Warning, Error }

public sealed record LogEntry(DateTime Time, string Category, LogLevel Level, string Message)
{
    public string TimeText => Time.ToString("HH:mm:ss");
}

public sealed record SetupProgress(double Percent, string Message, bool Indeterminate = false);

public sealed record AdbDevice(string Serial, string State, string Model)
{
    public bool IsOnline => State == "device";
    public string Display => string.IsNullOrEmpty(Model) ? $"{Serial} ({State})" : $"{Model} · {Serial} ({State})";
    public override string ToString() => Display;
}

public sealed class SdkComponent : ObservableObject
{
    private bool _ok; private string _detail = "";
    public string Name { get; init; } = "";
    public bool IsInstalled { get => _ok; set { if (Set(ref _ok, value)) OnPropertyChanged(nameof(StatusText)); } }
    public string Detail { get => _detail; set => Set(ref _detail, value); }
    public string StatusText => IsInstalled ? "Ready" : "Missing";
}

public sealed class VirtualizationStatus
{
    public string CpuName { get; set; } = "Unknown CPU";
    public string Vendor { get; set; } = "";
    public bool? FirmwareEnabled { get; set; }
    public bool HypervisorPresent { get; set; }
    public bool? AccelOk { get; set; }
    public string AccelOutput { get; set; } = "";
    public bool Checked { get; set; }
    public bool IsReady => (FirmwareEnabled == true || HypervisorPresent) && AccelOk != false;
}

public sealed record CreateAvdRequest(string Name, string ImageId, string DeviceProfile, int RamMb, int StorageMb, ResolutionOption Resolution);
