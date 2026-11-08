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

    private sealed class ChecklistItem { public bool Done; public string Text = ""; }

    private List<ChecklistItem> _checklist = new();

    private static List<ChecklistItem> ParseChecklist(string text)
    {
        var list = new List<ChecklistItem>();
        foreach (var raw in (text ?? "").Replace("\r\n", "\n").Split('\n'))
        {
            if (string.IsNullOrWhiteSpace(raw)) continue;
            var t = raw.TrimStart();
            if (t.StartsWith("- [x]", StringComparison.OrdinalIgnoreCase) || t.StartsWith("* [x]", StringComparison.OrdinalIgnoreCase))
                list.Add(new ChecklistItem { Done = true, Text = t.Length > 5 ? t[5..].Trim() : "" });
            else if (t.StartsWith("- [ ]", StringComparison.Ordinal) || t.StartsWith("* [ ]", StringComparison.Ordinal))
                list.Add(new ChecklistItem { Done = false, Text = t.Length > 5 ? t[5..].Trim() : "" });
            else
                list.Add(new ChecklistItem { Done = false, Text = t.TrimStart('-', '*', ' ').Trim() });
        }
        return list;
    }

    private string BuildChecklistText() =>
        string.Join("\n", _checklist.Select(i => (i.Done ? "- [x] " : "- [ ] ") + i.Text));

    private void RenderChecklist(List<ChecklistItem> items)
    {
        _checklist = items;
        ChecklistList.Children.Clear();

        if (_checklist.Count == 0)
        {
            ChecklistList.Children.Add(Hint("Пока нет задач. Добавьте первую задачу сверху."));
        }

        for (var i = 0; i < _checklist.Count; i++)
        {
            var idx = i;
            var item = _checklist[i];

            var cb = new CheckBox
            {
                IsChecked = item.Done,
                VerticalAlignment = VerticalAlignment.Center,
            };
            cb.IsCheckedChanged += (_, _) =>
            {
                if (_loading || idx >= _checklist.Count) return;
                _checklist[idx].Done = cb.IsChecked == true;
                RenderChecklist(_checklist.ToList());
                MarkDirty(); UpdateStats();
            };

            var tb = new TextBox
            {
                Text = item.Text,
                BorderThickness = new Thickness(0),
                Background = Brushes.Transparent,
                Foreground = Brush(item.Done ? "AppTextDim" : "AppText", "#d6d6d6"),
                FontSize = 14,
                VerticalAlignment = VerticalAlignment.Center,
                TextWrapping = TextWrapping.Wrap,
                Padding = new Thickness(4, 2),
                MinWidth = 200,
            };
            tb.TextChanged += (_, _) => { if (!_loading && idx < _checklist.Count) { _checklist[idx].Text = tb.Text ?? ""; MarkDirty(); UpdateStats(); } };

            var del = new Button
            {
                Content = "✕",
                Classes = { "tb-btn" },
                MinWidth = 28, Height = 26, Padding = new Thickness(0),
                VerticalAlignment = VerticalAlignment.Center,
            };
            del.Click += (_, _) =>
            {
                if (idx >= _checklist.Count) return;
                _checklist.RemoveAt(idx);
                RenderChecklist(_checklist.ToList());
                MarkDirty(); UpdateStats();
            };

            var row = new Border
            {
                Background = Brush("AppPanel2", "#252525"),
                BorderBrush = Brush("AppBorderSoft", "#3a3a3a"),
                BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(4),
                Padding = new Thickness(10, 6),
                Child = new Grid
                {
                    ColumnDefinitions = ColumnDefinitions.Parse("Auto,*,Auto"),
                    Children = { cb, tb, del }
                }
            };
            Grid.SetColumn(cb, 0);
            Grid.SetColumn(tb, 1);
            Grid.SetColumn(del, 2);
            ChecklistList.Children.Add(row);
        }

        var done = _checklist.Count(i => i.Done);
        var total = _checklist.Count;
        ChecklistProgress.Text = $"{done} из {total}";
        ChecklistBar.Maximum = Math.Max(1, total);
        ChecklistBar.Value = done;
    }

    private void AddChecklistTask(string text)
    {
        text = (text ?? "").Trim();
        if (text.Length == 0) return;
        _checklist.Add(new ChecklistItem { Done = false, Text = text });
        RenderChecklist(_checklist.ToList());
        MarkDirty(); UpdateStats();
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
        (_tomeType switch { "plain" => (Control)PlainBox, "markdown" => MarkdownBox, _ => TitleBox }).Focus();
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
