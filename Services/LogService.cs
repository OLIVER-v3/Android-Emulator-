using System.Collections.ObjectModel;
using System.Windows;
using Oliver.AndroidSimulator.Helpers;
using Oliver.AndroidSimulator.Models;

namespace Oliver.AndroidSimulator.Services;

public sealed class LogService
{
    private readonly object _fileLock = new();
    public ObservableCollection<LogEntry> Entries { get; } = new();

    public void Info(string cat, string msg) => Add(cat, LogLevel.Info, msg);
    public void Warn(string cat, string msg) => Add(cat, LogLevel.Warning, msg);
    public void Error(string cat, string msg) => Add(cat, LogLevel.Error, msg);

    public void Add(string cat, LogLevel level, string msg)
    {
        var e = new LogEntry(DateTime.Now, cat, level, msg);
        var d = Application.Current?.Dispatcher;
        if (d == null || d.CheckAccess()) Append(e); else d.BeginInvoke(() => Append(e));
        try { lock (_fileLock) File.AppendAllText(Path.Combine(AppPaths.LogDir, "oliver.log"), $"{e.Time:s} [{cat}] [{level}] {msg}{Environment.NewLine}"); } catch { }
    }

    private void Append(LogEntry e)
    {
        Entries.Add(e);
        while (Entries.Count > 5000) Entries.RemoveAt(0);
    }

    public void Clear()
    {
        var d = Application.Current?.Dispatcher;
        if (d == null || d.CheckAccess()) Entries.Clear(); else d.BeginInvoke(() => Entries.Clear());
    }
}
