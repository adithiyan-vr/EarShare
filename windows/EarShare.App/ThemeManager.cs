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
            SetBrush(res, "BgBrush", "#090B10");
            SetBrush(res, "SurfaceBrush", "#D4141824");
            SetBrush(res, "SurfaceSolidBrush", "#141824");
            SetBrush(res, "SurfaceAltBrush", "#B81D2232");
            SetBrush(res, "SurfaceHoverBrush", "#CC262D42");
            SetBrush(res, "BorderBrushSubtle", "#24FFFFFF");
            SetBrush(res, "BorderBrushHairline", "#14FFFFFF");
            SetBrush(res, "TextBrush", "#F4F6FB");
            SetBrush(res, "TextMutedBrush", "#9BA3B8");
            SetBrush(res, "PrimaryBrush", "#7C98FF");
            SetBrush(res, "PrimarySoftBrush", "#286366F1");
            SetBrush(res, "OnPrimaryBrush", "#FFFFFF");
            SetBrush(res, "SuccessBrush", "#3DD68C");
            SetBrush(res, "SuccessSoftBrush", "#243DD68C");
            SetBrush(res, "WarningBrush", "#FFC857");
            SetBrush(res, "WarningSoftBrush", "#24FFC857");
            SetBrush(res, "DangerBrush", "#FF6B7A");
            SetBrush(res, "DangerSoftBrush", "#28FF6B7A");
        }
        else
        {
            SetBrush(res, "BgBrush", "#F3F6FC");
            SetBrush(res, "SurfaceBrush", "#E6FFFFFF");
            SetBrush(res, "SurfaceSolidBrush", "#FFFFFF");
            SetBrush(res, "SurfaceAltBrush", "#D9EDF1FA");
            SetBrush(res, "SurfaceHoverBrush", "#E6E2E9F7");
            SetBrush(res, "BorderBrushSubtle", "#240F172A");
            SetBrush(res, "BorderBrushHairline", "#140F172A");
            SetBrush(res, "TextBrush", "#121622");
            SetBrush(res, "TextMutedBrush", "#535D75");
            SetBrush(res, "PrimaryBrush", "#3B5BDB");
            SetBrush(res, "PrimarySoftBrush", "#1F3B5BDB");
            SetBrush(res, "OnPrimaryBrush", "#FFFFFF");
            SetBrush(res, "SuccessBrush", "#0F7A4A");
            SetBrush(res, "SuccessSoftBrush", "#1F11663F");
            SetBrush(res, "WarningBrush", "#8A5A00");
            SetBrush(res, "WarningSoftBrush", "#1FFFC857");
            SetBrush(res, "DangerBrush", "#C92A2A");
            SetBrush(res, "DangerSoftBrush", "#1FE03131");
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
