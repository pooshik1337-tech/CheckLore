using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Threading.Tasks;
using Avalonia.Controls;
using Avalonia.Interactivity;
using CheckLore.App.Services;
using CheckLore.Core.Models;

namespace CheckLore.App.Views;

public partial class CardEditDialog : Window
{
    private static List<StatusDefinition> BaseStatusList() => new()
    {
        new() { Id = "todo",        Label = Loc.StatusTitle("todo"),        Title = Loc.StatusTitle("todo"),        Color = "#6b7280" },
        new() { Id = "in_progress", Label = Loc.StatusTitle("in_progress"), Title = Loc.StatusTitle("in_progress"), Color = "#3b82f6" },
        new() { Id = "done",        Label = Loc.StatusTitle("done"),        Title = Loc.StatusTitle("done"),        Color = "#16a34a" },
        new() { Id = "cancelled",   Label = Loc.StatusTitle("cancelled"),   Title = Loc.StatusTitle("cancelled"),   Color = "#b91c1c" },
    };

    private readonly CardItem _item;
    private readonly Func<Task<string?>>? _pickImage;
    private readonly List<StatusDefinition> _statuses;

    public CardEditDialog() : this(new CardItem(), Array.Empty<StatusDefinition>(), null) { }

    public CardEditDialog(
        CardItem item,
        IReadOnlyList<StatusDefinition> boardStatuses,
        Func<Task<string?>>? pickImage)
    {
        _item = item;
        _pickImage = pickImage;

        InitializeComponent();

        var bases = BaseStatusList();
        _statuses = new List<StatusDefinition> { new() { Id = "", Label = Loc.T("without_status") } };
        _statuses.AddRange(bases);
        _statuses.AddRange(boardStatuses.Where(s =>
            bases.All(b => b.Id != s.Id)));

        var titleBox = this.FindControl<TextBox>("TitleBox")!;
        var tagBox = this.FindControl<TextBox>("TagBox")!;
        var contentBox = this.FindControl<TextBox>("ContentBox")!;
        var urlBox = this.FindControl<TextBox>("UrlBox")!;
        var authorBox = this.FindControl<TextBox>("AuthorBox")!;
        var deadlineCheck = this.FindControl<CheckBox>("DeadlineCheck")!;
        var deadlinePicker = this.FindControl<CalendarDatePicker>("DeadlinePicker")!;
        var statusBox = this.FindControl<ComboBox>("StatusBox")!;
        var imagePathBox = this.FindControl<TextBox>("ImagePathBox")!;

        var headerText = this.FindControl<TextBlock>("HeaderText");
        if (headerText != null)
        {
            headerText.Text = item.Type switch
            {
                "note" => Loc.T("type_note"),
                "paragraph" => Loc.T("type_paragraph"),
                "tome" => Loc.T("type_tome"),
                "link" => Loc.T("type_link"),
                "image" => Loc.T("type_image"),
                "frame" => Loc.T("frame_default"),
                _ => Loc.T("type_card"),
            };
        }

        titleBox.Text = item.Title ?? "";
        tagBox.Text = item.Tag ?? "";
        contentBox.Text = item.Content ?? "";
        urlBox.Text = item.Url ?? "";
        authorBox.Text = item.Author ?? "";
        imagePathBox.Text = item.Src ?? "";

        // Дедлайн: флажок + календарь
        if (!string.IsNullOrWhiteSpace(item.Deadline) && DateTime.TryParse(item.Deadline, CultureInfo.InvariantCulture, DateTimeStyles.None, out var dl))
        {
            deadlineCheck.IsChecked = true;
            deadlinePicker.IsEnabled = true;
            deadlinePicker.SelectedDate = dl.Date;
        }
        deadlineCheck.IsCheckedChanged += (_, _) =>
        {
            deadlinePicker.IsEnabled = deadlineCheck.IsChecked == true;
            if (deadlineCheck.IsChecked != true) deadlinePicker.SelectedDate = null;
        };

        statusBox.ItemsSource = _statuses;
        statusBox.SelectedItem = _statuses.FirstOrDefault(s => s.Id == (item.Status ?? "")) ?? _statuses[0];

        var contentPanel = this.FindControl<StackPanel>("ContentPanel")!;
        var urlPanel = this.FindControl<StackPanel>("UrlPanel")!;
        var statusPanel = this.FindControl<StackPanel>("StatusPanel")!;
        var metaPanel = this.FindControl<Grid>("MetaPanel")!;
        var imagePanel = this.FindControl<StackPanel>("ImagePanel")!;
        var tomeHint = this.FindControl<Border>("TomeHint")!;
        var tagPanel = this.FindControl<StackPanel>("TagPanel")!;

        var isNote = item.Type == "note";
        var isParagraph = item.Type == "paragraph";
        var isLink = item.Type == "link";
        var isImage = item.Type == "image";
        var isTome = item.Type == "tome";

        contentPanel.IsVisible = isNote || isParagraph;
        urlPanel.IsVisible = isLink;
        statusPanel.IsVisible = isNote;
        metaPanel.IsVisible = isNote;
        imagePanel.IsVisible = isImage;
        tomeHint.IsVisible = isTome;
        tagPanel.IsVisible = !isImage || !string.IsNullOrWhiteSpace(item.Tag);

        Opened += (_, _) =>
        {
            titleBox.Focus();
            titleBox.SelectAll();
        };

        KeyDown += (_, e) =>
        {
            if (e.Key == Avalonia.Input.Key.Escape)
            {
                e.Handled = true;
                Close(false);
            }
            else if (e.Key == Avalonia.Input.Key.Enter
                     && !e.KeyModifiers.HasFlag(Avalonia.Input.KeyModifiers.Shift)
                     && contentBox.IsFocused == false)
            {
                e.Handled = true;
                SaveAndClose();
            }
        };
    }

    private async void OnPickImageClick(object? sender, RoutedEventArgs e)
    {
        if (_pickImage == null) return;
        var path = await _pickImage();
        if (string.IsNullOrWhiteSpace(path)) return;

        var imagePathBox = this.FindControl<TextBox>("ImagePathBox");
        if (imagePathBox != null) imagePathBox.Text = path;
    }

    private void OnCancel(object? sender, RoutedEventArgs e) => Close(false);

    private void OnSave(object? sender, RoutedEventArgs e) => SaveAndClose();

    private void SaveAndClose()
    {
        var titleBox = this.FindControl<TextBox>("TitleBox")!;
        var tagBox = this.FindControl<TextBox>("TagBox")!;
        var contentBox = this.FindControl<TextBox>("ContentBox")!;
        var urlBox = this.FindControl<TextBox>("UrlBox")!;
        var authorBox = this.FindControl<TextBox>("AuthorBox")!;
        var deadlineCheck = this.FindControl<CheckBox>("DeadlineCheck")!;
        var deadlinePicker = this.FindControl<CalendarDatePicker>("DeadlinePicker")!;
        var statusBox = this.FindControl<ComboBox>("StatusBox")!;
        var imagePathBox = this.FindControl<TextBox>("ImagePathBox")!;

        _item.Title = titleBox.Text?.Trim() ?? "";
        _item.Tag = string.IsNullOrWhiteSpace(tagBox.Text) ? null : tagBox.Text.Trim();

        if (contentBox.IsVisible)
            _item.Content = contentBox.Text ?? "";

        if (urlBox.IsVisible)
        {
            var url = urlBox.Text?.Trim() ?? "";
            _item.Url = url;
            if (string.IsNullOrWhiteSpace(_item.Title) && !string.IsNullOrWhiteSpace(url))
                _item.Title = url;
        }

        if (authorBox.IsVisible)
            _item.Author = string.IsNullOrWhiteSpace(authorBox.Text) ? null : authorBox.Text.Trim();

        if (deadlineCheck.IsVisible || authorBox.IsVisible) // meta panel
        {
            if (deadlineCheck.IsChecked == true && deadlinePicker.SelectedDate is { } d)
                _item.Deadline = d.ToString("yyyy-MM-dd");
            else
                _item.Deadline = null;
        }

        if (statusBox.IsVisible && statusBox.SelectedItem is StatusDefinition status)
            _item.Status = string.IsNullOrWhiteSpace(status.Id) ? null : status.Id;

        if (imagePathBox.IsVisible)
            _item.Src = string.IsNullOrWhiteSpace(imagePathBox.Text) ? null : imagePathBox.Text.Trim();

        _item.UpdatedAt = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds();
        Close(true);
    }
}
