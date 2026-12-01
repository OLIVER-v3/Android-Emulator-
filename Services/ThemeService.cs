using System.Windows;
using System.Windows.Media;

namespace Oliver.AndroidSimulator.Services;

public static class ThemeService
{
    public static readonly string[] Themes = { "Neon Blue + Purple", "Neon Purple + Blue", "Neon Cyan + Pink" };

    public static void Apply(string name)
    {
        var (a, b) = name switch
        {
            "Neon Purple + Blue" => ("#A855F7", "#00D4FF"),
            "Neon Cyan + Pink" => ("#22E5D2", "#FF3DB8"),
            _ => ("#00D4FF", "#A855F7")
        };
        var ca = (Color)ColorConverter.ConvertFromString(a);
        var cb = (Color)ColorConverter.ConvertFromString(b);
        var r = Application.Current.Resources;
        r["AccentBrush"] = new SolidColorBrush(ca);
        r["Accent2Brush"] = new SolidColorBrush(cb);
        r["AccentGradient"] = new LinearGradientBrush(ca, cb, 0) { StartPoint = new Point(0, 0), EndPoint = new Point(1, 1) };
    }
}
