using System;
using System.Threading.Tasks;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using CheckLore.App.Services;
using CheckLore.Core.Services;
using Serilog;

namespace CheckLore.App.Views;

/// <summary>
/// Окно «Сообщить об ошибке»: описание пользователя + последние 100 строк лога
/// уходят на почту через BugReportService.
/// </summary>
public partial class BugReportWindow : Window
{
    private readonly BugReportService _service = new();
    private bool _sending;

    public BugReportWindow()
    {
        InitializeComponent();
        CheckLore.App.Services.SpellCheckTextBoxHelper.AttachToWindow(this);

        Opened += (_, _) =>
        {
            var sendBtn = this.FindControl<Button>("SendBtn");
            if (!_service.IsConfigured)
            {
                if (sendBtn != null) sendBtn.IsEnabled = false;
                Log.Warning("Bug report window opened but service is not configured: {Reason}", _service.LastError);
            }
            this.FindControl<TextBox>("DescriptionBox")?.Focus();
        };
        AddHandler(KeyDownEvent, OnWindowKeyDown, RoutingStrategies.Tunnel);
    }

    private void OnWindowKeyDown(object? sender, KeyEventArgs e)
    {
        if (e.Key == Key.Escape && !_sending)
        {
            e.Handled = true;
            Close(false);
        }
    }

    private void OnDescriptionKeyDown(object? sender, KeyEventArgs e)
    {
        if (e.Key == Key.Enter && e.KeyModifiers.HasFlag(KeyModifiers.Control))
        {
            e.Handled = true;
            _ = SendAsync();
        }
    }

    private void OnEmailChanged(object? sender, TextChangedEventArgs e)
    {
        var error = this.FindControl<TextBlock>("EmailErrorText");
        if (error != null) error.IsVisible = false;
    }

    private static bool IsValidEmail(string value)
    {
        if (string.IsNullOrWhiteSpace(value) || value.Contains(' ')) return false;
        return System.Net.Mail.MailAddress.TryCreate(value, out var address) &&
               string.Equals(address.Address, value, StringComparison.OrdinalIgnoreCase);
    }

    private void OnCancel(object? sender, RoutedEventArgs e)
    {
        if (!_sending) Close(false);
    }

    private async void OnSend(object? sender, RoutedEventArgs e) => await SendAsync();

    private async Task SendAsync()
    {
        if (_sending) return;
        if (!_service.IsConfigured)
        {
            Log.Warning("Bug report send skipped: service not configured. {Reason}", _service.LastError);
            await MessageBoxHelper.InfoAsync(this, Loc.T("bug_fail_title"), Loc.T("bug_fail_msg"));
            return;
        }

        var descriptionBox = this.FindControl<TextBox>("DescriptionBox");
        var emailBox = this.FindControl<TextBox>("EmailBox");
        var emailError = this.FindControl<TextBlock>("EmailErrorText");
        var sendBtn = this.FindControl<Button>("SendBtn");
        var cancelBtn = this.FindControl<Button>("CancelBtn");
        var sendingPanel = this.FindControl<StackPanel>("SendingPanel");

        var email = emailBox?.Text?.Trim();
        if (!string.IsNullOrEmpty(email) && !IsValidEmail(email))
        {
            if (emailError != null) emailError.IsVisible = true;
            emailBox?.Focus();
            return;
        }
        if (emailError != null) emailError.IsVisible = false;

        _sending = true;
        if (sendBtn != null) sendBtn.IsEnabled = false;
        if (cancelBtn != null) cancelBtn.IsEnabled = false;
        if (sendingPanel != null) sendingPanel.IsVisible = true;

        bool ok;
        try
        {
            ok = await _service.SendReportAsync(
                descriptionBox?.Text?.Trim() ?? string.Empty, email);
        }
        catch
        {
            ok = false;
        }
        finally
        {
            _sending = false;
            if (sendBtn != null) sendBtn.IsEnabled = true;
            if (cancelBtn != null) cancelBtn.IsEnabled = true;
            if (sendingPanel != null) sendingPanel.IsVisible = false;
        }

        if (ok)
        {
            Log.Information("Bug report sent successfully");
            await MessageBoxHelper.InfoAsync(this, Loc.T("bug_ok_title"), Loc.T("bug_ok_msg"));
            Close(true);
        }
        else
        {
            Log.Error("Bug report send failed: {Error}", _service.LastError);
            await MessageBoxHelper.InfoAsync(this, Loc.T("bug_fail_title"), Loc.T("bug_fail_msg"));
        }
    }
}
