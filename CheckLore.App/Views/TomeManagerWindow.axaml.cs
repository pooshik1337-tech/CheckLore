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
using MsBox.Avalonia;
using MsBox.Avalonia.Enums;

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
    }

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
            var date = DateTimeOffset.FromUnixTimeMilliseconds(t.UpdatedAt)
                .ToLocalTime().ToString("dd.MM.yyyy HH:mm");
            var links = t.LinkedBoards.Count > 0
                ? "Доски: " + string.Join(", ", t.LinkedBoards.Select(b => b.Name))
                : "Нет связей с досками";
            return new TomeRow
            {
                FilePath = t.FilePath,
                Title = t.Title,
                Meta = $"{date} · {Math.Max(1, t.Chars)} симв. · {links}",
            };
        }).ToList();

        TomesList.ItemsSource = rows;
        CountText.Text = rows.Count == _all.Count
            ? $"Томов: {_all.Count}"
            : $"Показано: {rows.Count} из {_all.Count}";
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
            Title = "Экспорт тома",
            SuggestedFileName = safe,
            DefaultExtension = "md",
            FileTypeChoices = new[]
            {
                new FilePickerFileType("Markdown") { Patterns = new[] { "*.md" } },
                new FilePickerFileType("Текст") { Patterns = new[] { "*.txt" } },
                new FilePickerFileType("Все файлы") { Patterns = new[] { "*.*" } },
            },
        });
        if (file == null) return;

        var dest = file.TryGetLocalPath();
        if (dest == null)
        {
            await new InfoDialog("Экспорт тома", "Не удалось получить путь для сохранения.").ShowDialog(this);
            return;
        }

        var ok = _vm.TomeService.Export(item.FilePath, dest);
        if (!ok)
            await new InfoDialog("Экспорт тома", "Не удалось экспортировать том.").ShowDialog(this);
    }

    private async void OnDeleteItem(object? sender, RoutedEventArgs e)
    {
        var item = ItemByPath((sender as Button)?.Tag as string);
        if (item == null) return;

        var res = await MessageBoxManager.GetMessageBoxStandard(
            "Удалить том?",
            $"Том «{item.Title}» будет удалён с диска.\n\nКарточки тома на досках останутся, но файл будет потерян.",
            ButtonEnum.YesNo).ShowWindowDialogAsync(this);
        if (res != ButtonResult.Yes) return;

        _vm.TomeService.DeleteFile(item.FilePath);
        Load();
    }

    private async void OnCleanOrphans(object? sender, RoutedEventArgs e)
    {
        var empty = _all.Where(t => t.Chars == 0 && t.LinkedBoards.Count == 0).ToList();
        if (empty.Count == 0)
        {
            await new InfoDialog("Очистка", "Пустых томов без связей не найдено.").ShowDialog(this);
            return;
        }

        var res = await MessageBoxManager.GetMessageBoxStandard(
            "Очистить пустые тома?",
            $"Найдено пустых томов без связей: {empty.Count}.\nУдалить их?",
            ButtonEnum.YesNo).ShowWindowDialogAsync(this);
        if (res != ButtonResult.Yes) return;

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
