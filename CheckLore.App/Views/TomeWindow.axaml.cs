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
using CheckLore.App.Services;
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

        var titleBox = this.FindControl<TextBox>("TitleBox")!;
        var editorBox = this.FindControl<TextBox>("EditorBox")!;
        var modeBox = this.FindControl<ComboBox>("ModeBox")!;

        titleBox.Text = title;
        editorBox.Text = content;
        Title = "CheckLore — " + title;
        SelectMode(_tomeType);

        _autosaveTimer = new DispatcherTimer
        {
            Interval = TimeSpan.FromMinutes(Math.Max(0, _settings.AutosaveTomeMinutes)),
        };
        _autosaveTimer.Tick += (_, _) => { if (_dirty) Save(); };

        _backupTimer = new DispatcherTimer
        {
            Interval = TimeSpan.FromMinutes(Math.Max(0, _settings.BackupTomeMinutes)),
        };
        _backupTimer.Tick += (_, _) => BackupIfNeeded(force: true);

        _previewTimer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(220) };
        _previewTimer.Tick += (_, _) =>
        {
            _previewTimer.Stop();
            UpdatePreview();
        };

        titleBox.TextChanged += (_, _) =>
        {
            MarkDirty();
            Title = "CheckLore — " + (string.IsNullOrWhiteSpace(titleBox.Text) ? "Без названия" : titleBox.Text);
        };

        editorBox.TextChanged += (_, _) =>
        {
            MarkDirty();
            UpdateStats();
            _previewTimer.Stop();
            _previewTimer.Start();
        };

        modeBox.SelectionChanged += (_, _) =>
        {
            if (_loading) return;
            _tomeType = GetSelectedMode();
            ApplyModeUi();
            UpdatePreview();
            MarkDirty();
        };

        Opened += OnOpened;
        Closing += OnClosing;
        KeyDown += OnKeyDown;

        ApplyModeUi();
        _loading = false;
        UpdatePreview();
        UpdateStats();
    }

    private void OnOpened(object? sender, EventArgs e)
    {
        RestoreWindowState();

        if (_settings.AutosaveTomeMinutes > 0) _autosaveTimer.Start();
        if (_settings.BackupTomeMinutes > 0) _backupTimer.Start();

        this.FindControl<TextBox>("EditorBox")?.Focus();
    }

    private void RestoreWindowState()
    {
        var st = _appVm?.StateService.Load().TomeWindowState;
        if (st == null) return;

        if (st.Width > 400 && st.Height > 300)
        {
            Width = st.Width;
            Height = st.Height;
        }
        if (st.X is { } x && st.Y is { } y)
            Position = new PixelPoint((int)x, (int)y);
        if (st.Maximized) WindowState = WindowState.Maximized;
    }

    private void SaveWindowState()
    {
        _appVm?.StateService.Patch(s =>
        {
            var bounds = new WindowBounds
            {
                Width = Width,
                Height = Height,
                Maximized = WindowState == WindowState.Maximized,
            };
            if (WindowState != WindowState.Maximized)
            {
                bounds.X = Position.X;
                bounds.Y = Position.Y;
            }
            s.TomeWindowState = bounds;
        });
    }

    private void MarkDirty()
    {
        _dirty = true;
        var status = this.FindControl<TextBlock>("SaveStatus");
        if (status != null) status.Text = "Изменено…";
    }

    private void UpdateStats()
    {
        var editor = this.FindControl<TextBox>("EditorBox");
        var stats = this.FindControl<TextBlock>("StatsText");
        if (editor == null || stats == null) return;

        var text = editor.Text ?? "";
        var words = text.Split(new[] { ' ', '\t', '\r', '\n' },
            StringSplitOptions.RemoveEmptyEntries).Length;
        var lines = text.Count(c => c == '\n') + 1;
        stats.Text = $"{text.Length} символов · {words} слов · {lines} строк";
    }

    private static string NormalizeTomeType(string? type) => (type ?? "markdown").Trim().ToLowerInvariant() switch
    {
        "plain" or "text" => "plain",
        "outline" or "plan" or "structure" => "outline",
        "checklist" or "todo" or "tasks" => "checklist",
        _ => "markdown",
    };

    private string GetSelectedMode()
    {
        var box = this.FindControl<ComboBox>("ModeBox");
        if (box?.SelectedItem is ComboBoxItem item) return NormalizeTomeType(item.Tag as string);
        return _tomeType;
    }

    private void SelectMode(string type)
    {
        var box = this.FindControl<ComboBox>("ModeBox");
        if (box == null) return;
        var idx = 1; // markdown
        for (var i = 0; i < box.Items.Count; i++)
        {
            if (box.Items[i] is ComboBoxItem it && string.Equals(it.Tag as string, type, StringComparison.OrdinalIgnoreCase))
            { idx = i; break; }
        }
        box.SelectedIndex = idx;
    }

    private void ApplyModeUi()
    {
        var md = this.FindControl<StackPanel>("MarkdownTools");
        var outline = this.FindControl<StackPanel>("OutlineTools");
        var checklist = this.FindControl<StackPanel>("ChecklistTools");
        var plain = this.FindControl<StackPanel>("PlainTools");
        var editorLabel = this.FindControl<TextBlock>("EditorPaneLabel");
        var previewLabel = this.FindControl<TextBlock>("PreviewPaneLabel");
        var editor = this.FindControl<TextBox>("EditorBox");

        if (md != null) md.IsVisible = _tomeType == "markdown";
        if (outline != null) outline.IsVisible = _tomeType == "outline";
        if (checklist != null) checklist.IsVisible = _tomeType == "checklist";
        if (plain != null) plain.IsVisible = _tomeType == "plain";

        if (editorLabel != null)
            editorLabel.Text = _tomeType switch
            {
                "plain" => "ТЕКСТ",
                "outline" => "ПЛАН",
                "checklist" => "СПИСОК ЗАДАЧ",
                _ => "MARKDOWN",
            };
        if (previewLabel != null)
            previewLabel.Text = _tomeType switch
            {
                "plain" => "ПРОСМОТР",
                "outline" => "СТРУКТУРА",
                "checklist" => "ЗАДАЧИ",
                _ => "ПРЕВЬЮ",
            };

        if (editor != null)
            editor.FontFamily = _tomeType == "plain"
                ? new FontFamily("Segoe UI, Arial, sans-serif")
                : new FontFamily("Cascadia Code, Consolas, monospace");
    }

    private void UpdatePreview()
    {
        var editor = this.FindControl<TextBox>("EditorBox");
        var panel = this.FindControl<StackPanel>("PreviewPanel");
        if (editor == null || panel == null) return;

        panel.Children.Clear();
        var text = editor.Text ?? "";

        Control view = _tomeType switch
        {
            "plain" => RenderPlain(text),
            "outline" => RenderOutline(text),
            "checklist" => RenderChecklist(text),
            _ => MarkdownPreview.Render(text),
        };
        panel.Children.Add(view);
    }

    private static IBrush Brush(string key, string fallback)
    {
        if (Application.Current?.Resources.TryGetValue(key, out var v) == true && v is IBrush b) return b;
        return new SolidColorBrush(Color.Parse(fallback));
    }

    private static Control RenderPlain(string text)
    {
        if (string.IsNullOrWhiteSpace(text))
            return Hint("Пустой текст. Начните печатать слева.");
        return new TextBlock
        {
            Text = text,
            FontSize = 14,
            LineHeight = 22,
            Foreground = Brush("AppText", "#d6d6d6"),
            TextWrapping = TextWrapping.Wrap,
            FontFamily = new FontFamily("Segoe UI, Arial, sans-serif"),
        };
    }

    private static Control RenderOutline(string text)
    {
        var panel = new StackPanel { Spacing = 4 };
        if (string.IsNullOrWhiteSpace(text))
        {
            panel.Children.Add(Hint("Пустой план. Добавляйте пункты по одной строке. Отступы (Tab/пробелы) делают вложенность."));
            return panel;
        }

        var lines = text.Replace("\r\n", "\n").Split('\n');
        var hasAny = false;
        foreach (var raw in lines)
        {
            if (string.IsNullOrWhiteSpace(raw)) continue;
            hasAny = true;
            var line = raw.TrimEnd();
            var indent = 0;
            foreach (var ch in line)
            {
                if (ch == ' ') indent++;
                else if (ch == '\t') indent += 2;
                else break;
            }
            var clean = line.TrimStart().TrimStart('-', '*', '•').Trim();
            var level = Math.Min(indent / 2, 6);
            panel.Children.Add(new TextBlock
            {
                Text = (level > 0 ? "• " : "▸ ") + (string.IsNullOrWhiteSpace(clean) ? "…" : clean),
                FontSize = level == 0 ? 14 : 13,
                FontWeight = level == 0 ? FontWeight.SemiBold : FontWeight.Normal,
                Foreground = Brush(level == 0 ? "AppText" : "AppTextDim", "#d6d6d6"),
                Margin = new Thickness(level * 18, 1, 0, 1),
                TextWrapping = TextWrapping.Wrap,
            });
        }
        if (!hasAny) panel.Children.Add(Hint("Пустой план. Добавляйте пункты по одной строке."));
        return panel;
    }

    private Control RenderChecklist(string text)
    {
        var panel = new StackPanel { Spacing = 6 };
        if (string.IsNullOrWhiteSpace(text))
        {
            panel.Children.Add(Hint("Пустой список. Нажмите «+ Задача» или напишите: - [ ] задача"));
            return panel;
        }

        var lines = text.Replace("\r\n", "\n").Split('\n').ToList();
        var any = false;
        for (var i = 0; i < lines.Count; i++)
        {
            var line = lines[i];
            if (string.IsNullOrWhiteSpace(line)) continue;
            any = true;
            var done = line.TrimStart().StartsWith("- [x]", StringComparison.OrdinalIgnoreCase)
                       || line.TrimStart().StartsWith("- [X]", StringComparison.OrdinalIgnoreCase)
                       || line.TrimStart().StartsWith("* [x]", StringComparison.OrdinalIgnoreCase);
            var isTask = line.TrimStart().StartsWith("- [", StringComparison.Ordinal)
                         || line.TrimStart().StartsWith("* [", StringComparison.Ordinal);
            var label = line.TrimStart();
            if (isTask && label.Length > 5) label = label[5..].Trim();
            else label = label.TrimStart('-', '*', ' ').Trim();

            var idx = i;
            var cb = new CheckBox
            {
                IsChecked = done,
                Content = new TextBlock
                {
                    Text = string.IsNullOrWhiteSpace(label) ? "…" : label,
                    TextWrapping = TextWrapping.Wrap,
                    Foreground = Brush(done ? "AppTextDim" : "AppText", "#d6d6d6"),
                    TextDecorations = done ? TextDecorations.Strikethrough : null,
                },
                Foreground = Brush("AppText", "#d6d6d6"),
            };
            cb.IsCheckedChanged += (_, _) => ToggleChecklistLine(idx, cb.IsChecked == true);
            panel.Children.Add(cb);
        }
        if (!any) panel.Children.Add(Hint("Пустой список. Нажмите «+ Задача»."));
        return panel;
    }

    private void ToggleChecklistLine(int lineIndex, bool done)
    {
        if (_loading) return;
        var editor = this.FindControl<TextBox>("EditorBox");
        if (editor == null) return;
        var lines = (editor.Text ?? "").Replace("\r\n", "\n").Split('\n').ToList();
        if (lineIndex < 0 || lineIndex >= lines.Count) return;

        var line = lines[lineIndex];
        var trimmed = line.TrimStart();
        var indent = line[..(line.Length - trimmed.Length)];
        if (trimmed.StartsWith("- [", StringComparison.Ordinal) || trimmed.StartsWith("* [", StringComparison.Ordinal))
        {
            var rest = trimmed.Length > 5 ? trimmed[5..].TrimStart() : "";
            lines[lineIndex] = indent + (done ? "- [x] " : "- [ ] ") + rest;
        }
        else if (!string.IsNullOrWhiteSpace(trimmed))
        {
            lines[lineIndex] = indent + (done ? "- [x] " : "- [ ] ") + trimmed.TrimStart('-', '*', ' ').Trim();
        }

        _loading = true;
        try { editor.Text = string.Join("\n", lines); }
        finally { _loading = false; }
        MarkDirty();
        UpdatePreview();
    }

    private static Control Hint(string text) => new TextBlock
    {
        Text = text,
        FontSize = 13,
        Foreground = Brush("AppTextFaint", "#5c5c5c"),
        TextWrapping = TextWrapping.Wrap,
    };

    private bool Save()
    {
        var titleBox = this.FindControl<TextBox>("TitleBox");
        var editor = this.FindControl<TextBox>("EditorBox");
        if (titleBox == null || editor == null) return false;

        var title = string.IsNullOrWhiteSpace(titleBox.Text) ? "Без названия" : titleBox.Text.Trim();
        var content = editor.Text ?? "";

        var ok = _appVm?.TomeService.Write(_filePath, title, content, _tomeType) ?? false;
        var status = this.FindControl<TextBlock>("SaveStatus");

        if (ok)
        {
            _dirty = false;
            if (status != null) status.Text = $"Сохранено в {DateTime.Now:HH:mm:ss}";
            Saved?.Invoke(this, new TomeSavedEventArgs { Title = title, Content = content });
            BackupIfNeeded(force: false);
        }
        else if (status != null)
        {
            status.Text = "Ошибка сохранения";
        }

        return ok;
    }

    private void BackupIfNeeded(bool force)
    {
        if (_settings.BackupTomeMinutes <= 0 && !force) return;
        if (!force && DateTime.UtcNow - _lastBackup < TimeSpan.FromMinutes(Math.Max(1, _settings.BackupTomeMinutes)))
            return;

        _lastBackup = DateTime.UtcNow;
        _appVm?.TomeService.Backup(_filePath);
    }

    private void OnClosing(object? sender, WindowClosingEventArgs e)
    {
        if (_closing) return;
        _closing = true;

        _autosaveTimer.Stop();
        _backupTimer.Stop();
        _previewTimer.Stop();

        if (_dirty) Save();
        SaveWindowState();
    }

    private void OnTopbarPointerPressed(object? sender, PointerPressedEventArgs e)
    {
        if (!e.GetCurrentPoint(this).Properties.IsLeftButtonPressed) return;
        if (e.Source is Control c && c.FindAncestorOfType<Button>() != null) return;
        if (e.Source is TextBox) return;
        BeginMoveDrag(e);
    }

    private void OnMinimizeClick(object? sender, RoutedEventArgs e) => WindowState = WindowState.Minimized;
    private void OnMaximizeClick(object? sender, RoutedEventArgs e) =>
        WindowState = WindowState == WindowState.Maximized ? WindowState.Normal : WindowState.Maximized;
    private void OnCloseClick(object? sender, RoutedEventArgs e) => Close();

    private void OnSaveClick(object? sender, RoutedEventArgs e) => Save();

    // ---------- форматирование ----------

    private void OnKeyDown(object? sender, KeyEventArgs e)
    {
        var ctrl = e.KeyModifiers.HasFlag(KeyModifiers.Control);
        if (!ctrl) return;

        if (e.Key == Key.S)
        {
            e.Handled = true;
            Save();
        }
        else if (e.Key == Key.B)
        {
            e.Handled = true;
            WrapSelection("**", "**", "жирный текст");
        }
        else if (e.Key == Key.I)
        {
            e.Handled = true;
            WrapSelection("*", "*", "курсив");
        }
        else if (e.Key == Key.U)
        {
            e.Handled = true;
            WrapSelection("<u>", "</u>", "подчёркнутый текст");
        }
    }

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

    private void OnLinkClick(object? sender, RoutedEventArgs e) =>
        WrapSelection("[", "](https://example.com)", "текст ссылки");

    private void OnHrClick(object? sender, RoutedEventArgs e)
    {
        var editor = this.FindControl<TextBox>("EditorBox");
        if (editor == null) return;
        var index = editor.CaretIndex;
        var text = editor.Text ?? "";
        editor.Text = text.Insert(index, "\n\n---\n\n");
        editor.CaretIndex = index + 7;
        MarkDirty();
    }

    private void WrapSelection(string prefix, string suffix, string placeholder)
    {
        var editor = this.FindControl<TextBox>("EditorBox");
        if (editor == null) return;

        var text = editor.Text ?? "";
        var start = Math.Min(editor.SelectionStart, editor.SelectionEnd);
        var end = Math.Max(editor.SelectionStart, editor.SelectionEnd);
        if (start < 0) start = 0;
        if (end > text.Length) end = text.Length;

        var selected = text[start..end];
        var insert = string.IsNullOrEmpty(selected) ? placeholder : selected;
        var replacement = prefix + insert + suffix;

        editor.Text = text[..start] + replacement + text[end..];
        editor.SelectionStart = start + prefix.Length;
        editor.SelectionEnd = start + prefix.Length + insert.Length;
        editor.Focus();
        MarkDirty();
    }

    private void PrefixLines(string prefix)
    {
        var editor = this.FindControl<TextBox>("EditorBox");
        if (editor == null) return;

        var text = editor.Text ?? "";
        var start = Math.Min(editor.SelectionStart, editor.SelectionEnd);
        var end = Math.Max(editor.SelectionStart, editor.SelectionEnd);
        if (start < 0) start = 0;
        if (end > text.Length) end = text.Length;

        var lineStart = text.LastIndexOf('\n', Math.Max(0, start - 1)) + 1;
        var lineEnd = text.IndexOf('\n', end);
        if (lineEnd < 0) lineEnd = text.Length;

        var block = text[lineStart..lineEnd];
        var lines = block.Split('\n');
        var replaced = string.Join("\n", lines.Select(l => prefix + l));

        editor.Text = text[..lineStart] + replaced + text[lineEnd..];
        editor.SelectionStart = lineStart;
        editor.SelectionEnd = lineStart + replaced.Length;
        editor.Focus();
        MarkDirty();
    }

    // ---------- режимы: план / чек-лист ----------

    private void OnAddOutlineItem(object? sender, RoutedEventArgs e)
    {
        var editor = this.FindControl<TextBox>("EditorBox");
        if (editor == null) return;
        var text = editor.Text ?? "";
        var pos = Math.Clamp(editor.CaretIndex, 0, text.Length);
        var insert = (pos > 0 && text[pos - 1] != '\n' ? "\n" : "") + "- Новый пункт\n";
        editor.Text = text.Insert(pos, insert);
        editor.CaretIndex = Math.Min(pos + insert.Length, editor.Text.Length);
        editor.Focus();
        MarkDirty();
    }

    private void OnIndent(object? sender, RoutedEventArgs e) => PrefixLines("  ");
    private void OnOutdent(object? sender, RoutedEventArgs e) => UnindentLines();

    private void UnindentLines()
    {
        var editor = this.FindControl<TextBox>("EditorBox");
        if (editor == null) return;
        var text = editor.Text ?? "";
        var start = Math.Min(editor.SelectionStart, editor.SelectionEnd);
        var end = Math.Max(editor.SelectionStart, editor.SelectionEnd);
        if (start < 0) start = 0;
        if (end > text.Length) end = text.Length;

        var lineStart = text.LastIndexOf('\n', Math.Max(0, start - 1)) + 1;
        var lineEnd = text.IndexOf('\n', end);
        if (lineEnd < 0) lineEnd = text.Length;

        var block = text[lineStart..lineEnd];
        var lines = block.Split('\n');
        var replaced = string.Join("\n", lines.Select(l =>
        {
            if (l.StartsWith("  ")) return l[2..];
            if (l.StartsWith("\t")) return l[1..];
            if (l.StartsWith(" ")) return l[1..];
            return l;
        }));

        editor.Text = text[..lineStart] + replaced + text[lineEnd..];
        editor.SelectionStart = lineStart;
        editor.SelectionEnd = lineStart + replaced.Length;
        editor.Focus();
        MarkDirty();
    }

    private void OnAddChecklistItem(object? sender, RoutedEventArgs e)
    {
        var editor = this.FindControl<TextBox>("EditorBox");
        if (editor == null) return;
        var text = editor.Text ?? "";
        var pos = Math.Clamp(editor.CaretIndex, 0, text.Length);
        var insert = (pos > 0 && text[pos - 1] != '\n' ? "\n" : "") + "- [ ] Новая задача\n";
        editor.Text = text.Insert(pos, insert);
        editor.CaretIndex = Math.Min(pos + insert.Length, editor.Text.Length);
        editor.Focus();
        MarkDirty();
    }

    private void OnToggleChecklist(object? sender, RoutedEventArgs e)
    {
        var editor = this.FindControl<TextBox>("EditorBox");
        if (editor == null) return;
        var text = editor.Text ?? "";
        var caret = Math.Clamp(editor.CaretIndex, 0, text.Length);
        var lineStart = text.LastIndexOf('\n', Math.Max(0, caret - 1)) + 1;
        var lineIndex = text[..lineStart].Count(c => c == '\n');
        var lines = text.Replace("\r\n", "\n").Split('\n').ToList();
        if (lineIndex < 0 || lineIndex >= lines.Count) return;
        var line = lines[lineIndex];
        var done = line.TrimStart().StartsWith("- [x]", StringComparison.OrdinalIgnoreCase)
                   || line.TrimStart().StartsWith("- [X]", StringComparison.OrdinalIgnoreCase);
        ToggleChecklistLine(lineIndex, !done);
    }
}
