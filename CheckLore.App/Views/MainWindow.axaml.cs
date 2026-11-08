using System;
using System.Linq;
using System.Threading.Tasks;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Platform.Storage;
using Avalonia.VisualTree;
using CheckLore.App.Services;
using CheckLore.App.ViewModels;
using CheckLore.Core.Models;

namespace CheckLore.App.Views;

public partial class MainWindow : Window
{
    private bool _stateRestored;

    public MainWindow()
    {
        InitializeComponent();

        PropertyChanged += (_, e) =>
        {
            if (e.Property == WindowStateProperty)
            {
                var maxBtn = this.FindControl<Button>("MaxButton");
                if (maxBtn != null)
                    maxBtn.Content = WindowState == WindowState.Maximized ? "❐" : "□";
            }
        };

        Opened += (_, _) => RestoreWindowState();
        Closing += (_, _) => SaveWindowState();
        KeyDown += OnWindowKeyDown;
    }

    private MainWindowViewModel? Vm => DataContext as MainWindowViewModel;

    private BoardCanvas? FindCanvas() =>
        this.GetVisualDescendants().OfType<BoardCanvas>().FirstOrDefault();

    private void RestoreWindowState()
    {
        if (_stateRestored) return;
        _stateRestored = true;
        if (Vm is not { } vm) return;

        var st = vm.StateService.Load().WindowState;
        if (st == null) return;

        if (st.Width > 200 && st.Height > 200)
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
        if (Vm is not { } vm) return;

        vm.SaveCurrentBoard(showStatus: false);

        vm.StateService.Patch(s =>
        {
            var bounds = new WindowBounds();
            if (WindowState == WindowState.Maximized)
            {
                bounds.Maximized = true;
                bounds.Width = Width;
                bounds.Height = Height;
            }
            else
            {
                bounds.Width = Width;
                bounds.Height = Height;
                bounds.X = Position.X;
                bounds.Y = Position.Y;
            }
            s.WindowState = bounds;
        });
    }

    private void OnTopbarPointerPressed(object? sender, PointerPressedEventArgs e)
    {
        if (!e.GetCurrentPoint(this).Properties.IsLeftButtonPressed) return;
        if (e.Source is Control c && c.FindAncestorOfType<Button>() != null) return;
        BeginMoveDrag(e);
    }

    private void OnMinimizeClick(object? sender, RoutedEventArgs e)
        => WindowState = WindowState.Minimized;

    private void OnMaximizeClick(object? sender, RoutedEventArgs e)
        => WindowState = WindowState == WindowState.Maximized
            ? WindowState.Normal
            : WindowState.Maximized;

    private void OnCloseClick(object? sender, RoutedEventArgs e) => Close();

    private void OnWindowKeyDown(object? sender, KeyEventArgs e)
    {
        if (e.KeyModifiers.HasFlag(KeyModifiers.Control) && e.Key == Key.S)
        {
            e.Handled = true;
            Vm?.SaveCurrentBoard();
        }
    }

    // ---------- меню ----------

    private void OnCardMenuClick(object? sender, RoutedEventArgs e)
    {
        if (sender is not Button btn) return;
        var menu = new ContextMenu();
        AddMenu(menu, "Новая заметка", () => CreateItem("note"));
        AddMenu(menu, "Новый абзац", () => CreateItem("paragraph"));
        AddMenu(menu, "Новый том", () => CreateItem("tome"));
        AddMenu(menu, "Новая ссылка", () => CreateItem("link"));
        AddMenu(menu, "——", null);
        AddMenu(menu, "Новая область", () => CreateItem("frame"));
        menu.Open(btn);
    }

    private void OnFileMenuClick(object? sender, RoutedEventArgs e)
    {
        if (sender is not Button btn) return;
        var menu = new ContextMenu();
        AddMenu(menu, "Сохранить доску   Ctrl+S", () => Vm?.SaveCurrentBoard());
        AddMenu(menu, "——", null);
        AddMenu(menu, "Обзор досок…", async () => await ShowBrowseBoards());
        AddMenu(menu, "Экспорт доски (JSON)…", async () => await ExportBoardAsync());
        AddMenu(menu, "Импорт доски (JSON)…", async () => await ImportBoardAsync());
        AddMenu(menu, "——", null);
        AddMenu(menu, "Настройки…", async () => await ShowSettingsAsync());
        AddMenu(menu, "Выход", Close);
        menu.Open(btn);
    }

    private void OnEditMenuClick(object? sender, RoutedEventArgs e)
    {
        if (sender is not Button btn) return;
        var menu = new ContextMenu();
        AddMenu(menu, "Копировать   Ctrl+C", () => FindCanvas()?.CopySelection());
        AddMenu(menu, "Вставить   Ctrl+V", () => FindCanvas()?.PasteClipboard());
        AddMenu(menu, "Дублировать   Ctrl+D", () => FindCanvas()?.DuplicateSelection());
        AddMenu(menu, "——", null);
        AddMenu(menu, "Выделить всё   Ctrl+A", () => FindCanvas()?.SelectAll());
        AddMenu(menu, "Удалить выделенное   Del", () => FindCanvas()?.DeleteSelection());
        menu.Open(btn);
    }

    private void OnViewMenuClick(object? sender, RoutedEventArgs e)
    {
        if (sender is not Button btn) return;
        var menu = new ContextMenu();
        AddMenu(menu, "Приблизить   Ctrl++", () => FindCanvas()?.ZoomIn());
        AddMenu(menu, "Отдалить   Ctrl+−", () => FindCanvas()?.ZoomOut());
        AddMenu(menu, "Масштаб 100%   Ctrl+0", () => FindCanvas()?.ZoomReset());
        AddMenu(menu, "Вписать доску   Ctrl+1", () => FindCanvas()?.FitToView());
        AddMenu(menu, "——", null);

        var themeItem = new MenuItem { Header = "Тема" };
        foreach (var theme in ThemeService.All)
        {
            var item = new MenuItem
            {
                Header = (theme.Key == Vm?.CurrentTheme ? "✓ " : "   ") + theme.Name,
            };
            item.Click += (_, _) => Vm?.SetTheme(theme.Key);
            themeItem.Items.Add(item);
        }
        menu.Items.Add(themeItem);
        menu.Open(btn);
    }

    private void OnWindowMenuClick(object? sender, RoutedEventArgs e)
    {
        if (sender is not Button btn) return;
        var menu = new ContextMenu();
        AddMenu(menu, "Свернуть", () => WindowState = WindowState.Minimized);
        AddMenu(menu, "Развернуть / восстановить",
            () => WindowState = WindowState == WindowState.Maximized ? WindowState.Normal : WindowState.Maximized);
        AddMenu(menu, "Закрыть", Close);
        menu.Open(btn);
    }

    private void OnHelpMenuClick(object? sender, RoutedEventArgs e)
    {
        if (sender is not Button btn) return;
        var menu = new ContextMenu();
        AddMenu(menu, "Горячие клавиши", async () => await ShowHotkeysAsync());
        AddMenu(menu, "О программе", async () => await ShowAboutAsync());
        menu.Open(btn);
    }

    private static void AddMenu(ContextMenu menu, string header, Action? action)
    {
        if (header == "——")
        {
            menu.Items.Add(new Separator());
            return;
        }

        var item = new MenuItem { Header = header };
        if (action != null) item.Click += (_, _) => action();
        menu.Items.Add(item);
    }

    private static void AddMenu(ContextMenu menu, string header, Func<Task> action)
    {
        var item = new MenuItem { Header = header };
        item.Click += async (_, _) => await action();
        menu.Items.Add(item);
    }

    private void CreateItem(string type)
    {
        var canvas = FindCanvas();
        if (canvas == null) return;

        // Создаём в центре видимой области — тот же путь, что и через ПКМ.
        var point = new Point(canvas.Bounds.Width / 2, canvas.Bounds.Height / 2);
        canvas.CreateItemAtViewportCenter(type);
    }

    // ---------- диалоги ----------

    private async Task ShowBrowseBoards()
    {
        if (Vm is not { } vm) return;

        var dlg = new BrowseBoardsDialog(vm.BoardService);
        var result = await dlg.ShowDialog<bool?>(this);
        if (result != true) return;

        if (dlg.CreateRequested)
        {
            var create = new CreateBoardDialog();
            if (await create.ShowDialog<bool?>(this) == true)
                vm.CreateAndOpenBoard(create.BoardName, create.TemplateKey);
        }
        else if (dlg.OpenRequested && !string.IsNullOrEmpty(dlg.SelectedBoardId))
        {
            vm.TryOpenBoard(dlg.SelectedBoardId);
        }
    }

    private async Task ShowSettingsAsync()
    {
        if (Vm is not { } vm) return;

        var dlg = new SettingsWindow(vm.Settings);
        var ok = await dlg.ShowDialog<bool?>(this);
        if (ok != true) return;

        vm.ApplySettings(dlg.ResultSettings);
        ThemeService.Apply(dlg.ResultSettings.Theme);
    }

    private async Task ShowHotkeysAsync()
    {
        var text =
            "Ctrl+S — сохранить доску\n" +
            "Ctrl+Z / Ctrl+Y — отменить / повторить (в разработке)\n" +
            "Ctrl+A — выделить всё\n" +
            "Ctrl+C / Ctrl+V — копировать / вставить\n" +
            "Ctrl+D — дублировать\n" +
            "Delete — удалить выделенное\n" +
            "Ctrl+колесо — масштаб\n" +
            "Средняя кнопка мыши — панорама\n" +
            "Ctrl+0 — масштаб 100%\n" +
            "Ctrl+1 — вписать доску\n" +
            "F — вписать доску\n" +
            "Esc — снять выделение\n\n" +
            "В редакторе тома:\n" +
            "Ctrl+S — сохранить\n" +
            "Ctrl+B / Ctrl+I — жирный / курсив";

        var dlg = new InfoDialog("Горячие клавиши", text);
        await dlg.ShowDialog(this);
    }

    private async Task ShowAboutAsync()
    {
        var dlg = new InfoDialog(
            "О программе CheckLore",
            "CheckLore — визуальная доска и редактор томов.\n\n" +
            "Версия C# / .NET: 0.2 (миграция с Electron)\n" +
            "Avalonia UI · .NET 9\n\n" +
            "Данные хранятся в %APPDATA%\\CheckLoreWorkspace.");
        await dlg.ShowDialog(this);
    }

    // ---------- экспорт / импорт ----------

    private async Task ExportBoardAsync()
    {
        if (Vm is not { } vm || string.IsNullOrEmpty(vm.CurrentBoardId)) return;

        var file = await StorageProvider.SaveFilePickerAsync(new FilePickerSaveOptions
        {
            Title = "Экспорт доски",
            SuggestedFileName = (vm.CurrentBoard?.Name ?? "board") + ".json",
            DefaultExtension = "json",
            FileTypeChoices = new[]
            {
                new FilePickerFileType("CheckLore доска") { Patterns = new[] { "*.json" } },
            },
        });

        var path = file?.TryGetLocalPath();
        if (path is null) return;

        vm.SaveCurrentBoard(showStatus: false);
        vm.BoardService.Export(vm.CurrentBoardId, path);
    }

    private async Task ImportBoardAsync()
    {
        if (Vm is not { } vm) return;

        var files = await StorageProvider.OpenFilePickerAsync(new FilePickerOpenOptions
        {
            Title = "Импорт доски",
            AllowMultiple = false,
            FileTypeFilter = new[]
            {
                new FilePickerFileType("CheckLore доска") { Patterns = new[] { "*.json" } },
            },
        });

        var path = files.Count > 0 ? files[0].TryGetLocalPath() : null;
        if (path is null) return;

        var imported = vm.BoardService.Import(path);
        if (imported is null) return;

        vm.TryOpenBoard(imported.Value.Id);
    }

    // ---------- приветствие ----------

    private async void OnCreateBoardClick(object? sender, RoutedEventArgs e)
    {
        if (Vm is not { } vm) return;
        var dlg = new CreateBoardDialog();
        var result = await dlg.ShowDialog<bool?>(this);
        if (result == true)
            vm.CreateAndOpenBoard(dlg.BoardName, dlg.TemplateKey);
    }

    private async void OnBrowseBoardsClick(object? sender, RoutedEventArgs e)
    {
        await ShowBrowseBoards();
    }

    private void OnResumeLastClick(object? sender, RoutedEventArgs e)
    {
        Vm?.ResumeLast();
    }

    private void OnSettingsClick(object? sender, RoutedEventArgs e)
    {
        _ = ShowSettingsAsync();
    }

    private void OnRussianClick(object? sender, RoutedEventArgs e)
    {
        if (Vm is not { } vm) return;
        vm.Settings.Language = "ru";
        vm.Language = "ru";
        vm.SettingsService.Save(vm.Settings);
    }

    private void OnEnglishClick(object? sender, RoutedEventArgs e)
    {
        if (Vm is not { } vm) return;
        vm.Settings.Language = "en";
        vm.Language = "en";
        vm.SettingsService.Save(vm.Settings);
    }
}
