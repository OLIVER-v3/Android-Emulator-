using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Windows.Data;
using System.Windows.Input;
using Oliver.AndroidSimulator.Helpers;
using Oliver.AndroidSimulator.Models;
using Oliver.AndroidSimulator.Services;

namespace Oliver.AndroidSimulator.ViewModels;

public sealed class ImagesViewModel : BusyViewModel, IPage
{
    private bool _showAll;
    private SystemImageInfo? _selected;
    private string _recommended = "";
    public ObservableCollection<SystemImageInfo> Images { get; } = new();
    public ICollectionView View { get; }
    public bool ShowAll { get => _showAll; set { if (Set(ref _showAll, value)) View.Refresh(); } }
    public SystemImageInfo? Selected { get => _selected; set => Set(ref _selected, value); }
    public string Recommended { get => _recommended; set => Set(ref _recommended, value); }

    public ICommand RefreshCommand { get; }
    public ICommand InstallCommand { get; }
    public ICommand AutoSelectCommand { get; }

    public ImagesViewModel()
    {
        View = CollectionViewSource.GetDefaultView(Images);
        View.Filter = o => ShowAll || (o is SystemImageInfo i && i.IsPhoneCompatible);
        RefreshCommand = new AsyncCommand(LoadAsync, () => IsNotBusy);
        AutoSelectCommand = new RelayCommand(AutoSelect);
        InstallCommand = new AsyncCommand(InstallAsync, () => IsNotBusy && Selected is { IsInstalled: false });
        LoadInstalled();
    }

    public Task OnNavigatedToAsync() { if (Images.Count == 0) LoadInstalled(); return Task.CompletedTask; }

    private void LoadInstalled()
    {
        Images.Clear();
        foreach (var i in Hub.Env.InstalledImages().Where(i => i.Abi == "x86_64")) Images.Add(i);
        AutoSelect();
    }

    private async Task LoadAsync()
    {
        List<SystemImageInfo>? list = null;
        await RunAsync("Loading available system images", async (p, ct) => { list = await Hub.Sdk.ListSystemImagesAsync(ct); return true; });
        if (list == null) return;
        var installed = Hub.Env.InstalledImages().Select(i => i.Id).ToHashSet();
        Images.Clear();
        foreach (var i in list) { i.IsInstalled = i.IsInstalled || installed.Contains(i.Id); Images.Add(i); }
        AutoSelect();
        ProgressText = $"{Images.Count} x86_64 images available.";
    }

    private void AutoSelect()
    {
        var pick = SdkSetupService.PickRecommended(Images, Hub.Settings.Current.AndroidApiLevel);
        if (pick == null) { Recommended = "No compatible image listed yet. Click 'Refresh list'."; return; }
        Selected = pick; Recommended = "Recommended for Windows: " + pick.DisplayName;
    }

    private async Task InstallAsync()
    {
        var img = Selected; if (img == null) return;
        if (await RunAsync("Installing " + img.AndroidName, (p, ct) => Hub.Sdk.InstallPackagesAsync(new[] { img.Id }, p, ct)))
            img.IsInstalled = Hub.Env.InstalledImages().Any(i => i.Id == img.Id);
    }
}
