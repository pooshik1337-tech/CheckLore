using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Threading.Tasks;
using Avalonia.Controls;
using Avalonia.Interactivity;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia;
using CheckLore.App.Services;
using CheckLore.Core.Models;

namespace CheckLore.App.Views;

using CheckLore.Core.Constants;

public partial class CardEditDialog : Window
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
    private readonly Func<Task<string?>>? _pickImage;
    private readonly List<StatusDefinition> _statuses;
    private readonly List<string> _tags = new();
    private string? _selectedColor;

    public CardEditDialog() : this(new CardItem(), Array.Empty<StatusDefinition>(), null, null, null) { }

    public CardEditDialog(
        CardItem item,
        IReadOnlyList<StatusDefinition> boardStatuses,
        Func<Task<string?>>? pickImage,
        IEnumerable<string>? existingTags = null,
        IEnumerable<string>? existingTitles = null)
    {
        _item = item;
        _pickImage = pickImage;

        InitializeComponent();
        CheckLore.App.Services.SpellCheckTextBoxHelper.AttachToWindow(this);

        var bases = BaseStatusList();
        _statuses = new List<StatusDefinition> { new() { Id = "", Label = Loc.T("without_status") } };
        _statuses.AddRange(bases);
        _statuses.AddRange(boardStatuses.Where(s =>
            bases.All(b => b.Id != s.Id)));

        var titleBox = this.FindControl<AutoCompleteBox>("TitleBox")!;
        var tagInput = this.FindControl<AutoCompleteBox>("TagInputBox")!;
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
        titleBox.ItemsSource = (existingTitles ?? Array.Empty<string>())
            .Where(t => !string.IsNullOrWhiteSpace(t))
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .OrderBy(t => t, StringComparer.OrdinalIgnoreCase)
            .ToList();
        titleBox.MinimumPopulateDelay = TimeSpan.Zero;
        void OpenOnFocus(AutoCompleteBox box)
        {
            box.GotFocus += (_, _) => Avalonia.Threading.Dispatcher.UIThread.Post(() => box.IsDropDownOpen = true);
            box.SelectionChanged += (_, _) =>
            {
                if (box.SelectedItem is string s) box.Text = s;
            };
        }
        OpenOnFocus(titleBox);

        _tags.AddRange(ParseTags(item.Tag));
        RenderTagChips();
        tagInput.ItemsSource = (existingTags ?? Array.Empty<string>())
            .SelectMany(ParseTags)
            .Concat(_tags)
            .Where(t => !string.IsNullOrWhiteSpace(t))
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .OrderBy(t => t)
            .ToList();
        tagInput.MinimumPopulateDelay = TimeSpan.Zero;
        tagInput.GotFocus += (_, _) => Avalonia.Threading.Dispatcher.UIThread.Post(() => tagInput.IsDropDownOpen = true);
        tagInput.SelectionChanged += (_, _) =>
        {
            if (tagInput.SelectedItem is string s)
            {
                tagInput.Text = s;
                CommitTagFromInput();
            }
        };
        tagInput.KeyDown += (_, e) =>
        {
            if (e.Key == Avalonia.Input.Key.Enter)
            {
                e.Handled = true;
                CommitTagFromInput();
            }
        };
        contentBox.Text = item.Content ?? "";
        urlBox.Text = item.Url ?? "";
        authorBox.Text = item.Author ?? "";
        imagePathBox.Text = item.Src ?? "";
        _selectedColor = NormalizeHex(item.SimpleColorHex);
        RenderColorSwatches();

        // Дедлайн: флажок + календарь
        if (DeadlineFmt.TryParse(item.Deadline, out var dl))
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

        var header = this.FindControl<TextBlock>("HeaderText");
        if (header != null)
            header.PointerPressed += (_, e) => { if (e.GetCurrentPoint(this).Properties.IsLeftButtonPressed) BeginMoveDrag(e); };
        // не фокусируем поля автоматически при открытии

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
        var titleBox = this.FindControl<AutoCompleteBox>("TitleBox")!;
        var contentBox = this.FindControl<TextBox>("ContentBox")!;
        var urlBox = this.FindControl<TextBox>("UrlBox")!;
        var authorBox = this.FindControl<TextBox>("AuthorBox")!;
        var deadlineCheck = this.FindControl<CheckBox>("DeadlineCheck")!;
        var deadlinePicker = this.FindControl<CalendarDatePicker>("DeadlinePicker")!;
        var statusBox = this.FindControl<ComboBox>("StatusBox")!;
        var imagePathBox = this.FindControl<TextBox>("ImagePathBox")!;

        CommitTagFromInput(silent: true);

        _item.Title = titleBox.Text?.Trim() ?? "";
        _item.Tag = _tags.Count > 0 ? string.Join(", ", _tags) : null;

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
                _item.Deadline = DeadlineFmt.ToStorage(d.Date);
            else
                _item.Deadline = null;
        }

        if (statusBox.IsVisible && statusBox.SelectedItem is StatusDefinition status)
            _item.Status = string.IsNullOrWhiteSpace(status.Id) ? null : status.Id;

        if (imagePathBox.IsVisible)
            _item.Src = string.IsNullOrWhiteSpace(imagePathBox.Text) ? null : imagePathBox.Text.Trim();

        _item.SetSimpleColor(_selectedColor);

        _item.UpdatedAt = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds();
        Close(true);
    }

    private void OnAddTagClick(object? sender, RoutedEventArgs e) => CommitTagFromInput();

    private void CommitTagFromInput(bool silent = false)
    {
        var input = this.FindControl<AutoCompleteBox>("TagInputBox");
        var raw = input?.Text?.Trim();
        if (string.IsNullOrWhiteSpace(raw)) return;
        foreach (var tag in ParseTags(raw))
        {
            if (!_tags.Contains(tag, StringComparer.OrdinalIgnoreCase))
                _tags.Add(tag);
        }
        if (input != null) input.Text = "";
        RenderTagChips();
    }

    private void RenderTagChips()
    {
        var panel = this.FindControl<WrapPanel>("TagChipsPanel");
        if (panel == null) return;
        panel.Children.Clear();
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
                            MinWidth = 20,
                            Height = 20,
                            Padding = new Thickness(0),
                            Background = Brushes.Transparent,
                            BorderThickness = new Thickness(0),
                            Foreground = GetBrush("AppTextDim"),
                            Tag = tag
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
            panel.Children.Add(chip);
        }

        // show "+" affordance when there is at least one tag (request)
        var addBtn = this.FindControl<Button>("AddTagButton");
        if (addBtn != null) addBtn.IsVisible = true;
    }

    private void RenderColorSwatches()
    {
        var panel = this.FindControl<WrapPanel>("ColorSwatchesPanel");
        if (panel == null) return;
        panel.Children.Clear();

        panel.Children.Add(MakeColorSwatch(null, Loc.T("card_color_none")));
        foreach (var hex in Palette)
            panel.Children.Add(MakeColorSwatch(hex, hex));
    }

    private Control MakeColorSwatch(string? hex, string tip)
    {
        var isSelected = string.Equals(NormalizeHex(hex), NormalizeHex(_selectedColor), StringComparison.OrdinalIgnoreCase);
        var border = new Border
        {
            Width = 24,
            Height = 24,
            CornerRadius = new CornerRadius(12),
            Margin = new Thickness(0, 0, 8, 8),
            BorderThickness = new Thickness(isSelected ? 2 : 1),
            BorderBrush = isSelected ? GetBrush("AppAccent") : GetBrush("AppBorderSoft"),
            Background = hex == null ? Brushes.Transparent : BrushFromHex(hex),
            Child = hex == null ? new TextBlock { Text = "×", HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center, Foreground = GetBrush("AppTextDim"), FontSize = 12 } : null,
            Tag = hex,
        };
        border.PointerPressed += (_, e) =>
        {
            _selectedColor = NormalizeHex(hex);
            RenderColorSwatches();
            e.Handled = true;
        };
        ToolTip.SetTip(border, tip);
        return border;
    }

    private static IBrush BrushFromHex(string hex)
    {
        try { return new SolidColorBrush(Color.Parse(hex)); } catch { return Brushes.Transparent; }
    }

    private static IBrush GetBrush(string key)
    {
        if (Application.Current?.Resources.TryGetResource(key, Avalonia.Styling.ThemeVariant.Default, out var v) == true && v is IBrush b)
            return b;
        return Brushes.Gray;
    }

    private static string? NormalizeHex(string? hex)
    {
        if (string.IsNullOrWhiteSpace(hex)) return null;
        var h = hex.Trim();
        if (!h.StartsWith("#")) h = "#" + h;
        return h;
    }

    private static IEnumerable<string> ParseTags(string? raw)
    {
        if (string.IsNullOrWhiteSpace(raw)) return Array.Empty<string>();
        return raw.Split(new[] { ',', ';', '\n', '\r' }, StringSplitOptions.RemoveEmptyEntries)
            .Select(t => t.Trim())
            .Where(t => !string.IsNullOrWhiteSpace(t))
            .Distinct(StringComparer.OrdinalIgnoreCase);
    }
}






