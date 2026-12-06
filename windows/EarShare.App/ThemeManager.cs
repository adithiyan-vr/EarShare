using System.Windows;
using MediaColor = System.Windows.Media.Color;
using MediaSolidColorBrush = System.Windows.Media.SolidColorBrush;

namespace EarShare.App;

public static class ThemeManager
{
    public static void ApplyTheme(bool dark)
    {
        ResourceDictionary? res = System.Windows.Application.Current?.Resources;
        if (res is null) return;

        if (dark)
        {
            SetBrush(res, "BgBrush", "#0F1117");
            SetBrush(res, "SurfaceBrush", "#1A1D27");
            SetBrush(res, "SurfaceAltBrush", "#232838");
            SetBrush(res, "BorderBrushSubtle", "#2B3142");
            SetBrush(res, "TextBrush", "#F2F4F8");
            SetBrush(res, "TextMutedBrush", "#A7AEC1");
            SetBrush(res, "PrimaryBrush", "#7C98FF");
            SetBrush(res, "OnPrimaryBrush", "#0F1117");
            SetBrush(res, "SuccessBrush", "#3DD68C");
            SetBrush(res, "WarningBrush", "#FFC857");
            SetBrush(res, "DangerBrush", "#FF7A7A");
        }
        else
        {
            SetBrush(res, "BgBrush", "#F7F8FB");
            SetBrush(res, "SurfaceBrush", "#FFFFFF");
            SetBrush(res, "SurfaceAltBrush", "#EDF0F7");
            SetBrush(res, "BorderBrushSubtle", "#D7DCE8");
            SetBrush(res, "TextBrush", "#151823");
            SetBrush(res, "TextMutedBrush", "#545C70");
            SetBrush(res, "PrimaryBrush", "#3451C7");
            SetBrush(res, "OnPrimaryBrush", "#FFFFFF");
            SetBrush(res, "SuccessBrush", "#11663F");
            SetBrush(res, "WarningBrush", "#7A5200");
            SetBrush(res, "DangerBrush", "#B3261E");
        }
    }

    private static void SetBrush(ResourceDictionary res, string key, string hex)
    {
        var color = (MediaColor)System.Windows.Media.ColorConverter.ConvertFromString(hex);
        var brush = new MediaSolidColorBrush(color);
        brush.Freeze();
        res[key] = brush;
    }
}
