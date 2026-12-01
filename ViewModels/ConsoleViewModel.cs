using System.ComponentModel;
using System.Windows.Data;
using System.Windows.Input;
using Oliver.AndroidSimulator.Helpers;
using Oliver.AndroidSimulator.Models;
using Oliver.AndroidSimulator.Services;

namespace Oliver.AndroidSimulator.ViewModels;

public sealed class ConsoleViewModel : ViewModelBase
{
    private string _filter = "All";
    private bool _auto = true;
    public ICollectionView View { get; }
    public IReadOnlyList<string> Filters { get; } = new[] { "All", "Emulator", "SDK", "ADB", "Errors" };
    public string Filter { get => _filter; set { if (Set(ref _filter, value)) View.Refresh(); } }
    public bool AutoScroll { get => _auto; set => Set(ref _auto, value); }
    public ICommand ClearCommand { get; } = new RelayCommand(() => Hub.Log.Clear());

    public ConsoleViewModel()
    {
        View = CollectionViewSource.GetDefaultView(Hub.Log.Entries);
        View.Filter = o => o is LogEntry e && (Filter switch { "All" => true, "Errors" => e.Level == LogLevel.Error, var f => e.Category == f });
    }
}
