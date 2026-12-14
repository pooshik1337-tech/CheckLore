using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Notifications;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Platform.Storage;
using Avalonia.Threading;
using Avalonia.VisualTree;
using CheckLore.App.Services;
using CheckLore.App.ViewModels;
using CheckLore.Core.Models;

namespace CheckLore.App.Views;

using CheckLore.Core.Constants;

public partial class MainWindow : Window
{
    // Отправка отчётов об ошибках заморожена: код и сервис сохранены, пункт меню скрыт.
    // Чтобы вернуть функцию, достаточно поставить true (при наличии secrets.json).
    private static readonly bool BugReportEnabled = false;

    private bool _stateRestored;
    private bool _propsBuilding;
    private bool _forceClose;
    public TrayIcon? TrayIconRef { get; set; }

    private WindowNotificationManager? _tipNotifications;

    public void RestoreFromTray()
    {
        Dispatcher.UIThread.Post(() =>
        {
            try
            {
                Show();
                ShowInTaskbar = true;
                if (WindowState == WindowState.Minimized) WindowState = WindowState.Normal;
                Activate();
            }
            catch { }
        });
    }

    private void EnsureTipNotifications()
    {
        _tipNotifications ??= this.FindControl<WindowNotificationManager>("TipNotifications");
    }

    private void MaybeShowFirstRunTip(bool afterBoardCreate = false)
    {
        if (Vm is not { } vm) return;
        if (vm.Settings.FirstRunTipShown) return;

        try
        {
            // показать после создания первой доски или при первом открытии приложения
            if (!afterBoardCreate && !vm.IsWelcomeVisible) return;

            EnsureTipNotifications();
            _tipNotifications?.Show(new Notification(Loc.T("app_name"), Loc.T("first_run_tip"), NotificationType.Information, TimeSpan.FromSeconds(8)));
            vm.Settings.FirstRunTipShown = true;
            vm.SettingsService.Save(vm.Settings);
        }
        catch { }
    }

    public void HideToTrayOnStart()
    {
        Dispatcher.UIThread.Post(() =>
        {
            try { ShowInTaskbar = false; Hide(); } catch { }
        });
    }

    public void ExitFromTray()
    {
        _forceClose = true;
        Dispatcher.UIThread.Post(() =>
        {
            try
            {
                (Application.Current?.ApplicationLifetime as IClassicDesktopStyleApplicationLifetime)?.Shutdown();
            }
            catch { Close(); }
        });
    }

    private static List<StatusDefinition> BaseStatusList() => new()
    {
        new() { Id = StatusConstants.Todo, Label = Loc.StatusTitle(StatusConstants.Todo), Title = Loc.StatusTitle(StatusConstants.Todo), Color = StatusConstants.TodoColor },
        new() { Id = StatusConstants.InProgress, Label = Loc.StatusTitle(StatusConstants.InProgress), Title = Loc.StatusTitle(StatusConstants.InProgress), Color = StatusConstants.InProgressColor },
        new() { Id = StatusConstants.Done, Label = Loc.StatusTitle(StatusConstants.Done), Title = Loc.StatusTitle(StatusConstants.Done), Color = StatusConstants.DoneColor },
        new() { Id = "cancelled",   Label = Loc.StatusTitle("cancelled"),   Title = Loc.StatusTitle("cancelled"),   Color = "#b91c1c" },
    };

    private static readonly (string Id, string Mark)[] Labels =
    {
        ("important", "!"),
        ("question", "?"),
        ("done", "✓"),
    };

    public MainWindow()
    {
        InitializeComponent();
        CheckLore.App.Services.SpellCheckTextBoxHelper.AttachToWindow(this);

        PropertyChanged += (_, e) =>
        {
            if (e.Property == WindowStateProperty)
            {
                var maxBtn = this.FindControl<Button>("MaxButton");
                if (maxBtn != null)
                    maxBtn.Content = WindowState == WindowState.Maximized ? "❐" : "□";
            }
        };

        Opened += (_, _) =>
        {
            RestoreWindowState();
            WireCanvasEvents();
            RefreshInboxUi();
            UpdateWelcomeLangHighlight();
            Dispatcher.UIThread.Post(() => MaybeShowFirstRunTip());
        };
        Closing += OnWindowClosing;
        KeyDown += OnWindowKeyDown;

        BoardHost.SelectionChanged += (_, _) => UpdatePropsPanel();
        BoardHost.ZoomChanged += (_, zoom) =>
        {
            if (ZoomInfo != null)
                ZoomInfo.Text = $"{Math.Round(zoom * 100)}%";
        };

        WireSearchUi();

        Loc.LanguageChanged += () => Dispatcher.UIThread.Post(UpdateWelcomeLangHighlight);

        UpdateHistoryButtons();
        UpdatePropsPanel();
    }

    private void WireCanvasEvents()
    {
        if (BoardHost.Canvas is not { } canvas) return;
        canvas.ToolChanged += (_, tool) => UpdateToolButtons(tool);
        canvas.HistoryChanged += (_, _) => UpdateHistoryButtons();
        canvas.SearchChanged += (_, _) => UpdateSearchUi();
        canvas.FiltersChanged += (_, _) => UpdateFilterUi();
        canvas.PendingItemsChanged += (_, _) => Dispatcher.UIThread.Post(RefreshInboxUi);
        canvas.BoardChanged += (_, _) =>
        {
            RefreshFilterDropdowns(preserveSelection: true);
            RefreshInboxUi();
            if (_viewMode == "kanban") KanbanHostCtl?.Render();
            if (_viewMode == "calendar") CalendarHostCtl?.Render();
        };
    }

    private bool _suppressFilterEvents;

    // ---------- inbox (неразмещённые карточки) ----------
    private readonly DispatcherTimer _inboxPulseTimer = new() { Interval = TimeSpan.FromMilliseconds(60) };
    private double _inboxPulsePhase;
    private bool _inboxPulseHooked;

    private void OnInboxButtonClick(object? sender, RoutedEventArgs e)
    {
        var panel = this.FindControl<Border>("InboxPanel");
        if (panel == null) return;
        panel.IsVisible = !panel.IsVisible;
        if (panel.IsVisible) RenderInboxList();
    }

    private void RefreshInboxUi()
    {
        var canvas = FindCanvas();
        var host = this.FindControl<Control>("InboxButtonHost");
        var btn = this.FindControl<Button>("InboxButton");
        var panel = this.FindControl<Border>("InboxPanel");
        if (host == null || btn == null) return;
        var pending = canvas?.GetPendingPlacementItems() ?? Array.Empty<CardItem>();
        host.IsVisible = pending.Count > 0;
        if (pending.Count == 0 && panel != null) panel.IsVisible = false;
        if (host.IsVisible) StartInboxPulse(); else StopInboxPulse();
        if (panel?.IsVisible == true) RenderInboxList();
    }

    private void StartInboxPulse()
    {
        if (_inboxPulseHooked) { if (!_inboxPulseTimer.IsEnabled) _inboxPulseTimer.Start(); return; }
        _inboxPulseHooked = true;
        _inboxPulseTimer.Tick += (_, _) =>
        {
            _inboxPulsePhase += 0.12;
            var pulse = this.FindControl<Avalonia.Controls.Shapes.Ellipse>("InboxPulse");
            var btn = this.FindControl<Button>("InboxButton");
            var wave = 0.5 + 0.5 * Math.Sin(_inboxPulsePhase);
            if (pulse != null)
            {
                pulse.RenderTransformOrigin = new RelativePoint(0.5, 0.5, RelativeUnit.Relative);
                var ps = 1.0 + 0.22 * wave;
                pulse.RenderTransform = new ScaleTransform(ps, ps);
                pulse.Opacity = 0.18 + 0.18 * wave;
            }
            if (btn != null)
            {
                btn.RenderTransformOrigin = new RelativePoint(0.5, 0.5, RelativeUnit.Relative);
                var bs = 1.0 + 0.04 * Math.Sin(_inboxPulsePhase);
                btn.RenderTransform = new ScaleTransform(bs, bs);
            }
        };
        _inboxPulseTimer.Start();
    }

    private void StopInboxPulse()
    {
        _inboxPulseTimer.Stop();
        var pulse = this.FindControl<Avalonia.Controls.Shapes.Ellipse>("InboxPulse");
        var btn = this.FindControl<Button>("InboxButton");
        if (pulse != null) { pulse.RenderTransform = null; pulse.Opacity = 0.28; }
        if (btn != null) btn.RenderTransform = null;
    }

    private void RenderInboxList()
    {
        var list = this.FindControl<StackPanel>("InboxList");
        var canvas = FindCanvas();
        if (list == null || canvas == null) return;
        list.Children.Clear();
        var pending = canvas.GetPendingPlacementItems();
        if (pending.Count == 0)
        {
            list.Children.Add(new TextBlock
            {
                Text = Loc.T("inbox_empty"),
                Foreground = ResBrush("AppTextDim", Color.Parse("#888")),
                FontSize = GetUiFont("AppUiFontSizeSM", 12),
                Margin = new Thickness(4, 8),
            });
            return;
        }
        foreach (var item in pending)
        {
            var it = item;
            var row = new Border
            {
                Tag = it.Id,
                Background = ResBrush("AppPanel2", Color.Parse("#2a2a2a")),
                BorderBrush = ResBrush("AppBorderSoft", Color.Parse("#3a3a3a")),
                BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(4),
                Padding = new Thickness(8, 6),
                Cursor = new Cursor(StandardCursorType.SizeAll),
                Child = new StackPanel
                {
                    Spacing = 2,
                    Children =
                    {
                        new TextBlock { Text = string.IsNullOrWhiteSpace(it.Title) ? Loc.T("type_note") : it.Title, FontWeight = FontWeight.SemiBold, Foreground = ResBrush("AppText", Colors.White), TextTrimming = TextTrimming.CharacterEllipsis },
                        new TextBlock { Text = BuildInboxMeta(it), FontSize = GetUiFont("AppUiFontSizeS", 11), Foreground = ResBrush("AppTextDim", Color.Parse("#999")), TextTrimming = TextTrimming.CharacterEllipsis },
                    }
                }
            };
            row.PointerPressed += (_, e) => OnInboxItemPressed(row, it.Id, e);
            list.Children.Add(row);
        }
    }

    private static string BuildInboxMeta(CardItem item)
    {
        var parts = new List<string>();
        if (!string.IsNullOrWhiteSpace(item.Status)) parts.Add(Loc.StatusTitle(item.Status));
        if (DeadlineFmt.TryParse(item.Deadline, out var dlm)) parts.Add(DeadlineFmt.ToDisplay(dlm)); else if (!string.IsNullOrWhiteSpace(item.Deadline)) parts.Add(item.Deadline!);
        var c = (item.Content ?? "").Trim();
        if (c.Length > 0) parts.Add(c.Length > 40 ? c[..40] + "…" : c);
        return string.Join(" · ", parts);
    }

    private string? _inboxDragId;
    private Border? _inboxDragSource;

    private void OnInboxItemPressed(Border row, string itemId, PointerPressedEventArgs e)
    {
        if (!e.GetCurrentPoint(row).Properties.IsLeftButtonPressed) return;
        _inboxDragId = itemId;
        _inboxDragSource = row;
        e.Pointer.Capture(row);

        void OnMove(object? s, PointerEventArgs ev)
        {
            if (_inboxDragId == null) return;
            // show ghost on DragOverlay
            if (DragOverlay != null && DragOverlay.Children.Count == 0)
            {
                var ghost = new Border
                {
                    Width = 180,
                    Background = ResBrush("AppPanel2", Color.Parse("#2f2f2f")),
                    BorderBrush = ResBrush("AppAccent", Color.Parse("#4c8dff")),
                    BorderThickness = new Thickness(1),
                    CornerRadius = new CornerRadius(4),
                    Padding = new Thickness(8, 6),
                    Opacity = 0.92,
                    Child = new TextBlock { Text = "📄", Foreground = ResBrush("AppText", Colors.White) }
                };
                DragOverlay.Children.Add(ghost);
                DragOverlay.IsHitTestVisible = false;
            }
            if (DragOverlay?.Children.FirstOrDefault() is Control g)
            {
                var p = ev.GetPosition(DragOverlay);
                Canvas.SetLeft(g, p.X - 20);
                Canvas.SetTop(g, p.Y - 12);
            }
        }
        void OnUp(object? s, PointerReleasedEventArgs ev)
        {
            row.RemoveHandler(InputElement.PointerMovedEvent, OnMove);
            row.RemoveHandler(InputElement.PointerReleasedEvent, OnUp);
            try { ev.Pointer.Capture(null); } catch { }
            if (_inboxDragId != null)
            {
                var canvas = FindCanvas();
                if (canvas != null)
                {
                    var pInCanvas = ev.GetPosition(canvas);
                    if (pInCanvas.X >= 0 && pInCanvas.Y >= 0 && pInCanvas.X <= canvas.Bounds.Width && pInCanvas.Y <= canvas.Bounds.Height)
                    {
                        var boardPt = canvas.ScreenToBoardPoint(pInCanvas);
                        canvas.PlacePendingItem(_inboxDragId, boardPt);
                        Vm?.SaveCurrentBoard(showStatus: false);
                    }
                }
            }
            DragOverlay?.Children.Clear();
            _inboxDragId = null; _inboxDragSource = null;
            RefreshInboxUi();
        }
        row.AddHandler(InputElement.PointerMovedEvent, OnMove, RoutingStrategies.Tunnel);
        row.AddHandler(InputElement.PointerReleasedEvent, OnUp, RoutingStrategies.Tunnel);
        e.Handled = true;
    }

    private void WireSearchUi()
    {
        if (SearchInputCtl is { } input)
        {
            input.PropertyChanged += (_, e) =>
            {
                if (e.Property.Name == nameof(AutoCompleteBox.Text))
                {
                    if (FindCanvas() is { } c) c.Search(input.Text, SearchByTagCheckCtl?.IsChecked == true);
                }
            };
            input.KeyDown += (_, e) =>
            {
                if (e.Key == Key.Enter)
                {
                    e.Handled = true;
                    FindCanvas()?.SearchNext(e.KeyModifiers.HasFlag(KeyModifiers.Shift) ? -1 : 1);
                }
                else if (e.Key == Key.Escape)
                {
                    e.Handled = true;
                    CloseSearchBar();
                }
            };
            input.GotFocus += (_, _) => Avalonia.Threading.Dispatcher.UIThread.Post(() =>
            {
                if (SearchByTagCheckCtl?.IsChecked == true)
                    input.IsDropDownOpen = true;
            });
            input.SelectionChanged += (_, _) =>
            {
                if (input.SelectedItem is string s)
                {
                    input.Text = s;
                    if (FindCanvas() is { } c) c.Search(s, SearchByTagCheckCtl?.IsChecked == true);
                }
            };
        }

        if (SearchByTagCheckCtl is { } tagCheck)
        {
            tagCheck.IsCheckedChanged += (_, _) =>
            {
                RefreshSearchSuggestions();
                if (FindCanvas() is { } c)
                    c.Search(SearchInputCtl?.Text, tagCheck.IsChecked == true);
                if (tagCheck.IsChecked == true && SearchInputCtl != null)
                    SearchInputCtl.IsDropDownOpen = true;
            };
        }

        if (FilterTypeCtl != null) FilterTypeCtl.SelectedIndex = 0;
        if (FilterDeadlineCtl != null) FilterDeadlineCtl.SelectedIndex = 0;
    }

    private void RefreshSearchSuggestions()
    {
        if (SearchInputCtl == null) return;
        var tagsOnly = SearchByTagCheckCtl?.IsChecked == true;
        if (!tagsOnly) { SearchInputCtl.ItemsSource = null; return; }
        var tags = FindCanvas()?.GetAllTagsForSearch() ?? new List<string>();
        SearchInputCtl.ItemsSource = tags;
    }

    private MainWindowViewModel? Vm => DataContext as MainWindowViewModel;

    internal BoardCanvas? FindCanvas() => BoardHost?.Canvas;

    internal Task OpenBoardItemAsync(CardItem item)
        => FindCanvas()?.OpenItemByIdAsync(item.Id) ?? Task.CompletedTask;

    internal Task EditBoardItemAsync(CardItem item)
        => FindCanvas()?.EditItemByIdAsync(item.Id) ?? Task.CompletedTask;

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

    private void OnWindowClosing(object? sender, WindowClosingEventArgs e)
    {
        SaveWindowState();
        if (_forceClose) return;

        var closeAction = Vm?.Settings?.CloseAction ?? "close";
        if (string.Equals(closeAction, "tray", StringComparison.OrdinalIgnoreCase) && TrayIconRef != null)
        {
            e.Cancel = true;
            ShowInTaskbar = false;
            Hide();
            return;
        }

        // обычное закрытие — завершаем приложение (ShutdownMode = OnExplicitShutdown)
        _forceClose = true;
        Dispatcher.UIThread.Post(() =>
        {
            try { (Application.Current?.ApplicationLifetime as IClassicDesktopStyleApplicationLifetime)?.Shutdown(); } catch { }
        });
    }

    private static bool IsTextInputFocused(TopLevel? top)
    {
        var focused = top?.FocusManager?.GetFocusedElement();
        if (focused is TextBox) return true;
        if (focused is Control c)
        {
            var cur = c;
            while (cur != null)
            {
                var name = cur.GetType().Name;
                if (name.Contains("TextBox", StringComparison.Ordinal) ||
                    name.Contains("TextPresenter", StringComparison.Ordinal) ||
                    name.Contains("AutoCompleteBox", StringComparison.Ordinal))
                    return true;
                cur = cur.Parent as Control;
            }
        }
        return false;
    }

    private void OnWindowKeyDown(object? sender, KeyEventArgs e)
    {
        var ctrl = e.KeyModifiers.HasFlag(KeyModifiers.Control);
        var shift = e.KeyModifiers.HasFlag(KeyModifiers.Shift);
        var alt = e.KeyModifiers.HasFlag(KeyModifiers.Alt);
        var canvas = FindCanvas();
        var inText = IsTextInputFocused(this);

        if (ctrl && e.Key == Key.S)
        {
            e.Handled = true;
            Vm?.SaveCurrentBoard();
            return;
        }

        if (e.Key == Key.F1)
        {
            e.Handled = true;
            _ = ShowHotkeysAsync();
            return;
        }

        if (ctrl && shift && e.Key == Key.F)
        {
            e.Handled = true;
            _ = ShowGlobalTomeSearchAsync();
            return;
        }

        if (ctrl && e.Key == Key.F)
        {
            e.Handled = true;
            OpenSearchBar();
            return;
        }

        if (e.Key == Key.Escape)
        {
            if (SearchBarCtl?.IsVisible == true) { e.Handled = true; CloseSearchBar(); return; }
            if (FilterBarCtl?.IsVisible == true) { e.Handled = true; CloseFilterBar(); return; }
            // Escape: отмена инструмента/выделения на доске
            canvas?.SetTool(BoardTool.Select);
            return;
        }

        // Дальше — горячие клавиши доски; не мешаем вводу текста
        if (inText) return;

        if (ctrl && !alt)
        {
            switch (e.Key)
            {
                case Key.Z when !shift:
                    e.Handled = true; canvas?.Undo(); return;
                case Key.Y:
                case Key.Z when shift:
                    e.Handled = true; canvas?.Redo(); return;
                case Key.C:
                    e.Handled = true; canvas?.CopySelection(); return;
                case Key.V:
                    e.Handled = true; canvas?.PasteClipboard(); return;
                case Key.D:
                    e.Handled = true; canvas?.DuplicateSelection(); return;
                case Key.A:
                    e.Handled = true; canvas?.SelectAll(); return;
                case Key.D0:
                case Key.NumPad0:
                    e.Handled = true; canvas?.ZoomReset(); return;
                case Key.D1:
                case Key.NumPad1:
                    e.Handled = true; canvas?.FitToView(); return;
                case Key.OemPlus:
                case Key.Add:
                    e.Handled = true; canvas?.ZoomIn(); return;
                case Key.OemMinus:
                case Key.Subtract:
                    e.Handled = true; canvas?.ZoomOut(); return;
            }
        }

        if (!ctrl && !alt)
        {
            switch (e.Key)
            {
                case Key.Delete:
                case Key.Back:
                    e.Handled = true; canvas?.DeleteSelection(); return;
                case Key.V: canvas?.SetTool(BoardTool.Select); e.Handled = true; return;
                case Key.H: canvas?.SetTool(BoardTool.Pan); e.Handled = true; return;
                case Key.Z: canvas?.SetTool(BoardTool.Zoom); e.Handled = true; return;
                case Key.N: canvas?.SetTool(BoardTool.Note); e.Handled = true; return;
                case Key.P: canvas?.SetTool(BoardTool.Paragraph); e.Handled = true; return;
                case Key.B: canvas?.SetTool(BoardTool.Tome); e.Handled = true; return;
                case Key.L: canvas?.SetTool(BoardTool.Link); e.Handled = true; return;
                case Key.R: canvas?.SetTool(BoardTool.Frame); e.Handled = true; return;
                case Key.I: canvas?.SetTool(BoardTool.Image); e.Handled = true; return;
                case Key.K: canvas?.SetTool(BoardTool.Checklist); e.Handled = true; return; // быстрый чек-лист
            }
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
                     ToolTome, ToolChecklist, ToolLink, ToolFrame, ToolImage,
                 })
        {
            if (btn == null) continue;
            btn.Classes.Set("active", string.Equals(btn.Tag as string, key, StringComparison.Ordinal));
        }
    }

    private void OnToolClick(object? sender, RoutedEventArgs e)
    {
        if (sender is not Button btn) return;
        var tag = btn.Tag as string;
        if (string.Equals(tag, "image", StringComparison.Ordinal))
        {
            _ = FindCanvas()?.AddImageFromDiskAsync();
            return;
        }

        var tool = tag switch
        {
            "pan" => BoardTool.Pan,
            "zoom" => BoardTool.Zoom,
            "note" => BoardTool.Note,
            "paragraph" => BoardTool.Paragraph,
            "tome" => BoardTool.Tome,
            "checklist" => BoardTool.Checklist,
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
            Loc.T("menu_create_image"),
            Loc.T("create_image_body"));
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

    private void OnWelcomeThemeClick(object? sender, RoutedEventArgs e) => OnThemeCycleClick(sender, e);

    private void OnThemeMenuClick(object? sender, RoutedEventArgs e)
    {
        if (sender is not Button btn || Vm is not { } vm) return;
        var menu = new ContextMenu();
        foreach (var theme in ThemeService.All)
        {
            var item = new MenuItem
            {
                Header = (theme.Key == vm.CurrentTheme ? "✓  " : "     ") + theme.DisplayName,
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
            _ => Loc.T("snap_magnet"),
        };
    }

    private void OnAddCardClick(object? sender, RoutedEventArgs e) => CreateItem("note");

    // ---------- поиск ----------

    private Border? SearchBarCtl => this.FindControl<Border>("SearchBar");
    private Border? FilterBarCtl => this.FindControl<Border>("FilterBar");
    private AutoCompleteBox? SearchInputCtl => this.FindControl<AutoCompleteBox>("SearchInput");
    private TextBlock? SearchCounterCtl => this.FindControl<TextBlock>("SearchCounter");
    private TextBlock? FilterCounterCtl => this.FindControl<TextBlock>("FilterCounter");
    private Button? SearchButtonCtl => this.FindControl<Button>("SearchButton");
    private CheckBox? SearchByTagCheckCtl => this.FindControl<CheckBox>("SearchByTagCheck");
    private Button? FilterButtonCtl => this.FindControl<Button>("FilterButton");
    private ComboBox? FilterTypeCtl => this.FindControl<ComboBox>("FilterTypeBox");
    private ComboBox? FilterTagCtl => this.FindControl<ComboBox>("FilterTagBox");
    private ComboBox? FilterAuthorCtl => this.FindControl<ComboBox>("FilterAuthorBox");
    private ComboBox? FilterDeadlineCtl => this.FindControl<ComboBox>("FilterDeadlineBox");

    private void OpenSearchBar()
    {
        if (SearchBarCtl is not { } bar) return;
        CloseFilterBar();
        bar.IsVisible = true;
        SearchButtonCtl?.Classes.Set("active", true);
        RefreshSearchSuggestions();
        SearchInputCtl?.Focus();
        if (SearchByTagCheckCtl?.IsChecked == true && SearchInputCtl != null)
            SearchInputCtl.IsDropDownOpen = true;
    }

    private void CloseSearchBar()
    {
        if (SearchBarCtl is { } bar) bar.IsVisible = false;
        SearchButtonCtl?.Classes.Set("active", false);
        if (SearchInputCtl != null) SearchInputCtl.Text = "";
        FindCanvas()?.ClearSearch();
    }

    private void UpdateSearchUi()
    {
        if (SearchCounterCtl is not { } counter) return;
        var canvas = FindCanvas();
        if (canvas == null || !canvas.IsSearchActive)
        {
            counter.Text = "0/0";
            return;
        }
        counter.Text = canvas.SearchCount > 0
            ? $"{canvas.SearchIndex + 1}/{canvas.SearchCount}"
            : "0/0";
    }

    private void OnSearchClick(object? sender, RoutedEventArgs e)
    {
        if (SearchBarCtl?.IsVisible == true) CloseSearchBar();
        else OpenSearchBar();
    }

    private void OnSearchButtonContextRequested(object? sender, ContextRequestedEventArgs e)
    {
        e.Handled = true;
        var menu = new ContextMenu();
        var byTag = SearchByTagCheckCtl?.IsChecked == true;
        var mi = new MenuItem { Header = (byTag ? "✓ " : "   ") + Loc.T("search_by_tag") };
        mi.Click += (_, _) =>
        {
            if (SearchByTagCheckCtl != null) SearchByTagCheckCtl.IsChecked = !byTag;
            OpenSearchBar();
        };
        menu.Items.Add(mi);
        if (sender is Control c) menu.Open(c);
    }

    private void OnSearchPrevClick(object? sender, RoutedEventArgs e) => FindCanvas()?.SearchNext(-1);
    private void OnSearchNextClick(object? sender, RoutedEventArgs e) => FindCanvas()?.SearchNext(1);
    private void OnSearchCloseClick(object? sender, RoutedEventArgs e) => CloseSearchBar();

    private async Task ShowGlobalTomeSearchAsync()
    {
        if (Vm is not { } vm) return;
        var dlg = new TomeSearchDialog(vm);
        await dlg.ShowDialog(this);
    }

    private void OnGlobalSearchClick(object? sender, RoutedEventArgs e) => _ = ShowGlobalTomeSearchAsync();

    // ---------- фильтры ----------

    private void OpenFilterBar()
    {
        if (FilterBarCtl is not { } bar) return;
        CloseSearchBar();
        RefreshFilterDropdowns(preserveSelection: false);
        bar.IsVisible = true;
        FilterButtonCtl?.Classes.Set("active", true);
        ApplyFilterFromUi();
    }

    private void CloseFilterBar()
    {
        if (FilterBarCtl is { } bar) bar.IsVisible = false;
        // Кнопка Y остаётся активной, пока фильтр действительно активен (Electron-поведение ближе к индикатору).
        UpdateFilterUi();
    }

    private void OnFilterClick(object? sender, RoutedEventArgs e)
    {
        if (FilterBarCtl?.IsVisible == true) CloseFilterBar();
        else OpenFilterBar();
    }

    private void OnFilterCloseClick(object? sender, RoutedEventArgs e) => CloseFilterBar();

    private void OnFilterResetClick(object? sender, RoutedEventArgs e)
    {
        _suppressFilterEvents = true;
        try
        {
            if (FilterTypeCtl != null) FilterTypeCtl.SelectedIndex = 0;
            if (FilterTagCtl != null) FilterTagCtl.SelectedIndex = 0;
            if (FilterAuthorCtl != null) FilterAuthorCtl.SelectedIndex = 0;
            if (FilterDeadlineCtl != null) FilterDeadlineCtl.SelectedIndex = 0;
        }
        finally { _suppressFilterEvents = false; }
        ApplyFilterFromUi();
        RefreshFilterDropdowns(preserveSelection: true);
    }

    private void OnFilterSelectionChanged(object? sender, SelectionChangedEventArgs e)
    {
        if (_suppressFilterEvents) return;
        if (FilterBarCtl?.IsVisible != true && !(FindCanvas()?.IsFilterActive ?? false)) return;
        ApplyFilterFromUi();
    }

    private static string ComboTag(ComboBox? box)
    {
        if (box?.SelectedItem is ComboBoxItem item) return item.Tag as string ?? "";
        return "";
    }

    private void ApplyFilterFromUi()
    {
        var canvas = FindCanvas();
        if (canvas == null) return;
        var (shown, total) = canvas.ApplyFilters(new BoardFilterState
        {
            Type = ComboTag(FilterTypeCtl),
            Tag = ComboTag(FilterTagCtl),
            Author = ComboTag(FilterAuthorCtl),
            Deadline = ComboTag(FilterDeadlineCtl),
        });
        if (FilterCounterCtl != null)
            FilterCounterCtl.Text = canvas.IsFilterActive ? Loc.F("filter_counter_active", shown, total) : "";
        FilterButtonCtl?.Classes.Set("active", canvas.IsFilterActive);
    }

    private void UpdateFilterUi()
    {
        var canvas = FindCanvas();
        if (canvas == null) return;
        if (canvas.IsFilterActive)
        {
            var r = canvas.ApplyFilters();
            if (FilterCounterCtl != null)
                FilterCounterCtl.Text = Loc.F("filter_counter", r.Shown, r.Total);
        }
        else if (FilterCounterCtl != null)
        {
            FilterCounterCtl.Text = "";
        }
        FilterButtonCtl?.Classes.Set("active", canvas.IsFilterActive);
    }

    private void RefreshFilterDropdowns(bool preserveSelection)
    {
        if (FindCanvas() is not { } canvas) return;
        var (tags, authors) = canvas.GetFilterOptions();

        _suppressFilterEvents = true;
        try
        {
            RefillCombo(FilterTagCtl, Loc.T("filter_all_tags"), tags, preserveSelection);
            RefillCombo(FilterAuthorCtl, Loc.T("filter_all_authors"), authors, preserveSelection);
        }
        finally { _suppressFilterEvents = false; }
    }

    private static void RefillCombo(ComboBox? box, string allLabel, List<string> values, bool preserve)
    {
        if (box == null) return;
        var prev = preserve ? ComboTag(box) : "";
        box.Items.Clear();
        box.Items.Add(new ComboBoxItem { Content = allLabel, Tag = "" });
        foreach (var v in values)
            box.Items.Add(new ComboBoxItem { Content = v, Tag = v });

        var idx = 0;
        if (!string.IsNullOrWhiteSpace(prev))
        {
            for (var i = 1; i < box.Items.Count; i++)
            {
                if (box.Items[i] is ComboBoxItem it && string.Equals(it.Tag as string, prev, StringComparison.OrdinalIgnoreCase))
                { idx = i; break; }
            }
        }
        box.SelectedIndex = idx;
    }

    private void OnTomeManagerClick(object? sender, RoutedEventArgs e)
    {
        if (Vm is not { } vm) return;
        var win = new TomeManagerWindow(vm);
        win.Show(this);
    }

    private void OnExportBoardClick(object? sender, RoutedEventArgs e) => _ = ExportBoardAsync();

    private void OnExportPngClick(object? sender, RoutedEventArgs e)
    {
        var canvas = FindCanvas();
        if (canvas == null)
        {
            _ = new InfoDialog(Loc.T("tb_export_png"), Loc.T("open_board_first")).ShowDialog(this);
            return;
        }
        _ = canvas.ExportPngAsync(this);
    }

    private void OnAnalyticsClick(object? sender, RoutedEventArgs e)
    {
        if (Vm?.CurrentBoard is not { } board)
        {
            _ = new InfoDialog(Loc.T("tb_analytics"), Loc.T("open_board_first")).ShowDialog(this);
            return;
        }

        var total = board.Items.Count(i => i.Type != "frame" && i.Type != "folder");
        var frameCount = board.Items.Count(i => i.Type == "frame" || i.Type == "folder");
        var byType = board.Items
            .Where(i => i.Type != "frame" && i.Type != "folder")
            .GroupBy(i => i.Type)
            .Select(g => $"  {TypeName(g.Key)}: {g.Count()}");
        var byStatus = board.Items
            .Where(i => i.Type == "note" && !string.IsNullOrWhiteSpace(i.Status))
            .GroupBy(i => i.Status!)
            .Select(g => $"  {StatusName(board, g.Key)}: {g.Count()}");

        var text = Loc.F("analytics_total", total) + "\n" +
                   Loc.F("analytics_frames", frameCount) + "\n" +
                   Loc.F("analytics_links", board.Links.Count) + "\n\n" +
                   Loc.T("analytics_by_type") + "\n" + string.Join("\n", byType) + "\n\n" +
                   Loc.T("analytics_by_status") + "\n" + string.Join("\n", byStatus);

        _ = new InfoDialog(Loc.T("analytics_title"), text).ShowDialog(this);
    }

    private KanbanView? KanbanHostCtl => this.FindControl<KanbanView>("KanbanHost");
    private CalendarView? CalendarHostCtl => this.FindControl<CalendarView>("CalendarHost");
    private string _viewMode = "board";

    private void SetViewMode(string mode)
    {
        _viewMode = mode;
        if (BoardHost != null) BoardHost.IsVisible = mode == "board";
        if (KanbanHostCtl != null) KanbanHostCtl.IsVisible = mode == "kanban";
        if (CalendarHostCtl != null) CalendarHostCtl.IsVisible = mode == "calendar";

        var active = mode switch
        {
            "kanban" => ViewKanbanButton,
            "calendar" => ViewCalendarButton,
            _ => ViewBoardButton,
        };
        ViewBoardButton?.Classes.Set("active", ReferenceEquals(active, ViewBoardButton));
        ViewKanbanButton?.Classes.Set("active", ReferenceEquals(active, ViewKanbanButton));
        ViewCalendarButton?.Classes.Set("active", ReferenceEquals(active, ViewCalendarButton));

        if (mode != "board")
        {
            if (SearchBarCtl is { IsVisible: true }) CloseSearchBar();
            if (FilterBarCtl is { IsVisible: true }) CloseFilterBar();
        }

        if (mode == "board") FindCanvas()?.RefreshVisuals();
        if (mode == "kanban") KanbanHostCtl?.Render();
        if (mode == "calendar") CalendarHostCtl?.Render();
    }

    private void OnViewBoardClick(object? sender, RoutedEventArgs e) => SetViewMode("board");
    private void OnViewKanbanClick(object? sender, RoutedEventArgs e) => SetViewMode("kanban");
    private void OnViewCalendarClick(object? sender, RoutedEventArgs e) => SetViewMode("calendar");

    // ---------- меню ----------

    private void OnCardMenuClick(object? sender, RoutedEventArgs e)
    {
        if (sender is not Button btn) return;
        var menu = new ContextMenu();
        AddMenu(menu, Loc.T("ctx_new_note"), () => CreateItem("note"));
        AddMenu(menu, Loc.T("ctx_new_para"), () => CreateItem("paragraph"));
        AddMenu(menu, Loc.T("ctx_new_tome"), () => CreateItem("tome"));
        AddMenu(menu, Loc.T("tool_checklist"), () => CreateItem("checklist"));
        AddMenu(menu, Loc.T("ctx_new_link"), () => CreateItem("link"));
        AddMenu(menu, "——", null);
        AddMenu(menu, Loc.T("ctx_new_image"), () => CreateItem("image"));
        AddMenu(menu, Loc.T("menu_create_image"), () => OnCreateImageClick(btn, new RoutedEventArgs()));
        menu.Open(btn);
    }

    private void OnFileMenuClick(object? sender, RoutedEventArgs e)
    {
        if (sender is not Button btn) return;
        var menu = new ContextMenu();
        AddMenu(menu, Loc.T("menu_save_board") + "   Ctrl+S", () => Vm?.SaveCurrentBoard());
        AddMenu(menu, Loc.T("menu_export_json") + "…", async () => await ExportBoardAsync());
        AddMenu(menu, Loc.T("menu_import_json") + "…", async () => await ImportBoardAsync());
        AddMenu(menu, "——", null);
        AddMenu(menu, Loc.T("menu_browse_boards") + "…", async () => await ShowBrowseBoards());
        AddMenu(menu, "——", null);
        AddMenu(menu, Loc.T("menu_settings") + "…", async () => await ShowSettingsAsync());
        AddMenu(menu, Loc.T("menu_quit"), Close);
        menu.Open(btn);
    }

    private void OnEditMenuClick(object? sender, RoutedEventArgs e)
    {
        if (sender is not Button btn) return;
        var menu = new ContextMenu();
        AddMenu(menu, Loc.T("menu_undo") + "   Ctrl+Z", () => FindCanvas()?.Undo());
        AddMenu(menu, Loc.T("menu_redo") + "   Ctrl+Y", () => FindCanvas()?.Redo());
        AddMenu(menu, "——", null);
        AddMenu(menu, Loc.T("menu_copy") + "   Ctrl+C", () => FindCanvas()?.CopySelection());
        AddMenu(menu, Loc.T("menu_paste") + "   Ctrl+V", () => FindCanvas()?.PasteClipboard());
        AddMenu(menu, Loc.T("menu_duplicate") + "   Ctrl+D", () => FindCanvas()?.DuplicateSelection());
        AddMenu(menu, Loc.T("menu_select_all") + "   Ctrl+A", () => FindCanvas()?.SelectAll());
        AddMenu(menu, "——", null);
        AddMenu(menu, Loc.T("menu_delete") + "   Del", () => FindCanvas()?.DeleteSelection());
        menu.Open(btn);
    }

    private void OnViewMenuClick(object? sender, RoutedEventArgs e)
    {
        if (sender is not Button btn) return;
        var menu = new ContextMenu();
        AddMenu(menu, Loc.T("menu_zoom_in") + "   Ctrl++", () => FindCanvas()?.ZoomIn());
        AddMenu(menu, Loc.T("menu_zoom_out") + "   Ctrl+−", () => FindCanvas()?.ZoomOut());
        AddMenu(menu, Loc.T("menu_zoom_100") + "   Ctrl+0", () => FindCanvas()?.ZoomReset());
        AddMenu(menu, Loc.T("menu_fit") + "   Ctrl+1", () => FindCanvas()?.FitToView());
        AddMenu(menu, "——", null);
        AddMenu(menu, Loc.T("menu_view_board"), () => SetViewMode("board"));
        AddMenu(menu, Loc.T("menu_view_kanban"), () => SetViewMode("kanban"));
        AddMenu(menu, Loc.T("menu_view_calendar"), () => SetViewMode("calendar"));
        AddMenu(menu, "——", null);

        var themeItem = new MenuItem { Header = Loc.T("menu_theme") };
        foreach (var theme in ThemeService.All)
        {
            var item = new MenuItem
            {
                Header = (theme.Key == Vm?.CurrentTheme ? "✓ " : "   ") + theme.DisplayName,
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
        AddMenu(menu, Loc.T("menu_win_min"), () => WindowState = WindowState.Minimized);
        AddMenu(menu, Loc.T("menu_win_max"),
            () => WindowState = WindowState == WindowState.Maximized ? WindowState.Normal : WindowState.Maximized);
        AddMenu(menu, Loc.T("menu_win_close"), Close);
        menu.Open(btn);
    }

    private void OnHelpMenuClick(object? sender, RoutedEventArgs e)
    {
        if (sender is not Button btn) return;
        var menu = new ContextMenu();
        AddMenu(menu, Loc.T("menu_help_hotkeys"), async () => await ShowHotkeysAsync());
        AddMenu(menu, Loc.T("menu_help_analytics"), () => OnAnalyticsClick(btn, new RoutedEventArgs()));
        if (BugReportEnabled && CheckLore.Core.Services.BugReportService.IsSecretsConfigured())
            AddMenu(menu, Loc.T("menu_help_report"), () => _ = ShowBugReportAsync());
        AddMenu(menu, "——", null);
        AddMenu(menu, Loc.T("menu_help_about"), async () => await ShowAboutAsync());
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
            AddSection(PropsContent, Loc.F("props_selected", selected.Count));
            AddText(PropsContent, Loc.T("props_multiple"), 12, "AppTextDim");
            AddActions(PropsContent,
                (Loc.T("props_duplicate"), () => canvas.DuplicateSelection(), false),
                (Loc.T("props_delete"), () => canvas.DeleteSelection(), true));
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
            AddLabel(PropsContent, Loc.T("props_title_label"));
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
            AddLabel(PropsContent, Loc.T("props_text"));
            var content = MakeInput(item.Content ?? "", multiline: true);
            content.LostFocus += (_, _) => ApplyText(item, content.Text, v => item.Content = v, canvas);
            PropsContent.Children.Add(content);
        }

        if (item.Type == "link")
        {
            AddLabel(PropsContent, Loc.T("props_link"));
            var url = MakeInput(item.Url ?? "");
            url.LostFocus += (_, _) => ApplyText(item, url.Text, v => item.Url = v, canvas);
            PropsContent.Children.Add(url);

            var open = MakeAction(Loc.T("props_open_link"), () => _ = canvas.OpenSelectedAsync(), false);
            PropsContent.Children.Add(open);
        }

        if (item.Type == "tome")
        {
            var tome = !string.IsNullOrWhiteSpace(item.FilePath) ? Vm?.TomeService.Read(item.FilePath!) : null;
            var tomeType = (tome?.TomeType ?? item.TomeType ?? "markdown").Trim().ToLowerInvariant();
            if (tomeType == "checklist")
            {
                AddSection(PropsContent, Loc.T("props_tasks"));
                BuildChecklistProps(item, tome, canvas);
            }
            else
            {
                AddLabel(PropsContent, Loc.T("props_preview"));
                AddText(PropsContent, tome?.Content is { Length: > 0 } c
                    ? (c.Length > 180 ? c[..180] + "…" : c)
                    : (item.Preview ?? Loc.T("props_empty_tome")), 11, "AppTextDim");
            }
        }

        if (item.Type == "image")
        {
            AddLabel(PropsContent, Loc.T("props_file"));
            AddText(PropsContent, string.IsNullOrWhiteSpace(item.Src) ? Loc.T("props_not_selected") : item.Src!,
                10, "AppTextFaint");
            var replace = MakeAction(Loc.T("props_pick_image"),
                () => _ = canvas.ReplaceSelectedImageAsync(), false);
            PropsContent.Children.Add(replace);
        }

        if (item.Type == "frame" || item.Type == "folder")
        {
            var collapsed = new CheckBox
            {
                Content = Loc.T("props_collapsed"),
                IsChecked = item.Collapsed == true,
                Foreground = ResBrush("AppText", Colors.Gainsboro),
                FontSize = GetUiFont("AppUiFontSizeS", 11),
            };
            collapsed.IsCheckedChanged += (_, _) =>
            {
                if (_propsBuilding) return;
                item.Collapsed = collapsed.IsChecked == true;
                canvas.RefreshItem(item);
                canvas.MarkChanged();
            };
            PropsContent.Children.Add(collapsed);

            var open = MakeAction(Loc.T("folder_window_title"), () => canvas.OpenFolderWindow(item), false);
            PropsContent.Children.Add(open);
        }

        if (item.Type is "note" or "paragraph" or "tome" or "link" or "image")
        {
            AddLabel(PropsContent, Loc.T("props_tag"));
            var tag = MakeInput(item.Tag ?? "");
            tag.LostFocus += (_, _) => ApplyText(item, tag.Text, v => item.Tag = v, canvas);
            PropsContent.Children.Add(tag);
        }

        if (item.Type == "note")
        {
            AddLabel(PropsContent, Loc.T("props_status"));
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

            AddLabel(PropsContent, Loc.T("props_author"));
            var author = MakeInput(item.Author ?? "");
            author.LostFocus += (_, _) => ApplyText(item, author.Text, v => item.Author = v, canvas);
            PropsContent.Children.Add(author);

            AddLabel(PropsContent, Loc.T("props_deadline"));
            var deadline = MakeInput(DeadlineFmt.ToDisplay(item.Deadline) ?? "");
            deadline.LostFocus += (_, _) =>
            {
                var txt = deadline.Text?.Trim();
                if (string.IsNullOrWhiteSpace(txt))
                    ApplyText(item, null, v => item.Deadline = v, canvas);
                else if (DeadlineFmt.TryParse(txt, out var d))
                {
                    var stored = DeadlineFmt.ToStorage(d);
                    ApplyText(item, stored, v => item.Deadline = v, canvas);
                    deadline.Text = DeadlineFmt.ToDisplay(d);
                }
                else
                {
                    // keep as-is display but do not break; try to store trimmed text
                    ApplyText(item, txt, v => item.Deadline = v, canvas);
                }
            };
            PropsContent.Children.Add(deadline);
        }

        AddSection(PropsContent, Loc.T("props_labels"));
        var labelsPanel = new WrapPanel
        {
            Orientation = Orientation.Horizontal,
        };
        foreach (var (id, mark) in Labels)
        {
            var check = new CheckBox
            {
                Content = $"{mark}  {Loc.T("label_" + id)}",
                IsChecked = (item.Labels ?? new List<string>()).Contains(id),
                Foreground = ResBrush("AppText", Colors.Gainsboro),
                FontSize = GetUiFont("AppUiFontSizeS", 11),
                Margin = new Thickness(0, 0, 12, 6),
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

        AddSection(PropsContent, Loc.T("props_display"));
        var flags = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 12 };
        var hidden = new CheckBox
        {
            Content = Loc.T("props_hide"),
            IsChecked = item.Hidden == true || item.PendingPlacement == true,
            Foreground = ResBrush("AppText", Colors.Gainsboro),
            FontSize = GetUiFont("AppUiFontSizeS", 11),
        };
        hidden.IsCheckedChanged += (_, _) =>
        {
            if (_propsBuilding) return;
            if (hidden.IsChecked == true)
            {
                canvas.MoveToInbox(item);
                UpdatePropsPanel();
                RefreshInboxUi();
            }
            else
            {
                item.Hidden = null;
                item.PendingPlacement = null;
                canvas.RefreshItem(item);
                canvas.MarkChanged();
                UpdatePropsPanel();
            }
        };
        var locked = new CheckBox
        {
            Content = Loc.T("props_pin"),
            IsChecked = item.Locked == true,
            Foreground = ResBrush("AppText", Colors.Gainsboro),
            FontSize = GetUiFont("AppUiFontSizeS", 11),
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

        AddSection(PropsContent, Loc.T("props_position"));
        AddText(PropsContent, $"X: {Math.Round(item.X)}    Y: {Math.Round(item.Y)}", 11, "AppTextDim");
        AddText(PropsContent, Loc.F("props_size", Math.Round(item.W), Math.Round(item.H)), 11, "AppTextDim");

        AddActions(PropsContent,
            (Loc.T("props_duplicate"), () => canvas.DuplicateItem(item), false),
            (Loc.T("props_delete"), () => canvas.DeleteItem(item), true));
    }

    private List<StatusDefinition> BuildStatusList(BoardCanvas canvas, CardItem item)
    {
        var list = new List<StatusDefinition>();
        list.AddRange(BaseStatusList());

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
        // маппинг типичных UI-размеров на динамическую шкалу
        var key = size <= 10 ? "AppUiFontSizeXS"
            : size <= 11 ? "AppUiFontSizeS"
            : size <= 12 ? "AppUiFontSizeSM"
            : size <= 13 ? "AppUiFontSizeM"
            : size <= 14 ? "AppUiFontSize"
            : size <= 15 ? "AppUiFontSizeL"
            : "AppUiFontSizeXL";
        panel.Children.Add(new TextBlock
        {
            Text = text,
            FontSize = GetUiFont(key, size),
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

    private static double GetUiFont(string key, double fallback)
    {
        if (Application.Current?.Resources.TryGetValue(key, out var v) == true && v is double d) return d;
        return fallback;
    }

    private static string TypeName(string type) => type switch
    {
        "note" => Loc.T("type_note"),
        "paragraph" => Loc.T("type_paragraph"),
        "tome" => Loc.T("type_tome"),
        "link" => Loc.T("type_link"),
        "image" => Loc.T("type_image"),
        "frame" or "folder" => Loc.T("type_frame"),
        "checklist" => Loc.T("type_checklist"),
        _ => Loc.T("type_card"),
    };

    private static string StatusName(Board board, string id)
    {
        var status = BaseStatusList().FirstOrDefault(s => s.Id == id)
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
        var canvas = FindCanvas();
        void OnLinkColorPreview(object? sender, string color) => canvas?.SetLinkColorPreview(color);
        dlg.LinkColorChanged += OnLinkColorPreview;

        var ok = await dlg.ShowDialog<bool?>(this);
        dlg.LinkColorChanged -= OnLinkColorPreview;

        if (ok != true)
        {
            canvas?.SetLinkColorPreview(null);
            return;
        }

        vm.ApplySettings(dlg.ResultSettings);
        canvas?.SetLinkColorPreview(null);
        CheckLore.App.Views.CardControl.GlowEnabled = dlg.ResultSettings.CardGlow;
        CheckLore.App.Views.CardControl.GlowGradientEnabled = dlg.ResultSettings.CardGlowGradient;
        FindCanvas()?.ApplyBoardBackground(dlg.ResultSettings.BoardBackground);
        FindCanvas()?.RefreshVisuals();
        ThemeService.Apply(dlg.ResultSettings.Theme, dlg.ResultSettings.GlassOpacity);
        ThemeService.ApplyFontSize(dlg.ResultSettings.UiFontSize);
        Loc.SetLanguage(dlg.ResultSettings.Language);
        if (OperatingSystem.IsWindows())
            AutostartService.Apply(dlg.ResultSettings.AutostartMode);
        ApplyLocalization();
    }

    private void ApplyLocalization()
    {
        UpdateWelcomeLangHighlight();
        // Локализация видимых подписей (расширяется инкрементально)
        try
        {
            if (ViewBoardButton != null) ViewBoardButton.Content = Loc.T("tb_view_board");
            if (ViewKanbanButton != null) ViewKanbanButton.Content = Loc.T("tb_view_kanban");
            if (ViewCalendarButton != null) ViewCalendarButton.Content = Loc.T("tb_view_calendar");
            if (SaveButton != null) SaveButton.Content = Loc.T("tb_save");
            if (MenuCard != null) MenuCard.Content = Loc.T("m_card");
            if (MenuFile != null) MenuFile.Content = Loc.T("m_file");
            if (MenuEdit != null) MenuEdit.Content = Loc.T("m_edit");
            if (MenuView != null) MenuView.Content = Loc.T("m_view");
            if (MenuWindow != null) MenuWindow.Content = Loc.T("m_window");
            if (MenuHelp != null) MenuHelp.Content = Loc.T("m_help");
            if (AddCardBtn != null) AddCardBtn.Content = Loc.T("m_add_card");
        }
        catch { }
    }

    private async Task ShowHotkeysAsync()
    {
        var dlg = new HotkeysWindow();
        await dlg.ShowDialog(this);
    }

    private async Task ShowAboutAsync()
    {
        var dlg = new InfoDialog(Loc.T("about_title"), Loc.T("about_body"));
        await dlg.ShowDialog(this);
    }

    private async Task ShowBugReportAsync()
    {
        var dlg = new BugReportWindow();
        await dlg.ShowDialog<bool>(this);
    }

    // ---------- экспорт / импорт ----------

    private async Task ExportBoardAsync()
    {
        if (Vm is not { } vm || string.IsNullOrEmpty(vm.CurrentBoardId)) return;

        var file = await StorageProvider.SaveFilePickerAsync(new FilePickerSaveOptions
        {
            Title = Loc.T("export_board_title"),
            SuggestedFileName = (vm.CurrentBoard?.Name ?? "board") + ".checklore.zip",
            DefaultExtension = "zip",
            FileTypeChoices = new[]
            {
                new FilePickerFileType("CheckLore board (.zip)") { Patterns = new[] { "*.checklore.zip", "*.zip" } },
                new FilePickerFileType(Loc.T("filetype_board")) { Patterns = new[] { "*.json" } },
            },
        });

        var path = file?.TryGetLocalPath();
        if (path is null) return;

        vm.SaveCurrentBoard(showStatus: false);
        vm.BoardService.Export(vm.CurrentBoardId, path);
    }

    private void OnImportBoardClick(object? sender, RoutedEventArgs e) => _ = ImportBoardAsync();

    private async Task ImportBoardAsync()
    {
        if (Vm is not { } vm) return;

        try
        {
            var files = await StorageProvider.OpenFilePickerAsync(new FilePickerOpenOptions
            {
                Title = Loc.T("import_board_title"),
                AllowMultiple = false,
                FileTypeFilter = new[]
                {
                    new FilePickerFileType("CheckLore board") { Patterns = new[] { "*.zip", "*.json" } },
                    new FilePickerFileType("All files") { Patterns = new[] { "*.*" } },
                },
            });

            var path = files.Count > 0 ? files[0].TryGetLocalPath() : null;
            if (path is null) return;

            var imported = vm.BoardService.Import(path);
            if (imported is null)
            {
                vm.StatusText = "Import failed";
                await new InfoDialog(Loc.T("error"), "Import failed: " + System.IO.Path.GetFileName(path)).ShowDialog(this);
                return;
            }

            vm.TryOpenBoard(imported.Value.Id);
            UpdatePropsPanel();
            vm.StatusText = Loc.T("status_saved");
        }
        catch (Exception ex)
        {
            Serilog.Log.Error(ex, "Import board failed");
            if (Vm != null) Vm.StatusText = "Import error";
            try { await new InfoDialog(Loc.T("error"), "Import error: " + ex.Message).ShowDialog(this); } catch { }
        }
    }


    private async void OnCreateBoardClick(object? sender, RoutedEventArgs e)
    {
        if (Vm is not { } vm) return;
        var dlg = new CreateBoardDialog();
        var result = await dlg.ShowDialog<bool?>(this);
        if (result == true)
        {
            vm.CreateAndOpenBoard(dlg.BoardName, dlg.TemplateKey);
            UpdatePropsPanel();
            MaybeShowFirstRunTip(afterBoardCreate: true);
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
        Loc.SetLanguage("ru");
        ApplyLocalization();
        UpdateWelcomeLangHighlight();
    }

    private void OnEnglishClick(object? sender, RoutedEventArgs e)
    {
        if (Vm is not { } vm) return;
        vm.Settings.Language = "en";
        vm.Language = "en";
        vm.SettingsService.Save(vm.Settings);
        Loc.SetLanguage("en");
        ApplyLocalization();
        UpdateWelcomeLangHighlight();
    }

    private void UpdateWelcomeLangHighlight()
    {
        var ru = this.FindControl<Button>("WelcomeLangRuBtn");
        var en = this.FindControl<Button>("WelcomeLangEnBtn");
        if (ru != null) ru.Classes.Set("active", string.Equals(Loc.CurrentLanguage, "ru", StringComparison.OrdinalIgnoreCase));
        if (en != null) en.Classes.Set("active", string.Equals(Loc.CurrentLanguage, "en", StringComparison.OrdinalIgnoreCase));
    }

    // ---------- чек-лист в панели свойств (доска) ----------

    private sealed class PropChecklistItem
    {
        public bool Done;
        public bool Star;
        public string Text = "";
        public string Description = "";
    }

    private void BuildChecklistProps(CardItem item, CheckLore.Core.Models.Tome? tome, BoardCanvas canvas)
    {
        if (Vm == null || PropsContent == null) return;
        var title = tome?.Title ?? item.Title ?? Loc.T("type_checklist");
        var tasks = ParsePropChecklist(tome?.Content ?? "");
        var listHost = new StackPanel { Spacing = 4 };
        var searchBox = MakeInput("");
        searchBox.PlaceholderText = Loc.T("props_task_search");

        string BuildContent() => string.Join("\n", tasks.Select(i =>
        {
            var line = (i.Done ? "- [x] " : "- [ ] ") + (i.Star ? "★ " : "") + i.Text;
            if (!string.IsNullOrWhiteSpace(i.Description))
                line += "\n" + string.Join("\n", i.Description.Replace("\r\n", "\n").Split('\n')
                    .Where(l => !string.IsNullOrWhiteSpace(l)).Select(l => "  " + l.Trim()));
            return line;
        }));

        void SaveTasks()
        {
            var newContent = BuildContent();
            if (!string.IsNullOrWhiteSpace(item.FilePath))
                Vm.TomeService.Write(item.FilePath!, title, newContent, "checklist");
            item.Preview = Core.Services.TomeService.PlainText(newContent, 220);
            item.TomeType = "checklist";
            canvas.RefreshItem(item);
            canvas.MarkChanged();
        }

        async Task EditDesc(int index)
        {
            if (index < 0 || index >= tasks.Count) return;
            var box = new TextBox { Text = tasks[index].Description ?? "", AcceptsReturn = true, TextWrapping = TextWrapping.Wrap, MinHeight = 130, Margin = new Thickness(0, 8, 0, 0), PlaceholderText = Loc.T("tome_task_desc_placeholder") };
            var ok = false;
            var dlg = new Window { Title = Loc.T("tome_task_description"), Width = 400, Height = 250, WindowStartupLocation = WindowStartupLocation.CenterOwner, CanResize = false };
            var cancelBtn = new Button { Content = Loc.T("btn_cancel"), Height = 30, MinWidth = 80 };
            var saveBtn = new Button { Content = Loc.T("btn_save"), Height = 30, MinWidth = 90, Background = ResBrush("AppAccent", Color.Parse("#4c8dff")), Foreground = Brushes.White, BorderThickness = new Thickness(0) };
            cancelBtn.Click += (_, _) => { ok = false; dlg.Close(); };
            saveBtn.Click += (_, _) => { ok = true; dlg.Close(); };
            var bp = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8, HorizontalAlignment = HorizontalAlignment.Right, Margin = new Thickness(0, 10, 0, 0), Children = { cancelBtn, saveBtn } };
            var grid = new Grid { RowDefinitions = RowDefinitions.Parse("Auto,*,Auto"), Children = { new TextBlock { Text = Loc.T("props_task_desc_under"), FontWeight = FontWeight.SemiBold, Foreground = ResBrush("AppText", Colors.Gainsboro) }, box, bp } };
            Grid.SetRow(box, 1); Grid.SetRow(bp, 2);
            dlg.Content = new Border { Padding = new Thickness(14), Background = ResBrush("AppPanel", Color.Parse("#1e1e1e")), Child = grid };
            await dlg.ShowDialog(this);
            if (!ok || index < 0 || index >= tasks.Count) return;
            tasks[index].Description = (box.Text ?? "").Trim();
            SaveTasks(); Render();
        }

        // drag state (overlay ghost = free movement across window)
        Border? dragRow = null;
        Border? dragGhost = null;
        var swayTimer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(16) };
        double swayAngle = 0, swayTarget = 0, dragLastX = 0;
        Point dragStart = default, dragGrabOffset = default;
        bool dragging = false, dragOverDelete = false;
        int dragIdx = -1, dragTarget = -1;
        swayTimer.Tick += (_, _) =>
        {
            swayAngle += (swayTarget - swayAngle) * 0.16;
            swayTarget *= 0.88;
            swayAngle *= 0.995;
            if (dragGhost?.RenderTransform is TransformGroup tg)
                foreach (var t in tg.Children.OfType<RotateTransform>()) t.Angle = swayAngle;
            if (Math.Abs(swayAngle) < 0.02 && Math.Abs(swayTarget) < 0.02 && !dragging)
                swayTimer.Stop();
        };
        void ResetShift()
        {
            foreach (var r in listHost.Children.OfType<Border>())
                if (!ReferenceEquals(r, dragRow) && r.RenderTransform is TranslateTransform tt) tt.Y = 0;
        }
        void EndDragVisual()
        {
            swayTimer.Stop();
            swayAngle = 0; swayTarget = 0;
            ResetShift();
            if (dragRow != null) dragRow.Opacity = 1;
            if (dragGhost != null) { DragOverlay?.Children.Remove(dragGhost); dragGhost = null; }
            dragRow = null; dragTarget = -1;
        }

        Control? ScrollHost() => listHost.FindAncestorOfType<ScrollViewer>() as Control ?? listHost;

        void Render()
        {
            EndDragVisual();
            listHost.Children.Clear();
            var q = (searchBox.Text ?? "").Trim().ToLowerInvariant();
            var visible = tasks
                .Select((t, i) => (t, i))
                .Where(x => q.Length == 0 || (x.t.Text ?? "").ToLowerInvariant().Contains(q))
                .OrderBy(x => (x.t.Done ? 2 : 0) * 100000 + (x.t.Star ? 0 : 1) * 10000 + x.i)
                .ToList();

            if (visible.Count == 0)
                AddText(listHost, tasks.Count == 0 ? Loc.T("props_no_tasks") : Loc.T("props_nothing_found"), 11, "AppTextFaint");

            foreach (var (t, idx) in visible)
            {
                var index = idx;
                var row = new Border
                {
                    Background = ResBrush("AppPanel2", Color.Parse("#252525")),
                    BorderBrush = ResBrush("AppBorderSoft", Color.Parse("#3a3a3a")),
                    BorderThickness = new Thickness(1),
                    CornerRadius = new CornerRadius(3),
                    Padding = new Thickness(6, 4),
                    Tag = index,
                    Cursor = new Cursor(StandardCursorType.SizeAll),
                };
                var g = new Grid { ColumnDefinitions = ColumnDefinitions.Parse("Auto,*,Auto,Auto,Auto"), Background = Brushes.Transparent };
                var cb = new CheckBox { IsChecked = t.Done, VerticalAlignment = VerticalAlignment.Top, Margin = new Thickness(0, 1, 0, 0) };
                cb.IsCheckedChanged += (_, _) => { if (_propsBuilding) return; if (index >= tasks.Count) return; tasks[index].Done = cb.IsChecked == true; SaveTasks(); Render(); };

                var textStack = new StackPanel { Spacing = 1, Margin = new Thickness(4, 0), IsHitTestVisible = false };
                textStack.Children.Add(new TextBlock
                {
                    Text = string.IsNullOrWhiteSpace(t.Text) ? "…" : t.Text,
                    FontSize = GetUiFont("AppUiFontSizeSM", 12),
                    Foreground = ResBrush(t.Done ? "AppTextDim" : "AppText", Colors.Gainsboro),
                    TextWrapping = TextWrapping.Wrap,
                    TextDecorations = t.Done ? TextDecorations.Strikethrough : null,
                });
                if (!string.IsNullOrWhiteSpace(t.Description))
                {
                    var d = t.Description.Replace("\r\n", " ").Replace('\n', ' ').Trim();
                    if (d.Length > 70) d = d[..70] + "…";
                    textStack.Children.Add(new TextBlock { Text = d, FontSize = GetUiFont("AppUiFontSizeXS", 10), Foreground = ResBrush("AppTextFaint", Colors.Gray), TextTrimming = TextTrimming.CharacterEllipsis });
                }

                var descBtn = new Button { Content = "≡", MinWidth = 22, Height = 22, Padding = new Thickness(0), Background = Brushes.Transparent, BorderThickness = new Thickness(0), Foreground = ResBrush("AppTextDim", Colors.Gray), Cursor = new Cursor(StandardCursorType.Hand), VerticalAlignment = VerticalAlignment.Top };
                ToolTip.SetTip(descBtn, Loc.T("tome_task_description"));
                descBtn.Click += async (_, _) => await EditDesc(index);

                var star = new Button { Content = t.Star ? "★" : "☆", MinWidth = 22, Height = 22, Padding = new Thickness(0), Background = Brushes.Transparent, BorderThickness = new Thickness(0), Foreground = t.Star ? new SolidColorBrush(Color.Parse("#f59e0b")) : ResBrush("AppTextDim", Colors.Gray), Cursor = new Cursor(StandardCursorType.Hand), VerticalAlignment = VerticalAlignment.Top };
                ToolTip.SetTip(star, Loc.T("label_important"));
                star.Click += (_, _) => { if (_propsBuilding) return; if (index >= tasks.Count) return; tasks[index].Star = !tasks[index].Star; SaveTasks(); Render(); };

                var del = new Button { Content = "✕", MinWidth = 22, Height = 22, Padding = new Thickness(0), Background = Brushes.Transparent, BorderThickness = new Thickness(0), Foreground = ResBrush("AppTextDim", Colors.Gray), Cursor = new Cursor(StandardCursorType.Hand), VerticalAlignment = VerticalAlignment.Top };
                del.Click += (_, _) => { if (_propsBuilding) return; if (index >= tasks.Count) return; tasks.RemoveAt(index); SaveTasks(); Render(); };

                g.Children.Add(cb); Grid.SetColumn(cb, 0);
                g.Children.Add(textStack); Grid.SetColumn(textStack, 1);
                g.Children.Add(descBtn); Grid.SetColumn(descBtn, 2);
                g.Children.Add(star); Grid.SetColumn(star, 3);
                g.Children.Add(del); Grid.SetColumn(del, 4);
                row.Child = g;

                row.PointerPressed += (_, e) =>
                {
                    if (e.Source is Button or CheckBox || (e.Source as Control)?.FindAncestorOfType<Button>() != null) return;
                    if (!e.GetCurrentPoint(row).Properties.IsLeftButtonPressed) return;
                    dragIdx = index; dragging = false; dragOverDelete = false; dragTarget = index;
                    dragRow = row;
                    var overlay = DragOverlay;
                    var cursor = e.GetPosition(overlay ?? (Control)this);
                    dragStart = cursor; dragLastX = cursor.X;
                    swayAngle = 0; swayTarget = 0;
                    row.Opacity = 0.25;
                    e.Pointer.Capture(row);
                    if (overlay == null) return;
                    var ghostW = Math.Min(Math.Max(160, row.Bounds.Width > 0 ? row.Bounds.Width : 220), 380);
                    var ghostH = Math.Max(34, row.Bounds.Height > 0 ? row.Bounds.Height : 40);
                    var rowOrigin = row.TranslatePoint(new Point(0, 0), overlay);
                    var grab = rowOrigin.HasValue ? cursor - rowOrigin.Value : e.GetPosition(row);
                    dragGrabOffset = new Point(Math.Clamp(grab.X, 0, Math.Max(ghostW - 1, 1)), Math.Clamp(grab.Y, 0, Math.Max(ghostH - 1, 1)));
                    dragGhost = new Border
                    {
                        Width = ghostW,
                        Background = ResBrush("AppPanel2", Color.Parse("#2f2f2f")),
                        BorderBrush = ResBrush("AppAccent", Color.Parse("#4c8dff")),
                        BorderThickness = new Thickness(1),
                        CornerRadius = new CornerRadius(4),
                        Padding = new Thickness(10, 7),
                        Opacity = 0.98,
                        IsHitTestVisible = false,
                        BoxShadow = new BoxShadows(new BoxShadow { Blur = 20, OffsetY = 9, Color = Color.FromArgb(0x88, 0, 0, 0) }),
                        RenderTransformOrigin = new RelativePoint(0.5, 0.5, RelativeUnit.Relative),
                        RenderTransform = new TransformGroup { Children = { new RotateTransform() } },
                        Child = new TextBlock { Text = string.IsNullOrWhiteSpace(t.Text) ? "…" : t.Text, Foreground = ResBrush("AppText", Colors.Gainsboro), TextWrapping = TextWrapping.Wrap }
                    };
                    overlay.Children.Add(dragGhost);
                    Canvas.SetLeft(dragGhost, cursor.X - dragGrabOffset.X);
                    Canvas.SetTop(dragGhost, cursor.Y - dragGrabOffset.Y);
                    var ox = Math.Clamp(dragGrabOffset.X / ghostW, 0.05, 0.95);
                    var oy = Math.Clamp(dragGrabOffset.Y / ghostH, 0.1, 0.9);
                    dragGhost.RenderTransformOrigin = new RelativePoint(ox, oy, RelativeUnit.Relative);
                };
                row.PointerMoved += (_, e) =>
                {
                    if (dragIdx != index || dragRow != row || dragGhost == null) return;
                    if (!e.GetCurrentPoint(row).Properties.IsLeftButtonPressed) return;
                    var overlay = DragOverlay;
                    var pos = e.GetPosition(overlay ?? (Control)this);
                    if (!dragging)
                    {
                        if (Math.Abs(pos.X - dragStart.X) < 4 && Math.Abs(pos.Y - dragStart.Y) < 4) return;
                        dragging = true;
                    }
                    if (overlay != null)
                    {
                        Canvas.SetLeft(dragGhost, pos.X - dragGrabOffset.X);
                        Canvas.SetTop(dragGhost, pos.Y - dragGrabOffset.Y);
                    }
                    var vx = pos.X - dragLastX; dragLastX = pos.X;
                    swayTarget = Math.Clamp(swayTarget + vx * 0.55, -12, 12);
                    if (!swayTimer.IsEnabled) swayTimer.Start();

                    var host = ScrollHost();
                    var overDelete = host == null || !new Rect(host.Bounds.Size).Contains(e.GetPosition(host));
                    if (overDelete != dragOverDelete)
                    {
                        dragOverDelete = overDelete;
                        dragGhost.Background = overDelete ? new SolidColorBrush(Color.FromArgb(0xEE, 0xB9, 0x1C, 0x1C)) : ResBrush("AppPanel2", Color.Parse("#2f2f2f"));
                        dragGhost.BorderBrush = overDelete ? new SolidColorBrush(Color.Parse("#ef4444")) : ResBrush("AppAccent", Color.Parse("#4c8dff"));
                        if (dragGhost.Child is TextBlock tb) tb.Text = overDelete ? Loc.T("tome_delete_task") : (index < tasks.Count ? tasks[index].Text : "…");
                    }

                    if (!overDelete)
                    {
                        var rows = listHost.Children.OfType<Border>().Where(b => b.Tag is int).ToList();
                        var fromVis = rows.IndexOf(dragRow);
                        if (fromVis >= 0)
                        {
                            var y = e.GetPosition(listHost).Y;
                            var toVis = fromVis;
                            for (int i = 0; i < rows.Count; i++) if (y > rows[i].Bounds.Y + rows[i].Bounds.Height / 2) toVis = i;
                            toVis = Math.Clamp(toVis, 0, rows.Count - 1);
                            dragTarget = rows[toVis].Tag is int ti ? ti : dragIdx;
                            var shift = Math.Max(22, dragRow.Bounds.Height + 5);
                            for (int i = 0; i < rows.Count; i++)
                            {
                                var r = rows[i]; if (ReferenceEquals(r, dragRow)) continue;
                                double off = 0;
                                if (toVis > fromVis && i > fromVis && i <= toVis) off = -shift;
                                else if (toVis < fromVis && i >= toVis && i < fromVis) off = shift;
                                if (r.RenderTransform is not TranslateTransform tt)
                                {
                                    tt = new TranslateTransform();
                                    tt.Transitions = new Avalonia.Animation.Transitions { new Avalonia.Animation.DoubleTransition { Property = TranslateTransform.YProperty, Duration = TimeSpan.FromMilliseconds(150), Easing = new Avalonia.Animation.Easings.CubicEaseOut() } };
                                    r.RenderTransform = tt;
                                }
                                tt.Y = off;
                            }
                        }
                    }
                    else ResetShift();
                    e.Handled = true;
                };
                row.PointerReleased += (_, e) =>
                {
                    if (dragIdx != index) return;
                    var wasDragging = dragging;
                    var host = ScrollHost();
                    var overDelete = wasDragging && (host == null || !new Rect(host.Bounds.Size).Contains(e.GetPosition(host)));
                    var from = index;
                    var target = dragTarget >= 0 ? dragTarget : index;
                    try { e.Pointer.Capture(null); } catch { }
                    if (wasDragging)
                    {
                        if (overDelete)
                        {
                            if (from >= 0 && from < tasks.Count) { tasks.RemoveAt(from); SaveTasks(); }
                        }
                        else if (target != from && target >= 0 && target < tasks.Count)
                        {
                            var moved = tasks[from]; tasks.RemoveAt(from);
                            var ins = Math.Clamp(target, 0, tasks.Count);
                            tasks.Insert(ins, moved); SaveTasks();
                        }
                    }
                    EndDragVisual();
                    dragging = false; dragIdx = -1; dragOverDelete = false;
                    Render();
                    e.Handled = wasDragging;
                };
                row.PointerCaptureLost += (_, _) => { if (dragging && dragIdx == index) { EndDragVisual(); dragging = false; dragIdx = -1; } };

                listHost.Children.Add(row);
            }
        }

        searchBox.TextChanged += (_, _) => Render();
        PropsContent.Children.Add(searchBox);

        var addRow = new Grid { ColumnDefinitions = ColumnDefinitions.Parse("*,Auto"), Margin = new Thickness(0, 8, 0, 14) };
        var addBox = MakeInput("");
        addBox.PlaceholderText = Loc.T("tome_new_task");
        var addBtn = new Button { Content = "+", Classes = { "tb-btn" }, MinWidth = 30, Height = 28, Margin = new Thickness(6, 0, 0, 0) };
        void DoAdd()
        {
            var txt = (addBox.Text ?? "").Trim();
            if (txt.Length == 0) return;
            tasks.Add(new PropChecklistItem { Text = txt });
            addBox.Text = "";
            SaveTasks(); Render();
        }
        addBtn.Click += (_, _) => DoAdd();
        addBox.KeyDown += (_, e) => { if (e.Key == Key.Enter) { e.Handled = true; DoAdd(); } };
        Grid.SetColumn(addBox, 0); Grid.SetColumn(addBtn, 1);
        addRow.Children.Add(addBox); addRow.Children.Add(addBtn);
        PropsContent.Children.Add(addRow);
        PropsContent.Children.Add(listHost);

        var prevBuilding = _propsBuilding;
        _propsBuilding = true;
        try { Render(); }
        finally { _propsBuilding = prevBuilding; }
    }

    private static List<PropChecklistItem> ParsePropChecklist(string text)
    {
        var list = new List<PropChecklistItem>();
        PropChecklistItem? current = null;
        foreach (var raw in (text ?? "").Replace("\r\n", "\n").Split('\n'))
        {
            if (string.IsNullOrWhiteSpace(raw)) continue;
            var t = raw.TrimStart();
            bool done = false, isTask = false;
            if (t.StartsWith("- [x]", StringComparison.OrdinalIgnoreCase) || t.StartsWith("* [x]", StringComparison.OrdinalIgnoreCase))
            { done = true; isTask = true; t = t.Length > 5 ? t[5..].TrimStart() : ""; }
            else if (t.StartsWith("- [ ]", StringComparison.Ordinal) || t.StartsWith("* [ ]", StringComparison.Ordinal))
            { done = false; isTask = true; t = t.Length > 5 ? t[5..].TrimStart() : ""; }

            if (isTask)
            {
                var star = false;
                if (t.StartsWith("★") || t.StartsWith("⭐")) { star = true; t = t[1..].TrimStart(); }
                else if (t.StartsWith("[*]") || t.StartsWith("[!]")) { star = true; t = t[3..].TrimStart(); }
                current = new PropChecklistItem { Done = done, Star = star, Text = t };
                list.Add(current);
                continue;
            }

            if (current != null && raw.Length > 0 && char.IsWhiteSpace(raw[0]))
            {
                var desc = raw.Trim();
                if (desc.StartsWith(">")) desc = desc[1..].TrimStart();
                if (desc.Length > 0)
                    current.Description = string.IsNullOrEmpty(current.Description) ? desc : current.Description + "\n" + desc;
                continue;
            }

            t = raw.TrimStart('-', '*', ' ').Trim();
            if (t.Length == 0) continue;
            var starFb = false;
            if (t.StartsWith("★") || t.StartsWith("⭐")) { starFb = true; t = t[1..].TrimStart(); }
            current = new PropChecklistItem { Done = false, Star = starFb, Text = t };
            list.Add(current);
        }
        return list;
    }

}



