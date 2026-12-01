using System.Windows.Input;
using Microsoft.Win32;
using Oliver.AndroidSimulator.Helpers;
using Oliver.AndroidSimulator.Models;
using Oliver.AndroidSimulator.Services;

namespace Oliver.AndroidSimulator.ViewModels;

public sealed class SettingsViewModel : ViewModelBase, IPage
{
    private string _sdk = "", _emu = "", _adb = "", _theme = "", _saved = "";
    private int _api, _ram;
    private ResolutionOption _res = ResolutionOption.All[0];
    public IReadOnlyList<int> ApiLevels { get; } = new[] { 28, 29, 30, 31, 32, 33, 34, 35, 36 };
    public IReadOnlyList<int> RamOptions { get; } = new[] { 1024, 1536, 2048, 3072, 4096, 6144, 8192 };
    public IReadOnlyList<ResolutionOption> Resolutions => ResolutionOption.All;
    public IReadOnlyList<string> Themes => ThemeService.Themes;

    public string SdkPath { get => _sdk; set => Set(ref _sdk, value); }
    public string EmulatorPath { get => _emu; set => Set(ref _emu, value); }
    public string AdbPath { get => _adb; set => Set(ref _adb, value); }
    public int ApiLevel { get => _api; set => Set(ref _api, value); }
    public int RamMb { get => _ram; set => Set(ref _ram, value); }
    public ResolutionOption Resolution { get => _res; set => Set(ref _res, value); }
    public string Theme { get => _theme; set { if (Set(ref _theme, value)) ThemeService.Apply(value); } }
    public string SavedText { get => _saved; set => Set(ref _saved, value); }

    public ICommand SaveCommand { get; }
    public ICommand ResetCommand { get; }
    public ICommand BrowseSdkCommand { get; }
    public ICommand BrowseEmulatorCommand { get; }
    public ICommand BrowseAdbCommand { get; }

    public SettingsViewModel()
    {
        SaveCommand = new RelayCommand(Save);
        ResetCommand = new RelayCommand(() => { Hub.Settings.Current.SdkPath = Hub.Settings.Current.EmulatorPath = Hub.Settings.Current.AdbPath = ""; Hub.Settings.Save(); Load(); SavedText = "Paths reset to auto-detect."; });
        BrowseSdkCommand = new RelayCommand(() => { var d = new OpenFolderDialog(); if (d.ShowDialog() == true) SdkPath = d.FolderName; });
        BrowseEmulatorCommand = new RelayCommand(() => { var d = new OpenFileDialog { Filter = "emulator.exe|emulator.exe" }; if (d.ShowDialog() == true) EmulatorPath = d.FileName; });
        BrowseAdbCommand = new RelayCommand(() => { var d = new OpenFileDialog { Filter = "adb.exe|adb.exe" }; if (d.ShowDialog() == true) AdbPath = d.FileName; });
        Load();
    }

    public Task OnNavigatedToAsync() { Load(); return Task.CompletedTask; }

    private void Load()
    {
        var s = Hub.Settings.Current;
        SdkPath = s.SdkPath; EmulatorPath = s.EmulatorPath; AdbPath = s.AdbPath; ApiLevel = s.AndroidApiLevel;
        RamMb = RamOptions.Contains(s.EmulatorRamMb) ? s.EmulatorRamMb : 2048; Resolution = ResolutionOption.Find(s.Resolution); _theme = s.Theme; OnPropertyChanged(nameof(Theme));
    }

    private void Save()
    {
        var s = Hub.Settings.Current;
        s.SdkPath = SdkPath.Trim(); s.EmulatorPath = EmulatorPath.Trim(); s.AdbPath = AdbPath.Trim();
        s.AndroidApiLevel = ApiLevel; s.EmulatorRamMb = RamMb; s.Resolution = Resolution.Label; s.Theme = Theme;
        Hub.Settings.Save();
        SavedText = "Settings saved.";
        Hub.Log.Info("App", "Settings saved.");
    }
}
