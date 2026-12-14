using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Layout;
using Avalonia.Media;
using CheckLore.App.Services;
using CheckLore.Core.Models;

namespace CheckLore.App.Views;

using CheckLore.Core.Constants;

public sealed class NoteSavedEventArgs : EventArgs
{
    public string CardId { get; init; } = "";
}

public partial class NoteWindow : Window
{
    private static readonly string[] Palette =
    {
        "#ef4444", "#f97316", "#f59e0b", "#eab308", "#84cc16", "#22c55e", "#14b8a6",
        "#06b6d4", "#3b82f6", "#6366f1", "#8b5cf6", "#a855f7", "#ec4899", "#64748b"
    };

    private static List<StatusDefinition> BaseStatusList() => new()
    {
        new() { Id = StatusConstants.Todo, Label = Loc.StatusTitle(StatusConstants.Todo), Title = Loc.StatusTitle(StatusConstants.Todo), Color = StatusConstants.TodoColor },
        new() { Id = StatusConstants.InProgress, Label = Loc.StatusTitle(StatusConstants.InProgress), Title = Loc.StatusTitle(StatusConstants.InProgress), Color = StatusConstants.InProgressColor },
        new() { Id = StatusConstants.Done, Label = Loc.StatusTitle(StatusConstants.Done), Title = Loc.StatusTitle(StatusConstants.Done), Color = StatusConstants.DoneColor },
        new() { Id = "cancelled",   Label = Loc.StatusTitle("cancelled"),   Title = Loc.StatusTitle("cancelled"),   Color = "#b91c1c" },
    };

    private readonly CardItem _item;
    private readonly List<StatusDefinition> _statuses;
    private readonly List<string> _tags = new();
    private string? _selectedColor;

    public event EventHandler<NoteSavedEventArgs>? Saved;

    public NoteWindow() : this(new CardItem { Type = "note" }, Array.Empty<StatusDefinition>(), null, null) { }

    public NoteWindow(CardItem item, IReadOnlyList<StatusDefinition> boardStatuses, IEnumerable<string>? existingTags = null, IEnumerable<string>? existingTitles = null)
    {
        _item = item;
        InitializeComponent();
        CheckLore.App.Services.SpellCheckTextBoxHelper.AttachToWindow(this);

        var bases = BaseStatusList();
        _statuses = new List<StatusDefinition> { new() { Id = "", Label = Loc.T("without_status") } };
        _statuses.AddRange(bases);
        _statuses.AddRange(boardStatuses.Where(s => bases.All(b => b.Id != s.Id)));

        Title = string.IsNullOrWhiteSpace(item.Title) ? Loc.T("note_title") : item.Title;
        TitleBox.Text = item.Title ?? "";
        TitleBox.ItemsSource = (existingTitles ?? Array.Empty<string>())
            .Where(t => !string.IsNullOrWhiteSpace(t))
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .OrderBy(t => t, StringComparer.OrdinalIgnoreCase)
            .ToList();
        TitleBox.MinimumPopulateDelay = TimeSpan.Zero;
        void OpenOnFocus(AutoCompleteBox box)
        {
            box.GotFocus += (_, _) => Avalonia.Threading.Dispatcher.UIThread.Post(() => box.IsDropDownOpen = true);
            box.SelectionChanged += (_, _) => { if (box.SelectedItem is string s) box.Text = s; };
        }
        OpenOnFocus(TitleBox);

        _tags.AddRange(ParseTags(item.Tag));
        RenderTagChips();
        TagInputBox.ItemsSource = (existingTags ?? Array.Empty<string>())
            .SelectMany(ParseTags)
            .Concat(_tags)
            .Where(t => !string.IsNullOrWhiteSpace(t))
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .OrderBy(t => t)
            .ToList();
        TagInputBox.MinimumPopulateDelay = TimeSpan.Zero;
        TagInputBox.GotFocus += (_, _) => Avalonia.Threading.Dispatcher.UIThread.Post(() => TagInputBox.IsDropDownOpen = true);
        TagInputBox.SelectionChanged += (_, _) => { if (TagInputBox.SelectedItem is string s) { TagInputBox.Text = s; CommitTagFromInput(); } };
        TagInputBox.KeyDown += (_, e) =>
        {
            if (e.Key == Key.Enter) { e.Handled = true; CommitTagFromInput(); }
        };
        ContentBox.Text = item.Content ?? "";
        AuthorBox.Text = item.Author ?? "";
        _selectedColor = NormalizeHex(item.SimpleColorHex);
        RenderColorSwatches();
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

        var header = this.FindControl<TextBlock>("HeaderText");
        if (header != null)
            header.PointerPressed += (_, e) => { if (e.GetCurrentPoint(this).Properties.IsLeftButtonPressed) BeginMoveDrag(e); };
        // не фокусируем поля автоматически при открытии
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
        CommitTagFromInput(silent: true);
        _item.Title = TitleBox.Text?.Trim() ?? "";
        _item.Tag = _tags.Count > 0 ? string.Join(", ", _tags) : null;
        _item.Content = ContentBox.Text ?? "";
        _item.Author = string.IsNullOrWhiteSpace(AuthorBox.Text) ? null : AuthorBox.Text.Trim();
        if (DeadlineCheck.IsChecked == true && DeadlinePicker.SelectedDate is { } d)
            _item.Deadline = d.ToString("yyyy-MM-dd");
        else
            _item.Deadline = null;
        if (StatusBox.SelectedItem is StatusDefinition status)
            _item.Status = string.IsNullOrWhiteSpace(status.Id) ? null : status.Id;
        _item.SetSimpleColor(_selectedColor);
        _item.UpdatedAt = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds();
        Title = string.IsNullOrWhiteSpace(_item.Title) ? Loc.T("note_title") : _item.Title;
        Saved?.Invoke(this, new NoteSavedEventArgs { CardId = _item.Id ?? "" });
    }

    private void OnAddTagClick(object? sender, RoutedEventArgs e) => CommitTagFromInput();

    private void CommitTagFromInput(bool silent = false)
    {
        var raw = TagInputBox.Text?.Trim();
        if (string.IsNullOrWhiteSpace(raw)) return;
        foreach (var tag in ParseTags(raw))
        {
            if (!_tags.Contains(tag, StringComparer.OrdinalIgnoreCase))
                _tags.Add(tag);
        }
        TagInputBox.Text = "";
        RenderTagChips();
    }

    private void RenderTagChips()
    {
        TagChipsPanel.Children.Clear();
        foreach (var tag in _tags.ToList())
        {
            var chip = new Border
            {
                Background = GetBrush("AppPanel3"),
                BorderBrush = GetBrush("AppBorderSoft"),
                BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(3),
                Padding = new Thickness(8, 3),
                Margin = new Thickness(0, 0, 6, 6),
                Child = new StackPanel
                {
                    Orientation = Orientation.Horizontal,
                    Spacing = 6,
                    Children =
                    {
                        new TextBlock { Text = tag, Foreground = GetBrush("AppText"), FontSize = 12, VerticalAlignment = VerticalAlignment.Center },
                        new Button
                        {
                            Content = "×",
                            MinWidth = 20, Height = 20, Padding = new Thickness(0),
                            Background = Brushes.Transparent, BorderThickness = new Thickness(0),
                            Foreground = GetBrush("AppTextDim"), Tag = tag
                        }
                    }
                }
            };
            if (chip.Child is StackPanel sp && sp.Children.Count > 1 && sp.Children[1] is Button btn)
            {
                btn.Click += (_, _) =>
                {
                    _tags.RemoveAll(t => string.Equals(t, tag, StringComparison.OrdinalIgnoreCase));
                    RenderTagChips();
                };
            }
            TagChipsPanel.Children.Add(chip);
        }
    }

    private void RenderColorSwatches()
    {
        ColorSwatchesPanel.Children.Clear();
        ColorSwatchesPanel.Children.Add(MakeColorSwatch(null, Loc.T("card_color_none")));
        foreach (var hex in Palette) ColorSwatchesPanel.Children.Add(MakeColorSwatch(hex, hex));
    }

    private Control MakeColorSwatch(string? hex, string tip)
    {
        var isSelected = string.Equals(NormalizeHex(hex), NormalizeHex(_selectedColor), StringComparison.OrdinalIgnoreCase);
        var border = new Border
        {
            Width = 24, Height = 24, CornerRadius = new CornerRadius(12),
            Margin = new Thickness(0, 0, 8, 8),
            BorderThickness = new Thickness(isSelected ? 2 : 1),
            BorderBrush = isSelected ? GetBrush("AppAccent") : GetBrush("AppBorderSoft"),
            Background = hex == null ? Brushes.Transparent : BrushFromHex(hex),
            Child = hex == null ? new TextBlock { Text = "×", HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center, Foreground = GetBrush("AppTextDim"), FontSize = 12 } : null,
            Tag = hex,
        };
        border.PointerPressed += (_, e) => { _selectedColor = NormalizeHex(hex); RenderColorSwatches(); e.Handled = true; };
        ToolTip.SetTip(border, tip);
        return border;
    }

    private static IBrush BrushFromHex(string hex) { try { return new SolidColorBrush(Color.Parse(hex)); } catch { return Brushes.Transparent; } }
    private static IBrush GetBrush(string key)
    {
        if (Application.Current?.Resources.TryGetResource(key, Avalonia.Styling.ThemeVariant.Default, out var v) == true && v is IBrush b) return b;
        return Brushes.Gray;
    }
    private static string? NormalizeHex(string? hex) { if (string.IsNullOrWhiteSpace(hex)) return null; var h = hex.Trim(); if (!h.StartsWith("#")) h = "#" + h; return h; }
    private static IEnumerable<string> ParseTags(string? raw)
    {
        if (string.IsNullOrWhiteSpace(raw)) return Array.Empty<string>();
        return raw.Split(new[] { ',', ';', '\n', '\r' }, StringSplitOptions.RemoveEmptyEntries)
            .Select(t => t.Trim()).Where(t => !string.IsNullOrWhiteSpace(t)).Distinct(StringComparer.OrdinalIgnoreCase);
    }
}







