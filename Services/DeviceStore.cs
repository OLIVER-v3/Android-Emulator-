using System.Collections.ObjectModel;
using Oliver.AndroidSimulator.Helpers;
using Oliver.AndroidSimulator.Models;

namespace Oliver.AndroidSimulator.Services;

/// <summary>Shared list of virtual devices used by the Dashboard and Device Manager.</summary>
public sealed class DeviceStore : ObservableObject
{
    private AvdInfo? _selected;
    public ObservableCollection<AvdInfo> Items { get; } = new();
    public AvdInfo? Selected { get => _selected; set => Set(ref _selected, value); }

    public void Hook() => Hub.Emulator.Changed += UpdateRunning;

    public async Task RefreshAsync()
    {
        var list = await Hub.Avd.ListAsync();
        var selName = Selected?.Name;
        Items.Clear();
        foreach (var a in list) { a.IsRunning = Hub.Emulator.IsRunning(a.Name); Items.Add(a); }
        Selected = Items.FirstOrDefault(i => i.Name == selName) ?? Items.FirstOrDefault();
    }

    public void UpdateRunning() { foreach (var a in Items) a.IsRunning = Hub.Emulator.IsRunning(a.Name); }

    public async Task StartAsync(AvdInfo? a) { if (a != null) { await Hub.Emulator.StartAsync(a.Name); UpdateRunning(); } }
    public async Task StopAsync(AvdInfo? a) { if (a != null) { await Hub.Emulator.StopAsync(a.Name); UpdateRunning(); } }
    public async Task RestartAsync(AvdInfo? a) { if (a != null) { await Hub.Emulator.RestartAsync(a.Name); UpdateRunning(); } }
}
