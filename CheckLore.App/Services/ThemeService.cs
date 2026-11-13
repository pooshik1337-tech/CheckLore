using System;
using System.Collections.Generic;
using System.Linq;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;
using Avalonia.Styling;

namespace CheckLore.App.Services;

public sealed record ThemePalette(
    string Key,
    string Name,
    bool IsDark,
    string Bg,
    string Panel,
    string Panel2,
    string Panel3,
    string Border,
    string BorderSoft,
    string Text,
    string TextDim,
    string TextFaint,
    string Accent,
    string AccentDim,
    string BoardBg,
    string BoardGrid,
    string NoteBg,
    string NoteBd,
    string ParBg,
    string ParBd,
    string TomeBg,
    string TomeBd,
    string LinkBg,
    string LinkBd,
    string ImgBg)
{
    public string DisplayName => Loc.ThemeName(Key);
}

public static class ThemeService
{
    public static event Action? ThemeChanged;
    public static IReadOnlyList<ThemePalette> All { get; } = new[]
    {
        new ThemePalette("dark", "Тёмная", true,
            "#323232", "#2b2b2b", "#252525", "#1e1e1e", "#1a1a1a", "#3a3a3a",
            "#d6d6d6", "#8a8a8a", "#5c5c5c", "#4c8dff", "#2a4d8f",
            "#404040", "#484848",
            "#4a4433", "#6a6148", "#354450", "#4a5f70", "#403652", "#5a4b75",
            "#2d4348", "#405b62", "#363636"),

        new ThemePalette("light", "Светлая", false,
            "#e6e6e6", "#f2f2f2", "#e0e0e0", "#d0d0d0", "#b8b8b8", "#c8c8c8",
            "#202020", "#606060", "#909090", "#2a6df4", "#8aa9ee",
            "#f5f5f5", "#e0e0e0",
            "#fef4c8", "#d4c470", "#dce8f8", "#98bce4", "#eaddff", "#bca0e8",
            "#d4eef4", "#7cbcc8", "#fafafa"),

        new ThemePalette("sepia", "Сепия", false,
            "#ded4c2", "#d2c5b0", "#c6b8a2", "#b8a890", "#a89880", "#b8a890",
            "#3a2e22", "#6e5e4a", "#96846e", "#b87333", "#c8904d",
            "#eae0d0", "#d4c9b5",
            "#f6ecd2", "#d0bd88", "#d4e0dc", "#9cbab4", "#e0d2ee", "#b49cd0",
            "#d2e8ea", "#94c0c4", "#dcd0be"),

        new ThemePalette("nord", "Север", true,
            "#2e3440", "#3b4252", "#434c5e", "#4c566a", "#212730", "#4c566a",
            "#eceff4", "#d8dee9", "#81a1c1", "#88c0d0", "#5e81ac",
            "#2e3440", "#3b4252",
            "#434c5e", "#5e81ac", "#3b4252", "#4c566a", "#434c5e", "#b48ead",
            "#3b4252", "#8fbcbb", "#3b4252"),

        new ThemePalette("midnight", "Полночь", true,
            "#0f172a", "#1e293b", "#334155", "#475569", "#020617", "#334155",
            "#f8fafc", "#cbd5e1", "#64748b", "#38bdf8", "#0284c7",
            "#0f172a", "#1e293b",
            "#1e293b", "#38bdf8", "#1e293b", "#475569", "#1e293b", "#818cf8",
            "#1e293b", "#2dd4bf", "#1e293b"),

        new ThemePalette("dracula", "Дракула", true,
            "#282a36", "#21222c", "#343746", "#44475a", "#191a21", "#44475a",
            "#f8f8f2", "#6272a4", "#44475a", "#bd93f9", "#8be9fd",
            "#282a36", "#343746",
            "#44475a", "#bd93f9", "#343746", "#6272a4", "#343746", "#ff79c6",
            "#343746", "#8be9fd", "#21222c"),

        new ThemePalette("solarized", "Соляризованная", true,
            "#002b36", "#073642", "#073642", "#586e75", "#001f27", "#586e75",
            "#9fb8b8", "#93a1a1", "#7a9199", "#268bd2", "#2a7abf",
            "#002b36", "#073642",
            "#073642", "#5c5520", "#073642", "#1f5c56", "#073642", "#3f3f70",
            "#073642", "#1a5f8f", "#002b36"),

        new ThemePalette("gruvbox", "Грувбокс", true,
            "#282828", "#1d2021", "#32302f", "#3c3836", "#1d2021", "#504945",
            "#ebdbb2", "#d5c4a1", "#928374", "#d79921", "#689d6a",
            "#282828", "#3c3836",
            "#3c3836", "#d79921", "#32302f", "#83a598", "#3c3836", "#d3869b",
            "#32302f", "#8ec07c", "#1d2021"),

        new ThemePalette("rosepine", "Розовая сосна", true,
            "#191724", "#1f1d2e", "#26233a", "#6e6a86", "#191724", "#403d52",
            "#e0def4", "#908caa", "#6e6a86", "#c4a7e7", "#eb6f92",
            "#191724", "#1f1d2e",
            "#26233a", "#c4a7e7", "#1f1d2e", "#3e8fb0", "#26233a", "#ebbcba",
            "#1f1d2e", "#9ccfd8", "#1f1d2e"),


        new ThemePalette("liquid-glass", "Жидкое стекло", false,
            "#E8F2FA", "#CCF7FAFD", "#C0ECF2F8", "#99B8CCE0", "#88A8C0D8", "#99C8D8E8",
            "#1A2533", "#3A4A5A", "#5A7088", "#007AFF", "#0055CC",
            "#DDECF6", "#C8DBEA",
            "#CCFFF8E6", "#CCE8D48A", "#CCE8F2FF", "#CC8AB8E8", "#CCF0E8FF", "#CCC4A8E8",
            "#CCE6F8FA", "#CC8AC8D0", "#B8F0F4F8"),
        new ThemePalette("catppuccin", "Кофе с молоком", false,
            "#e8d5c4", "#d9c3ae", "#c9b19a", "#b89f87", "#a08870", "#b89f87",
            "#2e1f17", "#5e4538", "#8a7060", "#8b5a3c", "#b07a55",
            "#dcc4ad", "#c9b09a",
            "#f2e3d5", "#b08b6e", "#d9c5b0", "#9c8068", "#c9b39c", "#7d5e48",
            "#eddccd", "#8b5a3c", "#efe0d2"),
    };

    public static string CurrentKey { get; private set; } = "dark";

    public static ThemePalette? Find(string? key) =>
        All.FirstOrDefault(t => string.Equals(t.Key, key, StringComparison.OrdinalIgnoreCase));

    public static int GlassOpacityPercent { get; private set; } = 72;

    public static void Apply(string? key, int glassOpacityPercent = -1)
    {
        if (glassOpacityPercent >= 0) GlassOpacityPercent = Math.Clamp(glassOpacityPercent, 20, 100);
        var palette = Find(key) ?? All[0];
        CurrentKey = palette.Key;

        var app = Application.Current;
        if (app is null) return;

        app.RequestedThemeVariant = palette.IsDark ? ThemeVariant.Dark : ThemeVariant.Light;

        Set(app, "AppBg", palette.Bg);
        Set(app, "AppPanel", palette.Panel);
        Set(app, "AppPanel2", palette.Panel2);
        Set(app, "AppPanel3", palette.Panel3);
        Set(app, "AppBorder", palette.Border);
        Set(app, "AppBorderSoft", palette.BorderSoft);
        Set(app, "AppText", palette.Text);
        Set(app, "AppTextDim", palette.TextDim);
        Set(app, "AppTextFaint", palette.TextFaint);
        Set(app, "AppAccent", palette.Accent);
        Set(app, "AppAccentDim", palette.AccentDim);
        Set(app, "AppBoardBg", palette.BoardBg);
        Set(app, "AppBoardGrid", palette.BoardGrid);
        Set(app, "AppNoteBg", palette.NoteBg);
        Set(app, "AppNoteBd", palette.NoteBd);
        Set(app, "AppParBg", palette.ParBg);
        Set(app, "AppParBd", palette.ParBd);
        Set(app, "AppTomeBg", palette.TomeBg);
        Set(app, "AppTomeBd", palette.TomeBd);
        Set(app, "AppLinkBg", palette.LinkBg);
        Set(app, "AppLinkBd", palette.LinkBd);
        Set(app, "AppImgBg", palette.ImgBg);

        // Привязка акцента Fluent к теме (слайдеры, выделение, чекбоксы)
        try
        {
            var accent = Color.Parse(palette.Accent);
            var ab = new SolidColorBrush(accent);
            app.Resources["SystemAccentColor"] = accent;
            app.Resources["SystemAccentColorDark1"] = accent;
            app.Resources["SystemAccentColorDark2"] = accent;
            app.Resources["SystemAccentColorDark3"] = accent;
            app.Resources["SystemAccentColorLight1"] = accent;
            app.Resources["SystemAccentColorLight2"] = accent;
            app.Resources["SystemAccentColorLight3"] = accent;
            foreach (var k in new[]{
                "SystemControlHighlightAccentBrush","SystemControlHighlightAltAccentBrush",
                "SystemControlForegroundAccentBrush",
                "SliderTrackValueFill","SliderTrackValueFillPointerOver","SliderTrackValueFillPressed",
                "SliderThumbBackground","SliderThumbBackgroundPointerOver","SliderThumbBackgroundPressed",
                "SystemControlHighlightListAccentLowBrush","SystemControlHighlightListAccentMediumBrush","SystemControlHighlightListAccentHighBrush",
                "CheckBoxCheckBackgroundFillChecked","CheckBoxCheckBackgroundFillCheckedPointerOver","CheckBoxCheckBackgroundFillCheckedPressed",
                "ToggleSwitchFillOn","ToggleSwitchFillOnPointerOver","ToggleSwitchFillOnPressed"
            })
                app.Resources[k] = ab;
            app.Resources["SystemControlForegroundBaseHighBrush"] = new SolidColorBrush(Color.Parse(palette.Text));
            app.Resources["SystemControlForegroundBaseMediumBrush"] = new SolidColorBrush(Color.Parse(palette.TextDim));

            ApplyGlassResources(app, palette, GlassOpacityPercent);

            // window transparency + glass handled in ApplyGlassResources
        }
        catch { }
        try { ThemeChanged?.Invoke(); } catch { }
    }

    private static void Set(Application app, string key, string hex)
    {
        app.Resources[key] = new SolidColorBrush(Color.Parse(hex));
    }


    public static void ApplyGlassOpacity(int percent)
    {
        GlassOpacityPercent = Math.Clamp(percent, 20, 100);
        var app = Application.Current;
        if (app is null) return;
        var palette = Find(CurrentKey) ?? All[0];
        ApplyGlassResources(app, palette, GlassOpacityPercent);
        try { ThemeChanged?.Invoke(); } catch { }
    }

    private static void ApplyGlassResources(Application app, ThemePalette palette, int opacityPercent)
    {
        bool enabled = palette.Key == "liquid-glass";
        double op = Math.Clamp(opacityPercent, 20, 100) / 100.0;
        bool dark = palette.IsDark;
        app.Resources["GlassEnabled"] = enabled;
        app.Resources["GlassBackdropOpacity"] = enabled ? op : 1.0;
        app.Resources["GlassBlurRadius"] = enabled ? 30.0 : 0.0;
        app.Resources["GlassVibrancy"] = enabled ? (dark ? 0.55 : 0.42) : 0.0;
        app.Resources["GlassSaturation"] = enabled ? (dark ? 1.18 : 1.10) : 1.0;
        app.Resources["GlassBrightness"] = enabled ? (dark ? 0.03 : 0.07) : 0.0;
        app.Resources["GlassContrast"] = enabled ? 1.03 : 1.0;
        app.Resources["GlassRefractionAmount"] = enabled ? 0.22 : 0.0;
        app.Resources["GlassRefractionHeight"] = enabled ? 22.0 : 0.0;
        app.Resources["GlassChromaticAberration"] = enabled;
        app.Resources["GlassDepthEffect"] = enabled;
        app.Resources["GlassHighlightEnabled"] = enabled;
        app.Resources["GlassHighlightOpacity"] = enabled ? (dark ? 0.40 : 0.26) : 0.0;
        app.Resources["GlassHighlightWidth"] = 1.0;
        app.Resources["GlassHighlightBlurRadius"] = 8.0;
        app.Resources["GlassInnerShadowEnabled"] = enabled;
        app.Resources["GlassInnerShadowOpacity"] = enabled ? (dark ? 0.28 : 0.12) : 0.0;
        app.Resources["GlassInnerShadowRadius"] = 12.0;

        Color tint, surface, shadow, edge, innerShadow;
        if (dark)
        {
            tint = Color.Parse("#141824"); surface = Color.Parse("#283040");
            shadow = Color.Parse("#66000000"); edge = Color.Parse("#55FFFFFF"); innerShadow = Color.Parse("#44000000");
        }
        else
        {
            tint = Color.Parse("#F4F7FB"); surface = Color.Parse("#FFFFFF");
            shadow = Color.Parse("#33000000"); edge = Color.Parse("#55000000"); innerShadow = Color.Parse("#22000000");
        }
        byte ta = enabled ? (byte)Math.Clamp((int)(150 * op + 60), 70, 235) : (byte)255;
        byte sa = enabled ? (byte)Math.Clamp((int)(110 * op + 40), 45, 210) : (byte)255;
        app.Resources["GlassTintColor"] = Color.FromArgb(ta, tint.R, tint.G, tint.B);
        app.Resources["GlassSurfaceColor"] = Color.FromArgb(sa, surface.R, surface.G, surface.B);
        app.Resources["GlassShadowColor"] = shadow;
        app.Resources["GlassEdgeColor"] = edge;
        app.Resources["GlassInnerShadowColor"] = innerShadow;

        if (app.ApplicationLifetime is Avalonia.Controls.ApplicationLifetimes.IClassicDesktopStyleApplicationLifetime desktop)
        {
            foreach (var w in desktop.Windows)
            {
                try
                {
                    if (enabled)
                    {
                        // Не используем Transparent — иначе рабочая область/дно окна просвечивает до рабочего стола.
                        // Стекло даётся пер-контрольными AcrylicSurface; "пол" (доска/канбан) остаётся непрозрачным.
                        w.TransparencyLevelHint = new[] { WindowTransparencyLevel.AcrylicBlur, WindowTransparencyLevel.Blur, WindowTransparencyLevel.None };
                        w.Background = new SolidColorBrush(Color.Parse(palette.Bg));
                    }
                    else
                    {
                        w.TransparencyLevelHint = new[] { WindowTransparencyLevel.None };
                        w.Background = new SolidColorBrush(Color.Parse(palette.Bg));
                    }
                }
                catch { }
            }
        }
    }

    public static void ApplyFontSize(int size)
    {
        size = Math.Clamp(size, 11, 22);
        var app = Application.Current;
        if (app is null) return;

        var b = (double)size;
        app.Resources["AppUiFontSize"] = b;
        // относительная шкала UI (база = 14)
        app.Resources["AppUiFontSizeXS"] = Math.Max(8, b - 4);
        app.Resources["AppUiFontSizeS"] = Math.Max(9, b - 3);
        app.Resources["AppUiFontSizeSM"] = Math.Max(10, b - 2);
        app.Resources["AppUiFontSizeM"] = Math.Max(10, b - 1);
        app.Resources["AppUiFontSizeL"] = b + 1;
        app.Resources["AppUiFontSizeXL"] = b + 2;
        app.Resources["AppUiFontSizeXXL"] = b + 4;
        app.Resources["AppUiFontSizeTitle"] = b + 3;
        app.Resources["AppUiFontSizeHero"] = b + 12;
        app.Resources["AppUiFontSizeIcon"] = b + 30;

        if (app.ApplicationLifetime is Avalonia.Controls.ApplicationLifetimes.IClassicDesktopStyleApplicationLifetime desktop)
        {
            // включает главное окно, даже если вызвано до/во время показа
            try { if (desktop.MainWindow != null) desktop.MainWindow.FontSize = b; } catch { }
            foreach (var w in desktop.Windows)
                try { w.FontSize = b; } catch { }
        }
    }

    public static double GetUiFont(string key, double fallback = 14)
    {
        if (Application.Current?.Resources.TryGetValue(key, out var v) == true && v is double d) return d;
        return fallback;
    }
}
