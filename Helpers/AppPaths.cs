namespace Oliver.AndroidSimulator.Helpers;

public static class AppPaths
{
    public static string DataDir { get; } = Ensure(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "OLIVER"));
    public static string LocalDir { get; } = Ensure(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "OLIVER"));
    public static string DownloadDir => Ensure(Path.Combine(LocalDir, "downloads"));
    public static string JdkDir => Path.Combine(LocalDir, "jdk");
    public static string LogDir => Ensure(Path.Combine(DataDir, "logs"));
    public static string SettingsFile => Path.Combine(DataDir, "settings.json");

    private static string Ensure(string p) { try { Directory.CreateDirectory(p); } catch { } return p; }
}
