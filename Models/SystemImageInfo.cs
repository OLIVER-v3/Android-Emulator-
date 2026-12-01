using System.Text.RegularExpressions;
using Oliver.AndroidSimulator.Helpers;

namespace Oliver.AndroidSimulator.Models;

public sealed class SystemImageInfo : ObservableObject
{
    private static readonly Dictionary<int, string> Names = new()
    {
        [26] = "Android 8.0", [27] = "Android 8.1", [28] = "Android 9", [29] = "Android 10", [30] = "Android 11",
        [31] = "Android 12", [32] = "Android 12L", [33] = "Android 13", [34] = "Android 14", [35] = "Android 15", [36] = "Android 16"
    };
    private bool _installed;

    public string Id { get; init; } = "";
    public int? Api { get; init; }
    public string ApiRaw { get; init; } = "";
    public string Tag { get; init; } = "";
    public string Abi { get; init; } = "";
    public string Revision { get; init; } = "";
    public string Description { get; init; } = "";
    public bool IsExtension { get; init; }
    public bool IsInstalled { get => _installed; set { if (Set(ref _installed, value)) OnPropertyChanged(nameof(StatusText)); } }
    public bool IsPhoneCompatible => Abi == "x86_64" && Tag is "google_apis" or "google_apis_playstore" or "default";
    public string StatusText => IsInstalled ? "Installed" : "Not installed";
    public string AndroidName => Api is int a && Names.TryGetValue(a, out var n) ? n : (Api is int b ? $"Android (API {b})" : ApiRaw);
    public string TagDisplay => Tag switch { "google_apis" => "Google APIs", "google_apis_playstore" => "Google Play", "default" => "AOSP", _ => Tag };
    public string DisplayName => $"{AndroidName} (API {(Api?.ToString() ?? ApiRaw)}){(IsExtension ? " ext" : "")} · {TagDisplay} · {Abi}";
    public override string ToString() => DisplayName;

    public static SystemImageInfo FromId(string id, string desc = "", string rev = "", bool installed = false)
    {
        var p = id.Split(';');
        var apiRaw = p.Length > 1 ? p[1] : "";
        var m = Regex.Match(apiRaw, @"^android-(\d+)(-ext\d+)?$");
        return new SystemImageInfo
        {
            Id = id, ApiRaw = apiRaw.Replace("android-", ""), Tag = p.Length > 2 ? p[2] : "", Abi = p.Length > 3 ? p[3] : "",
            Api = m.Success ? int.Parse(m.Groups[1].Value) : null, IsExtension = m.Success && m.Groups[2].Success,
            Description = desc, Revision = rev, IsInstalled = installed
        };
    }
}
