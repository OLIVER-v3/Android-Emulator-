using System.Windows.Input;
using Oliver.AndroidSimulator.Services;

namespace Oliver.AndroidSimulator.Helpers;

public sealed class RelayCommand : ICommand
{
    private readonly Action<object?> _exec;
    private readonly Func<object?, bool>? _can;
    public RelayCommand(Action<object?> exec, Func<object?, bool>? can = null) { _exec = exec; _can = can; }
    public RelayCommand(Action exec) : this(_ => exec()) { }
    public event EventHandler? CanExecuteChanged { add => CommandManager.RequerySuggested += value; remove => CommandManager.RequerySuggested -= value; }
    public bool CanExecute(object? p) => _can?.Invoke(p) ?? true;
    public void Execute(object? p) => _exec(p);
}

/// <summary>Async command: never blocks the UI, disables itself while running and logs unhandled errors.</summary>
public sealed class AsyncCommand : ICommand
{
    private readonly Func<object?, Task> _exec;
    private readonly Func<object?, bool>? _can;
    private bool _running;

    public AsyncCommand(Func<object?, Task> exec, Func<object?, bool>? can = null) { _exec = exec; _can = can; }
    public AsyncCommand(Func<Task> exec, Func<bool>? can = null) : this(_ => exec(), can == null ? null : _ => can()) { }

    public event EventHandler? CanExecuteChanged { add => CommandManager.RequerySuggested += value; remove => CommandManager.RequerySuggested -= value; }
    public bool CanExecute(object? p) => !_running && (_can?.Invoke(p) ?? true);

    public async void Execute(object? p)
    {
        if (_running) return;
        _running = true;
        CommandManager.InvalidateRequerySuggested();
        try { await _exec(p); }
        catch (OperationCanceledException) { }
        catch (Exception ex) { Hub.Log.Error("App", ErrorHelper.Friendly(ex)); }
        finally { _running = false; CommandManager.InvalidateRequerySuggested(); }
    }
}
