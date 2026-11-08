using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Platform.Storage;
using Avalonia.VisualTree;
using CheckLore.App.Services;
using CheckLore.App.ViewModels;
using CheckLore.Core.Models;

namespace CheckLore.App.Views;

public partial class MainWindow : Window
{
    private bool _stateRestored;
    private bool _propsBuilding;

    private static readonly StatusDefinition[] BaseStatuses =
    {
        new() { Id = "todo",        Label = "TODO",      Title = "К выполнению", Color = "#6b7280" },
        new() { Id = "in_progress", Label = "В работе",  Title = "В работе",     Color = "#3b82f6" },
        new() { Id = "done",        Label = "Готово",    Title = "Готово",       Color = "#16a34a" },
        new() { Id = "cancelled",   Label = "Отменено",  Title = "Отменено",     Color = "#b91c1c" },
    };

    private static readonly (string Id, string Mark, string Title)[] Labels =
    {
        ("important", "!", "Важно"),
        ("question", "?", "Вопрос"),
        ("done", "✓", "Готово"),
    };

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

        BoardHost.SelectionChanged += (_, _) => UpdatePropsPanel();
        BoardHost.ZoomChanged += (_, zoom) =>
        {
            if (ZoomInfo != null)
                ZoomInfo.Text = $"{Math.Round(zoom * 100)}%";
        };

        if (BoardHost.Canvas is { } canvas)
        {
            canvas.ToolChanged += (_, tool) => UpdateToolButtons(tool);
            canvas.HistoryChanged += (_, _) => UpdateHistoryButtons();
        }

        UpdateHistoryButtons();
        UpdatePropsPanel();
    }

    private MainWindowViewModel? Vm => DataContext as MainWindowViewModel;

    private BoardCanvas? FindCanvas() => BoardHost?.Canvas;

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
        else if (e.Key == Key.F1)
        {
            e.Handled = true;
            _ = ShowHotkeysAsync();
        }
    }

    // ---------- тулбар ----------

    private void UpdateHistoryButtons()
    {
        var canvas = FindCanvas();
        if (UndoButton != null) UndoButton.IsEnabled = canvas?.CanUndo == true;
        if (RedoButton != null) RedoButton.IsEnabled = canvas?.CanRedo == true;
    }

    private void UpdateToolButtons(BoardTool tool)
    {
        var key = tool switch
        {
            BoardTool.Select => "select",
            BoardTool.Pan => "pan",
            BoardTool.Zoom => "zoom",
            BoardTool.Note => "note",
            BoardTool.Paragraph => "paragraph",
            BoardTool.Tome => "tome",
            BoardTool.Link => "link",
            BoardTool.Frame => "frame",
            BoardTool.Image => "image",
            _ => "select",
        };

        foreach (var btn in new[]
                 {
                     ToolSelect, ToolPan, ToolZoom, ToolNote, ToolParagraph,
                     ToolTome, ToolLink, ToolFrame, ToolImage,
                 })
        {
            if (btn == null) continue;
            btn.Classes.Set("active", string.Equals(btn.Tag as string, key, StringComparison.Ordinal));
        }
    }

    private void OnToolClick(object? sender, RoutedEventArgs e)
    {
        if (sender is not Button btn) return;
        var tool = (btn.Tag as string) switch
        {
            "pan" => BoardTool.Pan,
            "zoom" => BoardTool.Zoom,
            "note" => BoardTool.Note,
            "paragraph" => BoardTool.Paragraph,
            "tome" => BoardTool.Tome,
            "link" => BoardTool.Link,
            "frame" => BoardTool.Frame,
            "image" => BoardTool.Image,
            _ => BoardTool.Select,
        };
        FindCanvas()?.SetTool(tool);
    }

    private void OnCreateImageClick(object? sender, RoutedEventArgs e)
    {
        var dlg = new InfoDialog(
            "Создать изображение",
            "Графический редактор CheckLore Create будет добавлен в следующей версии.\n\n" +
            "Пока можно добавить готовое изображение с диска — кнопка с плюсом ниже.");
        _ = dlg.ShowDialog(this);
    }

    private void OnUndoClick(object? sender, RoutedEventArgs e) => FindCanvas()?.Undo();
    private void OnRedoClick(object? sender, RoutedEventArgs e) => FindCanvas()?.Redo();

    private void OnSaveBoardClick(object? sender, RoutedEventArgs e) => Vm?.SaveCurrentBoard();

    private void OnZoomInClick(object? sender, RoutedEventArgs e) => FindCanvas()?.ZoomIn();
    private void OnZoomOutClick(object? sender, RoutedEventArgs e) => FindCanvas()?.ZoomOut();
    private void OnZoomResetClick(object? sender, RoutedEventArgs e) => FindCanvas()?.ZoomReset();
    private void OnFitClick(object? sender, RoutedEventArgs e) => FindCanvas()?.FitToView();

    private void OnSwitchBoardClick(object? sender, RoutedEventArgs e) => _ = ShowBrowseBoards();
    private void OnHelpClick(object? sender, RoutedEventArgs e) => _ = ShowHotkeysAsync();
    private void OnSettingsClick(object? sender, RoutedEventArgs e) => _ = ShowSettingsAsync();

    private void OnThemeCycleClick(object? sender, RoutedEventArgs e)
    {
        if (Vm is not { } vm) return;
        var index = ThemeService.All.ToList().FindIndex(t => t.Key == vm.CurrentTheme);
        var next = ThemeService.All[(index + 1 + ThemeService.All.Count) % ThemeService.All.Count];
        vm.SetTheme(next.Key);
    }

    private void OnThemeMenuClick(object? sender, RoutedEventArgs e)
    {
        if (sender is not Button btn || Vm is not { } vm) return;
        var menu = new ContextMenu();
        foreach (var theme in ThemeService.All)
        {
            var item = new MenuItem
            {
                Header = (theme.Key == vm.CurrentTheme ? "✓  " : "     ") + theme.Name,
            };
            item.Click += (_, _) => vm.SetTheme(theme.Key);
            menu.Items.Add(item);
        }
        menu.Open(btn);
    }

    private void OnSnapClick(object? sender, RoutedEventArgs e)
    {
        var canvas = FindCanvas();
        if (canvas == null) return;
        var mode = canvas.CycleSnapMode();
        SnapButton.Content = mode switch
        {
            BoardSnapMode.Off => "#",
            BoardSnapMode.Grid => "#50",
            _ => "Магнит",
        };
    }

    private void OnAddCardClick(object? sender, RoutedEventArgs e) => CreateItem("note");

    private void OnSearchClick(object? sender, RoutedEventArgs e)
    {
        _ = new InfoDialog("Поиск по доске",
            "Поиск по карточкам будет добавлен на следующем шаге.\n\n" +
            "Сейчас можно пользоваться фильтрами по типу, тегу и статусу.").ShowDialog(this);
    }

    private void OnGlobalSearchClick(object? sender, RoutedEventArgs e)
    {
        _ = new InfoDialog("Поиск по томам",
            "Глобальный поиск по томам будет добавлен вместе с менеджером томов.").ShowDialog(this);
    }

    private void OnFilterClick(object? sender, RoutedEventArgs e)
    {
        _ = new InfoDialog("Фильтры",
            "Панель фильтров по типу, тегу, автору и сроку будет добавлена на следующем шаге.").ShowDialog(this);
    }

    private void OnTomeManagerClick(object? sender, RoutedEventArgs e)
    {
        if (Vm is not { } vm) return;

        var tomes = vm.TomeService.ListAll(vm.BoardService);
        if (tomes.Count == 0)
        {
            _ = new InfoDialog("Менеджер томов",
                "Томов пока нет.\n\nСоздайте том на доске через меню «Карточка» или кнопку «+ Карточка».")
                .ShowDialog(this);
            return;
        }

        var text = string.Join("\n", tomes.Take(30).Select(t =>
            $"• {t.Title}  ({Math.Max(1, t.Chars)} симв.)"));
        if (tomes.Count > 30) text += $"\n… и ещё {tomes.Count - 30}";

        _ = new InfoDialog("Менеджер томов", text).ShowDialog(this);
    }

    private void OnExportBoardClick(object? sender, RoutedEventArgs e) => _ = ExportBoardAsync();

    private void OnExportPngClick(object? sender, RoutedEventArgs e)
    {
        _ = new InfoDialog("Экспорт в PNG",
            "Экспорт доски в PNG будет добавлен на следующем шаге.\n\n" +
            "Экспорт в JSON уже работает: кнопка E в тулбаре.").ShowDialog(this);
    }

    private void OnAnalyticsClick(object? sender, RoutedEventArgs e)
    {
        if (Vm?.CurrentBoard is not { } board)
        {
            _ = new InfoDialog("Аналитика", "Сначала откройте доску.").ShowDialog(this);
            return;
        }

        var total = board.Items.Count(i => i.Type != "frame");
        var frameCount = board.Items.Count(i => i.Type == "frame");
        var byType = board.Items
            .Where(i => i.Type != "frame")
            .GroupBy(i => i.Type)
            .Select(g => $"  {TypeName(g.Key)}: {g.Count()}");
        var byStatus = board.Items
            .Where(i => i.Type == "note" && !string.IsNullOrWhiteSpace(i.Status))
            .GroupBy(i => i.Status!)
            .Select(g => $"  {StatusName(board, g.Key)}: {g.Count()}");

        var text = $"Всего карточек: {total}\n" +
                   $"Областей: {frameCount}\n" +
                   $"Связей: {board.Links.Count}\n\n" +
                   "По типам:\n" + string.Join("\n", byType) + "\n\n" +
                   "По статусам:\n" + string.Join("\n", byStatus);

        _ = new InfoDialog("Аналитика доски", text).ShowDialog(this);
    }

    private void OnViewBoardClick(object? sender, RoutedEventArgs e)
    {
        SetActiveView(ViewBoardButton);
    }

    private void OnViewKanbanClick(object? sender, RoutedEventArgs e)
    {
        _ = new InfoDialog("Канбан",
            "Канбан-вид по статусам будет добавлен на следующем шаге.").ShowDialog(this);
        SetActiveView(ViewBoardButton);
    }

    private void OnViewCalendarClick(object? sender, RoutedEventArgs e)
    {
        _ = new InfoDialog("Календарь",
            "Календарь по срокам будет добавлен на следующем шаге.").ShowDialog(this);
        SetActiveView(ViewBoardButton);
    }

    private void SetActiveView(Button active)
    {
        ViewBoardButton?.Classes.Set("active", ReferenceEquals(ViewBoardButton, active));
        ViewKanbanButton?.Classes.Set("active", ReferenceEquals(ViewKanbanButton, active));
        ViewCalendarButton?.Classes.Set("active", ReferenceEquals(ViewCalendarButton, active));
    }

    // ---------- меню ----------

    private void OnCardMenuClick(object? sender, RoutedEventArgs e)
    {
        if (sender is not Button btn) return;
        var menu = new ContextMenu();
        AddMenu(menu, "Создать заметку", () => CreateItem("note"));
        AddMenu(menu, "Создать абзац", () => CreateItem("paragraph"));
        AddMenu(menu, "Создать том", () => CreateItem("tome"));
        AddMenu(menu, "Создать ссылку", () => CreateItem("link"));
        AddMenu(menu, "——", null);
        AddMenu(menu, "Добавить изображение", () => CreateItem("image"));
        AddMenu(menu, "Создать изображение", () => OnCreateImageClick(btn, new RoutedEventArgs()));
        menu.Open(btn);
    }

    private void OnFileMenuClick(object? sender, RoutedEventArgs e)
    {
        if (sender is not Button btn) return;
        var menu = new ContextMenu();
        AddMenu(menu, "Сохранить доску   Ctrl+S", () => Vm?.SaveCurrentBoard());
        AddMenu(menu, "Экспорт доски (JSON)…", async () => await ExportBoardAsync());
        AddMenu(menu, "Импорт доски (JSON)…", async () => await ImportBoardAsync());
        AddMenu(menu, "——", null);
        AddMenu(menu, "Обзор досок…", async () => await ShowBrowseBoards());
        AddMenu(menu, "——", null);
        AddMenu(menu, "Настройки…", async () => await ShowSettingsAsync());
        AddMenu(menu, "Выход", Close);
        menu.Open(btn);
    }

    private void OnEditMenuClick(object? sender, RoutedEventArgs e)
    {
        if (sender is not Button btn) return;
        var menu = new ContextMenu();
        AddMenu(menu, "Отменить   Ctrl+Z", () => FindCanvas()?.Undo());
        AddMenu(menu, "Вернуть   Ctrl+Y", () => FindCanvas()?.Redo());
        AddMenu(menu, "——", null);
        AddMenu(menu, "Копировать   Ctrl+C", () => FindCanvas()?.CopySelection());
        AddMenu(menu, "Вставить   Ctrl+V", () => FindCanvas()?.PasteClipboard());
        AddMenu(menu, "Дублировать   Ctrl+D", () => FindCanvas()?.DuplicateSelection());
        AddMenu(menu, "Выделить всё   Ctrl+A", () => FindCanvas()?.SelectAll());
        AddMenu(menu, "——", null);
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
        AddMenu(menu, "Режим: Доска", () => SetActiveView(ViewBoardButton));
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
        AddMenu(menu, "Аналитика доски", () => OnAnalyticsClick(btn, new RoutedEventArgs()));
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
        canvas.CreateItemAtViewportCenter(type);
    }

    // ---------- панель свойств ----------

    private void UpdatePropsPanel()
    {
        if (PropsEmpty == null || PropsContent == null) return;

        var canvas = FindCanvas();
        var selected = canvas?.SelectedIds;
        PropsContent.Children.Clear();

        if (canvas == null || selected == null || selected.Count == 0)
        {
            PropsEmpty.IsVisible = true;
            PropsContent.IsVisible = false;
            return;
        }

        PropsEmpty.IsVisible = false;
        PropsContent.IsVisible = true;

        if (selected.Count > 1)
        {
            AddSection(PropsContent, $"ВЫБРАНО: {selected.Count}");
            AddText(PropsContent, "Несколько объектов", 12, "AppTextDim");
            AddActions(PropsContent,
                ("Дублировать", () => canvas.DuplicateSelection(), false),
                ("Удалить", () => canvas.DeleteSelection(), true));
            return;
        }

        var item = canvas.SelectedItem;
        if (item == null) return;

        _propsBuilding = true;
        try
        {
            BuildSingleProps(canvas, item);
        }
        finally
        {
            _propsBuilding = false;
        }
    }

    private void BuildSingleProps(BoardCanvas canvas, CardItem item)
    {
        AddSection(PropsContent, TypeName(item.Type).ToUpperInvariant());

        if (item.Type != "image")
        {
            AddLabel(PropsContent, "Заголовок");
            var title = MakeInput(item.Title ?? "");
            title.LostFocus += (_, _) => ApplyText(item, title.Text, v => item.Title = v, canvas);
            title.KeyDown += (_, e) =>
            {
                if (e.Key == Key.Enter)
                {
                    ApplyText(item, title.Text, v => item.Title = v, canvas);
                    e.Handled = true;
                }
            };
            PropsContent.Children.Add(title);
        }

        if (item.Type is "note" or "paragraph")
        {
            AddLabel(PropsContent, "Текст");
            var content = MakeInput(item.Content ?? "", multiline: true);
            content.LostFocus += (_, _) => ApplyText(item, content.Text, v => item.Content = v, canvas);
            PropsContent.Children.Add(content);
        }

        if (item.Type == "link")
        {
            AddLabel(PropsContent, "Ссылка");
            var url = MakeInput(item.Url ?? "");
            url.LostFocus += (_, _) => ApplyText(item, url.Text, v => item.Url = v, canvas);
            PropsContent.Children.Add(url);

            var open = MakeAction("Открыть ссылку", () => _ = canvas.OpenSelectedAsync(), false);
            PropsContent.Children.Add(open);
        }

        if (item.Type == "tome")
        {
            AddLabel(PropsContent, "Превью");
            AddText(PropsContent, item.Preview ?? "Пустой том", 11, "AppTextDim");
            var open = MakeAction("Открыть редактор", () => _ = canvas.OpenSelectedAsync(), false);
            PropsContent.Children.Add(open);
        }

        if (item.Type == "image")
        {
            AddLabel(PropsContent, "Файл");
            AddText(PropsContent, string.IsNullOrWhiteSpace(item.Src) ? "Не выбрано" : item.Src!,
                10, "AppTextFaint");
            var replace = MakeAction("Выбрать изображение…",
                () => _ = canvas.ReplaceSelectedImageAsync(), false);
            PropsContent.Children.Add(replace);
        }

        if (item.Type == "frame")
        {
            var collapsed = new CheckBox
            {
                Content = "Свёрнута",
                IsChecked = item.Collapsed == true,
                Foreground = ResBrush("AppText", Colors.Gainsboro),
                FontSize = 11,
            };
            collapsed.IsCheckedChanged += (_, _) =>
            {
                if (_propsBuilding) return;
                item.Collapsed = collapsed.IsChecked == true;
                canvas.RefreshItem(item);
                canvas.MarkChanged();
            };
            PropsContent.Children.Add(collapsed);
        }

        if (item.Type is "note" or "paragraph" or "tome" or "link" or "image")
        {
            AddLabel(PropsContent, "Тег");
            var tag = MakeInput(item.Tag ?? "");
            tag.LostFocus += (_, _) => ApplyText(item, tag.Text, v => item.Tag = v, canvas);
            PropsContent.Children.Add(tag);
        }

        if (item.Type == "note")
        {
            AddLabel(PropsContent, "Статус");
            var statuses = BuildStatusList(canvas, item);
            var statusBox = new ComboBox
            {
                ItemsSource = statuses.Select(s => StatusDisplay(s)).ToList(),
                SelectedIndex = Math.Max(0, statuses.FindIndex(s => s.Id == item.Status)),
                HorizontalAlignment = HorizontalAlignment.Stretch,
            };
            statusBox.Classes.Add("props-input");
            statusBox.SelectionChanged += (_, _) =>
            {
                if (_propsBuilding) return;
                var index = statusBox.SelectedIndex;
                if (index < 0 || index >= statuses.Count) return;
                item.Status = statuses[index].Id;
                canvas.RefreshItem(item);
                canvas.MarkChanged();
            };
            PropsContent.Children.Add(statusBox);

            AddLabel(PropsContent, "Автор");
            var author = MakeInput(item.Author ?? "");
            author.LostFocus += (_, _) => ApplyText(item, author.Text, v => item.Author = v, canvas);
            PropsContent.Children.Add(author);

            AddLabel(PropsContent, "Срок (ГГГГ-ММ-ДД)");
            var deadline = MakeInput(item.Deadline ?? "");
            deadline.LostFocus += (_, _) => ApplyText(item, deadline.Text, v => item.Deadline = v, canvas);
            PropsContent.Children.Add(deadline);
        }

        AddSection(PropsContent, "МЕТКИ");
        var labelsPanel = new StackPanel
        {
            Orientation = Orientation.Horizontal,
            Spacing = 12,
        };
        foreach (var (id, mark, title) in Labels)
        {
            var check = new CheckBox
            {
                Content = $"{mark}  {title}",
                IsChecked = (item.Labels ?? new List<string>()).Contains(id),
                Foreground = ResBrush("AppText", Colors.Gainsboro),
                FontSize = 11,
            };
            check.IsCheckedChanged += (_, _) =>
            {
                if (_propsBuilding) return;
                item.Labels ??= new List<string>();
                if (check.IsChecked == true)
                {
                    if (!item.Labels.Contains(id)) item.Labels.Add(id);
                }
                else
                {
                    item.Labels.RemoveAll(l => l == id);
                }
                canvas.RefreshItem(item);
                canvas.MarkChanged();
            };
            labelsPanel.Children.Add(check);
        }
        PropsContent.Children.Add(labelsPanel);

        AddSection(PropsContent, "ВИД");
        var opacityRow = new Grid { ColumnDefinitions = new ColumnDefinitions("*,Auto") };
        var slider = new Slider
        {
            Minimum = 0.1,
            Maximum = 1.0,
            Value = item.Opacity is { } op ? (op > 1 ? op / 100 : op) : 1.0,
            VerticalAlignment = VerticalAlignment.Center,
        };
        var opacityText = new TextBlock
        {
            Text = $"{Math.Round(slider.Value * 100)}%",
            FontSize = 11,
            Foreground = ResBrush("AppTextDim", Colors.Gray),
            VerticalAlignment = VerticalAlignment.Center,
            Margin = new Thickness(8, 0, 0, 0),
        };
        slider.ValueChanged += (_, _) =>
        {
            opacityText.Text = $"{Math.Round(slider.Value * 100)}%";
        };
        slider.PointerReleased += (_, _) =>
        {
            if (_propsBuilding) return;
            item.Opacity = Math.Round(slider.Value, 2);
            canvas.RefreshItem(item);
            canvas.MarkChanged();
        };
        Grid.SetColumn(slider, 0);
        Grid.SetColumn(opacityText, 1);
        opacityRow.Children.Add(slider);
        opacityRow.Children.Add(opacityText);
        PropsContent.Children.Add(opacityRow);

        var flags = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 12 };
        var hidden = new CheckBox
        {
            Content = "Скрыть",
            IsChecked = item.Hidden == true,
            Foreground = ResBrush("AppText", Colors.Gainsboro),
            FontSize = 11,
        };
        hidden.IsCheckedChanged += (_, _) =>
        {
            if (_propsBuilding) return;
            item.Hidden = hidden.IsChecked == true;
            canvas.RefreshItem(item);
            canvas.MarkChanged();
        };
        var locked = new CheckBox
        {
            Content = "Закрепить",
            IsChecked = item.Locked == true,
            Foreground = ResBrush("AppText", Colors.Gainsboro),
            FontSize = 11,
        };
        locked.IsCheckedChanged += (_, _) =>
        {
            if (_propsBuilding) return;
            item.Locked = locked.IsChecked == true;
            canvas.RefreshItem(item);
            canvas.MarkChanged();
        };
        flags.Children.Add(hidden);
        flags.Children.Add(locked);
        PropsContent.Children.Add(flags);

        AddSection(PropsContent, "ПОЛОЖЕНИЕ");
        AddText(PropsContent, $"X: {Math.Round(item.X)}    Y: {Math.Round(item.Y)}", 11, "AppTextDim");
        AddText(PropsContent, $"Ширина: {Math.Round(item.W)}    Высота: {Math.Round(item.H)}", 11, "AppTextDim");

        AddActions(PropsContent,
            ("Дублировать", () => canvas.DuplicateItem(item), false),
            ("Удалить", () => canvas.DeleteItem(item), true));
    }

    private List<StatusDefinition> BuildStatusList(BoardCanvas canvas, CardItem item)
    {
        var list = new List<StatusDefinition>();
        list.AddRange(BaseStatuses);

        var board = Vm?.CurrentBoard;
        if (board != null)
        {
            foreach (var status in board.Statuses)
            {
                if (list.All(s => s.Id != status.Id)) list.Add(status);
            }
        }

        if (!string.IsNullOrWhiteSpace(item.Status) && list.All(s => s.Id != item.Status))
            list.Add(new StatusDefinition { Id = item.Status!, Label = item.Status!, Title = item.Status! });

        return list;
    }

    private static string StatusDisplay(StatusDefinition status) =>
        !string.IsNullOrWhiteSpace(status.Label) ? status.Label : status.Title;

    private void ApplyText(CardItem item, string? value, Action<string?> apply, BoardCanvas canvas)
    {
        if (_propsBuilding) return;
        var text = value ?? "";
        apply(string.IsNullOrWhiteSpace(text) ? null : text);
        canvas.RefreshItem(item);
        canvas.MarkChanged();
    }

    private void AddSection(StackPanel panel, string text)
    {
        var block = new TextBlock { Text = text };
        block.Classes.Add("props-section");
        panel.Children.Add(block);
    }

    private void AddLabel(StackPanel panel, string text)
    {
        var block = new TextBlock { Text = text };
        block.Classes.Add("props-label");
        panel.Children.Add(block);
    }

    private void AddText(StackPanel panel, string text, double size, string brushKey)
    {
        panel.Children.Add(new TextBlock
        {
            Text = text,
            FontSize = size,
            Foreground = ResBrush(brushKey, Colors.Gray),
            TextWrapping = TextWrapping.Wrap,
            Margin = new Thickness(0, 2, 0, 2),
        });
    }

    private TextBox MakeInput(string text, bool multiline = false)
    {
        var box = new TextBox
        {
            Text = text,
            AcceptsReturn = multiline,
            TextWrapping = multiline ? TextWrapping.Wrap : TextWrapping.NoWrap,
            Height = multiline ? 96 : double.NaN,
            VerticalContentAlignment = multiline ? VerticalAlignment.Top : VerticalAlignment.Center,
            HorizontalAlignment = HorizontalAlignment.Stretch,
        };
        box.Classes.Add("props-input");
        if (multiline) box.AcceptsTab = false;
        return box;
    }

    private Button MakeAction(string text, Action action, bool danger)
    {
        var button = new Button
        {
            Content = text,
            HorizontalAlignment = HorizontalAlignment.Stretch,
            Margin = new Thickness(0, 6, 0, 0),
        };
        button.Classes.Add("props-action");
        if (danger) button.Classes.Add("danger");
        button.Click += (_, _) => action();
        return button;
    }

    private void AddActions(StackPanel panel, params (string Text, Action Action, bool Danger)[] actions)
    {
        var grid = new Grid
        {
            ColumnDefinitions = new ColumnDefinitions("*,*"),
            Margin = new Thickness(0, 10, 0, 0),
        };

        for (var i = 0; i < actions.Length && i < 2; i++)
        {
            var (text, action, danger) = actions[i];
            var button = MakeAction(text, action, danger);
            button.Margin = new Thickness(i == 0 ? 0 : 4, 0, i == 0 ? 4 : 0, 0);
            Grid.SetColumn(button, i);
            grid.Children.Add(button);
        }

        panel.Children.Add(grid);
    }

    private static IBrush ResBrush(string key, Color fallback)
    {
        if (Application.Current?.Resources.TryGetValue(key, out var value) == true && value is IBrush brush)
            return brush;
        return new SolidColorBrush(fallback);
    }

    private static string TypeName(string type) => type switch
    {
        "note" => "Заметка",
        "paragraph" => "Абзац",
        "tome" => "Том",
        "link" => "Ссылка",
        "image" => "Изображение",
        "frame" => "Область",
        _ => "Карточка",
    };

    private static string StatusName(Board board, string id)
    {
        var status = BaseStatuses.FirstOrDefault(s => s.Id == id)
                     ?? board.Statuses.FirstOrDefault(s => s.Id == id);
        return status == null ? id : StatusDisplay(status);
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

        UpdatePropsPanel();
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
            "Ctrl+Z / Ctrl+Y — отменить / повторить\n" +
            "Ctrl+A — выделить всё\n" +
            "Ctrl+C / Ctrl+V — копировать / вставить\n" +
            "Ctrl+D — дублировать\n" +
            "Delete — удалить выделенное\n" +
            "Ctrl+колесо — масштаб\n" +
            "Средняя кнопка мыши — панорама\n" +
            "Ctrl+0 — масштаб 100%\n" +
            "Ctrl+1 — вписать доску\n" +
            "Esc — снять выделение\n\n" +
            "Инструменты:\n" +
            "V — выделение, H — рука, Z — зум\n" +
            "N — заметка, P — абзац, B — том\n" +
            "L — ссылка, R — область, I — изображение";

        var dlg = new InfoDialog("Горячие клавиши", text);
        await dlg.ShowDialog(this);
    }

    private async Task ShowAboutAsync()
    {
        var dlg = new InfoDialog(
            "О программе CheckLore",
            "CheckLore — визуальная доска и редактор томов.\n\n" +
            "Версия C# / .NET: 0.3 (миграция с Electron)\n" +
            "Avalonia UI · .NET 9\n\n" +
            "Данные хранятся в %APPDATA%\\CheckLore\\CheckLoreWorkspace.");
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
        UpdatePropsPanel();
    }

    // ---------- приветствие ----------

    private async void OnCreateBoardClick(object? sender, RoutedEventArgs e)
    {
        if (Vm is not { } vm) return;
        var dlg = new CreateBoardDialog();
        var result = await dlg.ShowDialog<bool?>(this);
        if (result == true)
        {
            vm.CreateAndOpenBoard(dlg.BoardName, dlg.TemplateKey);
            UpdatePropsPanel();
        }
    }

    private async void OnBrowseBoardsClick(object? sender, RoutedEventArgs e)
    {
        await ShowBrowseBoards();
    }

    private void OnResumeLastClick(object? sender, RoutedEventArgs e)
    {
        Vm?.ResumeLast();
        UpdatePropsPanel();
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
