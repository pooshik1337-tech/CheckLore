using System;
using System.Collections.Generic;
using System.Linq;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Threading;
using Avalonia.VisualTree;
using CheckLore.App.ViewModels;
using CheckLore.Core.Models;

namespace CheckLore.App.Views;

public sealed class TomeSavedEventArgs : EventArgs
{
    public string Title { get; init; } = "";
    public string Content { get; init; } = "";
}

public partial class TomeWindow : Window
{
    private readonly MainWindowViewModel _appVm;
    private readonly string _filePath;
    private readonly AppSettings _settings;

    private readonly DispatcherTimer _autosaveTimer;
    private readonly DispatcherTimer _backupTimer;
    private readonly DispatcherTimer _previewTimer;

    private bool _dirty;
    private bool _closing;
    private bool _loading;
    private DateTime _lastBackup = DateTime.MinValue;
    private string _tomeType = "markdown";
    private int _outlineSelected = -1;

    public event EventHandler<TomeSavedEventArgs>? Saved;

    public TomeWindow() : this(null!, "") { }

    public TomeWindow(MainWindowViewModel appVm, string filePath)
    {
        _appVm = appVm;
        _filePath = filePath;
        _settings = appVm?.SettingsService.Load() ?? new AppSettings();

        InitializeComponent();

        _loading = true;
        var data = appVm?.TomeService.Read(filePath);
        var title = data?.Title ?? "Без названия";
        var content = data?.Content ?? "";
        _tomeType = NormalizeTomeType(data?.TomeType);

        TitleBox.Text = title;
        Title = "CheckLore — " + title;
        SelectMode(_tomeType);

        _autosaveTimer = new DispatcherTimer { Interval = TimeSpan.FromMinutes(Math.Max(0, _settings.AutosaveTomeMinutes)) };
        _autosaveTimer.Tick += (_, _) => { if (_dirty) Save(); };
        _backupTimer = new DispatcherTimer { Interval = TimeSpan.FromMinutes(Math.Max(0, _settings.BackupTomeMinutes)) };
        _backupTimer.Tick += (_, _) => BackupIfNeeded(force: true);
        _previewTimer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(220) };
        _previewTimer.Tick += (_, _) => { _previewTimer.Stop(); UpdateMarkdownPreview(); };
        _taskSwayTimer.Tick += (_, _) =>
        {
            _taskSwayAngle += (_taskSwayTarget - _taskSwayAngle) * 0.18;
            _taskSwayTarget *= 0.82;
            if (_taskDragRotate != null) _taskDragRotate.Angle = _taskSwayAngle;
            if (Math.Abs(_taskSwayAngle) < 0.05 && Math.Abs(_taskSwayTarget) < 0.05 && !_taskDragging)
                _taskSwayTimer.Stop();
        };

        TitleBox.TextChanged += (_, _) =>
        {
            if (_loading) return;
            MarkDirty();
            Title = "CheckLore — " + (string.IsNullOrWhiteSpace(TitleBox.Text) ? "Без названия" : TitleBox.Text);
        };
        PlainBox.TextChanged += (_, _) => { if (!_loading) { MarkDirty(); UpdateStats(); } };
        MarkdownBox.TextChanged += (_, _) =>
        {
            if (_loading) return;
            MarkDirty();
            UpdateStats();
            _previewTimer.Stop();
            _previewTimer.Start();
        };
        NewTaskBox.KeyDown += (_, e) =>
        {
            if (e.Key == Key.Enter) { e.Handled = true; AddChecklistTask(NewTaskBox.Text ?? ""); NewTaskBox.Text = ""; }
        };
        if (TaskSearchBox != null)
            TaskSearchBox.TextChanged += (_, _) => { if (!_loading && _tomeType == "checklist") { _loading = true; try { RenderChecklistUi(); } finally { _loading = false; } } };
        void WireFilter(CheckBox? box, CheckBox? opposite)
        {
            if (box == null) return;
            box.IsCheckedChanged += (_, _) =>
            {
                if (_loading) return;
                if (box.IsChecked == true && opposite != null) { _loading = true; try { opposite.IsChecked = false; } finally { _loading = false; } }
                if (_tomeType == "checklist") { _loading = true; try { RenderChecklistUi(); } finally { _loading = false; } }
            };
        }
        WireFilter(FilterDoneOnly, FilterUndoneOnly);
        WireFilter(FilterUndoneOnly, FilterDoneOnly);
        WireFilter(FilterStarOnly, FilterNoStarOnly);
        WireFilter(FilterNoStarOnly, FilterStarOnly);
        ModeBox.SelectionChanged += (_, _) =>
        {
            if (_loading) return;
            var next = GetSelectedMode();
            if (next == _tomeType) return;
            var text = GetCurrentText();
            _tomeType = next;
            _loading = true;
            try { LoadTextIntoCurrentMode(text); ApplyModeUi(); }
            finally { _loading = false; }
            MarkDirty();
            UpdateStats();
        };

        Opened += OnOpened;
        Closing += OnClosing;
        KeyDown += OnWindowKeyDown;

        LoadTextIntoCurrentMode(content);
        ApplyModeUi();
        _loading = false;
        UpdateStats();
    }

    // ---------- режимы ----------

    private static string NormalizeTomeType(string? type) => (type ?? "markdown").Trim().ToLowerInvariant() switch
    {
        "plain" or "text" => "plain",
        "outline" or "plan" or "structure" => "outline",
        "checklist" or "todo" or "tasks" => "checklist",
        _ => "markdown",
    };

    private string GetSelectedMode()
    {
        if (ModeBox.SelectedItem is ComboBoxItem item) return NormalizeTomeType(item.Tag as string);
        return _tomeType;
    }

    private void SelectMode(string type)
    {
        var idx = 1;
        for (var i = 0; i < ModeBox.Items.Count; i++)
        {
            if (ModeBox.Items[i] is ComboBoxItem it && string.Equals(it.Tag as string, type, StringComparison.OrdinalIgnoreCase))
            { idx = i; break; }
        }
        ModeBox.SelectedIndex = idx;
    }

    private void ApplyModeUi()
    {
        PlainView.IsVisible = _tomeType == "plain";
        MarkdownView.IsVisible = _tomeType == "markdown";
        OutlineView.IsVisible = _tomeType == "outline";
        ChecklistView.IsVisible = _tomeType == "checklist";
    }

    private string GetCurrentText() => _tomeType switch
    {
        "plain" => PlainBox.Text ?? "",
        "markdown" => MarkdownBox.Text ?? "",
        "outline" => BuildOutlineText(),
        "checklist" => BuildChecklistText(),
        _ => MarkdownBox.Text ?? "",
    };

    private void LoadTextIntoCurrentMode(string text)
    {
        switch (_tomeType)
        {
            case "plain":
                PlainBox.Text = text;
                break;
            case "markdown":
                MarkdownBox.Text = text;
                UpdateMarkdownPreview();
                break;
            case "outline":
                RenderOutline(ParseOutline(text));
                break;
            case "checklist":
                RenderChecklist(ParseChecklist(text));
                break;
        }
    }

    // ---------- markdown ----------

    private void UpdateMarkdownPreview()
    {
        if (_tomeType != "markdown") return;
        PreviewPanel.Children.Clear();
        PreviewPanel.Children.Add(MarkdownPreview.Render(MarkdownBox.Text ?? ""));
    }

    // ---------- чек-лист ----------

    private sealed class ChecklistItem
    {
        public bool Done;
        public bool Star;
        public string Text = "";
    }

    private List<ChecklistItem> _checklist = new();
    private int _taskSelected = -1;
    private Point _taskDragStart;
    private bool _taskDragging;
    private int _taskDragIndex = -1;
    private Border? _taskDragRow;
    private TranslateTransform? _taskDragTranslate;
    private RotateTransform? _taskDragRotate;
    private readonly DispatcherTimer _taskSwayTimer = new() { Interval = TimeSpan.FromMilliseconds(16) };
    private double _taskSwayAngle;
    private double _taskSwayTarget;
    private double _taskDragLastX;

    private static List<ChecklistItem> ParseChecklist(string text)
    {
        var list = new List<ChecklistItem>();
        foreach (var raw in (text ?? "").Replace("\r\n", "\n").Split('\n'))
        {
            if (string.IsNullOrWhiteSpace(raw)) continue;
            var t = raw.TrimStart();
            bool done = false, isTask = false;
            if (t.StartsWith("- [x]", StringComparison.OrdinalIgnoreCase) || t.StartsWith("* [x]", StringComparison.OrdinalIgnoreCase))
            { done = true; isTask = true; t = t.Length > 5 ? t[5..].TrimStart() : ""; }
            else if (t.StartsWith("- [ ]", StringComparison.Ordinal) || t.StartsWith("* [ ]", StringComparison.Ordinal))
            { done = false; isTask = true; t = t.Length > 5 ? t[5..].TrimStart() : ""; }
            else
                t = t.TrimStart('-', '*', ' ').Trim();

            var star = false;
            if (t.StartsWith("★") || t.StartsWith("⭐")) { star = true; t = t[1..].TrimStart(); }
            else if (t.StartsWith("[*]") || t.StartsWith("[!]")) { star = true; t = t[3..].TrimStart(); }

            if (!isTask && string.IsNullOrWhiteSpace(t) && !star) continue;
            list.Add(new ChecklistItem { Done = done, Star = star, Text = t });
        }
        return list;
    }

    private string BuildChecklistText() =>
        string.Join("\n", _checklist.Select(i => (i.Done ? "- [x] " : "- [ ] ") + (i.Star ? "★ " : "") + i.Text));

    private int TaskSortKey(ChecklistItem i, int index)
    {
        var doneRank = i.Done ? 2 : 0;
        var starRank = i.Star ? 0 : 1;
        return doneRank * 100000 + starRank * 10000 + index;
    }

    private List<int> VisibleTaskIndices()
    {
        var q = (TaskSearchBox?.Text ?? "").Trim().ToLowerInvariant();
        var doneOnly = FilterDoneOnly?.IsChecked == true;
        var undoneOnly = FilterUndoneOnly?.IsChecked == true;
        var starOnly = FilterStarOnly?.IsChecked == true;
        var noStarOnly = FilterNoStarOnly?.IsChecked == true;

        return Enumerable.Range(0, _checklist.Count)
            .Where(i =>
            {
                var it = _checklist[i];
                if (doneOnly && !it.Done) return false;
                if (undoneOnly && it.Done) return false;
                if (starOnly && !it.Star) return false;
                if (noStarOnly && it.Star) return false;
                if (q.Length > 0 && !(it.Text ?? "").ToLowerInvariant().Contains(q)) return false;
                return true;
            })
            .OrderBy(i => TaskSortKey(_checklist[i], i))
            .ToList();
    }

    private void RenderChecklist(List<ChecklistItem> items)
    {
        _checklist = items;
        _loading = true;
        try { RenderChecklistUi(); }
        finally { _loading = false; }
        UpdateTaskDetails();
    }

    private void HighlightTaskSelection()
    {
        foreach (var child in ChecklistList.Children.OfType<Border>())
        {
            if (child.Tag is not int idx) continue;
            var sel = idx == _taskSelected;
            child.Background = sel ? new SolidColorBrush(Color.FromArgb(0x28, 0x4c, 0x8d, 0xff)) : Brush("AppPanel2", "#252525");
            child.BorderBrush = sel ? Brush("AppAccent", "#4c8dff") : Brush("AppBorderSoft", "#3a3a3a");
        }
    }

    private void RenderChecklistUi()
    {
        if (ChecklistList == null) return;
        EndTaskDragVisual();
        ChecklistList.Children.Clear();

        var visible = VisibleTaskIndices();
        if (_checklist.Count == 0)
            ChecklistList.Children.Add(Hint("Пока нет задач. Введите задачу сверху и нажмите Enter."));
        else if (visible.Count == 0)
            ChecklistList.Children.Add(Hint("По текущим фильтрам/поиску задач не найдено."));

        foreach (var idx in visible)
        {
            var index = idx;
            var item = _checklist[index];
            var selected = index == _taskSelected;

            var cb = new CheckBox { IsChecked = item.Done, VerticalAlignment = VerticalAlignment.Center };
            cb.IsCheckedChanged += (_, _) =>
            {
                if (_loading || index >= _checklist.Count) return;
                _checklist[index].Done = cb.IsChecked == true;
                _loading = true; try { RenderChecklistUi(); } finally { _loading = false; }
                UpdateTaskDetails(); MarkDirty(); UpdateStats();
            };

            var starBtn = new Button
            {
                Content = item.Star ? "★" : "☆",
                Classes = { "tb-btn" },
                MinWidth = 28, Height = 26, Padding = new Thickness(0),
                Foreground = item.Star ? new SolidColorBrush(Color.Parse("#f59e0b")) : Brush("AppTextDim", "#8a8a8a"),
                VerticalAlignment = VerticalAlignment.Center,
            };
            ToolTip.SetTip(starBtn, "Важная задача (вверху списка)");
            starBtn.Click += (_, _) =>
            {
                if (_loading || index >= _checklist.Count) return;
                _checklist[index].Star = !_checklist[index].Star;
                _loading = true; try { RenderChecklistUi(); } finally { _loading = false; }
                UpdateTaskDetails(); MarkDirty(); UpdateStats();
            };

            var tb = new TextBlock
            {
                Text = string.IsNullOrWhiteSpace(item.Text) ? "…" : item.Text,
                FontSize = 14,
                Foreground = Brush(item.Done ? "AppTextDim" : "AppText", "#d6d6d6"),
                TextWrapping = TextWrapping.Wrap,
                VerticalAlignment = VerticalAlignment.Center,
                TextDecorations = item.Done ? TextDecorations.Strikethrough : null,
                Margin = new Thickness(4, 0),
            };

            var del = new Button
            {
                Content = "✕", Classes = { "tb-btn" },
                MinWidth = 28, Height = 26, Padding = new Thickness(0),
                VerticalAlignment = VerticalAlignment.Center,
            };
            ToolTip.SetTip(del, "Удалить задачу");
            del.Click += (_, _) =>
            {
                if (index >= _checklist.Count) return;
                _checklist.RemoveAt(index);
                if (_taskSelected == index) _taskSelected = -1;
                else if (_taskSelected > index) _taskSelected--;
                _loading = true; try { RenderChecklistUi(); } finally { _loading = false; }
                UpdateTaskDetails(); MarkDirty(); UpdateStats();
            };

            var grip = new TextBlock
            {
                Text = "⋮⋮", Foreground = Brush("AppTextFaint", "#5c5c5c"),
                VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, 6, 0),
                Cursor = new Cursor(StandardCursorType.SizeAll),
            };

            var content = new Grid
            {
                ColumnDefinitions = ColumnDefinitions.Parse("Auto,Auto,*,Auto,Auto"),
                Children = { grip, cb, tb, starBtn, del }
            };
            Grid.SetColumn(grip, 0); Grid.SetColumn(cb, 1); Grid.SetColumn(tb, 2);
            Grid.SetColumn(starBtn, 3); Grid.SetColumn(del, 4);

            var row = new Border
            {
                Background = selected ? new SolidColorBrush(Color.FromArgb(0x28, 0x4c, 0x8d, 0xff)) : Brush("AppPanel2", "#252525"),
                BorderBrush = selected ? Brush("AppAccent", "#4c8dff") : Brush("AppBorderSoft", "#3a3a3a"),
                BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(4),
                Padding = new Thickness(8, 7),
                Tag = index,
                Cursor = new Cursor(StandardCursorType.SizeAll),
                Child = content,
                RenderTransformOrigin = new RelativePoint(0.5, 0.5, RelativeUnit.Relative),
            };

            row.PointerPressed += (s, e) =>
            {
                if (e.Source is Button or CheckBox || (e.Source as Control)?.FindAncestorOfType<Button>() != null) return;
                if (!e.GetCurrentPoint(row).Properties.IsLeftButtonPressed) return;
                _taskSelected = index;
                HighlightTaskSelection();
                UpdateTaskDetails();
                BeginTaskDrag(row, index, e);
            };
            row.PointerMoved += (s, e) => ContinueTaskDrag(row, index, e);
            row.PointerReleased += (s, e) => FinishTaskDrag(row, index, e);

            ChecklistList.Children.Add(row);
        }

        var doneCount = _checklist.Count(i => i.Done);
        var total = _checklist.Count;
        ChecklistProgress.Text = $"{doneCount} из {total}";
        ChecklistBar.Maximum = Math.Max(1, total);
        ChecklistBar.Value = doneCount;
    }

    private void BeginTaskDrag(Border row, int index, PointerPressedEventArgs e)
    {
        _taskDragStart = e.GetPosition(ChecklistList);
        _taskDragLastX = _taskDragStart.X;
        _taskDragIndex = index;
        _taskDragging = false;
        _taskDragRow = row;
        _taskSwayAngle = 0; _taskSwayTarget = 0;
        _taskDragTranslate = new TranslateTransform();
        _taskDragRotate = new RotateTransform { Angle = 0 };
        row.RenderTransform = new TransformGroup { Children = { _taskDragTranslate, _taskDragRotate } };
        row.ZIndex = 50;
        row.BoxShadow = new BoxShadows(new BoxShadow { Blur = 16, Spread = 0, OffsetX = 0, OffsetY = 6, Color = Color.FromArgb(0x55, 0, 0, 0) });
        e.Pointer.Capture(row);
    }

    private void ContinueTaskDrag(Border row, int index, PointerEventArgs e)
    {
        if (_taskDragIndex != index || _taskDragRow != row) return;
        if (!e.GetCurrentPoint(row).Properties.IsLeftButtonPressed) return;
        var pos = e.GetPosition(ChecklistList);
        var dx = pos.X - _taskDragStart.X;
        var dy = pos.Y - _taskDragStart.Y;
        if (!_taskDragging && (Math.Abs(dx) > 4 || Math.Abs(dy) > 4)) _taskDragging = true;
        if (!_taskDragging) return;

        if (_taskDragTranslate != null)
        {
            _taskDragTranslate.X = dx * 0.08; // лёгкое "прилипание" с небольшим смещением
            _taskDragTranslate.Y = dy;
        }
        var vx = pos.X - _taskDragLastX;
        _taskDragLastX = pos.X;
        _taskSwayTarget = Math.Clamp(_taskSwayTarget + vx * 0.35, -7, 7);
        if (!_taskSwayTimer.IsEnabled) _taskSwayTimer.Start();
        e.Handled = true;
    }

    private void FinishTaskDrag(Border row, int index, PointerReleasedEventArgs e)
    {
        if (_taskDragIndex != index) return;
        var wasDragging = _taskDragging;
        var from = index;
        e.Pointer.Capture(null);

        if (wasDragging)
        {
            var y = e.GetPosition(ChecklistList).Y;
            var target = index;
            double best = double.MaxValue;
            foreach (var child in ChecklistList.Children.OfType<Border>())
            {
                if (child.Tag is not int ci) continue;
                var center = child.Bounds.Y + child.Bounds.Height / 2;
                var d = Math.Abs(center - y);
                if (d < best) { best = d; target = ci; }
            }
            if (target != from && target >= 0 && target < _checklist.Count)
            {
                var moved = _checklist[from];
                _checklist.RemoveAt(from);
                var ins = target > from ? target - 1 : target;
                ins = Math.Clamp(ins, 0, _checklist.Count);
                _checklist.Insert(ins, moved);
                _taskSelected = ins;
                MarkDirty();
            }
        }

        EndTaskDragVisual();
        _taskDragging = false; _taskDragIndex = -1; _taskDragRow = null;
        _loading = true; try { RenderChecklistUi(); } finally { _loading = false; }
        UpdateTaskDetails(); UpdateStats();
        e.Handled = wasDragging;
    }

    private void EndTaskDragVisual()
    {
        _taskSwayTimer.Stop();
        _taskSwayAngle = 0; _taskSwayTarget = 0;
        if (_taskDragRow != null)
        {
            _taskDragRow.RenderTransform = null;
            _taskDragRow.BoxShadow = default;
            _taskDragRow.ZIndex = 0;
        }
        _taskDragTranslate = null; _taskDragRotate = null;
    }

    private void UpdateTaskDetails()
    {
        if (TaskDetailPanel == null) return;
        TaskDetailPanel.Children.Clear();
        if (_taskSelected < 0 || _taskSelected >= _checklist.Count)
        {
            TaskDetailPanel.Children.Add(new TextBlock
            {
                Text = "Выберите задачу в списке, чтобы изменить её здесь.",
                FontSize = 12, Foreground = Brush("AppTextFaint", "#5c5c5c"), TextWrapping = TextWrapping.Wrap,
            });
            return;
        }
        var it = _checklist[_taskSelected];

        TaskDetailPanel.Children.Add(new TextBlock { Text = "Текст задачи", FontSize = 11, Foreground = Brush("AppTextDim", "#8a8a8a") });
        var textBox = new TextBox
        {
            Classes = { "field-input" }, Text = it.Text, AcceptsReturn = true,
            TextWrapping = TextWrapping.Wrap, MinHeight = 90,
        };
        textBox.TextChanged += (_, _) =>
        {
            if (_loading || _taskSelected < 0 || _taskSelected >= _checklist.Count) return;
            _checklist[_taskSelected].Text = textBox.Text ?? "";
            _loading = true; try { RenderChecklistUi(); } finally { _loading = false; }
            MarkDirty(); UpdateStats();
        };
        TaskDetailPanel.Children.Add(textBox);

        var doneCb = new CheckBox { Content = "Отмечено (выполнено)", IsChecked = it.Done };
        doneCb.IsCheckedChanged += (_, _) =>
        {
            if (_loading || _taskSelected < 0) return;
            _checklist[_taskSelected].Done = doneCb.IsChecked == true;
            _loading = true; try { RenderChecklistUi(); } finally { _loading = false; }
            UpdateTaskDetails(); MarkDirty(); UpdateStats();
        };
        TaskDetailPanel.Children.Add(doneCb);

        var starCb = new CheckBox { Content = "Важная (★ вверху списка)", IsChecked = it.Star };
        starCb.IsCheckedChanged += (_, _) =>
        {
            if (_loading || _taskSelected < 0) return;
            _checklist[_taskSelected].Star = starCb.IsChecked == true;
            _loading = true; try { RenderChecklistUi(); } finally { _loading = false; }
            UpdateTaskDetails(); MarkDirty(); UpdateStats();
        };
        TaskDetailPanel.Children.Add(starCb);

        var del = new Button { Content = "Удалить задачу", Classes = { "welcome-btn" }, Height = 32, HorizontalAlignment = HorizontalAlignment.Left };
        del.Click += (_, _) =>
        {
            if (_taskSelected < 0 || _taskSelected >= _checklist.Count) return;
            _checklist.RemoveAt(_taskSelected); _taskSelected = -1;
            _loading = true; try { RenderChecklistUi(); } finally { _loading = false; }
            UpdateTaskDetails(); MarkDirty(); UpdateStats();
        };
        TaskDetailPanel.Children.Add(del);
    }

    private void AddChecklistTask(string text)
    {
        text = (text ?? "").Trim();
        if (text.Length == 0) return;
        _checklist.Add(new ChecklistItem { Done = false, Star = false, Text = text });
        _taskSelected = _checklist.Count - 1;
        _loading = true; try { RenderChecklistUi(); } finally { _loading = false; }
        UpdateTaskDetails(); MarkDirty(); UpdateStats();
        NewTaskBox?.Focus();
    }

    // ---------- план / структура ----------

    private sealed class OutlineItem { public int Level; public string Text = ""; }

    private List<OutlineItem> _outline = new();

    private static List<OutlineItem> ParseOutline(string text)
    {
        var list = new List<OutlineItem>();
        foreach (var raw in (text ?? "").Replace("\r\n", "\n").Split('\n'))
        {
            if (raw.Length == 0) continue;
            var indent = 0;
            foreach (var ch in raw)
            {
                if (ch == ' ') indent++;
                else if (ch == '\t') indent += 2;
                else break;
            }
            var clean = raw.TrimStart().TrimStart('-', '*', '•').Trim();
            if (clean.Length == 0 && raw.Trim().Length == 0) continue;
            list.Add(new OutlineItem { Level = Math.Min(indent / 2, 8), Text = clean });
        }
        return list;
    }

    private string BuildOutlineText() =>
        string.Join("\n", _outline.Select(i => new string(' ', i.Level * 2) + "- " + i.Text));

    private void RenderOutline(List<OutlineItem> items)
    {
        _outline = items;
        if (_outlineSelected >= _outline.Count) _outlineSelected = _outline.Count - 1;
        OutlineList.Children.Clear();

        if (_outline.Count == 0)
        {
            OutlineList.Children.Add(Hint("Пустой план. Нажмите «+ Пункт», чтобы добавить первый шаг."));
        }

        for (var i = 0; i < _outline.Count; i++)
        {
            var idx = i;
            var item = _outline[i];
            var selected = idx == _outlineSelected;
            var marker = item.Level == 0 ? "▸" : "•";

            var tb = new TextBox
            {
                Text = item.Text,
                BorderThickness = new Thickness(0),
                Background = Brushes.Transparent,
                Foreground = Brush(item.Level == 0 ? "AppText" : "AppTextDim", "#d6d6d6"),
                FontSize = item.Level == 0 ? 15 : 14,
                FontWeight = item.Level == 0 ? FontWeight.SemiBold : FontWeight.Normal,
                TextWrapping = TextWrapping.Wrap,
                Padding = new Thickness(4, 3),
                MinWidth = 200,
            };
            tb.TextChanged += (_, _) => { if (!_loading && idx < _outline.Count) { _outline[idx].Text = tb.Text ?? ""; MarkDirty(); UpdateStats(); } };
            tb.GotFocus += (_, _) => { _outlineSelected = idx; HighlightOutlineSelection(); };

            var row = new Border
            {
                Background = selected ? new SolidColorBrush(Color.FromArgb(0x28, 0x4c, 0x8d, 0xff)) : Brushes.Transparent,
                BorderBrush = selected ? Brush("AppAccent", "#4c8dff") : Brushes.Transparent,
                BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(3),
                Padding = new Thickness(8, 2),
                Margin = new Thickness(item.Level * 24, 0, 0, 0),
                Tag = idx,
                Child = new Grid
                {
                    ColumnDefinitions = ColumnDefinitions.Parse("Auto,*"),
                    Children =
                    {
                        new TextBlock { Text = marker, Foreground = Brush("AppAccent", "#4c8dff"), Margin = new Thickness(0,6,8,0), FontSize=12 },
                        tb
                    }
                }
            };
            Grid.SetColumn(tb, 1);
            row.PointerPressed += (_, e) =>
            {
                if (e.GetCurrentPoint(row).Properties.IsLeftButtonPressed)
                { _outlineSelected = idx; HighlightOutlineSelection(); }
            };
            OutlineList.Children.Add(row);
        }
    }

    private void HighlightOutlineSelection()
    {
        foreach (var child in OutlineList.Children.OfType<Border>())
        {
            if (child.Tag is not int idx) continue;
            var sel = idx == _outlineSelected;
            child.Background = sel ? new SolidColorBrush(Color.FromArgb(0x28, 0x4c, 0x8d, 0xff)) : Brushes.Transparent;
            child.BorderBrush = sel ? Brush("AppAccent", "#4c8dff") : Brushes.Transparent;
        }
    }

    private void EnsureOutlineSelection()
    {
        if (_outline.Count == 0) { _outlineSelected = -1; return; }
        if (_outlineSelected < 0) _outlineSelected = 0;
        if (_outlineSelected >= _outline.Count) _outlineSelected = _outline.Count - 1;
    }

    private void OnOutlineAdd(object? sender, RoutedEventArgs e)
    {
        EnsureOutlineSelection();
        var level = _outlineSelected >= 0 && _outlineSelected < _outline.Count ? _outline[_outlineSelected].Level : 0;
        var insert = Math.Clamp(_outlineSelected + 1, 0, _outline.Count);
        _outline.Insert(insert, new OutlineItem { Level = level, Text = "Новый пункт" });
        _outlineSelected = insert;
        RenderOutline(_outline.ToList());
        MarkDirty(); UpdateStats();
        FocusOutlineSelected();
    }
    private void OnOutlineIndent(object? sender, RoutedEventArgs e)
    {
        EnsureOutlineSelection(); if (_outlineSelected < 0) return;
        _outline[_outlineSelected].Level = Math.Min(8, _outline[_outlineSelected].Level + 1);
        RenderOutline(_outline.ToList()); MarkDirty(); FocusOutlineSelected();
    }
    private void OnOutlineOutdent(object? sender, RoutedEventArgs e)
    {
        EnsureOutlineSelection(); if (_outlineSelected < 0) return;
        _outline[_outlineSelected].Level = Math.Max(0, _outline[_outlineSelected].Level - 1);
        RenderOutline(_outline.ToList()); MarkDirty(); FocusOutlineSelected();
    }
    private void OnOutlineUp(object? sender, RoutedEventArgs e)
    {
        EnsureOutlineSelection(); if (_outlineSelected <= 0) return;
        (_outline[_outlineSelected - 1], _outline[_outlineSelected]) = (_outline[_outlineSelected], _outline[_outlineSelected - 1]);
        _outlineSelected--; RenderOutline(_outline.ToList()); MarkDirty(); FocusOutlineSelected();
    }
    private void OnOutlineDown(object? sender, RoutedEventArgs e)
    {
        EnsureOutlineSelection(); if (_outlineSelected < 0 || _outlineSelected >= _outline.Count - 1) return;
        (_outline[_outlineSelected + 1], _outline[_outlineSelected]) = (_outline[_outlineSelected], _outline[_outlineSelected + 1]);
        _outlineSelected++; RenderOutline(_outline.ToList()); MarkDirty(); FocusOutlineSelected();
    }
    private void OnOutlineDelete(object? sender, RoutedEventArgs e)
    {
        EnsureOutlineSelection(); if (_outlineSelected < 0) return;
        _outline.RemoveAt(_outlineSelected);
        if (_outlineSelected >= _outline.Count) _outlineSelected = _outline.Count - 1;
        RenderOutline(_outline.ToList()); MarkDirty(); UpdateStats();
    }

    private void FocusOutlineSelected()
    {
        // Best-effort: focus the textbox in the selected row.
        if (_outlineSelected < 0) return;
        var row = OutlineList.Children.OfType<Border>().FirstOrDefault(b => b.Tag is int i && i == _outlineSelected);
        var tb = (row?.Child as Grid)?.Children.OfType<TextBox>().FirstOrDefault();
        if (tb != null)
        {
            tb.Focus();
            tb.CaretIndex = tb.Text?.Length ?? 0;
        }
    }

    // ---------- сохранение / окно ----------

    private void MarkDirty()
    {
        _dirty = true;
        SaveStatus.Text = "Изменено…";
    }

    private void UpdateStats()
    {
        var text = GetCurrentText() ?? "";
        var words = text.Split(new[] { ' ', '\t', '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries).Length;
        var lines = text.Length == 0 ? 0 : text.Count(c => c == '\n') + 1;
        var extra = _tomeType switch
        {
            "checklist" => $" · задач: {_checklist.Count}, готово: {_checklist.Count(i => i.Done)}",
            "outline" => $" · пунктов: {_outline.Count}",
            _ => "",
        };
        StatsText.Text = $"{text.Length} символов · {words} слов · {lines} строк{extra}";
    }

    private bool Save()
    {
        var title = string.IsNullOrWhiteSpace(TitleBox.Text) ? "Без названия" : TitleBox.Text.Trim();
        var content = GetCurrentText();
        var ok = _appVm?.TomeService.Write(_filePath, title, content, _tomeType) ?? false;
        if (ok)
        {
            _dirty = false;
            SaveStatus.Text = $"Сохранено в {DateTime.Now:HH:mm:ss}";
            Saved?.Invoke(this, new TomeSavedEventArgs { Title = title, Content = content });
            BackupIfNeeded(force: false);
        }
        else SaveStatus.Text = "Ошибка сохранения";
        return ok;
    }

    private void BackupIfNeeded(bool force)
    {
        if (_settings.BackupTomeMinutes <= 0 && !force) return;
        if (!force && DateTime.UtcNow - _lastBackup < TimeSpan.FromMinutes(Math.Max(1, _settings.BackupTomeMinutes))) return;
        _lastBackup = DateTime.UtcNow;
        _appVm?.TomeService.Backup(_filePath);
    }

    private void OnOpened(object? sender, EventArgs e)
    {
        RestoreWindowState();
        if (_settings.AutosaveTomeMinutes > 0) _autosaveTimer.Start();
        if (_settings.BackupTomeMinutes > 0) _backupTimer.Start();
        switch (_tomeType)
        {
            case "plain": PlainBox.Focus(); break;
            case "markdown": MarkdownBox.Focus(); break;
            case "outline":
                if (_outline.Count == 0) { _outline.Add(new OutlineItem { Level = 0, Text = "" }); RenderOutline(_outline.ToList()); }
                _outlineSelected = Math.Max(0, _outlineSelected);
                FocusOutlineSelected();
                if (!OutlineList.Children.OfType<Border>().Any()) TitleBox.Focus();
                break;
            case "checklist":
                NewTaskBox.Focus();
                break;
            default:
                TitleBox.Focus(); break;
        }
    }

    private void RestoreWindowState()
    {
        var st = _appVm?.StateService.Load().TomeWindowState;
        if (st == null) return;
        if (st.Width > 400 && st.Height > 300) { Width = st.Width; Height = st.Height; }
        if (st.X is { } x && st.Y is { } y) Position = new PixelPoint((int)x, (int)y);
        if (st.Maximized) WindowState = WindowState.Maximized;
    }

    private void SaveWindowState()
    {
        _appVm?.StateService.Patch(s =>
        {
            s.TomeWindowState = new WindowBounds
            {
                Width = Width, Height = Height,
                Maximized = WindowState == WindowState.Maximized,
                X = WindowState == WindowState.Maximized ? null : Position.X,
                Y = WindowState == WindowState.Maximized ? null : Position.Y,
            };
        });
    }

    private void OnClosing(object? sender, WindowClosingEventArgs e)
    {
        if (_closing) return;
        _closing = true;
        _autosaveTimer.Stop(); _backupTimer.Stop(); _previewTimer.Stop();
        if (_dirty) Save();
        SaveWindowState();
    }

    private void OnTopbarPointerPressed(object? sender, PointerPressedEventArgs e)
    {
        if (!e.GetCurrentPoint(this).Properties.IsLeftButtonPressed) return;
        if (e.Source is Control c && c.FindAncestorOfType<Button>() != null) return;
        if (e.Source is TextBox or ComboBox) return;
        BeginMoveDrag(e);
    }

    private void OnMinimizeClick(object? sender, RoutedEventArgs e) => WindowState = WindowState.Minimized;
    private void OnMaximizeClick(object? sender, RoutedEventArgs e) =>
        WindowState = WindowState == WindowState.Maximized ? WindowState.Normal : WindowState.Maximized;
    private void OnCloseClick(object? sender, RoutedEventArgs e) => Close();
    private void OnSaveClick(object? sender, RoutedEventArgs e) => Save();

    private void OnWindowKeyDown(object? sender, KeyEventArgs e)
    {
        var ctrl = e.KeyModifiers.HasFlag(KeyModifiers.Control);
        if (!ctrl) return;
        if (e.Key == Key.S) { e.Handled = true; Save(); }
        else if (e.Key == Key.B && _tomeType == "markdown") { e.Handled = true; WrapSelection("**", "**", "жирный текст"); }
        else if (e.Key == Key.I && _tomeType == "markdown") { e.Handled = true; WrapSelection("*", "*", "курсив"); }
    }

    // ---------- форматирование markdown ----------

    private TextBox? ActiveMarkdownBox => _tomeType == "markdown" ? MarkdownBox : null;
    private void OnH1Click(object? sender, RoutedEventArgs e) => PrefixLines("# ");
    private void OnH2Click(object? sender, RoutedEventArgs e) => PrefixLines("## ");
    private void OnH3Click(object? sender, RoutedEventArgs e) => PrefixLines("### ");
    private void OnBoldClick(object? sender, RoutedEventArgs e) => WrapSelection("**", "**", "жирный текст");
    private void OnItalicClick(object? sender, RoutedEventArgs e) => WrapSelection("*", "*", "курсив");
    private void OnStrikeClick(object? sender, RoutedEventArgs e) => WrapSelection("~~", "~~", "зачёркнутый текст");
    private void OnCodeClick(object? sender, RoutedEventArgs e) => WrapSelection("`", "`", "код");
    private void OnBulletClick(object? sender, RoutedEventArgs e) => PrefixLines("- ");
    private void OnNumberClick(object? sender, RoutedEventArgs e) => PrefixLines("1. ");
    private void OnQuoteClick(object? sender, RoutedEventArgs e) => PrefixLines("> ");
    private void OnLinkClick(object? sender, RoutedEventArgs e) => WrapSelection("[", "](https://example.com)", "текст ссылки");
    private void OnHrClick(object? sender, RoutedEventArgs e)
    {
        var editor = ActiveMarkdownBox; if (editor == null) return;
        var index = editor.CaretIndex; var text = editor.Text ?? "";
        editor.Text = text.Insert(Math.Clamp(index, 0, text.Length), "\n\n---\n\n");
        editor.CaretIndex = Math.Clamp(index + 7, 0, editor.Text.Length);
        editor.Focus(); MarkDirty();
    }

    private void WrapSelection(string prefix, string suffix, string placeholder)
    {
        var editor = ActiveMarkdownBox; if (editor == null) return;
        var text = editor.Text ?? "";
        var start = Math.Min(editor.SelectionStart, editor.SelectionEnd);
        var end = Math.Max(editor.SelectionStart, editor.SelectionEnd);
        if (start < 0) start = 0; if (end > text.Length) end = text.Length;
        var selected = text[start..end];
        var insert = string.IsNullOrEmpty(selected) ? placeholder : selected;
        var replacement = prefix + insert + suffix;
        editor.Text = text[..start] + replacement + text[end..];
        editor.SelectionStart = start + prefix.Length;
        editor.SelectionEnd = start + prefix.Length + insert.Length;
        editor.Focus(); MarkDirty();
    }

    private void PrefixLines(string prefix)
    {
        var editor = ActiveMarkdownBox; if (editor == null) return;
        var text = editor.Text ?? "";
        var start = Math.Min(editor.SelectionStart, editor.SelectionEnd);
        var end = Math.Max(editor.SelectionStart, editor.SelectionEnd);
        if (start < 0) start = 0; if (end > text.Length) end = text.Length;
        var lineStart = text.LastIndexOf('\n', Math.Max(0, start - 1)) + 1;
        var lineEnd = text.IndexOf('\n', end); if (lineEnd < 0) lineEnd = text.Length;
        var block = text[lineStart..lineEnd];
        var replaced = string.Join("\n", block.Split('\n').Select(l => prefix + l));
        editor.Text = text[..lineStart] + replaced + text[lineEnd..];
        editor.SelectionStart = lineStart;
        editor.SelectionEnd = lineStart + replaced.Length;
        editor.Focus(); MarkDirty();
    }

    private static IBrush Brush(string key, string fallback)
    {
        if (Application.Current?.Resources.TryGetValue(key, out var v) == true && v is IBrush b) return b;
        return new SolidColorBrush(Color.Parse(fallback));
    }

    private static Control Hint(string text) => new TextBlock
    {
        Text = text, FontSize = 13,
        Foreground = Brush("AppTextFaint", "#5c5c5c"),
        TextWrapping = TextWrapping.Wrap,
    };
}
