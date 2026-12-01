using System.Collections.ObjectModel;
using System.Windows.Input;
using Oliver.AndroidSimulator.Helpers;
using Oliver.AndroidSimulator.Models;
using Oliver.AndroidSimulator.Services;

namespace Oliver.AndroidSimulator.ViewModels;

public sealed class AdbViewModel : ViewModelBase, IPage
{
    private string _cmd = "devices -l", _output = "", _status = "";
    private AdbDevice? _device;
    public ObservableCollection<AdbDevice> Devices { get; } = new();
    public IReadOnlyList<string> QuickCommands { get; } = new[] { "devices -l", "version", "shell getprop ro.build.version.release", "shell wm size", "shell wm density", "shell dumpsys battery", "shell pm list packages -3", "logcat -d -t 100" };
    public string Command { get => _cmd; set => Set(ref _cmd, value); }
    public string Output { get => _output; set => Set(ref _output, value); }
    public string StatusText { get => _status; set => Set(ref _status, value); }
    public AdbDevice? SelectedDevice { get => _device; set => Set(ref _device, value); }

    public ICommand RefreshCommand { get; }
    public ICommand StartCommand { get; }
    public ICommand RestartCommand { get; }
    public ICommand RunCommand { get; }
    public ICommand QuickCommand { get; }

    public AdbViewModel()
    {
        RefreshCommand = new AsyncCommand(OnNavigatedToAsync);
        StartCommand = new AsyncCommand(async () => { await Hub.Adb.StartServerAsync(); await OnNavigatedToAsync(); });
        RestartCommand = new AsyncCommand(async () => { await Hub.Adb.RestartServerAsync(); await OnNavigatedToAsync(); });
        RunCommand = new AsyncCommand(RunAsync);
        QuickCommand = new AsyncCommand(async p => { Command = (string)p!; await RunAsync(); });
    }

    public async Task OnNavigatedToAsync()
    {
        StatusText = Hub.Adb.IsAvailable ? "ADB: " + Hub.Env.AdbPath : "ADB not found. Install Platform-Tools from SDK Setup.";
        var list = await Hub.Adb.GetDevicesAsync();
        var sel = SelectedDevice?.Serial;
        Devices.Clear(); foreach (var d in list) Devices.Add(d);
        SelectedDevice = Devices.FirstOrDefault(d => d.Serial == sel) ?? Devices.FirstOrDefault();
    }

    private async Task RunAsync()
    {
        try
        {
            Output = "Running...";
            var r = await Hub.Adb.ExecuteSafeAsync(SelectedDevice?.Serial, Command);
            Output = string.IsNullOrWhiteSpace(r.Combined) ? $"(no output, exit code {r.ExitCode})" : r.Combined;
        }
        catch (Exception ex) when (ex is InvalidOperationException or FileNotFoundException) { Output = ex.Message; }
    }
}
