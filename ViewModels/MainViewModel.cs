using System.Collections.ObjectModel;
using Oliver.AndroidSimulator.Services;

namespace Oliver.AndroidSimulator.ViewModels;

public sealed class NavItem
{
    public string Title { get; init; } = "";
    public string Icon { get; init; } = "";
    public ViewModelBase ViewModel { get; init; } = null!;
}

public sealed class MainViewModel : ViewModelBase
{
    private NavItem _selected;
    private string _status = "";
    public ObservableCollection<NavItem> Pages { get; } = new();
    public NavItem SelectedPage { get => _selected; set { if (Set(ref _selected, value)) _ = NavigatedAsync(value); } }
    public string StatusText { get => _status; private set => Set(ref _status, value); }

    public MainViewModel()
    {
        Add("Dashboard", "\uE80F", new DashboardViewModel());
        Add("Virtual Devices", "\uE8EA", new DevicesViewModel());
        Add("SDK Setup", "\uE896", new SdkViewModel());
        Add("System Images", "\uE8B9", new ImagesViewModel());
        Add("Virtualization", "\uE9D9", new VirtualizationViewModel());
        Add("APK Installer", "\uE7B8", new ApkViewModel());
        Add("ADB Manager", "\uE943", new AdbViewModel());
        Add("Console", "\uE756", new ConsoleViewModel());
        Add("Settings", "\uE713", new SettingsViewModel());
        _selected = Pages[0];
        Hub.Navigate = title => { var p = Pages.FirstOrDefault(x => x.Title == title); if (p != null) SelectedPage = p; };
        Hub.Emulator.Changed += UpdateStatus;
        UpdateStatus();
        _ = NavigatedAsync(_selected);
    }

    private void Add(string t, string i, ViewModelBase vm) => Pages.Add(new NavItem { Title = t, Icon = i, ViewModel = vm });

    private void UpdateStatus() => StatusText = $"{(Hub.Env.IsSdkPresent ? "SDK ready" : "SDK not set up")}  ·  {Hub.Emulator.RunningCount} running";

    private static async Task NavigatedAsync(NavItem item)
    {
        try { if (item.ViewModel is IPage page) await page.OnNavigatedToAsync(); }
        catch (Exception ex) { Hub.Log.Error("App", ex.Message); }
    }
}
