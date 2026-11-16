using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Threading.Tasks;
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

public partial class CalendarView : UserControl
{
    private MainWindowViewModel? _vm;
    private DateTime _anchor = DateTime.Today;
    private bool _weekMode;
    private readonly Action _locHandler;
    private readonly Action _themeHandler;

    // drag card between days
    private bool _dragging;
    private CardItem? _dragItem;
    private Border? _dragSourceChip;
    private Border? _dragGhost;
    private Border? _dragHoverCell;
    private Point _dragGrabOffset;
    private Point _dragPressPos;
    private Point _dragLastPos;
    private readonly DispatcherTimer _swayTimer = new() { Interval = TimeSpan.FromMilliseconds(16) };
    private double _swayAngle, _swayTarget;

    public CalendarView()
    {
        InitializeComponent();
        _locHandler = () => Avalonia.Threading.Dispatcher.UIThread.Post(() => { ApplyLocalization(); Render(); });
        _themeHandler = () => Avalonia.Threading.Dispatcher.UIThread.Post(Render);
        DataContextChanged += (_, _) =>
        {
            if (DataContext is MainWindowViewModel vm)
            {
                if (_vm != null) _vm.PropertyChanged -= OnVmPropertyChanged;
                _vm = vm;
                _vm.PropertyChanged += OnVmPropertyChanged;
                Render();
            }
        };
        AttachedToVisualTree += (_, _) =>
        {
            Loc.LanguageChanged -= _locHandler;
            Loc.LanguageChanged += _locHandler;
            ThemeService.ThemeChanged -= _themeHandler;
            ThemeService.ThemeChanged += _themeHandler;
            ApplyLocalization();
            Render();
        };
        DetachedFromVisualTree += (_, _) =>
        {
            Loc.LanguageChanged -= _locHandler;
            ThemeService.ThemeChanged -= _themeHandler;
            _swayTimer.Stop();
        };
    }

    private void ApplyLocalization()
    {
        if (this.FindControl<Button>("TodayBtn") is { } t) t.Content = Loc.T("cal_today");
        if (this.FindControl<Button>("WeekBtn") is { } w) w.Content = Loc.T("cal_week");
        if (this.FindControl<Button>("MonthBtn") is { } m) m.Content = Loc.T("cal_month");
        if (this.FindControl<TextBlock>("EmptyText") is { } e) e.Text = Loc.T("cal_empty");
    }

    private void OnVmPropertyChanged(object? sender, System.ComponentModel.PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(MainWindowViewModel.CurrentBoard))
            Render();
    }

    public void Render()
    {
        var host = this.FindControl<Grid>("CalendarHost");
        var empty = this.FindControl<TextBlock>("EmptyText");
        var period = this.FindControl<TextBlock>("PeriodText");
        var weekBtn = this.FindControl<Button>("WeekBtn");
        var monthBtn = this.FindControl<Button>("MonthBtn");
        if (host == null) return;
        host.Children.Clear();
        host.ColumnDefinitions.Clear();
        host.RowDefinitions.Clear();

        var board = _vm?.CurrentBoard;
        if (board == null)
        {
            if (empty != null) empty.IsVisible = true;
            if (period != null) period.Text = "";
            return;
        }
        if (empty != null) empty.IsVisible = false;

        weekBtn?.Classes.Set("active", _weekMode);
        monthBtn?.Classes.Set("active", !_weekMode);

        if (_weekMode) RenderWeek(host, board, period);
        else RenderMonth(host, board, period);
    }

    private void RenderMonth(Grid host, Board board, TextBlock? period)
    {
        var first = new DateTime(_anchor.Year, _anchor.Month, 1);
        var start = StartOfWeek(first);
        var days = 42;
        if (period != null)
        {
            var ci = Loc.CurrentLanguage == "en" ? CultureInfo.GetCultureInfo("en-US") : CultureInfo.GetCultureInfo("ru-RU");
            period.Text = first.ToString("MMMM yyyy", ci);
        }

        for (var c = 0; c < 7; c++) host.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star), MinWidth = 140 });
        host.RowDefinitions.Add(new RowDefinition(GridLength.Auto));
        for (var r = 0; r < 6; r++) host.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star), MinHeight = 110 });

        string[] names =
        {
            Loc.T("weekday_mon"), Loc.T("weekday_tue"), Loc.T("weekday_wed"),
            Loc.T("weekday_thu"), Loc.T("weekday_fri"), Loc.T("weekday_sat"),
            Loc.T("weekday_sun"),
        };
        for (var c = 0; c < 7; c++)
        {
            var hdrBorder = new Border
            {
                BorderBrush = GetBrush("AppBorderSoft"),
                BorderThickness = new Thickness(1, 1, 1, 1),
                Background = GetBrush("AppPanel"),
                Child = new TextBlock
                {
                    Text = names[c],
                    FontSize = 11,
                    FontWeight = FontWeight.SemiBold,
                    Foreground = GetBrush("AppTextDim"),
                    Margin = new Thickness(6, 5),
                }
            };
            Grid.SetColumn(hdrBorder, c);
            Grid.SetRow(hdrBorder, 0);
            host.Children.Add(hdrBorder);
        }

        var byDate = GroupByDeadline(board);
        for (var i = 0; i < days; i++)
        {
            var day = start.AddDays(i);
            var col = i % 7;
            var row = i / 7 + 1;
            host.Children.Add(BuildDayCell(day, day.Month == _anchor.Month, byDate, col, row, isWeek: false));
        }
    }

    private void RenderWeek(Grid host, Board board, TextBlock? period)
    {
        var start = StartOfWeek(_anchor);
        var end = start.AddDays(6);
        if (period != null)
        {
            var ci = Loc.CurrentLanguage == "en" ? CultureInfo.GetCultureInfo("en-US") : CultureInfo.GetCultureInfo("ru-RU");
            period.Text = $"{start.ToString("dd MMM", ci)} — {end.ToString("dd MMM yyyy", ci)}";
        }

        for (var c = 0; c < 7; c++) host.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star), MinWidth = 150 });
        host.RowDefinitions.Add(new RowDefinition(GridLength.Auto));
        host.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star), MinHeight = 300 });

        string[] names =
        {
            Loc.T("weekday_mon"), Loc.T("weekday_tue"), Loc.T("weekday_wed"),
            Loc.T("weekday_thu"), Loc.T("weekday_fri"), Loc.T("weekday_sat"),
            Loc.T("weekday_sun"),
        };
        var byDate = GroupByDeadline(board);
        for (var c = 0; c < 7; c++)
        {
            var day = start.AddDays(c);
            var hdrBorder = new Border
            {
                BorderBrush = GetBrush("AppBorderSoft"),
                BorderThickness = new Thickness(1),
                Background = GetBrush("AppPanel"),
                Child = new TextBlock
                {
                    Text = $"{names[c]} {day:dd.MM}",
                    FontSize = 12,
                    FontWeight = FontWeight.SemiBold,
                    Foreground = day.Date == DateTime.Today ? GetBrush("AppAccent") : GetBrush("AppText"),
                    Margin = new Thickness(6, 6),
                }
            };
            Grid.SetColumn(hdrBorder, c);
            Grid.SetRow(hdrBorder, 0);
            host.Children.Add(hdrBorder);
            host.Children.Add(BuildDayCell(day, true, byDate, c, 1, showDate: false, isWeek: true));
        }
    }

    private Control BuildDayCell(DateTime day, bool inMonth, Dictionary<DateTime, List<CardItem>> byDate,
        int col, int row, bool showDate = true, bool isWeek = false)
    {
        var stack = new StackPanel { Spacing = isWeek ? 6 : 4, Margin = new Thickness(4) };
        if (showDate)
        {
            stack.Children.Add(new TextBlock
            {
                Text = day.Day.ToString(),
                FontSize = 11,
                FontWeight = day.Date == DateTime.Today ? FontWeight.Bold : FontWeight.Normal,
                Foreground = day.Date == DateTime.Today ? GetBrush("AppAccent")
                    : inMonth ? GetBrush("AppText") : GetBrush("AppTextFaint"),
            });
        }

        if (byDate.TryGetValue(day.Date, out var items))
        {
            foreach (var item in items.Take(8))
            {
                stack.Children.Add(BuildItemChip(item, isWeek));
            }
            if (items.Count > 8)
                stack.Children.Add(new TextBlock { Text = Loc.F("cal_more", items.Count - 8), FontSize = 10, Foreground = GetBrush("AppTextFaint") });
        }

        var cell = new Border
        {
            Tag = day.Date,
            BorderBrush = GetBrush("AppBorderSoft"),
            BorderThickness = new Thickness(1),
            Background = day.Date == DateTime.Today ? GetTodayBrush() : GetBrush("AppPanel2"),
            MinHeight = 60,
            Child = stack,
            Opacity = inMonth ? 1.0 : 0.55,
            Margin = new Thickness(0),
        };
        cell.ContextRequested += (_, e) =>
        {
            e.Handled = true;
            ShowDayMenu(cell, day);
        };
        Grid.SetColumn(cell, col);
        Grid.SetRow(cell, row);
        return cell;
    }

    private void ShowDayMenu(Control anchor, DateTime day)
    {
        var menu = new ContextMenu();
        var create = new MenuItem { Header = Loc.F("cal_create_day", day.ToString("dd.MM.yyyy")) };
        create.Click += (_, _) => _ = CreateOnDayAsync(day);
        menu.Items.Add(create);
        menu.Open(anchor);
    }

    private async Task CreateOnDayAsync(DateTime day)
    {
        if (TopLevel.GetTopLevel(this) is not MainWindow mw) return;
        var canvas = mw.FindCanvas();
        if (canvas == null) return;

        var item = canvas.CreateNoteOnBoard(null, day.ToString("yyyy-MM-dd"), openEditor: false, pendingPlacement: true);
        Render();
        if (item != null) await mw.EditBoardItemAsync(item);
        Render();
    }

    private Control BuildItemChip(CardItem item, bool isWeek = false)
    {
        var settings = _vm?.SettingsService.Load();
        var showPreview = settings?.CalendarShowPreview ?? true;
        var height = isWeek
            ? Math.Clamp(settings?.CalendarCardHeightWeek ?? 34, 16, 120)
            : Math.Clamp(settings?.CalendarCardHeightMonth ?? 22, 16, 80);
        var title = string.IsNullOrWhiteSpace(item.Title) ? Loc.T("type_note") : item.Title!;
        var content = (item.Content ?? "").Trim();
        var hasPreview = showPreview && !string.IsNullOrWhiteSpace(content);
        var preview = hasPreview ? (content.Length > 60 ? content[..60] + "…" : content) : null;

        Control child;
        if (preview != null)
        {
            child = new StackPanel
            {
                Spacing = 1,
                Children =
                {
                    new TextBlock
                    {
                        Text = title,
                        FontSize = 11,
                        FontWeight = FontWeight.SemiBold,
                        Foreground = GetBrush("AppText"),
                        TextTrimming = TextTrimming.CharacterEllipsis,
                    },
                    new TextBlock
                    {
                        Text = preview,
                        FontSize = 10,
                        Foreground = GetBrush("AppTextDim"),
                        TextTrimming = TextTrimming.CharacterEllipsis,
                    }
                }
            };
        }
        else
        {
            child = new TextBlock
            {
                Text = title,
                FontSize = 11,
                Foreground = GetBrush("AppText"),
                TextTrimming = TextTrimming.CharacterEllipsis,
                VerticalAlignment = VerticalAlignment.Center,
            };
        }

        var chip = new Border
        {
            Tag = item,
            Background = GetBrush("AppPanel3"),
            BorderBrush = GetBrush("AppBorderSoft"),
            BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(3),
            Padding = new Thickness(6, 4),
            MinHeight = height,
            Cursor = new Cursor(StandardCursorType.Hand),
            Child = child
        };
        chip.AddHandler(InputElement.PointerPressedEvent, (_, e) =>
        {
            if (e is not PointerPressedEventArgs pe) return;
            if (!pe.GetCurrentPoint(chip).Properties.IsLeftButtonPressed) return;
            if (pe.ClickCount >= 2)
            {
                pe.Handled = true;
                _ = OpenItemAsync(item);
                return;
            }
            StartDrag(chip, item, pe);
        }, RoutingStrategies.Tunnel, handledEventsToo: true);
        chip.AddHandler(InputElement.PointerMovedEvent, (_, e) => { if (e is PointerEventArgs pe) MoveDrag(pe); }, RoutingStrategies.Tunnel | RoutingStrategies.Bubble, handledEventsToo: true);
        chip.AddHandler(InputElement.PointerReleasedEvent, (_, e) => { if (e is PointerReleasedEventArgs pe) _ = EndDragAsync(pe); }, RoutingStrategies.Tunnel | RoutingStrategies.Bubble, handledEventsToo: true);
        return chip;
    }

    private Task OpenItemAsync(CardItem item)
    {
        if (TopLevel.GetTopLevel(this) is MainWindow mw)
            return mw.OpenBoardItemAsync(item);
        return Task.CompletedTask;
    }

    private void StartDrag(Border chip, CardItem item, PointerPressedEventArgs e)
    {
        var overlay = this.FindControl<Canvas>("DragOverlay");
        if (overlay == null) return;
        var chipPos = chip.TranslatePoint(new Point(0, 0), overlay) ?? new Point(0, 0);
        var pointerPos = e.GetPosition(overlay);
        _dragPressPos = pointerPos;
        _dragLastPos = pointerPos;
        _dragGrabOffset = pointerPos - chipPos;
        _dragItem = item;
        _dragSourceChip = chip;
        e.Pointer.Capture(chip);
    }

    private void MoveDrag(PointerEventArgs e)
    {
        if (_dragItem == null || _dragSourceChip == null) return;
        var overlay = this.FindControl<Canvas>("DragOverlay");
        var host = this.FindControl<Grid>("CalendarHost");
        if (overlay == null || host == null) return;
        var pos = e.GetPosition(overlay);

        if (!_dragging)
        {
            if (Math.Abs(pos.X - _dragPressPos.X) + Math.Abs(pos.Y - _dragPressPos.Y) < 5) return;
            _dragging = true;
            _dragSourceChip.Opacity = 0.25;
            _dragGhost = new Border
            {
                Width = Math.Max(80, _dragSourceChip.Bounds.Width),
                Background = GetBrush("AppPanel3"),
                BorderBrush = GetBrush("AppAccent"),
                BorderThickness = new Thickness(1.5),
                CornerRadius = new CornerRadius(3),
                Padding = new Thickness(8, 4),
                Opacity = 0.92,
                IsHitTestVisible = false,
                BoxShadow = new BoxShadows(new BoxShadow { Blur = 12, OffsetY = 4, Color = Color.FromArgb(80, 0, 0, 0) }),
                RenderTransformOrigin = new RelativePoint(0.5, 1.0, RelativeUnit.Relative),
                Child = new TextBlock
                {
                    Text = string.IsNullOrWhiteSpace(_dragItem.Title) ? Loc.T("type_note") : _dragItem.Title,
                    FontSize = 12,
                    Foreground = GetBrush("AppText"),
                    TextTrimming = TextTrimming.CharacterEllipsis
                }
            };
            overlay.Children.Add(_dragGhost);
            overlay.IsHitTestVisible = false;
            _swayTarget = 4; _swayAngle = 0;
            _swayTimer.Tick -= OnSwayTick;
            _swayTimer.Tick += OnSwayTick;
            _swayTimer.Start();
        }

        var left = pos.X - _dragGrabOffset.X;
        var top = pos.Y - _dragGrabOffset.Y;
        Canvas.SetLeft(_dragGhost!, left);
        Canvas.SetTop(_dragGhost!, top);

        var dx = pos.X - _dragLastPos.X;
        _swayTarget = Math.Clamp(dx * 2.0, -14, 14);
        _dragLastPos = pos;

        var target = FindDayCellAt(host, e.GetPosition(host));
        if (!ReferenceEquals(target, _dragHoverCell))
        {
            SetCellHighlight(_dragHoverCell, false);
            _dragHoverCell = target;
            SetCellHighlight(_dragHoverCell, true);
        }
        e.Handled = true;
    }

    private Task EndDragAsync(PointerReleasedEventArgs e)
    {
        if (_dragItem == null) return Task.CompletedTask;
        try { e.Pointer.Capture(null); } catch { }
        _swayTimer.Stop();
        _swayTimer.Tick -= OnSwayTick;

        if (_dragging && _dragHoverCell?.Tag is DateTime day)
        {
            var newDeadline = day.ToString("yyyy-MM-dd");
            if (!string.Equals(_dragItem.Deadline, newDeadline, StringComparison.Ordinal))
            {
                _dragItem.Deadline = newDeadline;
                _dragItem.UpdatedAt = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds();
                _vm?.MarkDirty();
                _vm?.SaveCurrentBoard();
                Render();
            }
        }

        if (_dragSourceChip != null) _dragSourceChip.Opacity = 1.0;
        if (_dragGhost != null) this.FindControl<Canvas>("DragOverlay")?.Children.Remove(_dragGhost);
        SetCellHighlight(_dragHoverCell, false);
        _dragging = false;
        _dragItem = null;
        _dragSourceChip = null;
        _dragGhost = null;
        _dragHoverCell = null;
        return Task.CompletedTask;
    }

    private void OnSwayTick(object? sender, EventArgs e)
    {
        if (_dragGhost == null) return;
        _swayAngle += (_swayTarget - _swayAngle) * 0.25;
        _swayTarget *= 0.82;
        _dragGhost.RenderTransform = new RotateTransform(_swayAngle);
    }

    private static Border? FindDayCellAt(Grid host, Point pos)
    {
        foreach (var child in host.Children)
        {
            if (child is not Border b || b.Tag is not DateTime) continue;
            var tl = b.TranslatePoint(new Point(0, 0), host);
            if (tl == null) continue;
            var bounds = new Rect(tl.Value, b.Bounds.Size);
            if (bounds.Contains(pos)) return b;
        }
        return null;
    }

    private void SetCellHighlight(Border? cell, bool on)
    {
        if (cell == null) return;
        if (on)
        {
            cell.BorderBrush = GetBrush("AppAccent");
            cell.BorderThickness = new Thickness(2);
        }
        else
        {
            cell.BorderBrush = GetBrush("AppBorderSoft");
            cell.BorderThickness = new Thickness(1);
            // restore today background
            if (cell.Tag is DateTime d && d.Date == DateTime.Today)
                cell.Background = GetTodayBrush();
            else
                cell.Background = GetBrush("AppPanel2");
        }
    }

    private static Dictionary<DateTime, List<CardItem>> GroupByDeadline(Board board)
    {
        var dict = new Dictionary<DateTime, List<CardItem>>();
        foreach (var item in board.Items)
        {
            if (item.Hidden == true) continue;
            if (string.IsNullOrWhiteSpace(item.Deadline)) continue;
            if (!DeadlineFmt.TryParse(item.Deadline, out var d)) continue;
            var key = d.Date;
            if (!dict.TryGetValue(key, out var list)) { list = new List<CardItem>(); dict[key] = list; }
            list.Add(item);
        }
        return dict;
    }

    private static DateTime StartOfWeek(DateTime dt)
    {
        var diff = (7 + (int)dt.DayOfWeek - (int)DayOfWeek.Monday) % 7;
        return dt.AddDays(-diff).Date;
    }

    private void OnPrev(object? sender, RoutedEventArgs e) { _anchor = _weekMode ? _anchor.AddDays(-7) : _anchor.AddMonths(-1); Render(); }
    private void OnNext(object? sender, RoutedEventArgs e) { _anchor = _weekMode ? _anchor.AddDays(7) : _anchor.AddMonths(1); Render(); }
    private void OnToday(object? sender, RoutedEventArgs e) { _anchor = DateTime.Today; Render(); }
    private void OnWeek(object? sender, RoutedEventArgs e) { _weekMode = true; Render(); }
    private void OnMonth(object? sender, RoutedEventArgs e) { _weekMode = false; Render(); }

    private static IBrush GetTodayBrush()
    {
        if (Application.Current?.Resources.TryGetValue("AppAccent", out var v) == true && v is ISolidColorBrush sb)
            return new SolidColorBrush(Color.FromArgb(0x28, sb.Color.R, sb.Color.G, sb.Color.B));
        return new SolidColorBrush(Color.FromArgb(0x28, 0x4c, 0x8d, 0xff));
    }

    private static IBrush GetBrush(string key)
    {
        if (Application.Current?.Resources.TryGetValue(key, out var v) == true && v is IBrush b)
            return b;
        return Brushes.Transparent;
    }
}
