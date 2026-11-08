using System;
using System.Linq;
using Avalonia.Controls;
using Avalonia.Interactivity;
using CheckLore.App.Services;
using CheckLore.Core.Models;

namespace CheckLore.App.Views;

public partial class SettingsWindow : Window
{
    public AppSettings ResultSettings { get; }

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
        var opacityBox = this.FindControl<NumericUpDown>("OpacityBox")!;
        var linkColorBox = this.FindControl<TextBox>("LinkColorBox")!;
        var closeActionBox = this.FindControl<ComboBox>("CloseActionBox")!;
        var autostartBox = this.FindControl<ComboBox>("AutostartBox")!;

        themeBox.ItemsSource = ThemeService.All;
        themeBox.SelectedItem = ThemeService.Find(ResultSettings.Theme) ?? ThemeService.All[0];

        languageBox.SelectedIndex = ResultSettings.Language == "en" ? 1 : 0;
        welcomeBox.SelectedIndex = ResultSettings.WelcomeScreen == "last" ? 1 : 0;
        SelectByTag(fontSizeBox, (ResultSettings.UiFontSize <= 0 ? 14 : ResultSettings.UiFontSize).ToString());
        autosaveBox.Value = ResultSettings.AutosaveTomeMinutes;
        backupBox.Value = ResultSettings.BackupTomeMinutes;
        opacityBox.Value = ResultSettings.DefaultCardOpacity;
        linkColorBox.Text = ResultSettings.LinkColor;
        SelectByTag(closeActionBox, ResultSettings.CloseAction ?? "close");
        SelectByTag(autostartBox, ResultSettings.AutostartMode ?? "no");

        ShowSection("appearance");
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
        var opacityBox = this.FindControl<NumericUpDown>("OpacityBox")!;
        var linkColorBox = this.FindControl<TextBox>("LinkColorBox")!;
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
        ResultSettings.DefaultCardOpacity = (int)(opacityBox.Value ?? 85);

        var color = linkColorBox.Text?.Trim();
        if (!string.IsNullOrWhiteSpace(color))
            ResultSettings.LinkColor = color;

        if (closeActionBox.SelectedItem is ComboBoxItem ca && ca.Tag is string caTag) ResultSettings.CloseAction = caTag;
        if (autostartBox.SelectedItem is ComboBoxItem asb && asb.Tag is string asTag) ResultSettings.AutostartMode = asTag;

        Close(true);
    }
}
