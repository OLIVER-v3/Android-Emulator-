using System.Text.Json;
using Oliver.AndroidSimulator.Helpers;
using Oliver.AndroidSimulator.Models;

namespace Oliver.AndroidSimulator.Services;

public sealed class SettingsService
{
    private static readonly JsonSerializerOptions Opt = new() { WriteIndented = true };
    public AppSettings Current { get; private set; } = new();

    public SettingsService() => Load();

    public void Load()
    {
        try { if (File.Exists(AppPaths.SettingsFile)) Current = JsonSerializer.Deserialize<AppSettings>(File.ReadAllText(AppPaths.SettingsFile)) ?? new(); }
        catch { Current = new(); }
        Migrate();
    }

    // v2: better defaults for gaming (4 GB RAM, 16 GB storage) - only raises old low values, never lowers.
    private void Migrate()
    {
        if (Current.SettingsVersion >= 2) return;
        Current.EmulatorRamMb = Math.Max(Current.EmulatorRamMb, 4096);
        Current.StorageMb = Math.Max(Current.StorageMb, 16384);
        Current.SettingsVersion = 2;
        Save();
    }

    public void Save()
    {
        try { File.WriteAllText(AppPaths.SettingsFile, JsonSerializer.Serialize(Current, Opt)); }
        catch (Exception ex) { Hub.Log?.Error("App", "Could not save settings: " + ex.Message); }
    }
}
