using System.Collections.ObjectModel;
using System.Windows;
using System.Windows.Input;
using Oliver.AndroidSimulator.Helpers;
using Oliver.AndroidSimulator.Models;
using Oliver.AndroidSimulator.Services;

namespace Oliver.AndroidSimulator.ViewModels;

public sealed class DevicesViewModel : BusyViewModel, IPage
{
    private string _name = "OLIVER_Pixel";
    private string? _profile;
    private SystemImageInfo? _image;
    private int _ram, _storage;
    private ResolutionOption _res;

    public DeviceStore Devices => Hub.Devices;
    public ObservableCollection<string> Profiles { get; } = new();
    public ObservableCollection<SystemImageInfo> Images { get; } = new();
    public IReadOnlyList<ResolutionOption> Resolutions => ResolutionOption.All;
    public IReadOnlyList<int> RamOptions { get; } = new[] { 1024, 1536, 2048, 3072, 4096, 6144, 8192 };
    public IReadOnlyList<int> StorageOptions { get; } = new[] { 4096, 8192, 16384, 32768, 65536 };

    public string NewName { get => _name; set => Set(ref _name, value); }
    public string? SelectedProfile { get => _profile; set => Set(ref _profile, value); }
    public SystemImageInfo? SelectedImage { get => _image; set => Set(ref _image, value); }
    public int RamMb { get => _ram; set => Set(ref _ram, value); }
    public int StorageMb { get => _storage; set => Set(ref _storage, value); }
    public ResolutionOption SelectedResolution { get => _res; set => Set(ref _res, value); }

    public ICommand CreateCommand { get; }
    public ICommand DeleteCommand { get; }
    public ICommand StartCommand { get; }
    public ICommand StopCommand { get; }
    public ICommand RestartCommand { get; }
    public ICommand RefreshCommand { get; }
    public ICommand OptimizeCommand { get; }
    public ICommand OptimizeAllCommand { get; }

    public DevicesViewModel()
    {
        var s = Hub.Settings.Current;
        _ram = RamOptions.Contains(s.EmulatorRamMb) ? s.EmulatorRamMb : 4096;
        _storage = StorageOptions.Contains(s.StorageMb) ? s.StorageMb : 8192;
        _res = ResolutionOption.Find(s.Resolution);
        CreateCommand = new AsyncCommand(CreateAsync, () => IsNotBusy);
        DeleteCommand = new AsyncCommand(DeleteAsync);
        StartCommand = new AsyncCommand(() => Devices.StartAsync(Devices.Selected));
        StopCommand = new AsyncCommand(() => Devices.StopAsync(Devices.Selected));
        RestartCommand = new AsyncCommand(() => Devices.RestartAsync(Devices.Selected));
        RefreshCommand = new AsyncCommand(OnNavigatedToAsync);
        OptimizeCommand = new AsyncCommand(async () => { var a = Devices.Selected; if (a != null && await Hub.Avd.OptimizeAsync(a)) await Devices.RefreshAsync(); });
        OptimizeAllCommand = new AsyncCommand(async () =>
        {
            foreach (var a in Devices.Items.ToList()) await Hub.Avd.OptimizeAsync(a);
            await Devices.RefreshAsync();
        });
    }

    public async Task OnNavigatedToAsync()
    {
        await Devices.RefreshAsync();
        Images.Clear();
        foreach (var i in Hub.Env.InstalledImages().Where(i => i.Abi == "x86_64")) Images.Add(i);
        var pref = Images.FirstOrDefault(i => i.Api == Hub.Settings.Current.AndroidApiLevel && i.IsPhoneCompatible) ?? Images.FirstOrDefault();
        if (SelectedImage == null || !Images.Contains(SelectedImage)) SelectedImage = pref;
        var profiles = await Hub.Avd.GetDeviceProfilesAsync();
        Profiles.Clear(); foreach (var p in profiles) Profiles.Add(p);
        SelectedProfile ??= Profiles.FirstOrDefault(p => p == "pixel_6") ?? Profiles.FirstOrDefault();
        if (!Profiles.Contains(SelectedProfile ?? "")) SelectedProfile = Profiles.FirstOrDefault();
    }

    private async Task CreateAsync()
    {
        if (SelectedImage == null) { Hub.Log.Error("App", "No system image installed. Open 'System Images' (or SDK Setup) and install one first."); Hub.Navigate?.Invoke("System Images"); return; }
        if (string.IsNullOrWhiteSpace(SelectedProfile)) { Hub.Log.Error("App", "Select a device profile."); return; }
        if (Devices.Items.Any(d => d.Name.Equals(NewName.Trim(), StringComparison.OrdinalIgnoreCase))) { Hub.Log.Error("App", $"A device named '{NewName}' already exists."); return; }
        var req = new CreateAvdRequest(NewName.Trim(), SelectedImage.Id, SelectedProfile!, RamMb, StorageMb, SelectedResolution);
        if (await RunAsync("Creating device", (p, ct) => Hub.Avd.CreateAsync(req, ct))) await Devices.RefreshAsync();
    }

    private async Task DeleteAsync()
    {
        var a = Devices.Selected; if (a == null) return;
        if (Hub.Emulator.IsRunning(a.Name)) { Hub.Log.Error("App", "Stop the device before deleting it."); return; }
        if (MessageBox.Show($"Delete virtual device '{a.Name}'? This cannot be undone.", "Delete device", MessageBoxButton.YesNo, MessageBoxImage.Warning) != MessageBoxResult.Yes) return;
        if (await Hub.Avd.DeleteAsync(a.Name, CancellationToken.None)) Hub.Log.Info("SDK", $"Deleted '{a.Name}'.");
        await Devices.RefreshAsync();
    }
}
