using System.Windows;
using MediaBrush = System.Windows.Media.Brush;
using MediaColor = System.Windows.Media.Color;
using MediaGradientStop = System.Windows.Media.GradientStop;
using MediaLinearGradientBrush = System.Windows.Media.LinearGradientBrush;
using MediaRadialGradientBrush = System.Windows.Media.RadialGradientBrush;
using MediaSolidColorBrush = System.Windows.Media.SolidColorBrush;

namespace EarShare.App;

public sealed record ThemePaletteDefinition(
    string Id,
    string Name,
    string ModeLabel,
    bool IsDark,
    string Bg,
    string Surface,
    string SurfaceSolid,
    string SurfaceAlt,
    string SurfaceHover,
    string BorderSubtle,
    string BorderHairline,
    string Text,
    string TextMuted,
    string Primary,
    string PrimarySoft,
    string OnPrimary,
    string Success,
    string SuccessSoft,
    string Warning,
    string WarningSoft,
    string Danger,
    string DangerSoft,
    string GridDot,
    string CtaStart,
    string CtaMid,
    string CtaEnd,
    string Orb1,
    string Orb2,
    string Orb3);

public static class ThemeManager
{
    public const string DefaultPaletteId = "obsidian-indigo";

    public static IReadOnlyList<ThemePaletteDefinition> Palettes { get; } =
    [
        new(
            Id: "obsidian-indigo",
            Name: "Obsidian Indigo",
            ModeLabel: "Dark",
            IsDark: true,
            Bg: "#090B10",
            Surface: "#D4141824",
            SurfaceSolid: "#141824",
            SurfaceAlt: "#B81D2232",
            SurfaceHover: "#CC262D42",
            BorderSubtle: "#24FFFFFF",
            BorderHairline: "#14FFFFFF",
            Text: "#F4F6FB",
            TextMuted: "#9BA3B8",
            Primary: "#7C98FF",
            PrimarySoft: "#286366F1",
            OnPrimary: "#FFFFFF",
            Success: "#3DD68C",
            SuccessSoft: "#243DD68C",
            Warning: "#FFC857",
            WarningSoft: "#24FFC857",
            Danger: "#FF6B7A",
            DangerSoft: "#28FF6B7A",
            GridDot: "#18FFFFFF",
            CtaStart: "#6366F1",
            CtaMid: "#3B82F6",
            CtaEnd: "#0EA5E9",
            Orb1: "#6366F1",
            Orb2: "#06B6D4",
            Orb3: "#8B5CF6"),

        new(
            Id: "midnight-emerald",
            Name: "Midnight Emerald",
            ModeLabel: "Dark",
            IsDark: true,
            Bg: "#070D0B",
            Surface: "#D40E1A16",
            SurfaceSolid: "#0E1A16",
            SurfaceAlt: "#B8152620",
            SurfaceHover: "#CC1B322A",
            BorderSubtle: "#24FFFFFF",
            BorderHairline: "#14FFFFFF",
            Text: "#EFFAF5",
            TextMuted: "#94B3A6",
            Primary: "#34D399",
            PrimarySoft: "#2810B981",
            OnPrimary: "#062219",
            Success: "#3DD68C",
            SuccessSoft: "#243DD68C",
            Warning: "#FBBF24",
            WarningSoft: "#24FBBF24",
            Danger: "#FB7185",
            DangerSoft: "#28FB7185",
            GridDot: "#18A7F3D0",
            CtaStart: "#059669",
            CtaMid: "#10B981",
            CtaEnd: "#14B8A6",
            Orb1: "#10B981",
            Orb2: "#14B8A6",
            Orb3: "#34D399"),

        new(
            Id: "crimson-ember",
            Name: "Crimson Ember",
            ModeLabel: "Dark",
            IsDark: true,
            Bg: "#0E080B",
            Surface: "#D41A1015",
            SurfaceSolid: "#1A1015",
            SurfaceAlt: "#B826161D",
            SurfaceHover: "#CC331E27",
            BorderSubtle: "#24FFFFFF",
            BorderHairline: "#14FFFFFF",
            Text: "#FDF2F5",
            TextMuted: "#BCA0AB",
            Primary: "#FB7185",
            PrimarySoft: "#28F43F5E",
            OnPrimary: "#FFFFFF",
            Success: "#3DD68C",
            SuccessSoft: "#243DD68C",
            Warning: "#FBBF24",
            WarningSoft: "#24FBBF24",
            Danger: "#FF6B7A",
            DangerSoft: "#28FF6B7A",
            GridDot: "#16FDA4AF",
            CtaStart: "#E11D48",
            CtaMid: "#F43F5E",
            CtaEnd: "#F59E0B",
            Orb1: "#F43F5E",
            Orb2: "#F59E0B",
            Orb3: "#EC4899"),

        new(
            Id: "cyber-violet",
            Name: "Cyber Violet",
            ModeLabel: "Dark",
            IsDark: true,
            Bg: "#0A0814",
            Surface: "#D4141026",
            SurfaceSolid: "#141026",
            SurfaceAlt: "#B81E1838",
            SurfaceHover: "#CC28204A",
            BorderSubtle: "#24FFFFFF",
            BorderHairline: "#14FFFFFF",
            Text: "#F5F3FF",
            TextMuted: "#A99EC9",
            Primary: "#C084FC",
            PrimarySoft: "#28A855F7",
            OnPrimary: "#FFFFFF",
            Success: "#2DD4BF",
            SuccessSoft: "#242DD4BF",
            Warning: "#FBBF24",
            WarningSoft: "#24FBBF24",
            Danger: "#FB7185",
            DangerSoft: "#28FB7185",
            GridDot: "#18C4B5FD",
            CtaStart: "#9333EA",
            CtaMid: "#A855F7",
            CtaEnd: "#22D3EE",
            Orb1: "#A855F7",
            Orb2: "#22D3EE",
            Orb3: "#E879F9"),

        new(
            Id: "nordic-slate",
            Name: "Nordic Slate",
            ModeLabel: "Dark",
            IsDark: true,
            Bg: "#0B1018",
            Surface: "#D4131C29",
            SurfaceSolid: "#131C29",
            SurfaceAlt: "#B81B2738",
            SurfaceHover: "#CC243449",
            BorderSubtle: "#24FFFFFF",
            BorderHairline: "#14FFFFFF",
            Text: "#F0F7FF",
            TextMuted: "#95A9C4",
            Primary: "#38BDF8",
            PrimarySoft: "#2838BDF8",
            OnPrimary: "#071826",
            Success: "#2DD4BF",
            SuccessSoft: "#242DD4BF",
            Warning: "#FBBF24",
            WarningSoft: "#24FBBF24",
            Danger: "#FF6B7A",
            DangerSoft: "#28FF6B7A",
            GridDot: "#16BAE6FD",
            CtaStart: "#0284C7",
            CtaMid: "#38BDF8",
            CtaEnd: "#818CF8",
            Orb1: "#38BDF8",
            Orb2: "#2DD4BF",
            Orb3: "#818CF8"),

        new(
            Id: "cloud-daylight",
            Name: "Cloud Daylight",
            ModeLabel: "Light",
            IsDark: false,
            Bg: "#F3F6FC",
            Surface: "#E8FFFFFF",
            SurfaceSolid: "#FFFFFF",
            SurfaceAlt: "#D9EDF1FA",
            SurfaceHover: "#E6E2E9F7",
            BorderSubtle: "#240F172A",
            BorderHairline: "#140F172A",
            Text: "#121622",
            TextMuted: "#535D75",
            Primary: "#3B5BDB",
            PrimarySoft: "#1F3B5BDB",
            OnPrimary: "#FFFFFF",
            Success: "#0F7A4A",
            SuccessSoft: "#1F11663F",
            Warning: "#8A5A00",
            WarningSoft: "#1FFFC857",
            Danger: "#C92A2A",
            DangerSoft: "#1FE03131",
            GridDot: "#160F172A",
            CtaStart: "#4F46E5",
            CtaMid: "#3B5BDB",
            CtaEnd: "#0284C7",
            Orb1: "#818CF8",
            Orb2: "#38BDF8",
            Orb3: "#A78BFA"),
    ];

    public static ThemePaletteDefinition GetPalette(string? id)
        => Palettes.FirstOrDefault(p => string.Equals(p.Id, id, StringComparison.OrdinalIgnoreCase)) ?? Palettes[0];

    public static ThemePaletteDefinition ApplyTheme(string? paletteId)
    {
        ThemePaletteDefinition p = GetPalette(paletteId);
        ResourceDictionary? res = System.Windows.Application.Current?.Resources;
        if (res is null) return p;

        SetBrush(res, "BgBrush", p.Bg);
        SetBrush(res, "SurfaceBrush", p.Surface);
        SetBrush(res, "SurfaceSolidBrush", p.SurfaceSolid);
        SetBrush(res, "SurfaceAltBrush", p.SurfaceAlt);
        SetBrush(res, "SurfaceHoverBrush", p.SurfaceHover);
        SetBrush(res, "BorderBrushSubtle", p.BorderSubtle);
        SetBrush(res, "BorderBrushHairline", p.BorderHairline);
        SetBrush(res, "TextBrush", p.Text);
        SetBrush(res, "TextMutedBrush", p.TextMuted);
        SetBrush(res, "PrimaryBrush", p.Primary);
        SetBrush(res, "PrimarySoftBrush", p.PrimarySoft);
        SetBrush(res, "OnPrimaryBrush", p.OnPrimary);
        SetBrush(res, "SuccessBrush", p.Success);
        SetBrush(res, "SuccessSoftBrush", p.SuccessSoft);
        SetBrush(res, "WarningBrush", p.Warning);
        SetBrush(res, "WarningSoftBrush", p.WarningSoft);
        SetBrush(res, "DangerBrush", p.Danger);
        SetBrush(res, "DangerSoftBrush", p.DangerSoft);
        SetBrush(res, "GridDotColorBrush", p.GridDot);

        SetLinearGradient(res, "PrimaryCtaGradient", p.CtaStart, p.CtaMid, p.CtaEnd);
        SetAuroraOrb(res, "AuroraOrb1Brush", p.Orb1);
        SetAuroraOrb(res, "AuroraOrb2Brush", p.Orb2);
        SetAuroraOrb(res, "AuroraOrb3Brush", p.Orb3);

        return p;
    }

    private static void SetBrush(ResourceDictionary res, string key, string hex)
    {
        var color = (MediaColor)System.Windows.Media.ColorConverter.ConvertFromString(hex);
        var brush = new MediaSolidColorBrush(color);
        brush.Freeze();
        res[key] = brush;
    }

    private static void SetLinearGradient(ResourceDictionary res, string key, string c0, string c1, string c2)
    {
        var grad = new MediaLinearGradientBrush
        {
            StartPoint = new System.Windows.Point(0, 0),
            EndPoint = new System.Windows.Point(1, 0)
        };
        grad.GradientStops.Add(new MediaGradientStop(ParseColor(c0), 0.0));
        grad.GradientStops.Add(new MediaGradientStop(ParseColor(c1), 0.55));
        grad.GradientStops.Add(new MediaGradientStop(ParseColor(c2), 1.0));
        grad.Freeze();
        res[key] = grad;
    }

    private static void SetAuroraOrb(ResourceDictionary res, string key, string hex)
    {
        MediaColor baseCol = ParseColor(hex);
        MediaColor midCol = MediaColor.FromArgb(0x22, baseCol.R, baseCol.G, baseCol.B);
        MediaColor edgeCol = MediaColor.FromArgb(0x00, baseCol.R, baseCol.G, baseCol.B);

        var radial = new MediaRadialGradientBrush();
        radial.GradientStops.Add(new MediaGradientStop(baseCol, 0.0));
        radial.GradientStops.Add(new MediaGradientStop(midCol, 0.45));
        radial.GradientStops.Add(new MediaGradientStop(edgeCol, 1.0));
        radial.Freeze();
        res[key] = radial;
    }

    public static MediaBrush CreateFrozenBrush(string hex)
    {
        var brush = new MediaSolidColorBrush(ParseColor(hex));
        brush.Freeze();
        return brush;
    }

    private static MediaColor ParseColor(string hex)
        => (MediaColor)System.Windows.Media.ColorConverter.ConvertFromString(hex);
}
