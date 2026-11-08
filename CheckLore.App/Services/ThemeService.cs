using System;
using System.Collections.Generic;
using System.Linq;
using Avalonia;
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
    string ImgBg);

public static class ThemeService
{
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
            "#93a1a1", "#839496", "#657b83", "#268bd2", "#1a5f8f",
            "#002b36", "#073642",
            "#073642", "#7a6a1a", "#073642", "#1f6f68", "#073642", "#4f4f8a",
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
            "#e8f0f8", "#f5f8fc", "#edf2f8", "#d8e4f0", "#c8d8e8", "#d0dce8",
            "#1a2533", "#4a5a6a", "#7a8a9a", "#007aff", "#0055cc",
            "#eef4fa", "#d8e4f0",
            "#fff8e6", "#e8d48a", "#e8f2ff", "#8ab8e8", "#f0e8ff", "#c4a8e8",
            "#e6f8fa", "#8ac8d0", "#f0f4f8"),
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

    public static void Apply(string? key)
    {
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
        }
        catch { }
    }

    private static void Set(Application app, string key, string hex)
    {
        app.Resources[key] = new SolidColorBrush(Color.Parse(hex));
    }

    public static void ApplyFontSize(int size)
    {
        size = Math.Clamp(size, 11, 22);
        var app = Application.Current;
        if (app is null) return;
        app.Resources["AppUiFontSize"] = (double)size;
        if (app.ApplicationLifetime is Avalonia.Controls.ApplicationLifetimes.IClassicDesktopStyleApplicationLifetime desktop)
        {
            foreach (var w in desktop.Windows)
                try { w.FontSize = size; } catch { }
        }
    }
}
