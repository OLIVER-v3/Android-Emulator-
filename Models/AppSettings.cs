namespace Oliver.AndroidSimulator.Models;

public sealed class AppSettings
{
    public string SdkPath { get; set; } = "";
    public string EmulatorPath { get; set; } = "";
    public string AdbPath { get; set; } = "";
    public int AndroidApiLevel { get; set; } = 34;
    public int EmulatorRamMb { get; set; } = 2048;
    public int StorageMb { get; set; } = 8192;
    public string Resolution { get; set; } = ResolutionOption.All[0].Label;
    public string Theme { get; set; } = "Neon Blue + Purple";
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
