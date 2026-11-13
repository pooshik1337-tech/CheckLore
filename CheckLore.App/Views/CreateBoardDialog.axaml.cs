using Avalonia.Controls;
using Avalonia.Interactivity;
using CheckLore.App.Services;

namespace CheckLore.App.Views;

public partial class CreateBoardDialog : Window
{
    public string BoardName { get; private set; } = Loc.T("create_default_name");
    public string TemplateKey { get; private set; } = "default";

    public CreateBoardDialog()
    {
        InitializeComponent();

        var box = this.FindControl<ComboBox>("TemplateBox");
        if (box != null) box.SelectedIndex = 0;

        Opened += (_, _) =>
        {
            var nameBox = this.FindControl<TextBox>("NameBox");
            nameBox?.Focus();
            nameBox?.SelectAll();
        };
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
            if (nameBox != null)
            {
                nameBox.BorderBrush = Avalonia.Media.Brushes.Red;
                nameBox.Focus();
            }
            return;
        }

        BoardName = name;

        if (templateBox?.SelectedItem is ComboBoxItem item && item.Tag is string t)
            TemplateKey = t;

        Close(true);
    }
}
