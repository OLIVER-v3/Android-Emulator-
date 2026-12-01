using System.Collections.ObjectModel;
using System.Windows.Input;
using Oliver.AndroidSimulator.Helpers;
using Oliver.AndroidSimulator.Models;
using Oliver.AndroidSimulator.Services;

namespace Oliver.AndroidSimulator.ViewModels;

public sealed class DashboardViewModel : ViewModelBase, IPage
{
    private string _sdk = "Checking...", _emu = "Checking...", _virt = "Not checked", _adb = "Checking...";
    public DeviceStore Devices => Hub.Devices;
    public ObservableCollection<string> InstalledVersions { get; } = new();
    public ObservableCollection<SdkComponent> Checklist { get; } = new();
    public string SdkStatus { get => _sdk; set => Set(ref _sdk, value); }
    public string EmulatorStatus { get => _emu; set => Set(ref _emu, value); }
    public string AdbStatus { get => _adb; set => Set(ref _adb, value); }
    public string VirtStatus { get => _virt; set => Set(ref _virt, value); }
    public string DevicesText => $"{Devices.Items.Count} device(s) · {Hub.Emulator.RunningCount} running";

    public ICommand RefreshCommand { get; }
    public ICommand StartCommand { get; }
    public ICommand StopCommand { get; }
    public ICommand RestartCommand { get; }
    public ICommand RestartAdbCommand { get; }
    public ICommand CheckVirtCommand { get; }
    public ICommand GoCommand { get; }

    public DashboardViewModel()
    {
        RefreshCommand = new AsyncCommand(RefreshAsync);
        StartCommand = new AsyncCommand(() => Devices.StartAsync(Devices.Selected));
        StopCommand = new AsyncCommand(() => Devices.StopAsync(Devices.Selected));
        RestartCommand = new AsyncCommand(() => Devices.RestartAsync(Devices.Selected));
        RestartAdbCommand = new AsyncCommand(async () => { await Hub.Adb.RestartServerAsync(); await RefreshAsync(); });
        CheckVirtCommand = new AsyncCommand(async () => { await Hub.Virtualization.CheckAsync(); UpdateVirt(); });
        GoCommand = new RelayCommand(p => Hub.Navigate?.Invoke((string)p!));
        Hub.Emulator.Changed += () => { OnPropertyChanged(nameof(DevicesText)); EmulatorStatus = EmuText(); };
    }

    public Task OnNavigatedToAsync() => RefreshAsync();

    private string EmuText() => !Hub.Env.HasEmulator ? "Not installed" : $"Ready · {Hub.Emulator.RunningCount} running";

    public async Task RefreshAsync()
    {
        await Hub.Devices.RefreshAsync();
        var comps = await Hub.Sdk.VerifyAsync();
        Checklist.Clear(); foreach (var c in comps) Checklist.Add(c);
        InstalledVersions.Clear();
        foreach (var i in Hub.Env.InstalledImages().GroupBy(i => i.DisplayName).Select(g => g.Key)) InstalledVersions.Add(i);
        SdkStatus = Hub.Env.IsSdkPresent ? "Detected" : "Not found";
        EmulatorStatus = EmuText();
        AdbStatus = Hub.Env.HasAdb ? "Available" : "Not installed";
        UpdateVirt();
        OnPropertyChanged(nameof(DevicesText));
    }

    private void UpdateVirt()
    {
        var v = Hub.Virtualization.Last;
        VirtStatus = !v.Checked ? "Not checked" : v.IsReady ? "Ready" : "Action needed";
    }
}
