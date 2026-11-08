using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using CheckLore.Core.Models;

namespace CheckLore.App.Views;

public sealed class NoteSavedEventArgs : EventArgs
{
    public string CardId { get; init; } = "";
}

public partial class NoteWindow : Window
{
    private static readonly StatusDefinition[] BaseStatuses =
    {
        new() { Id = "todo",        Label = "К выполнению",      Title = "К выполнению", Color = "#6b7280" },
        new() { Id = "in_progress", Label = "В работе",  Title = "В работе",     Color = "#3b82f6" },
        new() { Id = "done",        Label = "Готово",    Title = "Готово",       Color = "#16a34a" },
        new() { Id = "cancelled",   Label = "Отменено",  Title = "Отменено",     Color = "#b91c1c" },
    };

    private readonly CardItem _item;
    private readonly List<StatusDefinition> _statuses;

    public event EventHandler<NoteSavedEventArgs>? Saved;

    public NoteWindow() : this(new CardItem { Type = "note" }, Array.Empty<StatusDefinition>()) { }

    public NoteWindow(CardItem item, IReadOnlyList<StatusDefinition> boardStatuses)
    {
        _item = item;
        InitializeComponent();

        _statuses = new List<StatusDefinition> { new() { Id = "", Label = "— без статуса —" } };
        _statuses.AddRange(BaseStatuses);
        _statuses.AddRange(boardStatuses.Where(s => BaseStatuses.All(b => b.Id != s.Id)));

        Title = string.IsNullOrWhiteSpace(item.Title) ? "Заметка" : item.Title;
        TitleBox.Text = item.Title ?? "";
        TagBox.Text = item.Tag ?? "";
        ContentBox.Text = item.Content ?? "";
        AuthorBox.Text = item.Author ?? "";
        if (!string.IsNullOrWhiteSpace(item.Deadline) && DateTime.TryParse(item.Deadline, CultureInfo.InvariantCulture, DateTimeStyles.None, out var dl))
        {
            DeadlineCheck.IsChecked = true;
            DeadlinePicker.IsEnabled = true;
            DeadlinePicker.SelectedDate = dl.Date;
        }
        DeadlineCheck.IsCheckedChanged += (_, _) =>
        {
            DeadlinePicker.IsEnabled = DeadlineCheck.IsChecked == true;
            if (DeadlineCheck.IsChecked != true) DeadlinePicker.SelectedDate = null;
        };
        StatusBox.ItemsSource = _statuses;
        StatusBox.SelectedItem = _statuses.FirstOrDefault(s => s.Id == (item.Status ?? "")) ?? _statuses[0];

        Opened += (_, _) => { TitleBox.Focus(); TitleBox.SelectAll(); };
        KeyDown += (_, e) =>
        {
            if (e.Key == Key.Escape) { e.Handled = true; Close(); }
            else if (e.Key == Key.S && e.KeyModifiers.HasFlag(KeyModifiers.Control)) { e.Handled = true; Save(); Close(); }
        };
        Closing += (_, _) => Save();
    }

    private void OnSaveClick(object? sender, RoutedEventArgs e) { Save(); Close(); }

    private void OnCloseClick(object? sender, RoutedEventArgs e) => Close();

    private void Save()
    {
        _item.Title = TitleBox.Text?.Trim() ?? "";
        _item.Tag = string.IsNullOrWhiteSpace(TagBox.Text) ? null : TagBox.Text.Trim();
        _item.Content = ContentBox.Text ?? "";
        _item.Author = string.IsNullOrWhiteSpace(AuthorBox.Text) ? null : AuthorBox.Text.Trim();
        if (DeadlineCheck.IsChecked == true && DeadlinePicker.SelectedDate is { } d)
            _item.Deadline = d.ToString("yyyy-MM-dd");
        else
            _item.Deadline = null;
        if (StatusBox.SelectedItem is StatusDefinition status)
            _item.Status = string.IsNullOrWhiteSpace(status.Id) ? null : status.Id;
        _item.UpdatedAt = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds();
        Title = string.IsNullOrWhiteSpace(_item.Title) ? "Заметка" : _item.Title;
        Saved?.Invoke(this, new NoteSavedEventArgs { CardId = _item.Id ?? "" });
    }
}
