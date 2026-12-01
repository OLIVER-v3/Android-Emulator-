using System.Diagnostics;
using System.Windows.Input;
using Oliver.AndroidSimulator.Helpers;
using Oliver.AndroidSimulator.Models;
using Oliver.AndroidSimulator.Services;

namespace Oliver.AndroidSimulator.ViewModels;

public sealed class VirtualizationViewModel : ViewModelBase, IPage
{
    private VirtualizationStatus _s = new();
    private bool _checking;
    public VirtualizationStatus Result { get => _s; private set { Set(ref _s, value); OnPropertyChanged(nameof(Headline)); OnPropertyChanged(nameof(CpuFlagText)); OnPropertyChanged(nameof(HypervisorText)); OnPropertyChanged(nameof(AccelText)); OnPropertyChanged(nameof(ShowInstructions)); } }
    public bool IsChecking { get => _checking; set => Set(ref _checking, value); }
    public string Headline => !Result.Checked ? "Not checked yet" : Result.IsReady ? "Virtualization is enabled - the emulator can use hardware acceleration" : "Virtualization is not ready";
    public string CpuFlagText => Result.FirmwareEnabled switch { true => "Enabled in firmware", false => Result.HypervisorPresent ? "Reported off, but a hypervisor is active" : "Disabled", _ => "Unknown" };
    public string HypervisorText => Result.HypervisorPresent ? "Present (Windows Hypervisor running)" : "Not detected";
    public string AccelText => Result.AccelOk switch { true => "Usable", false => "Not usable", _ => "Not checked (install the Emulator first)" };
    public bool ShowInstructions => Result.Checked && !Result.IsReady;
    public string Instructions =>
        "OLIVER never changes BIOS settings. If virtualization is disabled:\n" +
        "1. Restart your PC and enter BIOS/UEFI (usually F2, Del, F10 or Esc during boot).\n" +
        "2. Enable Intel Virtualization Technology (VT-x) or AMD SVM Mode / AMD-V, then save and exit.\n" +
        "3. In Windows, open 'Turn Windows features on or off' and enable 'Windows Hypervisor Platform' and 'Virtual Machine Platform'.\n" +
        "4. Restart Windows and click 'Check again'.";

    public ICommand CheckCommand { get; }
    public ICommand OpenFeaturesCommand { get; }

    public VirtualizationViewModel()
    {
        CheckCommand = new AsyncCommand(CheckAsync);
        OpenFeaturesCommand = new RelayCommand(() =>
        {
            try { Process.Start(new ProcessStartInfo("optionalfeatures.exe") { UseShellExecute = true }); }
            catch (Exception ex) { Hub.Log.Error("App", "Could not open Windows Features: " + ex.Message); }
        });
    }

    public async Task OnNavigatedToAsync() { if (!Result.Checked) await CheckAsync(); }

    private async Task CheckAsync()
    {
        IsChecking = true;
        try { Result = await Hub.Virtualization.CheckAsync(); }
        finally { IsChecking = false; }
    }
}
