namespace Oliver.AndroidSimulator.Helpers;

public static class ErrorHelper
{
    public static string Friendly(Exception ex) => ex switch
    {
        UnauthorizedAccessException => "Permission denied. Choose an SDK folder you own (for example under %LocalAppData%) or run OLIVER as Administrator. " + ex.Message,
        HttpRequestException => "Network error: " + ex.Message + " Check your internet connection and use Retry.",
        IOException io when (io.HResult & 0xFFFF) == 112 => "Not enough disk space. Free some space or choose another SDK folder.",
        TaskCanceledException => "The operation timed out or was cancelled.",
        _ => ex.Message
    };
}
