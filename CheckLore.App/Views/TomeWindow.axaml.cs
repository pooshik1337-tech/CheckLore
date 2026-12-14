using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Notifications;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Platform.Storage;
using Avalonia.Threading;
using Avalonia.VisualTree;
using CheckLore.App.ViewModels;
using CheckLore.App.Services;
using CheckLore.Core.Models;
using CheckLore.Core.Services;

namespace CheckLore.App.Views;

public sealed class TomeSavedEventArgs : EventArgs
{
    public string Title { get; init; } = "";
    public string Content { get; init; } = "";
    public string TomeType { get; init; } = "markdown";
}

public partial class TomeWindow : Window
{
    private readonly MainWindowViewModel _appVm;
    private readonly string _filePath;
    private readonly AppSettings _settings;

    private readonly DispatcherTimer _autosaveTimer;
    private readonly DispatcherTimer _backupTimer;
    private readonly DispatcherTimer _previewTimer;
    private readonly SoundService _sound = new();
    private EventHandler? _soundStateHandler;

    private bool _dirty;
    private bool _closing;
    private bool _loading;
    private DateTime _lastBackup = DateTime.MinValue;
    private string _tomeType = "markdown";
    private int _outlineSelected = -1;
    private bool _tocVisible = true;
    private bool _searchVisible;

    public event EventHandler<TomeSavedEventArgs>? Saved;

    public TomeWindow() : this(null!, "") { }

    public TomeWindow(MainWindowViewModel appVm, string filePath)
    {
        _appVm = appVm;
        _filePath = filePath;
        _settings = appVm?.SettingsService.Load() ?? new AppSettings();

        InitializeComponent();
        CheckLore.App.Services.SpellCheckTextBoxHelper.AttachToWindow(this);

        _loading = true;
        var data = appVm?.TomeService.Read(filePath);
        var title = data?.Title ?? Loc.T("tome_untitled");
        var content = data?.Content ?? "";
        _tomeType = NormalizeTomeType(data?.TomeType);

        TitleBox.Text = title;
        Title = title;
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
            Title = (string.IsNullOrWhiteSpace(TitleBox.Text) ? Loc.T("tome_untitled") : TitleBox.Text);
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

        // оглавление / поиск / PDF
        TocToggleBtn.Click += (_, _) => SetTocVisible(!_tocVisible);
        TocRefreshBtn.Click += (_, _) => RefreshToc();
        SearchToggleBtn.Click += (_, _) => SetSearchVisible(!_searchVisible);
        SearchCloseBtn.Click += (_, _) => SetSearchVisible(false);
        SearchNextBtn.Click += (_, _) => FindNext(true);
        SearchPrevBtn.Click += (_, _) => FindNext(false);
        ReplaceBtn.Click += (_, _) => ReplaceCurrent();
        ReplaceAllBtn.Click += (_, _) => ReplaceAll();
        PdfExportBtn.Click += OnPdfExportClick;
        SearchBox.KeyDown += (_, e) =>
        {
            if (e.Key == Key.Enter) { e.Handled = true; FindNext(!e.KeyModifiers.HasFlag(KeyModifiers.Shift)); }
            else if (e.Key == Key.Escape) { e.Handled = true; SetSearchVisible(false); }
        };
        ReplaceBox.KeyDown += (_, e) =>
        {
            if (e.Key == Key.Enter) { e.Handled = true; ReplaceCurrent(); }
            else if (e.Key == Key.Escape) { e.Handled = true; SetSearchVisible(false); }
        };
        TocPanel.IsVisible = _tocVisible;
        TocSplitter.IsVisible = _tocVisible;
        SearchBar.IsVisible = _searchVisible;
        NewTaskBox.KeyDown += (_, e) =>
        {
            if (e.Key == Key.Enter) { e.Handled = true; AddChecklistTask(NewTaskBox.Text ?? ""); NewTaskBox.Text = ""; }
        };
        if (TaskSearchBox != null)
            TaskSearchBox.TextChanged += (_, _) => { if (!_loading && _tomeType == "checklist") { _loading = true; try { RenderChecklistUi(); } finally { _loading = false; } } };

        void WireFilterBtn(Button? btn, Func<bool> get, Action<bool> set, Func<bool> getOpp, Action<bool> setOpp)
        {
            if (btn == null) return;
            btn.Click += (_, _) =>
            {
                if (_loading) return;
                set(!get());
                if (get() && getOpp()) setOpp(false);
                UpdateFilterBtnStyles();
                if (_tomeType == "checklist") { _loading = true; try { RenderChecklistUi(); } finally { _loading = false; } }
            };
        }
        WireFilterBtn(FilterDoneOnlyBtn, () => _filterDoneOnly, v => _filterDoneOnly = v, () => _filterUndoneOnly, v => _filterUndoneOnly = v);
        WireFilterBtn(FilterUndoneOnlyBtn, () => _filterUndoneOnly, v => _filterUndoneOnly = v, () => _filterDoneOnly, v => _filterDoneOnly = v);
        WireFilterBtn(FilterStarOnlyBtn, () => _filterStarOnly, v => _filterStarOnly = v, () => _filterNoStarOnly, v => _filterNoStarOnly = v);
        WireFilterBtn(FilterNoStarOnlyBtn, () => _filterNoStarOnly, v => _filterNoStarOnly = v, () => _filterStarOnly, v => _filterStarOnly = v);
        UpdateFilterBtnStyles();
        InitSoundBar();
        InitTypographyControls();
        InitWordGoalAndPomodoro();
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

        Loc.LanguageChanged += OnLanguageChanged;
        Closed += (_, _) => Loc.LanguageChanged -= OnLanguageChanged;
    }

    private void OnLanguageChanged()
        => Dispatcher.UIThread.Post(() =>
        {
            UpdateStats();
            if (_tomeType == "checklist")
            {
                _loading = true;
                try { RenderChecklistUi(); UpdateTaskDetails(); }
                finally { _loading = false; }
            }
            else if (_tomeType == "outline") RenderOutline(_outline.ToList());
            // "Изменено..." не показываем по требованию UI
        });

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
        if (_tocVisible) RefreshToc();
    }

    // ---------- оглавление / поиск / PDF ----------

    private void SetTocVisible(bool visible)
    {
        _tocVisible = visible;
        TocPanel.IsVisible = visible;
        TocSplitter.IsVisible = visible;
        if (visible) RefreshToc();
    }

    private void RefreshToc()
    {
        if (!_tocVisible || TocList == null) return;
        TocList.Children.Clear();

        var headings = MarkdownPreview.ExtractHeadings(MarkdownBox.Text ?? "");
        if (headings.Count == 0)
        {
            TocList.Children.Add(new TextBlock
            {
                Text = Loc.T("tome_toc_empty"),
                FontSize = 12,
                Foreground = Brush("AppTextFaint", "#5c5c5c"),
                TextWrapping = TextWrapping.Wrap,
                Margin = new Thickness(2, 6, 2, 0),
            });
            return;
        }

        foreach (var heading in headings)
        {
            var btn = new Button
            {
                Content = heading.Text,
                Tag = heading,
                Classes = { "toc-item" },
                Padding = new Thickness(8 + Math.Max(0, heading.Level - 1) * 12, 4, 8, 4),
                HorizontalContentAlignment = HorizontalAlignment.Left,
            };
            btn.Click += (_, _) => ScrollToHeading(heading);
            TocList.Children.Add(btn);
        }
    }

    private void ScrollToHeading(MarkdownPreview.MarkdownHeading heading)
    {
        var text = MarkdownBox.Text ?? "";
        var pos = Math.Clamp(heading.SourceIndex, 0, text.Length);
        MarkdownBox.Focus();
        MarkdownBox.SelectionStart = pos;
        MarkdownBox.SelectionEnd = pos;
        ScrollEditorToOffset(pos);

        var target = PreviewPanel.GetVisualDescendants().OfType<TextBlock>()
            .FirstOrDefault(t => t.Tag is int idx && idx == heading.SourceIndex);
        target?.BringIntoView();
    }

    private void ScrollEditorToOffset(int offset)
    {
        var text = MarkdownBox.Text ?? "";
        var pos = Math.Clamp(offset, 0, text.Length);
        var line = 0;
        for (var i = 0; i < pos; i++) if (text[i] == '\n') line++;
        var lineHeight = Math.Max(12, MarkdownBox.FontSize * 1.45);
        var sv = MarkdownBox.GetVisualDescendants().OfType<ScrollViewer>().FirstOrDefault();
        if (sv == null) return;
        var target = Math.Max(0, line * lineHeight - sv.Viewport.Height / 3);
        sv.Offset = new Vector(sv.Offset.X, target);
    }

    private void SetSearchVisible(bool visible)
    {
        _searchVisible = visible;
        SearchBar.IsVisible = visible;
        if (visible)
        {
            SearchBox.Focus();
            SearchBox.SelectAll();
        }
        else
        {
            MarkdownBox.Focus();
        }
    }

    private bool FindNext(bool forward)
    {
        var query = SearchBox.Text ?? "";
        if (query.Length == 0) { SearchBox.Focus(); return false; }
        var text = MarkdownBox.Text ?? "";
        if (text.Length == 0) return false;

        var selStart = Math.Min(MarkdownBox.SelectionStart, MarkdownBox.SelectionEnd);
        var selEnd = Math.Max(MarkdownBox.SelectionStart, MarkdownBox.SelectionEnd);
        var index = -1;

        if (forward)
        {
            var from = Math.Clamp(selEnd, 0, text.Length);
            index = text.IndexOf(query, from, StringComparison.OrdinalIgnoreCase);
            if (index < 0) index = text.IndexOf(query, 0, StringComparison.OrdinalIgnoreCase);
        }
        else
        {
            var from = Math.Clamp(selStart - 1, 0, text.Length - 1);
            index = text.LastIndexOf(query, from, StringComparison.OrdinalIgnoreCase);
            if (index < 0) index = text.LastIndexOf(query, StringComparison.OrdinalIgnoreCase);
        }

        if (index < 0)
        {
            SearchBox.Focus();
            SearchBox.SelectAll();
            return false;
        }

        MarkdownBox.Focus();
        MarkdownBox.SelectionStart = index;
        MarkdownBox.SelectionEnd = index + query.Length;
        ScrollEditorToOffset(index);
        return true;
    }

    private void ReplaceCurrent()
    {
        var query = SearchBox.Text ?? "";
        if (query.Length == 0) return;
        var replacement = ReplaceBox.Text ?? "";
        var text = MarkdownBox.Text ?? "";
        var start = Math.Min(MarkdownBox.SelectionStart, MarkdownBox.SelectionEnd);
        var end = Math.Max(MarkdownBox.SelectionStart, MarkdownBox.SelectionEnd);

        // Заменяем текущее выделение, если оно совпадает с запросом.
        // Иначе ищем ближайшее вхождение от каретки — кнопка «Заменить»
        // должна работать даже после потери фокуса редактором.
        if (start < 0) start = 0;
        if (end > text.Length) end = text.Length;
        var selectionMatches = end > start && start <= text.Length &&
            string.Equals(text[start..end], query, StringComparison.OrdinalIgnoreCase);

        if (!selectionMatches)
        {
            var from = Math.Clamp(start, 0, text.Length);
            start = text.IndexOf(query, from, StringComparison.OrdinalIgnoreCase);
            if (start < 0) start = text.IndexOf(query, 0, StringComparison.OrdinalIgnoreCase);
            if (start < 0)
            {
                SearchBox.Focus();
                SearchBox.SelectAll();
                return;
            }
            end = start + query.Length;
        }

        MarkdownBox.Text = text[..start] + replacement + text[end..];
        MarkdownBox.SelectionStart = start;
        MarkdownBox.SelectionEnd = start + replacement.Length;
        MarkDirty();
        UpdateStats();

        FindNext(true);
    }

    private void ReplaceAll()
    {
        var query = SearchBox.Text ?? "";
        if (query.Length == 0) return;
        var replacement = ReplaceBox.Text ?? "";
        var text = MarkdownBox.Text ?? "";
        var sb = new StringBuilder(text.Length);
        var count = 0;
        var i = 0;
        while (i < text.Length)
        {
            var idx = text.IndexOf(query, i, StringComparison.OrdinalIgnoreCase);
            if (idx < 0) { sb.Append(text, i, text.Length - i); break; }
            sb.Append(text, i, idx - i);
            sb.Append(replacement);
            i = idx + query.Length;
            count++;
        }

        if (count == 0) return;
        MarkdownBox.Text = sb.ToString();
        MarkDirty();
        UpdateStats();
        SaveStatus.Text = Loc.F("tome_replaced", count);
    }

    private async void OnPdfExportClick(object? sender, RoutedEventArgs e)
    {
        try
        {
            if (_dirty) Save();

            var title = string.IsNullOrWhiteSpace(TitleBox.Text) ? Loc.T("tome_untitled") : TitleBox.Text.Trim();
            var safe = new string(title.Select(c => Path.GetInvalidFileNameChars().Contains(c) ? '_' : c).ToArray()).Trim();
            if (safe.Length == 0) safe = "tome";

            var file = await StorageProvider.SaveFilePickerAsync(new FilePickerSaveOptions
            {
                Title = Loc.T("tome_pdf_export"),
                SuggestedFileName = safe + ".pdf",
                DefaultExtension = "pdf",
                FileTypeChoices = new[]
                {
                    new FilePickerFileType("PDF") { Patterns = new[] { "*.pdf" } },
                    new FilePickerFileType(Loc.T("filetype_all")) { Patterns = new[] { "*.*" } },
                },
            });
            if (file == null) return;

            var dest = file.TryGetLocalPath();
            if (dest == null)
            {
                await MessageBoxHelper.InfoAsync(this, Loc.T("tome_pdf_dialog_title"), Loc.T("tome_pdf_no_path"));
                return;
            }

            var content = GetCurrentText();
            var type = _tomeType;
            var ok = await Task.Run(() => TomePdfExporter.Export(content, title, dest, type));
            if (ok) SaveStatus.Text = Loc.T("tome_pdf_saved");
            else await MessageBoxHelper.InfoAsync(this, Loc.T("tome_pdf_dialog_title"),
                Loc.T("tome_pdf_error_retry") +
                (string.IsNullOrEmpty(TomePdfExporter.LastError) ? "" : "\n\n" + TomePdfExporter.LastError));
        }
        catch (Exception ex)
        {
            await MessageBoxHelper.InfoAsync(this, Loc.T("tome_pdf_dialog_title"), Loc.F("tome_pdf_exception", ex.Message));
        }
    }

    // ---------- чек-лист (чистая реализация) ----------

    private sealed class ChecklistItem
    {
        public bool Done;
        public bool Star;
        public string Text = "";
        public string Description = "";
    }

    private readonly List<ChecklistItem> _checklist = new();
    private int _taskSelected = -1;

    // фильтры (иконки-кнопки)
    private bool _filterDoneOnly, _filterUndoneOnly, _filterStarOnly, _filterNoStarOnly;

    // перетаскивание
    private bool _taskDragging;
    private bool _taskDragOverDelete;
    private int _taskDragIndex = -1;
    private int _taskDragTarget = -1;
    private Border? _taskDragRow;
    private Border? _taskDragGhost;
    private Point _taskDragGrabOffset;
    private Point _taskDragPressPos;
    private double _taskDragLastX;
    private readonly DispatcherTimer _taskSwayTimer = new() { Interval = TimeSpan.FromMilliseconds(16) };
    private double _taskSwayAngle, _taskSwayTarget;

    private static List<ChecklistItem> ParseChecklist(string text)
    {
        var list = new List<ChecklistItem>();
        ChecklistItem? cur = null;
        foreach (var raw in (text ?? "").Replace("\r\n", "\n").Split('\n'))
        {
            if (string.IsNullOrWhiteSpace(raw)) continue;
            var t = raw.TrimStart();
            bool done = false, isTask = false;
            if (t.StartsWith("- [x]", StringComparison.OrdinalIgnoreCase) || t.StartsWith("* [x]", StringComparison.OrdinalIgnoreCase))
            { done = true; isTask = true; t = t.Length > 5 ? t[5..].TrimStart() : ""; }
            else if (t.StartsWith("- [ ]", StringComparison.Ordinal) || t.StartsWith("* [ ]", StringComparison.Ordinal))
            { isTask = true; t = t.Length > 5 ? t[5..].TrimStart() : ""; }

            if (isTask)
            {
                var star = t.StartsWith("★") || t.StartsWith("⭐") || t.StartsWith("[*]") || t.StartsWith("[!]");
                if (t.StartsWith("★") || t.StartsWith("⭐")) t = t[1..].TrimStart();
                else if (t.StartsWith("[*]") || t.StartsWith("[!]")) t = t[3..].TrimStart();
                cur = new ChecklistItem { Done = done, Star = star, Text = t };
                list.Add(cur);
                continue;
            }

            if (cur != null && raw.Length > 0 && char.IsWhiteSpace(raw[0]))
            {
                var d = raw.Trim();
                if (d.StartsWith(">")) d = d[1..].TrimStart();
                if (d.Length > 0) cur.Description = string.IsNullOrEmpty(cur.Description) ? d : cur.Description + "\n" + d;
                continue;
            }

            t = raw.TrimStart('-', '*', ' ').Trim();
            if (t.Length == 0) continue;
            var starFb = t.StartsWith("★") || t.StartsWith("⭐");
            if (starFb) t = t[1..].TrimStart();
            cur = new ChecklistItem { Text = t, Star = starFb };
            list.Add(cur);
        }
        return list;
    }

    private string BuildChecklistText() => string.Join("\n", _checklist.Select(i =>
    {
        var line = (i.Done ? "- [x] " : "- [ ] ") + (i.Star ? "★ " : "") + (i.Text ?? "");
        if (!string.IsNullOrWhiteSpace(i.Description))
            line += "\n" + string.Join("\n", i.Description.Replace("\r\n", "\n").Split('\n')
                .Where(l => !string.IsNullOrWhiteSpace(l)).Select(l => "  " + l.Trim()));
        return line;
    }));

    // Сорт: активные выше выполненных; ★ выше обычных; в группах — исходный порядок
    private static int TaskSortKey(ChecklistItem i, int index) => (i.Done ? 2 : 0) * 10000 + (i.Star ? 0 : 1) * 100 + index;

    private void UpdateFilterBtnStyles()
    {
        void Set(Button? b, bool on)
        {
            if (b == null) return;
            b.Background = on ? Brush("AppAccent", "#4c8dff") : Brushes.Transparent;
            b.Foreground = on ? Brushes.White : Brush("AppTextDim", "#9a9a9a");
        }
        Set(FilterDoneOnlyBtn, _filterDoneOnly);
        Set(FilterUndoneOnlyBtn, _filterUndoneOnly);
        Set(FilterStarOnlyBtn, _filterStarOnly);
        Set(FilterNoStarOnlyBtn, _filterNoStarOnly);
    }

    private List<int> VisibleTaskIndices()
    {
        var q = (TaskSearchBox?.Text ?? "").Trim().ToLowerInvariant();
        return Enumerable.Range(0, _checklist.Count)
            .Where(i =>
            {
                var it = _checklist[i];
                if (_filterDoneOnly && !it.Done) return false;
                if (_filterUndoneOnly && it.Done) return false;
                if (_filterStarOnly && !it.Star) return false;
                if (_filterNoStarOnly && it.Star) return false;
                if (q.Length > 0 && !(it.Text ?? "").ToLowerInvariant().Contains(q)) return false;
                return true;
            })
            .OrderBy(i => TaskSortKey(_checklist[i], i))
            .ToList();
    }

    private void RenderChecklist(List<ChecklistItem> items)
    {
        _checklist.Clear();
        _checklist.AddRange(items);
        _taskSelected = Math.Clamp(_taskSelected, -1, _checklist.Count - 1);
        _loading = true;
        try { RenderChecklistUi(); } finally { _loading = false; }
        UpdateTaskDetails();
    }

    private void CommitChecklistChange(bool rerender = true)
    {
        MarkDirty();
        if (rerender)
        {
            _loading = true;
            try { RenderChecklistUi(); } finally { _loading = false; }
        }
        UpdateTaskDetails();
        UpdateStats();
    }

    private void HighlightTaskSelection()
    {
        if (ChecklistList == null) return;
        foreach (var child in ChecklistList.Children.OfType<Border>())
        {
            if (child.Tag is not int idx) continue;
            var sel = idx == _taskSelected;
            child.Background = sel ? new SolidColorBrush(Color.FromArgb(0x28, 0x4c, 0x8d, 0xff)) : Brush("AppPanel2", "#252525");
            child.BorderBrush = sel ? Brush("AppAccent", "#4c8dff") : Brush("AppBorderSoft", "#3a3a3a");
        }
    }

    private static string OneLine(string? s)
    {
        if (string.IsNullOrWhiteSpace(s)) return "";
        var t = s.Replace("\r\n", " ").Replace('\n', ' ').Trim();
        return t.Length > 90 ? t[..90] + "…" : t;
    }

    private void RenderChecklistUi()
    {
        if (ChecklistList == null) return;
        CancelTaskDrag();
        ChecklistList.Children.Clear();

        var visible = VisibleTaskIndices();
        if (_checklist.Count == 0)
            ChecklistList.Children.Add(Hint(Loc.T("tome_checklist_empty")));
        else if (visible.Count == 0)
            ChecklistList.Children.Add(Hint(Loc.T("tome_checklist_no_filter")));

        foreach (var index in visible)
        {
            if (index < 0 || index >= _checklist.Count) continue;
            var item = _checklist[index];
            var selected = index == _taskSelected;

            var cb = new CheckBox { IsChecked = item.Done, VerticalAlignment = VerticalAlignment.Top, Margin = new Thickness(0, 1, 0, 0) };
            cb.IsCheckedChanged += (_, _) =>
            {
                if (_loading || index >= _checklist.Count) return;
                _checklist[index].Done = cb.IsChecked == true;
                CommitChecklistChange();
            };

            var starBtn = new Button
            {
                Content = item.Star ? "★" : "☆",
                Classes = { "tb-btn" },
                MinWidth = 28,
                Height = 26,
                Padding = new Thickness(0),
                Foreground = item.Star ? new SolidColorBrush(Color.Parse("#f59e0b")) : Brush("AppTextDim", "#8a8a8a"),
                VerticalAlignment = VerticalAlignment.Top,
            };
            ToolTip.SetTip(starBtn, Loc.T("label_important"));
            starBtn.Click += (_, _) =>
            {
                if (_loading || index >= _checklist.Count) return;
                _checklist[index].Star = !_checklist[index].Star;
                CommitChecklistChange();
            };

            var descBtn = new Button { Content = "≡", Classes = { "tb-btn" }, MinWidth = 28, Height = 26, Padding = new Thickness(0), VerticalAlignment = VerticalAlignment.Top };
            ToolTip.SetTip(descBtn, Loc.T("tome_task_description"));
            descBtn.Click += async (_, _) => await EditTaskDescriptionAsync(index);

            var delBtn = new Button { Content = "✕", Classes = { "tb-btn" }, MinWidth = 28, Height = 26, Padding = new Thickness(0), VerticalAlignment = VerticalAlignment.Top };
            ToolTip.SetTip(delBtn, Loc.T("btn_delete"));
            delBtn.Click += (_, _) =>
            {
                if (_loading || index >= _checklist.Count) return;
                _checklist.RemoveAt(index);
                if (_taskSelected == index) _taskSelected = -1;
                else if (_taskSelected > index) _taskSelected--;
                CommitChecklistChange();
            };

            var textStack = new StackPanel { Spacing = 2, Margin = new Thickness(4, 0), IsHitTestVisible = false };
            textStack.Children.Add(new TextBlock
            {
                Text = string.IsNullOrWhiteSpace(item.Text) ? "…" : item.Text,
                FontSize = 14,
                Foreground = Brush(item.Done ? "AppTextDim" : "AppText", "#d6d6d6"),
                TextWrapping = TextWrapping.Wrap,
                TextDecorations = item.Done ? TextDecorations.Strikethrough : null,
            });
            if (!string.IsNullOrWhiteSpace(item.Description))
                textStack.Children.Add(new TextBlock
                {
                    Text = OneLine(item.Description),
                    FontSize = 11,
                    Foreground = Brush("AppTextFaint", "#6a6a6a"),
                    TextTrimming = TextTrimming.CharacterEllipsis,
                });

            var grip = new TextBlock { Text = "⋮⋮", Foreground = Brush("AppTextFaint", "#5c5c5c"), VerticalAlignment = VerticalAlignment.Top, Margin = new Thickness(0, 2, 6, 0), IsHitTestVisible = false };

            var content = new Grid { ColumnDefinitions = ColumnDefinitions.Parse("Auto,Auto,*,Auto,Auto,Auto"), Background = Brushes.Transparent };
            content.Children.Add(grip); Grid.SetColumn(grip, 0);
            content.Children.Add(cb); Grid.SetColumn(cb, 1);
            content.Children.Add(textStack); Grid.SetColumn(textStack, 2);
            content.Children.Add(descBtn); Grid.SetColumn(descBtn, 3);
            content.Children.Add(starBtn); Grid.SetColumn(starBtn, 4);
            content.Children.Add(delBtn); Grid.SetColumn(delBtn, 5);

            var row = new Border
            {
                Tag = index,
                Child = content,
                Padding = new Thickness(8, 7),
                CornerRadius = new CornerRadius(4),
                BorderThickness = new Thickness(1),
                Background = selected ? new SolidColorBrush(Color.FromArgb(0x28, 0x4c, 0x8d, 0xff)) : Brush("AppPanel2", "#252525"),
                BorderBrush = selected ? Brush("AppAccent", "#4c8dff") : Brush("AppBorderSoft", "#3a3a3a"),
                Cursor = new Cursor(StandardCursorType.SizeAll),
            };

            row.AddHandler(InputElement.PointerPressedEvent, (_, e) => OnTaskPressed(row, index, e), RoutingStrategies.Tunnel, handledEventsToo: true);
            row.AddHandler(InputElement.PointerMovedEvent, (_, e) => OnTaskMoved(row, index, e), RoutingStrategies.Tunnel | RoutingStrategies.Bubble, handledEventsToo: true);
            row.AddHandler(InputElement.PointerReleasedEvent, (_, e) => OnTaskReleased(row, index, e), RoutingStrategies.Tunnel | RoutingStrategies.Bubble, handledEventsToo: true);
            row.AddHandler(InputElement.PointerCaptureLostEvent, (_, _) => { if (_taskDragIndex == index) CancelTaskDrag(); }, RoutingStrategies.Bubble, handledEventsToo: true);

            ChecklistList.Children.Add(row);
        }

        var doneCount = _checklist.Count(i => i.Done);
        ChecklistProgress.Text = Loc.F("tome_checklist_progress", doneCount, _checklist.Count);
        ChecklistBar.Maximum = Math.Max(1, _checklist.Count);
        ChecklistBar.Value = doneCount;
    }

    private static bool IsInteractiveSource(object? source)
        => source is Button or CheckBox || (source as Control)?.FindAncestorOfType<Button>() != null || (source as Control)?.FindAncestorOfType<CheckBox>() != null;

    private Canvas? GetDragOverlay() => DragOverlay ?? this.FindControl<Canvas>("DragOverlay");
    private Control TaskHitHost => (ChecklistScroll as Control) ?? (ChecklistList?.Parent as Control) ?? ChecklistList ?? (Control)this;

    private void OnTaskPressed(Border row, int index, PointerPressedEventArgs e)
    {
        if (IsInteractiveSource(e.Source) || !e.GetCurrentPoint(row).Properties.IsLeftButtonPressed) return;
        _taskSelected = index;
        HighlightTaskSelection();
        StartTaskDrag(row, index, e);
        UpdateTaskDetails();
        e.Handled = true;
    }

    private void OnTaskMoved(Border row, int index, PointerEventArgs e)
    {
        if (_taskDragIndex != index || _taskDragRow != row) return;
        var overlay = GetDragOverlay();
        var pos = e.GetPosition(overlay ?? (Control)this);
        if (!_taskDragging)
        {
            if (Math.Abs(pos.X - _taskDragPressPos.X) < 4 && Math.Abs(pos.Y - _taskDragPressPos.Y) < 4) return;
            _taskDragging = true;
        }

        if (overlay != null && _taskDragGhost != null)
        {
            // якорь захвата (где нажали) остаётся под курсором
            var gl = pos.X - _taskDragGrabOffset.X;
            var gt = pos.Y - _taskDragGrabOffset.Y;
            Canvas.SetLeft(_taskDragGhost, gl);
            Canvas.SetTop(_taskDragGhost, gt);


            // больше гравитации: сильнее реакция на скорость, мягкое затухание
            var vx = pos.X - _taskDragLastX;
            _taskDragLastX = pos.X;
            _taskSwayTarget = Math.Clamp(_taskSwayTargetSafe(_taskSwayTarget + vx * 0.55), -12, 12);
            if (!_taskSwayTimer.IsEnabled) _taskSwayTimer.Start();
        }

        var overDelete = !new Rect(TaskHitHost.Bounds.Size).Contains(e.GetPosition(TaskHitHost));
        if (overDelete != _taskDragOverDelete && _taskDragGhost != null)
        {
            _taskDragOverDelete = overDelete;
            _taskDragGhost.Background = overDelete ? new SolidColorBrush(Color.FromArgb(0xEE, 0xB9, 0x1C, 0x1C)) : Brush("AppPanel2", "#2f2f2f");
            _taskDragGhost.BorderBrush = overDelete ? new SolidColorBrush(Color.Parse("#ef4444")) : Brush("AppAccent", "#4c8dff");
            if (_taskDragGhost.Child is TextBlock tb)
                tb.Text = overDelete ? Loc.T("tome_delete_task") : (index < _checklist.Count ? _checklist[index].Text : "…");
        }

        if (!overDelete) UpdateTaskDragShift(e);
        else ResetTaskDragShift();
        e.Handled = true;
    }

    private static double _taskSwayTargetSafe(double v) => double.IsFinite(v) ? v : 0;

    private void UpdateTaskDragShift(PointerEventArgs e)
    {
        if (ChecklistList == null || _taskDragRow == null) return;
        var rows = ChecklistList.Children.OfType<Border>().Where(b => b.Tag is int).ToList();
        var fromVisual = rows.IndexOf(_taskDragRow);
        if (fromVisual < 0) return;

        var y = e.GetPosition(ChecklistList).Y;
        var toVisual = fromVisual;
        for (int i = 0; i < rows.Count; i++)
        {
            var mid = rows[i].Bounds.Y + rows[i].Bounds.Height / 2;
            if (y > mid) toVisual = i;
        }
        toVisual = Math.Clamp(toVisual, 0, rows.Count - 1);
        _taskDragTarget = rows[toVisual].Tag is int ti ? ti : _taskDragIndex;

        var shift = Math.Max(24, _taskDragRow.Bounds.Height + 6);
        for (int i = 0; i < rows.Count; i++)
        {
            var r = rows[i];
            if (ReferenceEquals(r, _taskDragRow)) continue;
            double offset = 0;
            if (toVisual > fromVisual && i > fromVisual && i <= toVisual) offset = -shift;
            else if (toVisual < fromVisual && i >= toVisual && i < fromVisual) offset = shift;
            ApplyRowShift(r, offset);
        }
    }

    private static void ApplyRowShift(Border row, double y)
    {
        if (row.RenderTransform is not TranslateTransform tt)
        {
            tt = new TranslateTransform();
            tt.Transitions = new Avalonia.Animation.Transitions
            {
                new Avalonia.Animation.DoubleTransition
                {
                    Property = TranslateTransform.YProperty,
                    Duration = TimeSpan.FromMilliseconds(150),
                    Easing = new Avalonia.Animation.Easings.CubicEaseOut()
                }
            };
            row.RenderTransform = tt;
        }
        tt.Y = y;
    }

    private void ResetTaskDragShift()
    {
        if (ChecklistList == null) return;
        foreach (var r in ChecklistList.Children.OfType<Border>())
        {
            if (ReferenceEquals(r, _taskDragRow)) continue;
            if (r.RenderTransform is TranslateTransform tt) tt.Y = 0;
        }
    }

    private void OnTaskReleased(Border row, int index, PointerReleasedEventArgs e)
    {
        if (_taskDragIndex != index) return;
        var wasDrag = _taskDragging;
        var overDelete = wasDrag && !new Rect(TaskHitHost.Bounds.Size).Contains(e.GetPosition(TaskHitHost));
        var from = index;
        var target = _taskDragTarget >= 0 ? _taskDragTarget : index;
        try { e.Pointer.Capture(null); } catch { }

        // сначала убираем трансформы, потом перестраиваем (плавный переход к итоговому виду)
        _taskSwayTimer.Stop();
        if (_taskDragGhost != null) { GetDragOverlay()?.Children.Remove(_taskDragGhost); _taskDragGhost = null; }
        if (ChecklistList != null)
        {
            foreach (var r in ChecklistList.Children.OfType<Border>())
                if (r.RenderTransform is TranslateTransform tt) tt.Y = 0;
        }
        if (_taskDragRow != null) _taskDragRow.Opacity = 1;

        if (wasDrag)
        {
            if (overDelete && from >= 0 && from < _checklist.Count)
            {
                _checklist.RemoveAt(from);
                if (_taskSelected == from) _taskSelected = -1;
                else if (_taskSelected > from) _taskSelected--;
                MarkDirty();
            }
            else if (target != from && target >= 0 && target < _checklist.Count && from >= 0 && from < _checklist.Count)
            {
                var moved = _checklist[from];
                _checklist.RemoveAt(from);
                var ins = Math.Clamp(target, 0, _checklist.Count);
                _checklist.Insert(ins, moved);
                _taskSelected = ins;
                MarkDirty();
            }
        }

        _taskDragging = false; _taskDragOverDelete = false; _taskDragIndex = -1; _taskDragTarget = -1; _taskDragRow = null;
        _loading = true; try { RenderChecklistUi(); } finally { _loading = false; }
        UpdateTaskDetails(); UpdateStats();
        e.Handled = wasDrag;
    }

    private void StartTaskDrag(Border row, int index, PointerPressedEventArgs e)
    {
        CancelTaskDrag();
        _taskDragIndex = index;
        _taskDragTarget = index;
        _taskDragRow = row;
        _taskDragging = false;
        _taskDragOverDelete = false;
        row.Opacity = 0.25;
        try { e.Pointer.Capture(row); } catch { }

        var overlay = GetDragOverlay();
        if (overlay == null) return;
        var cursor = e.GetPosition(overlay);
        _taskDragPressPos = cursor;
        _taskDragLastX = cursor.X;

        _taskSwayAngle = 0; _taskSwayTarget = 0;
        _taskSwayTimer.Tick -= OnTaskSwayTick;
        _taskSwayTimer.Tick += OnTaskSwayTick;

        // якорь = точка захвата внутри строки (локальные координаты строки, надёжно)
        // компактный призрак (иначе широкая строка выглядит "прилипшей" к левому краю)
        var ghostW = Math.Min(Math.Max(180, row.Bounds.Width > 0 ? row.Bounds.Width : 240), 420);
        var ghostH = Math.Max(36, row.Bounds.Height > 0 ? row.Bounds.Height : 40);
        var grabInRow = e.GetPosition(row);
        _taskDragGrabOffset = new Point(
            Math.Clamp(grabInRow.X, 0, Math.Max(ghostW - 1, 1)),
            Math.Clamp(grabInRow.Y, 0, Math.Max(ghostH - 1, 1)));

        _taskDragGhost = new Border
        {
            Width = ghostW,
            Padding = new Thickness(10, 8),
            CornerRadius = new CornerRadius(5),
            BorderThickness = new Thickness(1),
            Background = Brush("AppPanel2", "#2f2f2f"),
            BorderBrush = Brush("AppAccent", "#4c8dff"),
            Opacity = 0.98,
            IsHitTestVisible = false,
            RenderTransformOrigin = new RelativePoint(0.5, 0.5, RelativeUnit.Relative),
            RenderTransform = new TransformGroup { Children = { new RotateTransform() } },
            BoxShadow = new BoxShadows(new BoxShadow { Blur = 22, OffsetY = 10, Color = Color.FromArgb(0x88, 0, 0, 0) }),
            Child = new TextBlock { Text = index < _checklist.Count ? (_checklist[index].Text ?? "…") : "…", Foreground = Brush("AppText", "#e6e6e6"), FontSize = 14, TextWrapping = TextWrapping.Wrap }
        };
        // позиция до добавления — чтобы не было "прыжка" при первом layout
        Canvas.SetLeft(_taskDragGhost, cursor.X - _taskDragGrabOffset.X);
        Canvas.SetTop(_taskDragGhost, cursor.Y - _taskDragGrabOffset.Y);
        overlay.Children.Add(_taskDragGhost);
        var ox = Math.Clamp(_taskDragGrabOffset.X / Math.Max(ghostW, 1), 0.05, 0.95);
        var oy = Math.Clamp(_taskDragGrabOffset.Y / Math.Max(ghostH, 1), 0.1, 0.9);
        _taskDragGhost.RenderTransformOrigin = new RelativePoint(ox, oy, RelativeUnit.Relative);
    }

    private void OnTaskSwayTick(object? sender, EventArgs e)
    {
        // тяжёлая гравитация: инерция + заметное покачивание
        _taskSwayAngle += (_taskSwayTarget - _taskSwayAngle) * 0.16;
        _taskSwayTarget *= 0.88;
        _taskSwayAngle *= 0.995;
        if (_taskDragGhost?.RenderTransform is TransformGroup tg)
            foreach (var r in tg.Children.OfType<RotateTransform>()) r.Angle = _taskSwayAngle;
        if (Math.Abs(_taskSwayAngle) < 0.02 && Math.Abs(_taskSwayTarget) < 0.02 && !_taskDragging)
            _taskSwayTimer.Stop();
    }

    private void CancelTaskDrag()
    {
        _taskSwayTimer.Stop();
        _taskSwayTimer.Tick -= OnTaskSwayTick;
        _taskSwayAngle = _taskSwayTarget = 0;
        if (ChecklistList != null)
        {
            foreach (var r in ChecklistList.Children.OfType<Border>())
            {
                if (ReferenceEquals(r, _taskDragRow))
                    r.Opacity = 1;
                else if (r.RenderTransform is TranslateTransform tt)
                    tt.Y = 0;
            }
        }
        else if (_taskDragRow != null)
        {
            _taskDragRow.Opacity = 1;
        }
        if (_taskDragGhost != null)
        {
            GetDragOverlay()?.Children.Remove(_taskDragGhost);
            _taskDragGhost = null;
        }
        _taskDragging = false;
        _taskDragOverDelete = false;
        _taskDragIndex = -1;
        _taskDragTarget = -1;
        _taskDragRow = null;
    }

    private void UpdateTaskDetails()
    {
        if (TaskDetailPanel == null) return;
        TaskDetailPanel.Children.Clear();
        if (_taskSelected < 0 || _taskSelected >= _checklist.Count)
        {
            TaskDetailPanel.Children.Add(new TextBlock { Text = Loc.T("tome_task_details_empty"), FontSize = 12, Foreground = Brush("AppTextFaint", "#5c5c5c"), TextWrapping = TextWrapping.Wrap });
            return;
        }
        var it = _checklist[_taskSelected];

        TaskDetailPanel.Children.Add(new TextBlock { Text = Loc.T("tome_task_label"), FontSize = 11, Foreground = Brush("AppTextDim", "#8a8a8a") });
        var textBox = new TextBox { Classes = { "field-input" }, Text = it.Text, AcceptsReturn = true, TextWrapping = TextWrapping.Wrap, MinHeight = 70 };
        textBox.LostFocus += (_, _) =>
        {
            if (_taskSelected < 0 || _taskSelected >= _checklist.Count) return;
            if ((_checklist[_taskSelected].Text ?? "") == (textBox.Text ?? "")) return;
            _checklist[_taskSelected].Text = textBox.Text ?? "";
            CommitChecklistChange();
        };
        TaskDetailPanel.Children.Add(textBox);

        var descBtn = new Button { Content = Loc.T("tome_task_desc_btn"), Classes = { "welcome-btn" }, Height = 30, HorizontalAlignment = HorizontalAlignment.Stretch };
        descBtn.Click += async (_, _) => await EditTaskDescriptionAsync(_taskSelected);
        TaskDetailPanel.Children.Add(descBtn);

        var starCb = new CheckBox { Content = Loc.T("label_important"), IsChecked = it.Star };
        starCb.IsCheckedChanged += (_, _) =>
        {
            if (_loading || _taskSelected < 0 || _taskSelected >= _checklist.Count) return;
            _checklist[_taskSelected].Star = starCb.IsChecked == true;
            CommitChecklistChange();
        };
        TaskDetailPanel.Children.Add(starCb);

        var delBtn = new Button { Content = Loc.T("btn_delete"), Classes = { "welcome-btn" }, Height = 30, HorizontalAlignment = HorizontalAlignment.Left };
        delBtn.Click += (_, _) =>
        {
            if (_taskSelected < 0 || _taskSelected >= _checklist.Count) return;
            _checklist.RemoveAt(_taskSelected);
            _taskSelected = -1;
            CommitChecklistChange();
        };
        TaskDetailPanel.Children.Add(delBtn);
    }

    private async Task EditTaskDescriptionAsync(int index)
    {
        if (index < 0 || index >= _checklist.Count) return;
        var box = new TextBox { Text = _checklist[index].Description ?? "", AcceptsReturn = true, TextWrapping = TextWrapping.Wrap, MinHeight = 140, Margin = new Thickness(0, 8, 0, 0), PlaceholderText = Loc.T("tome_task_desc_placeholder") };
        var ok = false;
        var dlg = new Window { Title = Loc.T("tome_task_description"), Width = 420, Height = 260, WindowStartupLocation = WindowStartupLocation.CenterOwner, CanResize = false };
        var cancelBtn = MakeDlgBtn(Loc.T("btn_cancel"), false);
        var saveBtn = MakeDlgBtn(Loc.T("btn_save"), true);
        cancelBtn.Click += (_, _) => { ok = false; dlg.Close(); };
        saveBtn.Click += (_, _) => { ok = true; dlg.Close(); };
        var btnPanel = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8, HorizontalAlignment = HorizontalAlignment.Right, Margin = new Thickness(0, 10, 0, 0), Children = { cancelBtn, saveBtn } };
        var grid = new Grid { RowDefinitions = RowDefinitions.Parse("Auto,*,Auto"), Children = { new TextBlock { Text = Loc.T("tome_task_modal"), FontSize = 13, FontWeight = FontWeight.SemiBold, Foreground = Brush("AppText", "#ddd") }, box, btnPanel } };
        Grid.SetRow(box, 1); Grid.SetRow(btnPanel, 2);
        dlg.Content = new Border { Padding = new Thickness(14), Background = Brush("AppPanel", "#1e1e1e"), Child = grid };
        await dlg.ShowDialog(this);
        if (!ok || index < 0 || index >= _checklist.Count) return;
        _checklist[index].Description = (box.Text ?? "").Trim();
        CommitChecklistChange();
    }

    private static Button MakeDlgBtn(string text, bool primary) => new()
    {
        Content = text,
        Height = 30,
        MinWidth = 90,
        Padding = new Thickness(12, 0),
        Background = primary ? Brush("AppAccent", "#4c8dff") : Brush("AppPanel2", "#2a2a2a"),
        Foreground = Brushes.White,
        BorderThickness = new Thickness(0),
        CornerRadius = new CornerRadius(4),
    };

    private void AddChecklistTask(string text)
    {
        text = (text ?? "").Trim();
        if (text.Length == 0) return;
        _checklist.Add(new ChecklistItem { Text = text });
        _taskSelected = _checklist.Count - 1;
        CommitChecklistChange();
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
            OutlineList.Children.Add(Hint(Loc.T("tome_outline_empty")));
        }

        for (var i = 0; i < _outline.Count; i++)
        {
            var idx = i;
            var item = _outline[i];
            var selected = idx == _outlineSelected;
            var marker = item.Level == 0 ? "▸" : "•";

            var baseSize = GetEditorFontSize(item.Level == 0 ? 15 : 14);
            var tb = new TextBox
            {
                Text = item.Text,
                PlaceholderText = Loc.T("tome_outline_placeholder"),
                BorderThickness = new Thickness(0),
                Background = Brushes.Transparent,
                Foreground = Brush(item.Level == 0 ? "AppText" : "AppTextDim", "#d6d6d6"),
                FontSize = baseSize,
                FontFamily = GetEditorFontFamily(FontFamily.Default),
                FontWeight = item.Level == 0 ? FontWeight.SemiBold : FontWeight.Normal,
                TextWrapping = TextWrapping.Wrap,
                Padding = new Thickness(4, 3),
                MinWidth = 200,
            };
            tb.TextChanged += (_, _) => { if (!_loading && idx < _outline.Count) { _outline[idx].Text = tb.Text ?? ""; MarkDirty(); UpdateStats(); } };
            tb.GotFocus += (_, _) => { _outlineSelected = idx; HighlightOutlineSelection(); };
            tb.KeyDown += (_, e) =>
            {
                if (e.Key == Key.Enter)
                {
                    e.Handled = true;
                    _outlineSelected = idx;
                    var level = idx >= 0 && idx < _outline.Count ? _outline[idx].Level : 0;
                    var insert = Math.Clamp(idx + 1, 0, _outline.Count);
                    _outline.Insert(insert, new OutlineItem { Level = level, Text = "" });
                    _outlineSelected = insert;
                    RenderOutline(_outline.ToList());
                    MarkDirty(); UpdateStats();
                    FocusOutlineSelected();
                }
                else if (e.Key == Key.Tab)
                {
                    e.Handled = true;
                    _outlineSelected = idx;
                    if (e.KeyModifiers.HasFlag(KeyModifiers.Shift)) OnOutlineOutdent(null, null!);
                    else OnOutlineIndent(null, null!);
                }
            };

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
        _outline.Insert(insert, new OutlineItem { Level = level, Text = "" });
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
        if (SaveStatus != null) SaveStatus.Text = "";
    }

    private int _wordGoal = 1000;

    private void UpdateStats()
    {
        var text = GetCurrentText() ?? "";
        var words = text.Split(new[] { ' ', '\t', '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries).Length;
        var lines = text.Length == 0 ? 0 : text.Count(c => c == '\n') + 1;
        var extra = _tomeType switch
        {
            "checklist" => Loc.F("tome_stats_checklist", _checklist.Count, _checklist.Count(i => i.Done)),
            "outline" => Loc.F("tome_stats_outline", _outline.Count),
            _ => "",
        };
        StatsText.Text = Loc.F("tome_stats", text.Length, words, lines, extra);
        UpdateWordGoalUi(words);
    }

    private void UpdateWordGoalUi(int words)
    {
        try
        {
            if (WordGoalText == null) return;
            var goal = Math.Max(1, _wordGoal);
            WordGoalText.Text = $"{words} / {goal}";
            WordGoalText.Foreground = words >= goal
                ? new SolidColorBrush(Color.Parse("#22c55e"))
                : Brush("AppTextDim", "#9a9a9a");
        }
        catch { }
    }

    private bool Save()
    {
        var title = string.IsNullOrWhiteSpace(TitleBox.Text) ? Loc.T("tome_untitled") : TitleBox.Text.Trim();
        var content = GetCurrentText();
        var ok = _appVm?.TomeService.Write(_filePath, title, content, _tomeType) ?? false;
        if (ok)
        {
            _dirty = false;
            SaveStatus.Text = Loc.F("tome_saved", DateTime.Now.ToString("HH:mm:ss"));
            Saved?.Invoke(this, new TomeSavedEventArgs { Title = title, Content = content, TomeType = _tomeType });
            BackupIfNeeded(force: false);
        }
        else SaveStatus.Text = Loc.T("tome_save_error");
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
                Width = Width,
                Height = Height,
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
        if (_soundStateHandler != null) _sound.StateChanged -= _soundStateHandler;
        try { _sound.Dispose(); } catch { }
        if (_dirty) Save();
        SaveWindowState();
    }

    // ---------- фоновые звуки ----------
    // ---------- Pomodoro / word goal ----------

    private DispatcherTimer? _pomodoroTimer;
    private TimeSpan _pomodoroRemaining = TimeSpan.FromMinutes(25);
    private TimeSpan _pomodoroWork = TimeSpan.FromMinutes(25);
    private TimeSpan _pomodoroBreak = TimeSpan.FromMinutes(5);
    private bool _pomodoroRunning;
    private bool _pomodoroIsBreak;

    private void InitWordGoalAndPomodoro()
    {
        try
        {
            if (WordGoalBox != null)
            {
                WordGoalBox.Text = _wordGoal.ToString();
                WordGoalBox.LostFocus += (_, _) => ApplyWordGoalFromBox();
                WordGoalBox.KeyDown += (_, e) => { if (e.Key == Key.Enter) { e.Handled = true; ApplyWordGoalFromBox(); } };
            }
            _pomodoroRemaining = _pomodoroWork;
            UpdatePomodoroUi();
        }
        catch { }
    }

    private void ApplyWordGoalFromBox()
    {
        if (WordGoalBox == null) return;
        if (int.TryParse((WordGoalBox.Text ?? "").Trim(), out var g) && g > 0)
            _wordGoal = Math.Clamp(g, 1, 1000000);
        WordGoalBox.Text = _wordGoal.ToString();
        UpdateStats();
    }

    private void UpdatePomodoroUi()
    {
        if (PomodoroBtnText == null) return;
        if (!_pomodoroRunning)
        {
            PomodoroBtnText.Text = "⏱";
            return;
        }
        var m = Math.Max(0, (int)_pomodoroRemaining.TotalMinutes);
        var s = Math.Max(0, _pomodoroRemaining.Seconds);
        var icon = _pomodoroIsBreak ? "☕" : "⏱";
        PomodoroBtnText.Text = $"{icon} {m:00}:{s:00}";
    }

    private async void OnPomodoroClick(object? sender, RoutedEventArgs e)
    {
        try
        {
            var panel = new StackPanel { Spacing = 12 };
            panel.Children.Add(new TextBlock
            {
                Text = Loc.T("pomodoro"),
                FontSize = 16,
                FontWeight = FontWeight.SemiBold,
                Foreground = Brush("AppText", "#ddd")
            });

            var inputs = new Grid
            {
                ColumnDefinitions = ColumnDefinitions.Parse("*,Auto"),
                RowDefinitions = RowDefinitions.Parse("Auto,Auto"),
                ColumnSpacing = 12,
                RowSpacing = 12
            };

            var workLabel = new TextBlock
            {
                Text = Loc.T("pomodoro_work"),
                VerticalAlignment = VerticalAlignment.Center,
                Foreground = Brush("AppTextDim", "#aaa")
            };
            var workBox = new NumericUpDown
            {
                Minimum = 1,
                Maximum = 180,
                Value = (decimal)_pomodoroWork.TotalMinutes,
                Width = 80,
                HorizontalAlignment = HorizontalAlignment.Right
            };
            Grid.SetRow(workLabel, 0); Grid.SetColumn(workLabel, 0);
            Grid.SetRow(workBox, 0); Grid.SetColumn(workBox, 1);

            var breakLabel = new TextBlock
            {
                Text = Loc.T("pomodoro_break"),
                VerticalAlignment = VerticalAlignment.Center,
                Foreground = Brush("AppTextDim", "#aaa")
            };
            var breakBox = new NumericUpDown
            {
                Minimum = 1,
                Maximum = 60,
                Value = (decimal)_pomodoroBreak.TotalMinutes,
                Width = 80,
                HorizontalAlignment = HorizontalAlignment.Right
            };
            Grid.SetRow(breakLabel, 1); Grid.SetColumn(breakLabel, 0);
            Grid.SetRow(breakBox, 1); Grid.SetColumn(breakBox, 1);

            inputs.Children.Add(workLabel);
            inputs.Children.Add(workBox);
            inputs.Children.Add(breakLabel);
            inputs.Children.Add(breakBox);
            panel.Children.Add(inputs);

            var btns = new Grid
            {
                ColumnDefinitions = ColumnDefinitions.Parse("*,*"),
                ColumnSpacing = 8,
                Margin = new Thickness(0, 4, 0, 0)
            };
            var stopBtn = new Button
            {
                Content = Loc.T("pomodoro_stop"),
                Height = 32,
                HorizontalAlignment = HorizontalAlignment.Stretch
            };
            var startBtn = new Button
            {
                Content = Loc.T("pomodoro_start"),
                Height = 32,
                HorizontalAlignment = HorizontalAlignment.Stretch
            };
            Grid.SetColumn(stopBtn, 0);
            Grid.SetColumn(startBtn, 1);
            btns.Children.Add(stopBtn);
            btns.Children.Add(startBtn);
            panel.Children.Add(btns);

            var dlg = new Window
            {
                Title = Loc.T("pomodoro"),
                Width = 280,
                SizeToContent = SizeToContent.Height,
                CanResize = false,
                WindowStartupLocation = WindowStartupLocation.CenterOwner,
                WindowDecorations = WindowDecorations.None,
                Background = Brushes.Transparent,
                Content = new Border
                {
                    Padding = new Thickness(16),
                    Background = Brush("AppPanel", "#1e1e1e"),
                    BorderBrush = Brush("AppBorder", "#3a3a3a"),
                    BorderThickness = new Thickness(1),
                    CornerRadius = new CornerRadius(8),
                    Child = panel
                }
            };
            dlg.PointerPressed += (_, pe) => { if (pe.GetCurrentPoint(dlg).Properties.IsLeftButtonPressed) { try { dlg.BeginMoveDrag(pe); } catch { } } };

            var result = 0; // 0 none, 1 start, 2 stop
            stopBtn.Click += (_, _) => { result = 2; dlg.Close(); };
            startBtn.Click += (_, _) => { result = 1; dlg.Close(); };
            await dlg.ShowDialog(this);

            _pomodoroWork = TimeSpan.FromMinutes((double)(workBox.Value ?? 25));
            _pomodoroBreak = TimeSpan.FromMinutes((double)(breakBox.Value ?? 5));

            if (result == 2)
            {
                StopPomodoro(reset: true);
            }
            else if (result == 1)
            {
                StartPomodoro();
            }
        }
        catch { }
    }

    private void StartPomodoro()
    {
        _pomodoroIsBreak = false;
        _pomodoroRemaining = _pomodoroWork;
        _pomodoroRunning = true;
        _pomodoroTimer ??= new DispatcherTimer { Interval = TimeSpan.FromSeconds(1) };
        _pomodoroTimer.Tick -= OnPomodoroTick;
        _pomodoroTimer.Tick += OnPomodoroTick;
        _pomodoroTimer.Start();
        UpdatePomodoroUi();
    }

    private void StopPomodoro(bool reset)
    {
        _pomodoroRunning = false;
        _pomodoroTimer?.Stop();
        if (reset) { _pomodoroIsBreak = false; _pomodoroRemaining = _pomodoroWork; }
        UpdatePomodoroUi();
    }

    private void OnPomodoroTick(object? sender, EventArgs e)
    {
        if (!_pomodoroRunning) return;
        _pomodoroRemaining -= TimeSpan.FromSeconds(1);
        if (_pomodoroRemaining <= TimeSpan.Zero)
        {
            _pomodoroTimer?.Stop();
            _pomodoroRunning = false;
            PlayBell();
            ShowPomodoroDoneNotification();
            // after work -> suggest break timer preset; keep stopped with break duration shown
            _pomodoroIsBreak = !_pomodoroIsBreak;
            _pomodoroRemaining = _pomodoroIsBreak ? _pomodoroBreak : _pomodoroWork;
        }
        UpdatePomodoroUi();
    }

    private void PlayBell()
    {
        try
        {
            var baseDir = AppContext.BaseDirectory;
            var path = System.IO.Path.Combine(baseDir, "Assets", "Sounds", "bell.wav");
            if (!System.IO.File.Exists(path))
                path = System.IO.Path.GetFullPath(System.IO.Path.Combine(baseDir, "..", "..", "..", "Assets", "Sounds", "bell.wav"));
            if (!System.IO.File.Exists(path)) return;
            var audio = new NAudio.Wave.AudioFileReader(path);
            var output = new NAudio.Wave.WaveOutEvent { Volume = 0.35f };
            output.Init(audio);
            output.PlaybackStopped += (_, _) => { try { output.Dispose(); audio.Dispose(); } catch { } };
            output.Play();
        }
        catch { }
    }

    private void ShowPomodoroDoneNotification()
    {
        try
        {
            var nm = this.FindControl<WindowNotificationManager>("TomeNotifications");
            nm?.Show(new Notification(Loc.T("pomodoro"), Loc.T("pomodoro_done"), NotificationType.Information, TimeSpan.FromSeconds(6)));
        }
        catch { }
    }

    private void InitSoundBar()
    {
        try
        {
            _sound.LoadTracks();
            if (SoundSelect != null)
            {
                SoundSelect.ItemsSource = _sound.Tracks;
                if (_sound.Tracks.Count > 0) SoundSelect.SelectedIndex = 0;
                SoundSelect.SelectionChanged += (_, _) =>
                {
                    if (_sound.IsPlaying && SoundSelect.SelectedItem is SoundTrack t)
                        _sound.Play(t.FileName);
                };
            }
            if (SoundVolume != null)
            {
                SoundVolume.PropertyChanged += (_, e) =>
                {
                    if (e.Property.Name == "Value" && SoundVolume != null)
                        _sound.SetVolume((float)(SoundVolume.Value / 100.0));
                };
            }
            _soundStateHandler = (_, _) => Dispatcher.UIThread.Post(UpdateSoundUi);
            _sound.StateChanged += _soundStateHandler;
            UpdateSoundUi();
        }
        catch { }
    }

    private bool _soundVolumeShown;

    private void UpdateSoundUi()
    {
        try
        {
            var icon = _sound.IsPlaying ? "⏸" : "▶";
            if (SoundPlayIcon != null) { SoundPlayIcon.Text = icon; SoundPlayIcon.Margin = _sound.IsPlaying ? new Thickness(0) : new Thickness(2, 0, 0, 0); }
            else if (SoundPlayBtn != null) SoundPlayBtn.Content = icon;
            if (_sound.IsPlaying && !_soundVolumeShown && SoundVolume != null)
            {
                _soundVolumeShown = true;
                SoundVolume.IsVisible = true;
            }
            if (SoundSelect != null && !string.IsNullOrEmpty(_sound.CurrentFile))
            {
                var idx = -1;
                for (int i = 0; i < _sound.Tracks.Count; i++)
                    if (string.Equals(_sound.Tracks[i].FileName, _sound.CurrentFile, StringComparison.OrdinalIgnoreCase)) { idx = i; break; }
                if (idx >= 0 && SoundSelect.SelectedIndex != idx) SoundSelect.SelectedIndex = idx;
            }
        }
        catch { }
    }

    private void OnSoundPlayClick(object? sender, RoutedEventArgs e)
    {
        var file = (SoundSelect?.SelectedItem as SoundTrack)?.FileName
                   ?? _sound.Tracks.FirstOrDefault()?.FileName
                   ?? "";
        _sound.Toggle(file);
    }

    private void OnTopbarPointerPressed(object? sender, PointerPressedEventArgs e)
    {
        if (!e.GetCurrentPoint(this).Properties.IsLeftButtonPressed) return;
        if (e.Source is Control c)
        {
            // Не перехватываем клики по интерактивным элементам (включая внутренности ComboBox/Slider).
            if (c.FindAncestorOfType<Button>() != null) return;
            if (c.FindAncestorOfType<TextBox>() != null) return;
            if (c.FindAncestorOfType<ComboBox>() != null) return;
            if (c.FindAncestorOfType<Slider>() != null) return;
            if (c is TextBox or ComboBox or Slider) return;
        }
        BeginMoveDrag(e);
    }

    private void OnMinimizeClick(object? sender, RoutedEventArgs e) => WindowState = WindowState.Minimized;
    private void OnMaximizeClick(object? sender, RoutedEventArgs e) =>
        WindowState = WindowState == WindowState.Maximized ? WindowState.Normal : WindowState.Maximized;
    private void OnCloseClick(object? sender, RoutedEventArgs e) => Close();
    private void OnSaveClick(object? sender, RoutedEventArgs e) => Save();

    private void OnWindowKeyDown(object? sender, KeyEventArgs e)
    {
        if (e.Key == Key.Escape && _searchVisible) { e.Handled = true; SetSearchVisible(false); return; }
        if (e.Key == Key.F3 && _tomeType == "markdown")
        {
            e.Handled = true;
            if (!_searchVisible) SetSearchVisible(true);
            FindNext(!e.KeyModifiers.HasFlag(KeyModifiers.Shift));
            return;
        }

        var ctrl = e.KeyModifiers.HasFlag(KeyModifiers.Control);
        if (!ctrl) return;
        if (e.Key == Key.S) { e.Handled = true; Save(); }
        else if (e.Key == Key.F && _tomeType == "markdown")
        {
            e.Handled = true;
            SetSearchVisible(true);
            SearchBox.Focus();
            SearchBox.SelectAll();
        }
        else if (e.Key == Key.H && _tomeType == "markdown")
        {
            e.Handled = true;
            SetSearchVisible(true);
            ReplaceBox.Focus();
            ReplaceBox.SelectAll();
        }
        else if (e.Key == Key.B && _tomeType == "markdown") { e.Handled = true; WrapSelection("**", "**", Loc.T("wrap_bold")); }
        else if (e.Key == Key.I && _tomeType == "markdown") { e.Handled = true; WrapSelection("*", "*", Loc.T("wrap_italic")); }
    }

    // ---------- форматирование markdown ----------

    private TextBox? ActiveMarkdownBox => _tomeType == "markdown" ? MarkdownBox : null;
    private void OnH1Click(object? sender, RoutedEventArgs e) => PrefixLines("# ");
    private void OnH2Click(object? sender, RoutedEventArgs e) => PrefixLines("## ");
    private void OnH3Click(object? sender, RoutedEventArgs e) => PrefixLines("### ");
    private void OnBoldClick(object? sender, RoutedEventArgs e) => WrapSelection("**", "**", Loc.T("wrap_bold"));
    private void OnItalicClick(object? sender, RoutedEventArgs e) => WrapSelection("*", "*", Loc.T("wrap_italic"));
    private void OnStrikeClick(object? sender, RoutedEventArgs e) => WrapSelection("~~", "~~", Loc.T("wrap_strike"));
    private void OnCodeClick(object? sender, RoutedEventArgs e) => WrapSelection("`", "`", Loc.T("wrap_code"));
    private void OnBulletClick(object? sender, RoutedEventArgs e) => PrefixLines("- ");
    private void OnNumberClick(object? sender, RoutedEventArgs e) => PrefixLines("1. ");
    private void OnQuoteClick(object? sender, RoutedEventArgs e) => PrefixLines("> ");
    private void OnLinkClick(object? sender, RoutedEventArgs e) => WrapSelection("[", "](https://example.com)", Loc.T("wrap_link"));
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
        var hadSelection = start != end;
        var lineStart = text.LastIndexOf('\n', Math.Max(0, start - 1)) + 1;
        var lineEnd = text.IndexOf('\n', end); if (lineEnd < 0) lineEnd = text.Length;
        var block = text[lineStart..lineEnd];
        var replaced = string.Join("\n", block.Split('\n').Select(l => prefix + l));
        editor.Text = text[..lineStart] + replaced + text[lineEnd..];

        if (hadSelection)
        {
            // Сохраняем выделение преобразованного блока для повторного форматирования.
            editor.SelectionStart = lineStart;
            editor.SelectionEnd = lineStart + replaced.Length;
        }
        else
        {
            // Без выделения: вставляем префикс и ставим каретку после него, чтобы ввод не стирал символы.
            var caret = Math.Clamp(lineStart + prefix.Length, 0, editor.Text?.Length ?? 0);
            editor.SelectionStart = caret;
            editor.SelectionEnd = caret;
        }
        editor.Focus(); MarkDirty();
    }

    private static IBrush Brush(string key, string fallback)
    {
        if (Application.Current?.Resources.TryGetValue(key, out var v) == true && v is IBrush b) return b;
        return new SolidColorBrush(Color.Parse(fallback));
    }

    private static Control Hint(string text) => new TextBlock
    {
        Text = text,
        FontSize = 13,
        Foreground = Brush("AppTextFaint", "#5c5c5c"),
        TextWrapping = TextWrapping.Wrap,
    };

    // ---------- типографика редактора ----------

    private static readonly string[] EditorFontFamilies =
    {
        "Segoe UI", "Inter", "Arial", "Georgia", "Cambria", "Times New Roman",
        "Cascadia Code", "Consolas", "Courier New", "Verdana", "Tahoma",
    };

    private static readonly int[] EditorFontSizes = { 12, 13, 14, 15, 16, 18, 20, 22, 24 };

    private void InitTypographyControls()
    {
        if (EditorFontFamilyBox == null || EditorFontSizeBox == null) return;

        var families = EditorFontFamilies.ToList();
        var savedFamily = (_settings?.EditorFontFamily ?? "").Trim();
        if (savedFamily.Length > 0 && !families.Contains(savedFamily, StringComparer.OrdinalIgnoreCase))
            families.Insert(0, savedFamily);
        EditorFontFamilyBox.ItemsSource = families;

        EditorFontSizeBox.ItemsSource = EditorFontSizes.Select(s => s.ToString()).ToList();

        var familyIdx = families.FindIndex(f => string.Equals(f, _settings?.EditorFontFamily, StringComparison.OrdinalIgnoreCase));
        EditorFontFamilyBox.SelectedIndex = familyIdx >= 0 ? familyIdx : Math.Max(0, families.IndexOf("Segoe UI"));

        var sizeStr = Math.Clamp(_settings?.EditorFontSize ?? 16, 10, 48).ToString();
        var sizeIdx = EditorFontSizes.ToList().FindIndex(s => s.ToString() == sizeStr);
        EditorFontSizeBox.SelectedIndex = sizeIdx >= 0 ? sizeIdx : 4; // 16

        ApplyEditorTypography();

        EditorFontFamilyBox.SelectionChanged += (_, _) => { if (!_loading) { SaveTypographySettings(); ApplyEditorTypography(); } };
        EditorFontSizeBox.SelectionChanged += (_, _) => { if (!_loading) { SaveTypographySettings(); ApplyEditorTypography(); } };
    }

    private void SaveTypographySettings()
    {
        try
        {
            var s = _appVm?.SettingsService.Load() ?? _settings;
            if (EditorFontFamilyBox?.SelectedItem is string f && f.Length > 0) s.EditorFontFamily = f;
            if (EditorFontSizeBox?.SelectedItem is string sz && int.TryParse(sz, out var n) && n > 0) s.EditorFontSize = n;
            _appVm?.SettingsService.Save(s);
            _settings.EditorFontFamily = s.EditorFontFamily;
            _settings.EditorFontSize = s.EditorFontSize;
        }
        catch { }
    }

    private FontFamily GetEditorFontFamily(FontFamily fallback)
    {
        var name = (_settings?.EditorFontFamily ?? "").Trim();
        if (name.Length == 0) return fallback;
        try { return new FontFamily(name); } catch { return fallback; }
    }

    private double GetEditorFontSize(double fallback)
    {
        var n = _settings?.EditorFontSize ?? 0;
        return n >= 10 && n <= 72 ? n : fallback;
    }

    private void ApplyEditorTypography()
    {
        try
        {
            var plainFallback = new FontFamily("Georgia, Cambria, Segoe UI, serif");
            var mdFallback = new FontFamily("Cascadia Code, Consolas, monospace");
            var family = GetEditorFontFamily(plainFallback);
            var mdFamily = GetEditorFontFamily(mdFallback);
            var size = GetEditorFontSize(18);
            var mdSize = GetEditorFontSize(16);

            if (PlainBox != null)
            {
                PlainBox.FontFamily = family;
                PlainBox.FontSize = size;
                PlainBox.LineHeight = Math.Round(size * 1.55);
            }
            if (MarkdownBox != null)
            {
                // Для markdown по умолчанию моноширинный, но уважаем явный выбор пользователя.
                MarkdownBox.FontFamily = mdFamily;
                MarkdownBox.FontSize = mdSize;
            }
            if (_tomeType == "outline" && !_loading)
            {
                var items = _outline.ToList();
                RenderOutline(items);
                MarkDirty();
            }
        }
        catch { }
    }
}
