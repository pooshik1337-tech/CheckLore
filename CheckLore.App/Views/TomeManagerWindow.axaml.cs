using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Platform.Storage;
using CheckLore.App.ViewModels;
using CheckLore.Core.Services;
using CheckLore.App.Services;

namespace CheckLore.App.Views;

public partial class TomeManagerWindow : Window
{
    public sealed class TomeRow
    {
        public string FilePath { get; init; } = "";
        public string Title { get; init; } = "";
        public string Meta { get; init; } = "";
    }

    private readonly MainWindowViewModel _vm;
    private List<TomeService.TomeListItem> _all = new();
    private List<TomeService.TomeListItem> _filtered = new();

    public TomeManagerWindow()
    {
        InitializeComponent();
        CheckLore.App.Services.SpellCheckTextBoxHelper.AttachToWindow(this);
        _vm = null!;
    }

    public TomeManagerWindow(MainWindowViewModel vm)
    {
        InitializeComponent();
        _vm = vm;

        SearchBox.TextChanged += (_, _) => ApplyFilter();
        TomesList.DoubleTapped += OnDoubleTapped;
        KeyDown += (_, e) => { if (e.Key == Key.Escape) { e.Handled = true; Close(); } };
        Opened += (_, _) => { Load(); SearchBox.Focus(); };
        Loc.LanguageChanged += OnLanguageChanged;
        Closed += (_, _) => Loc.LanguageChanged -= OnLanguageChanged;
    }

    private void OnLanguageChanged()
        => Avalonia.Threading.Dispatcher.UIThread.Post(Render);

    private void Load()
    {
        _all = _vm.TomeService.ListAll(_vm.BoardService);
        ApplyFilter();
    }

    private void ApplyFilter()
    {
        var q = (SearchBox.Text ?? "").Trim().ToLowerInvariant();
        _filtered = q.Length == 0
            ? _all.ToList()
            : _all.Where(t => (t.Title ?? "").ToLowerInvariant().Contains(q)).ToList();
        Render();
    }

    private void Render()
    {
        var rows = _filtered.Select(t =>
        {
            var date = t.UpdatedAt is > 0 and <= 253402300799999
                ? DateTimeOffset.FromUnixTimeMilliseconds(t.UpdatedAt).ToLocalTime().ToString("dd.MM.yyyy HH:mm")
                : "";
            var links = t.LinkedBoards.Count > 0
                ? Loc.F("tm_links", string.Join(", ", t.LinkedBoards.Select(b => b.Name)))
                : Loc.T("tm_no_links");
            return new TomeRow
            {
                FilePath = t.FilePath,
                Title = t.Title,
                Meta = Loc.F("tm_meta", date, Math.Max(1, t.Chars), links),
            };
        }).ToList();

        TomesList.ItemsSource = rows;
        CountText.Text = rows.Count == _all.Count
            ? Loc.F("tm_count", _all.Count)
            : Loc.F("tm_filtered", rows.Count, _all.Count);
    }

    private TomeService.TomeListItem? ItemByPath(string? path) =>
        path == null ? null : _all.FirstOrDefault(t => string.Equals(t.FilePath, path, StringComparison.OrdinalIgnoreCase));

    private void OpenPath(string? path)
    {
        var item = ItemByPath(path);
        if (item == null) return;
        var win = new TomeWindow(_vm, item.FilePath);
        win.Show(this);
    }

    private void OnDoubleTapped(object? sender, TappedEventArgs e)
    {
        if (TomesList.SelectedItem is TomeRow row) OpenPath(row.FilePath);
    }

    private void OnOpenItem(object? sender, RoutedEventArgs e) =>
        OpenPath((sender as Button)?.Tag as string);

    private async void OnRenameItem(object? sender, RoutedEventArgs e)
    {
        var item = ItemByPath((sender as Button)?.Tag as string);
        if (item == null) return;

        var dlg = new RenamePromptDialog(item.Title);
        var ok = await dlg.ShowDialog<bool>(this);
        if (!ok || string.IsNullOrWhiteSpace(dlg.NewName)) return;

        _vm.TomeService.RenameFile(item.FilePath, dlg.NewName.Trim());
        Load();
    }

    private async void OnExportItem(object? sender, RoutedEventArgs e)
    {
        var item = ItemByPath((sender as Button)?.Tag as string);
        if (item == null) return;

        var safe = Sanitize(item.Title) + ".md";
        var file = await StorageProvider.SaveFilePickerAsync(new FilePickerSaveOptions
        {
            Title = Loc.T("tm_export_title"),
            SuggestedFileName = safe,
            DefaultExtension = "md",
            FileTypeChoices = new[]
            {
                new FilePickerFileType(Loc.T("filetype_markdown")) { Patterns = new[] { "*.md" } },
                new FilePickerFileType(Loc.T("filetype_text")) { Patterns = new[] { "*.txt" } },
                new FilePickerFileType(Loc.T("filetype_all")) { Patterns = new[] { "*.*" } },
            },
        });
        if (file == null) return;

        var dest = file.TryGetLocalPath();
        if (dest == null)
        {
            await new InfoDialog(Loc.T("tm_export_title"), Loc.T("tm_export_no_path")).ShowDialog(this);
            return;
        }

        var ok = _vm.TomeService.Export(item.FilePath, dest);
        if (!ok)
            await new InfoDialog(Loc.T("tm_export_title"), Loc.T("tm_export_failed")).ShowDialog(this);
    }

    private async void OnDeleteItem(object? sender, RoutedEventArgs e)
    {
        var item = ItemByPath((sender as Button)?.Tag as string);
        if (item == null) return;

        var res = await MessageBoxHelper.ConfirmAsync(this, Loc.T("tm_delete_title"), Loc.F("tm_delete_msg", item.Title));
        if (!res) return;

        _vm.TomeService.DeleteFile(item.FilePath);
        Load();
    }

    private async void OnCleanOrphans(object? sender, RoutedEventArgs e)
    {
        var empty = _all.Where(t => t.Chars == 0 && t.LinkedBoards.Count == 0).ToList();
        if (empty.Count == 0)
        {
            await new InfoDialog(Loc.T("tm_clean_title"), Loc.T("tm_clean_none")).ShowDialog(this);
            return;
        }

        var res = await MessageBoxHelper.ConfirmAsync(this, Loc.T("tm_clean_confirm_title"), Loc.F("tm_clean_confirm_msg", empty.Count));
        if (!res) return;

        foreach (var t in empty) _vm.TomeService.DeleteFile(t.FilePath);
        Load();
    }

    private void OnRefresh(object? sender, RoutedEventArgs e) => Load();
    private void OnClose(object? sender, RoutedEventArgs e) => Close();

    private static string Sanitize(string name)
    {
        foreach (var c in System.IO.Path.GetInvalidFileNameChars())
            name = name.Replace(c, '_');
        return string.IsNullOrWhiteSpace(name) ? "tome" : name;
    }
}
