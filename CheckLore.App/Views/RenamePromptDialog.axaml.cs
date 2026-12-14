using Avalonia.Controls;
using Avalonia.Interactivity;

namespace CheckLore.App.Views;

public partial class RenamePromptDialog : Window
{
    public string NewName { get; private set; } = "";

    public RenamePromptDialog() : this("") { }

    public RenamePromptDialog(string initial)
    {
        InitializeComponent();
        CheckLore.App.Services.SpellCheckTextBoxHelper.AttachToWindow(this);

        var box = this.FindControl<TextBox>("NameBox");
        if (box != null)
        {
            box.Text = initial;
            Opened += (_, _) => { box.Focus(); box.SelectAll(); };
        }
    }

    private void OnCancel(object? sender, RoutedEventArgs e) => Close(false);

    private void OnOk(object? sender, RoutedEventArgs e)
    {
        var box = this.FindControl<TextBox>("NameBox");
        var text = box?.Text?.Trim();
        if (string.IsNullOrEmpty(text)) return;
        NewName = text;
        Close(true);
    }
}
