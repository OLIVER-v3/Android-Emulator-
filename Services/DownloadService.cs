using System.Diagnostics;
using Oliver.AndroidSimulator.Models;

namespace Oliver.AndroidSimulator.Services;

public sealed class DownloadService
{
    private static readonly HttpClient Http = CreateClient();

    private static HttpClient CreateClient()
    {
        var c = new HttpClient { Timeout = Timeout.InfiniteTimeSpan };
        c.DefaultRequestHeaders.UserAgent.ParseAdd("OLIVER-Android-Simulator/1.0");
        return c;
    }

    public static Task<string> GetStringAsync(string url, CancellationToken ct) => Http.GetStringAsync(url, ct);

    /// <summary>Downloads with progress, size validation and automatic retries (3 attempts, increasing back-off).</summary>
    public async Task DownloadAsync(string url, string dest, string label, IProgress<SetupProgress>? progress, CancellationToken ct, int maxAttempts = 3)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(dest)!);
        for (int attempt = 1; ; attempt++)
        {
            try
            {
                Hub.Log.Info("SDK", $"Downloading {label} (attempt {attempt}/{maxAttempts}): {url}");
                using var resp = await Http.GetAsync(url, HttpCompletionOption.ResponseHeadersRead, ct);
                resp.EnsureSuccessStatusCode();
                long? total = resp.Content.Headers.ContentLength;
                var tmp = dest + ".part";
                var sw = Stopwatch.StartNew(); var last = TimeSpan.Zero; long read = 0;
                await using (var src = await resp.Content.ReadAsStreamAsync(ct))
                await using (var dst = File.Create(tmp))
                {
                    var buf = new byte[81920]; int n;
                    while ((n = await src.ReadAsync(buf, ct)) > 0)
                    {
                        await dst.WriteAsync(buf.AsMemory(0, n), ct);
                        read += n;
                        if (sw.Elapsed - last > TimeSpan.FromMilliseconds(250))
                        {
                            last = sw.Elapsed;
                            double speed = read / 1048576.0 / Math.Max(sw.Elapsed.TotalSeconds, 0.1);
                            string msg = total is > 0
                                ? $"Downloading {label}: {read / 1048576.0:F1} / {total / 1048576.0:F1} MB ({speed:F1} MB/s)"
                                : $"Downloading {label}: {read / 1048576.0:F1} MB ({speed:F1} MB/s)";
                            progress?.Report(new SetupProgress(total is > 0 ? read * 100.0 / total.Value : 0, msg, total is not > 0));
                        }
                    }
                }
                if (total != null && new FileInfo(tmp).Length != total) throw new IOException("Downloaded file is incomplete.");
                File.Move(tmp, dest, true);
                Hub.Log.Info("SDK", $"{label} downloaded ({read / 1048576.0:F1} MB).");
                return;
            }
            catch (Exception ex) when (ex is not OperationCanceledException and not UnauthorizedAccessException && attempt < maxAttempts)
            {
                Hub.Log.Warn("SDK", $"Download failed: {ex.Message}. Retrying...");
                await Task.Delay(TimeSpan.FromSeconds(2 * attempt), ct);
            }
        }
    }
}
