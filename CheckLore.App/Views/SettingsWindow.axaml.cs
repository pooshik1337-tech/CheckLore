using System;
using System.Globalization;
using System.Linq;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Layout;
using Avalonia.Media;
using CheckLore.App.Services;
using CheckLore.Core.Models;

namespace CheckLore.App.Views;

public partial class SettingsWindow : Window
{
    private static readonly string[] PaletteColors =
    {
        "#ffffff","#c0c0c0","#808080","#404040","#000000",
        "#ff6b6b","#ef4444","#dc2626","#b91c1c","#7f1d1d",
        "#f97316","#ea580c","#c2410c","#fb923c","#fdba74",
        "#f59e0b","#eab308","#facc15","#fde047","#fef08a",
        "#22c55e","#16a34a","#15803d","#4ade80","#86efac",
        "#14b8a6","#0d9488","#2dd4bf","#5eead4","#99f6e4",
        "#3b82f6","#2563eb","#1d4ed8","#4c8dff","#60a5fa",
        "#8b5cf6","#7c3aed","#6d28d9","#a78bfa","#c4b5fd",
        "#ec4899","#db2777","#be185d","#f472b6","#f9a8d4",
        "#06b6d4","#0891b2","#22d3ee","#67e8f9","#a5f3fc",
    };

    public AppSettings ResultSettings { get; }
    private string _linkColor = "#4c8dff";

    public SettingsWindow() : this(new AppSettings()) { }

    public SettingsWindow(AppSettings settings)
    {
        ResultSettings = settings.Clone();
        InitializeComponent();

        var themeBox = this.FindControl<ComboBox>("ThemeBox")!;
        var languageBox = this.FindControl<ComboBox>("LanguageBox")!;
        var welcomeBox = this.FindControl<ComboBox>("WelcomeBox")!;
        var fontSizeBox = this.FindControl<ComboBox>("FontSizeBox")!;
        var autosaveBox = this.FindControl<NumericUpDown>("AutosaveBox")!;
        var backupBox = this.FindControl<NumericUpDown>("BackupBox")!;
        var opacitySlider = this.FindControl<Slider>("OpacitySlider")!;
        var closeActionBox = this.FindControl<ComboBox>("CloseActionBox")!;
        var autostartBox = this.FindControl<ComboBox>("AutostartBox")!;

        themeBox.ItemsSource = ThemeService.All;
        themeBox.SelectedItem = ThemeService.Find(ResultSettings.Theme) ?? ThemeService.All[0];

        languageBox.SelectedIndex = ResultSettings.Language == "en" ? 1 : 0;
        welcomeBox.SelectedIndex = ResultSettings.WelcomeScreen == "last" ? 1 : 0;
        SelectByTag(fontSizeBox, (ResultSettings.UiFontSize <= 0 ? 14 : ResultSettings.UiFontSize).ToString());
        autosaveBox.Value = ResultSettings.AutosaveTomeMinutes;
        backupBox.Value = ResultSettings.BackupTomeMinutes;
        opacitySlider.Value = Math.Clamp(ResultSettings.DefaultCardOpacity <= 0 ? 85 : ResultSettings.DefaultCardOpacity, 10, 100);
        UpdateOpacityLabel();
        opacitySlider.PropertyChanged += (_, e) => { if (e.Property.Name == "Value") UpdateOpacityLabel(); };

        _linkColor = string.IsNullOrWhiteSpace(ResultSettings.LinkColor) ? "#4c8dff" : ResultSettings.LinkColor;
        BuildPalette();
        ApplyLinkColor(_linkColor, updateHex: true);

        var hexBox = this.FindControl<TextBox>("LinkColorHexBox");
        if (hexBox != null)
        {
            hexBox.LostFocus += (_, _) => ApplyLinkColor(hexBox.Text?.Trim() ?? _linkColor, updateHex: true);
            hexBox.KeyDown += (_, e) =>
            {
                if (e.Key == Key.Enter) { ApplyLinkColor(hexBox.Text?.Trim() ?? _linkColor, updateHex: true); e.Handled = true; }
            };
        }

        SelectByTag(closeActionBox, ResultSettings.CloseAction ?? "close");
        SelectByTag(autostartBox, ResultSettings.AutostartMode ?? "no");

        ShowSection("appearance");
    }

    private void BuildPalette()
    {
        var panel = this.FindControl<WrapPanel>("ColorPalette");
        if (panel == null) return;
        panel.Children.Clear();
        foreach (var hex in PaletteColors)
        {
            Color c;
            try { c = Color.Parse(hex); } catch { continue; }
            var sw = new Border
            {
                Width = 22, Height = 22,
                Margin = new Avalonia.Thickness(2),
                CornerRadius = new Avalonia.CornerRadius(3),
                Background = new SolidColorBrush(c),
                BorderBrush = new SolidColorBrush(Color.FromArgb(80, 255, 255, 255)),
                BorderThickness = new Avalonia.Thickness(1),
                Cursor = new Cursor(StandardCursorType.Hand),
                Tag = hex
            };
            sw.PointerPressed += (_, e) => { if (e.GetCurrentPoint(sw).Properties.IsLeftButtonPressed) ApplyLinkColor(hex, updateHex: true); };
            panel.Children.Add(sw);
        }
    }

    private void ApplyLinkColor(string color, bool updateHex)
    {
        color = (color ?? "").Trim();
        if (string.IsNullOrWhiteSpace(color)) color = "#4c8dff";
        if (!color.StartsWith("#", StringComparison.Ordinal) && color.Length is 6 or 8) color = "#" + color;
        try
        {
            var c = Color.Parse(color);
            _linkColor = color;
            var swatch = this.FindControl<Border>("LinkColorSwatch");
            if (swatch != null) swatch.Background = new SolidColorBrush(c);
            var text = this.FindControl<TextBlock>("LinkColorText");
            if (text != null) text.Text = color;
            if (updateHex)
            {
                var hex = this.FindControl<TextBox>("LinkColorHexBox");
                if (hex != null && !string.Equals(hex.Text, color, StringComparison.OrdinalIgnoreCase))
                    hex.Text = color;
            }
        }
        catch { /* keep previous */ }
    }

    private void UpdateOpacityLabel()
    {
        var slider = this.FindControl<Slider>("OpacitySlider");
        var label = this.FindControl<TextBlock>("OpacityLabel");
        if (slider != null && label != null)
            label.Text = $"{(int)Math.Round(slider.Value)}%";
    }

    private void OnNavChanged(object? sender, SelectionChangedEventArgs e)
    {
        if (NavList?.SelectedItem is ListBoxItem item && item.Tag is string tag)
            ShowSection(tag);
    }

    private void ShowSection(string tag)
    {
        if (SecAppearance != null) SecAppearance.IsVisible = tag == "appearance";
        if (SecCards != null) SecCards.IsVisible = tag == "cards";
        if (SecTomes != null) SecTomes.IsVisible = tag == "tomes";
        if (SecSystem != null) SecSystem.IsVisible = tag == "system";
    }

    private static void SelectByTag(ComboBox box, string tag)
    {
        foreach (var item in box.Items.OfType<ComboBoxItem>())
        {
            if (string.Equals(item.Tag as string, tag, StringComparison.OrdinalIgnoreCase))
            { box.SelectedItem = item; return; }
        }
        if (box.ItemCount > 0) box.SelectedIndex = 0;
    }

    private void OnCancel(object? sender, RoutedEventArgs e) => Close(false);

    private void OnSave(object? sender, RoutedEventArgs e)
    {
        var themeBox = this.FindControl<ComboBox>("ThemeBox")!;
        var languageBox = this.FindControl<ComboBox>("LanguageBox")!;
        var welcomeBox = this.FindControl<ComboBox>("WelcomeBox")!;
        var fontSizeBox = this.FindControl<ComboBox>("FontSizeBox")!;
        var autosaveBox = this.FindControl<NumericUpDown>("AutosaveBox")!;
        var backupBox = this.FindControl<NumericUpDown>("BackupBox")!;
        var opacitySlider = this.FindControl<Slider>("OpacitySlider")!;
        var closeActionBox = this.FindControl<ComboBox>("CloseActionBox")!;
        var autostartBox = this.FindControl<ComboBox>("AutostartBox")!;

        if (themeBox.SelectedItem is ThemePalette theme)
            ResultSettings.Theme = theme.Key;

        if (languageBox.SelectedItem is ComboBoxItem lang && lang.Tag is string langKey)
            ResultSettings.Language = langKey;

        if (welcomeBox.SelectedItem is ComboBoxItem welcome && welcome.Tag is string welcomeKey)
            ResultSettings.WelcomeScreen = welcomeKey;

        if (fontSizeBox.SelectedItem is ComboBoxItem fs && fs.Tag is string fsTag && int.TryParse(fsTag, out var fsVal))
            ResultSettings.UiFontSize = fsVal;

        ResultSettings.AutosaveTomeMinutes = (int)(autosaveBox.Value ?? 3);
        ResultSettings.BackupTomeMinutes = (int)(backupBox.Value ?? 10);
        ResultSettings.DefaultCardOpacity = (int)Math.Round(opacitySlider.Value);
        ResultSettings.LinkColor = _linkColor;

        if (closeActionBox.SelectedItem is ComboBoxItem ca && ca.Tag is string caTag) ResultSettings.CloseAction = caTag;
        if (autostartBox.SelectedItem is ComboBoxItem asb && asb.Tag is string asTag) ResultSettings.AutostartMode = asTag;

        Close(true);
    }
}
