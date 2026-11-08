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
        var autosaveBox = this.FindControl<NumericUpDown>("AutosaveBox")!;
        var backupBox = this.FindControl<NumericUpDown>("BackupBox")!;
        var opacityBox = this.FindControl<NumericUpDown>("OpacityBox")!;
        var linkColorBox = this.FindControl<TextBox>("LinkColorBox")!;

        themeBox.ItemsSource = ThemeService.All;
        themeBox.SelectedItem = ThemeService.Find(ResultSettings.Theme) ?? ThemeService.All[0];

        languageBox.SelectedIndex = ResultSettings.Language == "en" ? 1 : 0;
        welcomeBox.SelectedIndex = ResultSettings.WelcomeScreen == "last" ? 1 : 0;
        autosaveBox.Value = ResultSettings.AutosaveTomeMinutes;
        backupBox.Value = ResultSettings.BackupTomeMinutes;
        opacityBox.Value = ResultSettings.DefaultCardOpacity;
        linkColorBox.Text = ResultSettings.LinkColor;
    }

    private void OnCancel(object? sender, RoutedEventArgs e) => Close(false);

    private void OnSave(object? sender, RoutedEventArgs e)
    {
        var themeBox = this.FindControl<ComboBox>("ThemeBox")!;
        var languageBox = this.FindControl<ComboBox>("LanguageBox")!;
        var welcomeBox = this.FindControl<ComboBox>("WelcomeBox")!;
        var autosaveBox = this.FindControl<NumericUpDown>("AutosaveBox")!;
        var backupBox = this.FindControl<NumericUpDown>("BackupBox")!;
        var opacityBox = this.FindControl<NumericUpDown>("OpacityBox")!;
        var linkColorBox = this.FindControl<TextBox>("LinkColorBox")!;

        if (themeBox.SelectedItem is ThemePalette theme)
            ResultSettings.Theme = theme.Key;

        if (languageBox.SelectedItem is ComboBoxItem lang && lang.Tag is string langKey)
            ResultSettings.Language = langKey;

        if (welcomeBox.SelectedItem is ComboBoxItem welcome && welcome.Tag is string welcomeKey)
            ResultSettings.WelcomeScreen = welcomeKey;

        ResultSettings.AutosaveTomeMinutes = (int)(autosaveBox.Value ?? 3);
        ResultSettings.BackupTomeMinutes = (int)(backupBox.Value ?? 10);
        ResultSettings.DefaultCardOpacity = (int)(opacityBox.Value ?? 85);

        var color = linkColorBox.Text?.Trim();
        if (!string.IsNullOrWhiteSpace(color))
            ResultSettings.LinkColor = color;

        Close(true);
    }
}
