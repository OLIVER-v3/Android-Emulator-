using System.Diagnostics;
using System.Text;

namespace Oliver.AndroidSimulator.Services;

public sealed record ProcessResult(int ExitCode, string StdOut, string StdErr, bool TimedOut = false)
{
    public bool Success => ExitCode == 0 && !TimedOut;
    public string Combined => (StdOut + Environment.NewLine + StdErr).Trim();
}

/// <summary>Safe process execution: no shell, every argument quoted, async output pumping, timeout + cancellation (kills the process tree).</summary>
public static class ProcessRunner
{
    public static string Quote(string a)
    {
        if (a.Contains('"')) throw new ArgumentException("Argument contains a quote character.");
        return "\"" + (a.EndsWith('\\') ? a + "\\" : a) + "\"";
    }

    public static async Task<ProcessResult> RunAsync(string fileName, IEnumerable<string> args, Action<string>? onLine = null,
        IDictionary<string, string>? env = null, string? stdIn = null, string? workingDir = null,
        TimeSpan? timeout = null, CancellationToken ct = default)
    {
        var psi = new ProcessStartInfo
        {
            FileName = fileName,
            Arguments = string.Join(" ", args.Select(Quote)),
            UseShellExecute = false, CreateNoWindow = true,
            RedirectStandardOutput = true, RedirectStandardError = true, RedirectStandardInput = stdIn != null
        };
        if (workingDir != null) psi.WorkingDirectory = workingDir;
        if (env != null) foreach (var kv in env) psi.Environment[kv.Key] = kv.Value;

        using var p = new Process { StartInfo = psi };
        var so = new StringBuilder(); var se = new StringBuilder();
        p.Start();
        var t1 = Pump(p.StandardOutput, so, onLine);
        var t2 = Pump(p.StandardError, se, onLine);
        if (stdIn != null)
        {
            try { await p.StandardInput.WriteAsync(stdIn); p.StandardInput.Close(); } catch (IOException) { }
        }

        using var cts = CancellationTokenSource.CreateLinkedTokenSource(ct);
        if (timeout != null) cts.CancelAfter(timeout.Value);
        try { await p.WaitForExitAsync(cts.Token); }
        catch (OperationCanceledException)
        {
            try { p.Kill(true); } catch { }
            if (ct.IsCancellationRequested) throw;
            return new ProcessResult(-1, so.ToString(), se.ToString(), true);
        }
        await Task.WhenAll(t1, t2);
        return new ProcessResult(p.ExitCode, so.ToString(), se.ToString());
    }

    // Splits on \r and \n so progress bars (which use \r) arrive as separate updates.
    private static async Task Pump(StreamReader r, StringBuilder all, Action<string>? cb)
    {
        var line = new StringBuilder(); var buf = new char[1024]; int n;
        while ((n = await r.ReadAsync(buf, 0, buf.Length)) > 0)
        {
            for (int i = 0; i < n; i++)
            {
                char c = buf[i];
                if (c == '\r' || c == '\n')
                {
                    if (line.Length > 0) { var s = line.ToString(); line.Clear(); lock (all) all.AppendLine(s); cb?.Invoke(s); }
                }
                else line.Append(c);
            }
        }
        if (line.Length > 0) { var s = line.ToString(); lock (all) all.AppendLine(s); cb?.Invoke(s); }
    }
}
