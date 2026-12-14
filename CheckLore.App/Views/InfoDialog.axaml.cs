using Avalonia.Controls;
using Avalonia.Interactivity;

namespace CheckLore.App.Views;

public partial class InfoDialog : Window
{
    public InfoDialog() : this("CheckLore", "") { }

    public InfoDialog(string title, string body)
    {
        InitializeComponent();
        CheckLore.App.Services.SpellCheckTextBoxHelper.AttachToWindow(this);

        var titleText = this.FindControl<TextBlock>("TitleText");
        var bodyText = this.FindControl<TextBlock>("BodyText");

        if (titleText != null) titleText.Text = title;
        if (bodyText != null) bodyText.Text = body;

        Title = title;
    }

    private void OnClose(object? sender, RoutedEventArgs e) => Close();
}
