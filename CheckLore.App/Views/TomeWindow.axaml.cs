using System;
using System.Linq;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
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
    private DateTime _lastBackup = DateTime.MinValue;

    public event EventHandler<TomeSavedEventArgs>? Saved;

    public TomeWindow() : this(null!, "") { }

    public TomeWindow(MainWindowViewModel appVm, string filePath)
    {
        _appVm = appVm;
        _filePath = filePath;
        _settings = appVm?.SettingsService.Load() ?? new AppSettings();

        InitializeComponent();

        var data = appVm?.TomeService.Read(filePath);
        var title = data?.Title ?? "Без названия";
        var content = data?.Content ?? "";

        var titleBox = this.FindControl<TextBox>("TitleBox")!;
        var editorBox = this.FindControl<TextBox>("EditorBox")!;

        titleBox.Text = title;
        editorBox.Text = content;
        Title = "CheckLore — " + title;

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

        Opened += OnOpened;
        Closing += OnClosing;
        KeyDown += OnKeyDown;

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

    private void UpdatePreview()
    {
        var editor = this.FindControl<TextBox>("EditorBox");
        var panel = this.FindControl<StackPanel>("PreviewPanel");
        if (editor == null || panel == null) return;

        panel.Children.Clear();
        panel.Children.Add(MarkdownPreview.Render(editor.Text ?? ""));
    }

    private bool Save()
    {
        var titleBox = this.FindControl<TextBox>("TitleBox");
        var editor = this.FindControl<TextBox>("EditorBox");
        if (titleBox == null || editor == null) return false;

        var title = string.IsNullOrWhiteSpace(titleBox.Text) ? "Без названия" : titleBox.Text.Trim();
        var content = editor.Text ?? "";

        var ok = _appVm?.TomeService.Write(_filePath, title, content) ?? false;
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
}
