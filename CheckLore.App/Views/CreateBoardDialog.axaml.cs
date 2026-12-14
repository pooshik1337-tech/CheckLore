using Avalonia;
using Avalonia.Controls;
using Avalonia.Interactivity;
using Avalonia.Media;
using CheckLore.App.Services;

namespace CheckLore.App.Views;

public partial class CreateBoardDialog : Window
{
    public string BoardName { get; private set; } = Loc.T("create_default_name");
    public string TemplateKey { get; private set; } = "default";

    public CreateBoardDialog()
    {
        InitializeComponent();
        CheckLore.App.Services.SpellCheckTextBoxHelper.AttachToWindow(this);

        var box = this.FindControl<ComboBox>("TemplateBox");
        if (box != null) box.SelectedIndex = 0;

        Opened += (_, _) =>
        {
            var nameBox = this.FindControl<TextBox>("NameBox");
            nameBox?.Focus();
            nameBox?.SelectAll();
        };
    }

    private void ShowNameRequired()
    {
        var nameBox = this.FindControl<TextBox>("NameBox");
        var error = this.FindControl<TextBlock>("NameErrorText");
        var card = this.FindControl<Border>("DialogCard");

        if (error != null) error.IsVisible = true;
        if (nameBox != null)
        {
            nameBox.BorderBrush = new SolidColorBrush(Color.Parse("#FF4D4D"));
            nameBox.Focus();
        }
        if (card != null)
        {
            card.BorderBrush = new Avalonia.Media.LinearGradientBrush
            {
                StartPoint = new Avalonia.RelativePoint(0, 0, Avalonia.RelativeUnit.Relative),
                EndPoint = new Avalonia.RelativePoint(1, 1, Avalonia.RelativeUnit.Relative),
                GradientStops =
                {
                    new Avalonia.Media.GradientStop(Avalonia.Media.Color.Parse("#FFFF5A5A"), 0),
                    new Avalonia.Media.GradientStop(Avalonia.Media.Color.Parse("#FFB02020"), 1),
                }
            };
            card.BoxShadow = Avalonia.Media.BoxShadows.Parse("0 0 0 1 #90FF4444, 0 0 24 0 #40FF2222, 0 10 30 0 #60000000");
        }
    }

    private void ClearNameError()
    {
        var error = this.FindControl<TextBlock>("NameErrorText");
        var card = this.FindControl<Border>("DialogCard");
        var nameBox = this.FindControl<TextBox>("NameBox");
        if (error != null) error.IsVisible = false;
        if (card != null)
        {
            card.BorderBrush = TryResBrush("AppBorder", "#30FFFFFF");
            card.BoxShadow = BoxShadows.Parse("0 10 30 0 #40000000");
        }
        if (nameBox != null)
            nameBox.ClearValue(TextBox.BorderBrushProperty);
    }

    private static IBrush TryResBrush(string key, string fallback)
    {
        try
        {
            if (Application.Current?.Resources.TryGetResource(key, Application.Current.ActualThemeVariant, out var v) == true && v is IBrush b)
                return b;
            if (Application.Current?.Resources.TryGetResource(key, null, out v) == true && v is IBrush b2)
                return b2;
        }
        catch { }
        return new SolidColorBrush(Color.Parse(fallback));
    }

    private void OnNameChanged(object? sender, TextChangedEventArgs e)
    {
        if (!string.IsNullOrWhiteSpace((sender as TextBox)?.Text))
            ClearNameError();
    }

    private void OnCancel(object? sender, RoutedEventArgs e)
    {
        Close(false);
    }

    private void OnOk(object? sender, RoutedEventArgs e)
    {
        var nameBox = this.FindControl<TextBox>("NameBox");
        var templateBox = this.FindControl<ComboBox>("TemplateBox");

        var name = nameBox?.Text?.Trim();
        if (string.IsNullOrEmpty(name))
        {
            ShowNameRequired();
            return;
        }

        ClearNameError();
        BoardName = name;

        if (templateBox?.SelectedItem is ComboBoxItem item && item.Tag is string t)
            TemplateKey = t;

        Close(true);
    }
}
