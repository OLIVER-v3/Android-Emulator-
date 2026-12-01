using System.Windows.Input;
using Oliver.AndroidSimulator.Helpers;
using Oliver.AndroidSimulator.Models;
using Oliver.AndroidSimulator.Services;

namespace Oliver.AndroidSimulator.ViewModels;

public interface IPage { Task OnNavigatedToAsync(); }

public abstract class ViewModelBase : ObservableObject { }

/// <summary>Base for pages that run long operations with progress, cancel and error handling.</summary>
public abstract class BusyViewModel : ViewModelBase
{
    private CancellationTokenSource? _cts;
    private bool _busy, _indeterminate, _failed;
    private double _progress;
    private string _progressText = "Idle";

    public bool IsBusy { get => _busy; private set { if (Set(ref _busy, value)) OnPropertyChanged(nameof(IsNotBusy)); } }
    public bool IsNotBusy => !_busy;
    public bool IsIndeterminate { get => _indeterminate; set => Set(ref _indeterminate, value); }
    public double Progress { get => _progress; set => Set(ref _progress, value); }
    public string ProgressText { get => _progressText; set => Set(ref _progressText, value); }
    public bool HasFailed { get => _failed; protected set => Set(ref _failed, value); }
    public ICommand CancelCommand => new RelayCommand(() => _cts?.Cancel());

    protected async Task<bool> RunAsync(string name, Func<IProgress<SetupProgress>, CancellationToken, Task<bool>> op)
    {
        if (IsBusy) return false;
        IsBusy = true; HasFailed = false; Progress = 0; IsIndeterminate = true; ProgressText = name + "...";
        _cts = new CancellationTokenSource();
        var prog = new Progress<SetupProgress>(p => { Progress = p.Percent; IsIndeterminate = p.Indeterminate; ProgressText = p.Message; });
        bool ok = false;
        try
        {
            ok = await Task.Run(() => op(prog, _cts.Token));
            ProgressText = ok ? name + " - completed" : name + " - failed (see Console). You can retry.";
            Hub.Log.Add("SDK", ok ? LogLevel.Info : LogLevel.Error, ProgressText);
        }
        catch (OperationCanceledException) { ProgressText = name + " - cancelled"; Hub.Log.Warn("SDK", ProgressText); }
        catch (Exception ex) { ProgressText = name + " - failed"; Hub.Log.Error("SDK", ErrorHelper.Friendly(ex)); }
        finally { IsBusy = false; IsIndeterminate = false; _cts.Dispose(); _cts = null; }
        if (!ok) HasFailed = true;
        if (ok) Progress = 100;
        return ok;
    }
}
