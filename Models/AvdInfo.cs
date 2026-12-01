using Oliver.AndroidSimulator.Helpers;

namespace Oliver.AndroidSimulator.Models;

public sealed class AvdInfo : ObservableObject
{
    private bool _running;
    public string Name { get; init; } = "";
    public string Api { get; init; } = "";
    public string Device { get; init; } = "";
    public string RamText { get; init; } = "";
    public string StorageText { get; init; } = "";
    public string Resolution { get; init; } = "";
    public string Path { get; init; } = "";
    public bool IsRunning { get => _running; set { if (Set(ref _running, value)) OnPropertyChanged(nameof(Status)); } }
    public string Status => IsRunning ? "Running" : "Stopped";
    public string Summary => $"{Api} · {Device} · {RamText} · {Resolution}";
    public override string ToString() => Name;
}
