using System;
using System.Linq;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Interactivity;
using Avalonia.Media;
using CheckLore.App.Services;
using CheckLore.Core.Models;

namespace CheckLore.App.Views;

public partial class SettingsWindow : Window
{
    public AppSettings ResultSettings { get; }

    /// <summary>Живой предпросмотр цвета связей (до нажатия «Сохранить»).</summary>
    public event EventHandler<string>? LinkColorChanged;

    private string _linkColor = "#4c8dff";

    public SettingsWindow() : this(new AppSettings()) { }

    public SettingsWindow(AppSettings settings)
    {
        ResultSettings = settings.Clone();
        InitializeComponent();
        CheckLore.App.Services.SpellCheckTextBoxHelper.AttachToWindow(this);

        var themeBox = this.FindControl<ComboBox>("ThemeBox")!;
        var languageBox = this.FindControl<ComboBox>("LanguageBox")!;
        var welcomeBox = this.FindControl<ComboBox>("WelcomeBox")!;
        var fontSizeBox = this.FindControl<ComboBox>("FontSizeBox")!;
        var autosaveBox = this.FindControl<NumericUpDown>("AutosaveBox")!;
        var backupBox = this.FindControl<NumericUpDown>("BackupBox")!;
        var opacitySlider = this.FindControl<Slider>("OpacitySlider")!;
        var cardColorOpacitySlider = this.FindControl<Slider>("CardColorOpacitySlider")!;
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
        cardColorOpacitySlider.Value = Math.Clamp(ResultSettings.CardColorOpacity < 0 ? 50 : ResultSettings.CardColorOpacity, 0, 100);
        UpdateCardColorOpacityLabel();
        cardColorOpacitySlider.PropertyChanged += (_, e) => { if (e.Property.Name == "Value") UpdateCardColorOpacityLabel(); };

        var glassSlider = this.FindControl<Slider>("GlassOpacitySlider");
        if (glassSlider != null)
        {
            glassSlider.Value = Math.Clamp(ResultSettings.GlassOpacity <= 0 ? 72 : ResultSettings.GlassOpacity, 20, 100);
            UpdateGlassOpacityLabel();
            glassSlider.PropertyChanged += (_, e) => { if (e.Property.Name == "Value") UpdateGlassOpacityLabel(); };
        }

        var calPreview = this.FindControl<CheckBox>("CalPreviewBox");
        var calMonth = this.FindControl<NumericUpDown>("CalHeightMonthBox");
        var calWeek = this.FindControl<NumericUpDown>("CalHeightWeekBox");
        if (calPreview != null) calPreview.IsChecked = ResultSettings.CalendarShowPreview;
        if (calMonth != null) calMonth.Value = Math.Clamp(ResultSettings.CalendarCardHeightMonth <= 0 ? 22 : ResultSettings.CalendarCardHeightMonth, 16, 80);
        if (calWeek != null) calWeek.Value = Math.Clamp(ResultSettings.CalendarCardHeightWeek <= 0 ? 34 : ResultSettings.CalendarCardHeightWeek, 16, 120);

        var boardBgBox = this.FindControl<ComboBox>("BoardBgBox");
        if (boardBgBox != null) SelectByTag(boardBgBox, ResultSettings.BoardBackground ?? "none");

        _linkColor = string.IsNullOrWhiteSpace(ResultSettings.LinkColor) ? "#4c8dff" : ResultSettings.LinkColor;
        var picker = this.FindControl<ColorPicker>("LinkColorPicker");
        if (picker != null)
        {
            try { picker.Palette = new FullColorPalette(); } catch { }
            try { picker.Color = Color.Parse(_linkColor); } catch { }
            picker.ColorChanged += (_, e) =>
            {
                _linkColor = FormatColor(e.NewColor);
                LinkColorChanged?.Invoke(this, _linkColor);
            };
        }
        else
        {
            ApplyLinkColor(_linkColor);
        }

        SelectByTag(closeActionBox, ResultSettings.CloseAction ?? "close");
        SelectByTag(autostartBox, ResultSettings.AutostartMode ?? "no");

        ShowSection("appearance");
    }

    private static string FormatColor(Color c)
        => c.A < 255 ? $"#{c.A:X2}{c.R:X2}{c.G:X2}{c.B:X2}" : $"#{c.R:X2}{c.G:X2}{c.B:X2}";

    private void ApplyLinkColor(string color)
    {
        color = (color ?? "").Trim();
        if (string.IsNullOrWhiteSpace(color)) color = "#4c8dff";
        if (!color.StartsWith("#", StringComparison.Ordinal) && color.Length is 6 or 8) color = "#" + color;
        try
        {
            var c = Color.Parse(color);
            _linkColor = FormatColor(c);
            var picker = this.FindControl<ColorPicker>("LinkColorPicker");
            if (picker != null) picker.Color = c;
            var swatch = this.FindControl<Border>("LinkColorSwatch");
            if (swatch != null) swatch.Background = new SolidColorBrush(c);
            var text = this.FindControl<TextBlock>("LinkColorText");
            if (text != null) text.Text = _linkColor;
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

    private void UpdateCardColorOpacityLabel()
    {
        var slider = this.FindControl<Slider>("CardColorOpacitySlider");
        var label = this.FindControl<TextBlock>("CardColorOpacityLabel");
        if (slider == null || label == null) return;
        label.Text = $"{(int)Math.Round(slider.Value)}%";
    }

    private void UpdateGlassOpacityLabel()
    {
        var slider = this.FindControl<Slider>("GlassOpacitySlider");
        var label = this.FindControl<TextBlock>("GlassOpacityLabel");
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
        var cardColorOpacitySlider = this.FindControl<Slider>("CardColorOpacitySlider")!;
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
        var cardColorOpacitySlider2 = this.FindControl<Slider>("CardColorOpacitySlider");
        if (cardColorOpacitySlider2 != null) ResultSettings.CardColorOpacity = (int)Math.Round(cardColorOpacitySlider2.Value);
        var defaultCardStatusBox2 = this.FindControl<ComboBox>("DefaultCardStatusBox");
        if (defaultCardStatusBox2?.SelectedItem is ComboBoxItem dcs && dcs.Tag is string dcsTag) ResultSettings.DefaultNewCardStatus = dcsTag;
        var glassSlider = this.FindControl<Slider>("GlassOpacitySlider");
        if (glassSlider != null) ResultSettings.GlassOpacity = (int)Math.Round(glassSlider.Value);
        ResultSettings.LinkColor = _linkColor;

        var calPreview = this.FindControl<CheckBox>("CalPreviewBox");
        var calMonth = this.FindControl<NumericUpDown>("CalHeightMonthBox");
        var calWeek = this.FindControl<NumericUpDown>("CalHeightWeekBox");
        if (calPreview != null) ResultSettings.CalendarShowPreview = calPreview.IsChecked == true;
        if (calMonth != null) ResultSettings.CalendarCardHeightMonth = (int)(calMonth.Value ?? 22);
        if (calWeek != null) ResultSettings.CalendarCardHeightWeek = (int)(calWeek.Value ?? 34);

        var boardBgBox = this.FindControl<ComboBox>("BoardBgBox");
        if (boardBgBox?.SelectedItem is ComboBoxItem bgb && bgb.Tag is string bgbTag) ResultSettings.BoardBackground = bgbTag;

        if (closeActionBox.SelectedItem is ComboBoxItem ca && ca.Tag is string caTag) ResultSettings.CloseAction = caTag;
        if (autostartBox.SelectedItem is ComboBoxItem asb && asb.Tag is string asTag) ResultSettings.AutostartMode = asTag;

        Close(true);
    }
}






