using Avalonia.Controls;
using Avalonia.Interactivity;
using CheckLore.App.Services;

namespace CheckLore.App.Views;

public partial class ConfirmDialog : Window
{
    public ConfirmDialog() : this(Loc.T("confirm_title"), "", Loc.T("btn_ok")) { }

    public ConfirmDialog(string title, string message, string confirmText = "OK")
    {
        InitializeComponent();
        CheckLore.App.Services.SpellCheckTextBoxHelper.AttachToWindow(this);

        var titleText = this.FindControl<TextBlock>("TitleText");
        var messageText = this.FindControl<TextBlock>("MessageText");
        var confirmButton = this.FindControl<Button>("ConfirmButton");

        if (titleText != null) titleText.Text = title;
        if (messageText != null) messageText.Text = message;
        if (confirmButton != null) confirmButton.Content = confirmText;

        Opened += (_, _) => confirmButton?.Focus();
    }

    private void OnCancel(object? sender, RoutedEventArgs e) => Close(false);

    private void OnConfirm(object? sender, RoutedEventArgs e) => Close(true);
}
