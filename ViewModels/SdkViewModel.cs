using System.Collections.ObjectModel;
using System.Diagnostics;
using System.Windows.Input;
using Microsoft.Win32;
using Oliver.AndroidSimulator.Helpers;
using Oliver.AndroidSimulator.Models;
using Oliver.AndroidSimulator.Services;

namespace Oliver.AndroidSimulator.ViewModels;

public sealed class SdkViewModel : BusyViewModel, IPage
{
    private string _path = "";
    private string _status = "";
    private Func<Task>? _last;
    public ObservableCollection<SdkComponent> Components { get; } = new();
    public string SdkPath { get => _path; set => Set(ref _path, value); }
    public string StatusText { get => _status; set => Set(ref _status, value); }

    public ICommand DetectCommand { get; }
    public ICommand AutoSetupCommand { get; }
    public ICommand InstallToolsCommand { get; }
    public ICommand InstallPlatformToolsCommand { get; }
    public ICommand InstallEmulatorCommand { get; }
    public ICommand VerifyCommand { get; }
    public ICommand RetryCommand { get; }
    public ICommand BrowseCommand { get; }
    public ICommand SavePathCommand { get; }
    public ICommand OpenFolderCommand { get; }

    public SdkViewModel()
    {
        DetectCommand = new AsyncCommand(DetectAsync);
        AutoSetupCommand = new AsyncCommand(() => Op("Full SDK setup", async (p, ct) =>
        {
            var v = await Hub.Virtualization.CheckAsync(false, ct);
            if (!v.IsReady) Hub.Log.Warn("SDK", "Virtualization does not look enabled. Setup continues, but the emulator may not start. See the Virtualization page.");
            return await Hub.Sdk.RunFullSetupAsync(p, ct);
        }), () => IsNotBusy);
        InstallToolsCommand = new AsyncCommand(() => Op("Installing command-line tools", async (p, ct) => { await Hub.Java.EnsureAsync(p, ct); await Hub.Sdk.InstallCmdlineToolsAsync(p, ct); return true; }), () => IsNotBusy);
        InstallPlatformToolsCommand = new AsyncCommand(() => Op("Installing Platform-Tools", (p, ct) => Hub.Sdk.InstallPackagesAsync(new[] { "platform-tools" }, p, ct)), () => IsNotBusy);
        InstallEmulatorCommand = new AsyncCommand(() => Op("Installing Android Emulator", (p, ct) => Hub.Sdk.InstallPackagesAsync(new[] { "emulator" }, p, ct)), () => IsNotBusy);
        VerifyCommand = new AsyncCommand(VerifyAsync, () => IsNotBusy);
        RetryCommand = new AsyncCommand(() => _last == null ? Task.CompletedTask : _last(), () => HasFailed && IsNotBusy);
        BrowseCommand = new RelayCommand(() =>
        {
            var d = new OpenFolderDialog { Title = "Select Android SDK folder" };
            if (d.ShowDialog() == true) SdkPath = d.FolderName;
        });
        SavePathCommand = new AsyncCommand(async () =>
        {
            Hub.Settings.Current.SdkPath = SdkPath.Trim(); Hub.Settings.Save();
            Hub.Log.Info("SDK", "SDK path set to " + Hub.Env.SdkRoot);
            await VerifyAsync();
        });
        OpenFolderCommand = new RelayCommand(() =>
        {
            Directory.CreateDirectory(Hub.Env.SdkRoot);
            Process.Start(new ProcessStartInfo("explorer.exe", ProcessRunner.Quote(Hub.Env.SdkRoot)) { UseShellExecute = true });
        });
    }

    public async Task OnNavigatedToAsync()
    {
        SdkPath = Hub.Env.SdkRoot;
        await VerifyAsync();
    }

    private async Task Op(string name, Func<IProgress<SetupProgress>, CancellationToken, Task<bool>> f)
    {
        _last = () => Op(name, f);
        await RunAsync(name, f);
        await VerifyAsync();
    }

    private async Task DetectAsync()
    {
        var found = Hub.Env.DetectSdkRoot();
        if (found != null) { SdkPath = found; Hub.Settings.Current.SdkPath = found; Hub.Settings.Save(); Hub.Log.Info("SDK", "Android SDK detected at " + found); }
        else { SdkPath = Hub.Env.DefaultSdkRoot; Hub.Log.Warn("SDK", "No Android SDK found. Click 'Auto Setup' to download it into " + Hub.Env.DefaultSdkRoot); }
        await VerifyAsync();
    }

    private async Task VerifyAsync()
    {
        var comps = await Hub.Sdk.VerifyAsync();
        Components.Clear(); foreach (var c in comps) Components.Add(c);
        int ok = comps.Count(c => c.IsInstalled);
        StatusText = ok == comps.Count ? "Everything is installed and verified." : $"{ok} of {comps.Count} components ready. Click 'Auto Setup' to install the rest.";
    }
}
