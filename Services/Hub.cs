namespace Oliver.AndroidSimulator.Services;

/// <summary>Simple service locator holding the application-wide singletons.</summary>
public static class Hub
{
    public static SettingsService Settings = null!;
    public static LogService Log = null!;
    public static JavaService Java = null!;
    public static SdkEnvironment Env = null!;
    public static DownloadService Downloads = null!;
    public static SdkSetupService Sdk = null!;
    public static AdbService Adb = null!;
    public static AvdService Avd = null!;
    public static EmulatorService Emulator = null!;
    public static VirtualizationService Virtualization = null!;
    public static DeviceStore Devices = null!;
    public static GameModeService GameMode = null!;
    /// <summary>Navigation callback set by the main view model (argument = page title).</summary>
    public static Action<string>? Navigate;

    public static void Init()
    {
        Log = new LogService();
        Settings = new SettingsService();
        Java = new JavaService();
        Env = new SdkEnvironment(Settings, Java);
        Downloads = new DownloadService();
        Sdk = new SdkSetupService();
        Adb = new AdbService();
        Avd = new AvdService();
        GameMode = new GameModeService();
        Emulator = new EmulatorService();
        Virtualization = new VirtualizationService();
        Devices = new DeviceStore();
        Devices.Hook();
        Log.Info("App", "OLIVER Android Simulator started.");
    }
}
