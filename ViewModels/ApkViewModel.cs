using System.Collections.ObjectModel;
using System.Windows.Input;
using Microsoft.Win32;
using Oliver.AndroidSimulator.Helpers;
using Oliver.AndroidSimulator.Models;
using Oliver.AndroidSimulator.Services;

namespace Oliver.AndroidSimulator.ViewModels;

public sealed class ApkViewModel : BusyViewModel, IPage
{
    private string _apk = "";
    private AdbDevice? _device;
    private bool _replace = true, _downgrade;
    private string _result = "";
    private bool? _success;
    public ObservableCollection<AdbDevice> Devices { get; } = new();
    public string ApkPath { get => _apk; set => Set(ref _apk, value); }
    public AdbDevice? SelectedDevice { get => _device; set => Set(ref _device, value); }
    public bool Replace { get => _replace; set => Set(ref _replace, value); }
    public bool Downgrade { get => _downgrade; set => Set(ref _downgrade, value); }
    public string ResultText { get => _result; set => Set(ref _result, value); }
    public bool? Success { get => _success; set => Set(ref _success, value); }

    public ICommand BrowseCommand { get; }
    public ICommand InstallCommand { get; }
    public ICommand RefreshCommand { get; }

    public ApkViewModel()
    {
        BrowseCommand = new RelayCommand(() =>
        {
            var d = new OpenFileDialog { Filter = "Android packages (*.apk;*.xapk;*.apks;*.apkm)|*.apk;*.xapk;*.apks;*.apkm|All files (*.*)|*.*", Title = "Select APK / XAPK / APKS" };
            if (d.ShowDialog() == true) ApkPath = d.FileName;
        });
        RefreshCommand = new AsyncCommand(OnNavigatedToAsync);
        InstallCommand = new AsyncCommand(InstallAsync, () => IsNotBusy);
    }

    public async Task OnNavigatedToAsync()
    {
        var list = await Hub.Adb.GetDevicesAsync();
        var sel = SelectedDevice?.Serial;
        Devices.Clear(); foreach (var d in list) Devices.Add(d);
        SelectedDevice = Devices.FirstOrDefault(d => d.Serial == sel) ?? Devices.FirstOrDefault(d => d.IsOnline) ?? Devices.FirstOrDefault();
    }

    private async Task InstallAsync()
    {
        Success = null; ResultText = "";
        if (SelectedDevice is not { IsOnline: true }) { Success = false; ResultText = "No online device. Start an emulator from the Dashboard and click Refresh."; return; }
        var serial = SelectedDevice.Serial;
        (bool ok, string msg) res = (false, "");
        await RunAsync("Installing APK", async (p, ct) =>
        {
            p.Report(new SetupProgress(0, "Installing " + Path.GetFileName(ApkPath) + " on " + serial + "...", true));
            res = await Hub.Adb.InstallAnyAsync(serial, ApkPath, Replace, Downgrade, p, ct);
            return res.ok;
        });
        Success = res.ok; ResultText = string.IsNullOrEmpty(res.msg) ? ProgressText : res.msg;
    }
}
