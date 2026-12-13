using System.Windows;
using System.Windows.Media;

namespace IconicLauncher.Services;

public static class GameTheme
{
    private static readonly Dictionary<string, (string Gold, string Ice)> Palette = new()
    {
        ["AccentBrush"] = ("#D4AF37", "#69CCF0"),
        ["AccentSoftBrush"] = ("#EBCF6E", "#9FDFF7"),
        ["AccentDeepBrush"] = ("#9A7B1F", "#3D93B8"),
        ["HotBrush"] = ("#FFF4CE", "#D6F2FC"),
        ["HairlineBrush"] = ("#29D4AF37", "#2969CCF0"),
        ["AccentTintBrush"] = ("#1AD4AF37", "#1A69CCF0"),
        ["AccentRimBrush"] = ("#40D4AF37", "#4069CCF0")
    };

    public static void Apply(bool ice)
    {
        var app = Application.Current;
        if (app is null) return;
        foreach (var key in Palette.Keys)
        {
            var brush = new SolidColorBrush(Pick(key, ice));
            brush.Freeze();
            app.Resources[key] = brush;
        }
        var face = new LinearGradientBrush { StartPoint = new Point(0, 0), EndPoint = new Point(0, 1) };
        face.GradientStops.Add(new GradientStop(Pick("AccentSoftBrush", ice), 0));
        face.GradientStops.Add(new GradientStop(Pick("AccentBrush", ice), 0.55));
        face.GradientStops.Add(new GradientStop(Pick("AccentDeepBrush", ice), 1));
        face.Freeze();
        app.Resources["PlayFaceBrush"] = face;
    }

    private static Color Pick(string key, bool ice)
    {
        var colors = Palette[key];
        return (Color)ColorConverter.ConvertFromString(ice ? colors.Ice : colors.Gold);
    }
}
