namespace Oliver.AndroidSimulator.Models;

public sealed class AppSettings
{
    public int SettingsVersion { get; set; } = 1;   // upgraded to 2 by SettingsService.Migrate
    public string SdkPath { get; set; } = "";
    public string EmulatorPath { get; set; } = "";
    public string AdbPath { get; set; } = "";
    public int AndroidApiLevel { get; set; } = 34;
    public int EmulatorRamMb { get; set; } = 4096;     // 16 GB PC: 4 GB for Android is the sweet spot for games
    public int StorageMb { get; set; } = 16384;
    public string Resolution { get; set; } = ResolutionOption.All[2].Label;   // 720 x 1600: much smoother on Intel HD graphics
    public string Theme { get; set; } = "Neon Blue + Purple";
    // Emulator performance
    public string GpuMode { get; set; } = "host";
    public int CpuCores { get; set; } = 0;          // 0 = automatic (based on this PC's physical cores)
    public bool ColdBoot { get; set; } = false;
    public bool DisableBootAnimation { get; set; } = true;
    public bool NoAudio { get; set; } = false;
    public bool NoSnapshotSave { get; set; } = false;   // true = do not write a multi-GB snapshot on exit (saves SSD space)
    // Game Mode
    public bool GameMode { get; set; } = true;
    public bool HideOnScreenKeyboard { get; set; } = true;
    public bool HideMouseCursor { get; set; } = true;
    public bool HighPerformancePower { get; set; } = true;
    public bool BoostPriority { get; set; } = true;
    public bool FastAnimations { get; set; } = true;
}

public sealed record ResolutionOption(string Label, int Width, int Height, int Density)
{
    public static readonly IReadOnlyList<ResolutionOption> All = new[]
    {
        new ResolutionOption("1080 x 2400 (FHD+)", 1080, 2400, 420),
        new ResolutionOption("1080 x 1920 (FHD)", 1080, 1920, 420),
        new ResolutionOption("720 x 1600 (HD+)", 720, 1600, 320),
        new ResolutionOption("1440 x 3120 (QHD+)", 1440, 3120, 560),
        new ResolutionOption("1200 x 1920 (Tablet)", 1200, 1920, 240),
    };
    public override string ToString() => Label;
    public static ResolutionOption Find(string label) => All.FirstOrDefault(r => r.Label == label) ?? All[0];
}
