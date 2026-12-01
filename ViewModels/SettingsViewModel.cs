using System.Windows.Input;
using Microsoft.Win32;
using Oliver.AndroidSimulator.Helpers;
using Oliver.AndroidSimulator.Models;
using Oliver.AndroidSimulator.Services;

namespace Oliver.AndroidSimulator.ViewModels;

public sealed class SettingsViewModel : ViewModelBase, IPage
{
    private string _sdk = "", _emu = "", _adb = "", _theme = "", _saved = "";
    private int _api, _ram, _cores;
    private string _gpu = "host";
    private bool _cold, _noAnim, _noAudio, _noSnap, _game, _hideKb, _hideMouse, _power, _prio, _fastAnim;
    private ResolutionOption _res = ResolutionOption.All[0];
    public IReadOnlyList<int> ApiLevels { get; } = new[] { 28, 29, 30, 31, 32, 33, 34, 35, 36 };
    public IReadOnlyList<int> RamOptions { get; } = new[] { 1024, 1536, 2048, 3072, 4096, 6144, 8192 };
    public IReadOnlyList<ResolutionOption> Resolutions => ResolutionOption.All;
    public IReadOnlyList<string> Themes => ThemeService.Themes;

    public IReadOnlyList<string> GpuModes { get; } = new[] { "host", "angle_indirect", "auto", "swiftshader_indirect" };
    public IReadOnlyList<int> CoreOptions { get; } = new[] { 0, 2, 3, 4, 6, 8 };
    public string GpuMode { get => _gpu; set => Set(ref _gpu, value); }
    public int CpuCores { get => _cores; set => Set(ref _cores, value); }
    public bool ColdBoot { get => _cold; set => Set(ref _cold, value); }
    public bool DisableBootAnimation { get => _noAnim; set => Set(ref _noAnim, value); }
    public bool NoAudio { get => _noAudio; set => Set(ref _noAudio, value); }

    public bool NoSnapshotSave { get => _noSnap; set => Set(ref _noSnap, value); }
    public bool GameMode { get => _game; set => Set(ref _game, value); }
    public bool HideOnScreenKeyboard { get => _hideKb; set => Set(ref _hideKb, value); }
    public bool HideMouseCursor { get => _hideMouse; set => Set(ref _hideMouse, value); }
    public bool HighPerformancePower { get => _power; set => Set(ref _power, value); }
    public bool BoostPriority { get => _prio; set => Set(ref _prio, value); }
    public bool FastAnimations { get => _fastAnim; set => Set(ref _fastAnim, value); }
    public string PcInfo => $"This PC: {HardwareInfo.PhysicalCores} physical cores, auto = {HardwareInfo.AutoCores} emulator cores.";
    public ICommand PresetCommand { get; }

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
        PresetCommand = new RelayCommand(ApplyPreset);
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
        GpuMode = s.GpuMode; CpuCores = s.CpuCores; ColdBoot = s.ColdBoot; DisableBootAnimation = s.DisableBootAnimation; NoAudio = s.NoAudio;
        NoSnapshotSave = s.NoSnapshotSave; GameMode = s.GameMode; HideOnScreenKeyboard = s.HideOnScreenKeyboard; HideMouseCursor = s.HideMouseCursor;
        HighPerformancePower = s.HighPerformancePower; BoostPriority = s.BoostPriority; FastAnimations = s.FastAnimations;
        RamMb = RamOptions.Contains(s.EmulatorRamMb) ? s.EmulatorRamMb : 4096; Resolution = ResolutionOption.Find(s.Resolution); _theme = s.Theme; OnPropertyChanged(nameof(Theme));
    }

    /// <summary>Best settings for a Core i5 7th gen / 16 GB RAM / SSD PC (Intel HD graphics): 4 GB RAM, HD+ resolution, host GPU, Game Mode on.</summary>
    private void ApplyPreset()
    {
        RamMb = 4096; CpuCores = 0; GpuMode = "host"; Resolution = ResolutionOption.All[2];
        DisableBootAnimation = true; NoAudio = false; ColdBoot = false; NoSnapshotSave = false;
        GameMode = HideOnScreenKeyboard = HideMouseCursor = HighPerformancePower = BoostPriority = FastAnimations = true;
        Save();
        SavedText = "i5 7th gen / 16 GB preset applied. Use 'Optimize for Games' on the Virtual Devices page for existing phones.";
    }

    private void Save()
    {
        var s = Hub.Settings.Current;
        s.SdkPath = SdkPath.Trim(); s.EmulatorPath = EmulatorPath.Trim(); s.AdbPath = AdbPath.Trim();
        s.GpuMode = GpuMode; s.CpuCores = CpuCores; s.ColdBoot = ColdBoot; s.DisableBootAnimation = DisableBootAnimation; s.NoAudio = NoAudio;
        s.NoSnapshotSave = NoSnapshotSave; s.GameMode = GameMode; s.HideOnScreenKeyboard = HideOnScreenKeyboard; s.HideMouseCursor = HideMouseCursor;
        s.HighPerformancePower = HighPerformancePower; s.BoostPriority = BoostPriority; s.FastAnimations = FastAnimations;
        s.AndroidApiLevel = ApiLevel; s.EmulatorRamMb = RamMb; s.Resolution = Resolution.Label; s.Theme = Theme;
        Hub.Settings.Save();
        SavedText = "Settings saved.";
        Hub.Log.Info("App", "Settings saved.");
    }
}
