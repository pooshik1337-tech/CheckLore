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
using Avalonia.Threading;
using Avalonia.VisualTree;
using CheckLore.App.Services;
using CheckLore.Core.Constants;
using CheckLore.App.ViewModels;
using CheckLore.Core.Models;

namespace CheckLore.App.Views;

public partial class KanbanView : UserControl
{
    private static readonly (string Id, string Color)[] BaseStatuses =
    {
        ("todo", "#6b7280"),
        ("in_progress", "#3b82f6"),
        ("done", "#16a34a"),
        ("cancelled", "#b91c1c"),
    };

    private MainWindowViewModel? _vm;
    private readonly Action _locHandler;

    // custom drag (как в чек-листе): призрак + подсветка колонки
    private bool _dragging;
    private string? _dragCardId;
    private string? _dragFromStatus;
    private Border? _dragSourceCard;
    private Border? _dragGhost;
    private Point _dragGrabOffset;
    private Point _dragPressPos;
    private Point _dragLastPos;
    private Border? _dragHoverColumn;
    private readonly DispatcherTimer _swayTimer = new() { Interval = TimeSpan.FromMilliseconds(16) };
    private double _swayAngle, _swayTarget;

    public KanbanView()
    {
        InitializeComponent();
        _locHandler = () => Avalonia.Threading.Dispatcher.UIThread.Post(Render);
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
            Render();
            var outer = this.FindControl<ScrollViewer>("OuterScroll");
            if (outer != null)
            {
                outer.RemoveHandler(InputElement.PointerWheelChangedEvent, OnOuterWheel);
                outer.AddHandler(InputElement.PointerWheelChangedEvent, OnOuterWheel, RoutingStrategies.Tunnel);
            }
        };
        DetachedFromVisualTree += (_, _) => Loc.LanguageChanged -= _locHandler;
    }



    private Task OpenItemAsync(CardItem item)
    {
        if (TopLevel.GetTopLevel(this) is MainWindow mw)
            return mw.OpenBoardItemAsync(item);
        return Task.CompletedTask;
    }

    private void OnOuterWheel(object? sender, PointerWheelEventArgs e)
    {
        var outer = this.FindControl<ScrollViewer>("OuterScroll");
        if (outer == null) return;

        // Shift+колесо или горизонтальный жест — прокрутка канбана по горизонтали
        if (e.KeyModifiers.HasFlag(KeyModifiers.Shift) || Math.Abs(e.Delta.X) > Math.Abs(e.Delta.Y))
        {
            var dx = Math.Abs(e.Delta.X) > Math.Abs(e.Delta.Y) ? e.Delta.X : e.Delta.Y;
            outer.Offset = new Vector(outer.Offset.X - dx * 50, outer.Offset.Y);
            e.Handled = true;
            return;
        }

        // Вертикальное колесо — прокручиваем колонку под курсором
        if (Math.Abs(e.Delta.Y) < 0.01) return;
        var host = this.FindControl<StackPanel>("ColumnsHost");
        if (host == null) return;
        var pos = e.GetPosition(host);
        foreach (var child in host.Children)
        {
            if (child is not Control col) continue;
            var topLeft = col.TranslatePoint(new Point(0, 0), host);
            if (topLeft == null) continue;
            var bounds = new Rect(topLeft.Value, col.Bounds.Size);
            if (!bounds.Contains(pos)) continue;
            var sv = FindDescendantScrollViewer(col);
            if (sv != null)
            {
                sv.Offset = new Vector(sv.Offset.X, sv.Offset.Y - e.Delta.Y * 40);
                e.Handled = true;
            }
            return;
        }

        // Курсор вне колонок — горизонтальная прокрутка вертикальным колесом
        outer.Offset = new Vector(outer.Offset.X - e.Delta.Y * 50, outer.Offset.Y);
        e.Handled = true;
    }

    private static ScrollViewer? FindDescendantScrollViewer(Control root)
    {
        if (root is ScrollViewer sv) return sv;
        if (root is Panel p)
            foreach (var c in p.Children.OfType<Control>())
                if (FindDescendantScrollViewer(c) is { } found) return found;
        if (root is Decorator d && d.Child is Control dc)
            return FindDescendantScrollViewer(dc);
        if (root is ContentControl cc && cc.Content is Control ccc)
            return FindDescendantScrollViewer(ccc);
        return null;
    }

    private void OnVmPropertyChanged(object? sender, System.ComponentModel.PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(MainWindowViewModel.CurrentBoard))
            Render();
    }

    public void Render()
    {
        var host = this.FindControl<StackPanel>("ColumnsHost");
        var empty = this.FindControl<TextBlock>("EmptyText");
        if (host == null) return;
        host.Children.Clear();

        var board = _vm?.CurrentBoard;
        if (board == null)
        {
            if (empty != null) empty.IsVisible = true;
            return;
        }
        if (empty != null) empty.IsVisible = false;

        var statuses = GetAllStatuses(board);
        foreach (var st in statuses)
        {
            var items = board.Items
                .Where(i => i.Type == "note" && i.Hidden != true && (i.Status ?? StatusConstants.Todo) == st.Id)
                .OrderByDescending(i => i.UpdatedAt ?? i.CreatedAt ?? 0)
                .ToList();
            host.Children.Add(BuildColumn(board, st, items));
        }
    }

    private static List<StatusDefinition> GetAllStatuses(Board board)
    {
        var list = BaseStatuses
            .Select(s => new StatusDefinition
            {
                Id = s.Id,
                Label = Loc.StatusTitle(s.Id),
                Title = Loc.StatusTitle(s.Id),
                Color = s.Color,
            })
            .ToList();
        if (board.Statuses != null)
        {
            foreach (var s in board.Statuses)
            {
                if (s == null || string.IsNullOrWhiteSpace(s.Id)) continue;
                if (list.Any(b => b.Id == s.Id)) continue;
                list.Add(new StatusDefinition
                {
                    Id = s.Id,
                    Label = s.Label ?? s.Title ?? s.Id,
                    Title = s.Title ?? s.Label ?? s.Id,
                    Color = s.Color ?? StatusConstants.TodoColor,
                });
            }
        }
        return list;
    }

    private Control BuildColumn(Board board, StatusDefinition st, List<CardItem> items)
    {
        var color = CssColor.Parse(st.Color, Color.FromRgb(0x6b, 0x72, 0x80));

        var header = new Border
        {
            Padding = new Thickness(10, 8),
            BorderBrush = new SolidColorBrush(color),
            BorderThickness = new Thickness(0, 0, 0, 2),
            Child = new Grid
            {
                ColumnDefinitions = ColumnDefinitions.Parse("*,Auto,Auto"),
                Children =
                {
                    new TextBlock
                    {
                        Text = st.Title ?? st.Label ?? st.Id,
                        FontSize = 13,
                        FontWeight = FontWeight.SemiBold,
                        Foreground = new SolidColorBrush(color),
                        VerticalAlignment = VerticalAlignment.Center,
                    },
                    new Border
                    {
                        [Grid.ColumnProperty] = 1,
                        Background = GetBrush("AppPanel3"),
                        CornerRadius = new CornerRadius(10),
                        Padding = new Thickness(7, 1),
                        Child = new TextBlock
                        {
                            Text = items.Count.ToString(),
                            FontSize = 11,
                            Foreground = GetBrush("AppTextDim"),
                        }
                    },
                    BuildAddButton(st.Id)
                }
            }
        };

        var body = new StackPanel { Spacing = 8, Margin = new Thickness(8), MinHeight = 40, Tag = st.Id };
        if (items.Count == 0)
        {
            body.Children.Add(new TextBlock
            {
                Text = Loc.T("kanban_empty"),
                FontSize = 12,
                Foreground = GetBrush("AppTextFaint"),
                Margin = new Thickness(4, 8),
                IsHitTestVisible = false,
                Tag = "placeholder",
            });
        }
        else
        {
            foreach (var item in items)
                body.Children.Add(BuildCard(board, item));
        }

        var dropTarget = new Border
        {
            [Grid.RowProperty] = 1,
            Background = Brushes.Transparent,
            Child = new ScrollViewer
            {
                VerticalScrollBarVisibility = Avalonia.Controls.Primitives.ScrollBarVisibility.Auto,
                Content = body,
            },
            Tag = st.Id
        };
        dropTarget.ContextRequested += (_, e) =>
        {
            if (e.Handled) return;
            e.Handled = true;
            ShowColumnMenu(dropTarget, st.Id);
        };

        return new Border
        {
            Width = 300,
            Background = GetBrush("AppPanel2"),
            BorderBrush = GetBrush("AppBorderSoft"),
            BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(4),
            ClipToBounds = true,
            VerticalAlignment = VerticalAlignment.Stretch,
            Tag = st.Id,
            Name = "KanbanCol",
            Child = new Grid
            {
                RowDefinitions = RowDefinitions.Parse("Auto,*"),
                Children = { header, dropTarget }
            }
        };
    }

    private Button BuildAddButton(string statusId)
    {
        var btn = new Button
        {
            [Grid.ColumnProperty] = 2,
            Content = "+",
            Width = 24,
            Height = 24,
            MinWidth = 24,
            MinHeight = 24,
            Padding = new Thickness(0),
            Margin = new Thickness(6, 0, 0, 0),
            FontSize = 16,
            FontWeight = FontWeight.SemiBold,
            HorizontalContentAlignment = HorizontalAlignment.Center,
            VerticalContentAlignment = VerticalAlignment.Center,
            Background = Brushes.Transparent,
            BorderThickness = new Thickness(0),
            Foreground = GetBrush("AppTextDim"),
            Cursor = new Cursor(StandardCursorType.Hand),
            VerticalAlignment = VerticalAlignment.Center,
        };
        ToolTip.SetTip(btn, Loc.T("kanban_add_card"));
        btn.Click += (_, _) => _ = AddCardToColumnAsync(statusId);
        return btn;
    }

    private async Task AddCardToColumnAsync(string statusId)
    {
        if (TopLevel.GetTopLevel(this) is not MainWindow mw) return;
        var canvas = mw.FindCanvas();
        if (canvas == null) return;

        var item = canvas.CreateNoteOnBoard(statusId, openEditor: false, pendingPlacement: true);
        Render();
        if (item != null) await mw.EditBoardItemAsync(item);
        Render();
    }

    private Control BuildCard(Board board, CardItem item)
    {
        var title = string.IsNullOrWhiteSpace(item.Title) ? Loc.T("type_note") : item.Title!;
        var card = new Border
        {
            Background = GetBrush("AppPanel3"),
            BorderBrush = GetBrush("AppBorderSoft"),
            BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(3),
            Padding = new Thickness(10, 8),
            Cursor = new Cursor(StandardCursorType.SizeAll),
            Tag = item.Id,
            RenderTransform = new TranslateTransform(),
            Child = new StackPanel
            {
                Spacing = 4,
                Children =
                {
                    new TextBlock
                    {
                        Text = title,
                        FontSize = 13,
                        FontWeight = FontWeight.SemiBold,
                        Foreground = GetBrush("AppText"),
                        TextWrapping = TextWrapping.Wrap,
                    },
                }
            }
        };

        if (card.Child is StackPanel sp)
        {
            if (!string.IsNullOrWhiteSpace(item.Tag))
                sp.Children.Add(new TextBlock { Text = item.Tag, FontSize = 10, Foreground = GetBrush("AppTextDim") });
            if (!string.IsNullOrWhiteSpace(item.Deadline))
                sp.Children.Add(new TextBlock { Text = Loc.F("deadline_prefix", DeadlineFmt.ToDisplay(item.Deadline) ?? item.Deadline), FontSize = 10, Foreground = GetBrush("AppTextFaint") });
            if (!string.IsNullOrWhiteSpace(item.Content))
            {
                var preview = item.Content!.Length > 120 ? item.Content.Substring(0, 120) + "…" : item.Content;
                sp.Children.Add(new TextBlock
                {
                    Text = preview,
                    FontSize = 11,
                    Foreground = GetBrush("AppTextDim"),
                    TextWrapping = TextWrapping.Wrap,
                    MaxLines = 3,
                });
            }
        }

        card.ContextRequested += (_, e) =>
        {
            e.Handled = true;
            if (_dragging) return;
            ShowCardMenu(card, board, item);
        };

        var statusId = item.Status ?? StatusConstants.Todo;
        card.AddHandler(InputElement.PointerPressedEvent, (_, e) =>
        {
            if (e is not PointerPressedEventArgs pe) return;
            if (!pe.GetCurrentPoint(card).Properties.IsLeftButtonPressed) return;
            if (pe.ClickCount >= 2)
            {
                pe.Handled = true;
                _ = OpenItemAsync(item);
                return;
            }
            StartCardDrag(card, item, statusId, pe);
        }, RoutingStrategies.Tunnel, handledEventsToo: true);
        card.AddHandler(InputElement.PointerMovedEvent, (_, e) => { if (e is PointerEventArgs pe) MoveCardDrag(pe); }, RoutingStrategies.Tunnel | RoutingStrategies.Bubble, handledEventsToo: true);
        card.AddHandler(InputElement.PointerReleasedEvent, (_, e) => { if (e is PointerReleasedEventArgs re) EndCardDrag(re); }, RoutingStrategies.Tunnel | RoutingStrategies.Bubble, handledEventsToo: true);
        card.AddHandler(InputElement.PointerCaptureLostEvent, (_, _) => { if (_dragCardId == item.Id) CancelCardDrag(); }, RoutingStrategies.Bubble, handledEventsToo: true);

        return card;
    }

    private void ShowColumnMenu(Control anchor, string statusId)
    {
        var menu = new ContextMenu();
        var add = new MenuItem { Header = Loc.T("kanban_add_card") };
        add.Click += (_, _) => _ = AddCardToColumnAsync(statusId);
        menu.Items.Add(add);
        menu.Open(anchor);
    }

    private void ShowCardMenu(Control anchor, Board board, CardItem item)
    {
        var menu = new ContextMenu();
        var statuses = GetAllStatuses(board);
        foreach (var st in statuses)
        {
            var mi = new MenuItem
            {
                Header = (st.Id == (item.Status ?? StatusConstants.Todo) ? "✓ " : "   ") + (st.Title ?? st.Label ?? st.Id),
            };
            var statusId = st.Id;
            mi.Click += (_, _) =>
            {
                item.Status = statusId;
                item.UpdatedAt = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds();
                _vm?.MarkDirty();
                _vm?.SaveCurrentBoard(showStatus: false);
                Render();
            };
            menu.Items.Add(mi);
        }
        menu.Items.Add(new Separator());
        var del = new MenuItem { Header = Loc.T("ctx_delete") };
        del.Click += (_, _) =>
        {
            board.Items.Remove(item);
            board.Links.RemoveAll(l => l.From == item.Id || l.To == item.Id);
            _vm?.MarkDirty();
            _vm?.SaveCurrentBoard(showStatus: false);
            Render();
        };
        menu.Items.Add(del);
        menu.Open(anchor);
    }

    private Canvas? Overlay => this.FindControl<Canvas>("DragOverlay");

    private void StartCardDrag(Border card, CardItem item, string fromStatus, PointerPressedEventArgs e)
    {
        if (_dragging) CancelCardDrag();
        var overlay = Overlay;
        if (overlay == null) return;

        _dragCardId = item.Id;
        _dragFromStatus = item.Status ?? StatusConstants.Todo;
        _dragSourceCard = card;
        _dragging = false;
        try { e.Pointer.Capture(card); } catch { }

        var cursor = e.GetPosition(overlay);
        _dragPressPos = cursor;
        _dragLastPos = cursor;

        // призрак (компактный, с якорем захвата — как в чек-листе)
        var ghostW = Math.Min(Math.Max(180, card.Bounds.Width > 0 ? card.Bounds.Width : 240), 300);
        var grabInCard = e.GetPosition(card);
        _dragGrabOffset = new Point(
            Math.Clamp(grabInCard.X, 0, Math.Max(ghostW - 1, 1)),
            Math.Clamp(grabInCard.Y, 0, Math.Max(card.Bounds.Height - 1, 1)));

        var title = string.IsNullOrWhiteSpace(item.Title) ? Loc.T("type_note") : item.Title!;
        _dragGhost = new Border
        {
            Width = ghostW,
            Padding = new Thickness(10, 8),
            CornerRadius = new CornerRadius(4),
            BorderThickness = new Thickness(1),
            Background = GetBrush("AppPanel2"),
            BorderBrush = GetBrush("AppAccent"),
            Opacity = 0.96,
            IsHitTestVisible = false,
            BoxShadow = new BoxShadows(new BoxShadow { Blur = 18, OffsetY = 8, Color = Color.FromArgb(0x77, 0, 0, 0) }),
            RenderTransform = new TransformGroup { Children = { new RotateTransform(), new ScaleTransform(1, 1) } },
            Child = new TextBlock { Text = title, Foreground = GetBrush("AppText"), FontSize = 13, FontWeight = FontWeight.SemiBold, TextWrapping = TextWrapping.Wrap }
        };
        Canvas.SetLeft(_dragGhost, cursor.X - _dragGrabOffset.X);
        Canvas.SetTop(_dragGhost, cursor.Y - _dragGrabOffset.Y);
        overlay.Children.Add(_dragGhost);

        _swayAngle = 0; _swayTarget = 0;
        _swayTimer.Tick -= OnSwayTick;
        _swayTimer.Tick += OnSwayTick;
    }

    private void MoveCardDrag(PointerEventArgs e)
    {
        if (_dragCardId == null || _dragGhost == null) return;
        var overlay = Overlay;
        if (overlay == null) return;
        var pos = e.GetPosition(overlay);

        if (!_dragging)
        {
            if (Math.Abs(pos.X - _dragPressPos.X) < 5 && Math.Abs(pos.Y - _dragPressPos.Y) < 5) return;
            _dragging = true;
            if (_dragSourceCard != null) _dragSourceCard.Opacity = 0.25;
            if (!_swayTimer.IsEnabled) _swayTimer.Start();
        }

        Canvas.SetLeft(_dragGhost, pos.X - _dragGrabOffset.X);
        Canvas.SetTop(_dragGhost, pos.Y - _dragGrabOffset.Y);

        var vx = pos.X - _dragLastPos.X;
        _dragLastPos = pos;
        _swayTarget = Math.Clamp(_swayTarget + vx * 0.35, -8, 8);

        HighlightColumn(FindColumnAt(pos)?.Tag as string);
        e.Handled = true;
    }

    private void EndCardDrag(PointerReleasedEventArgs e)
    {
        if (_dragCardId == null) return;
        try { e.Pointer.Capture(null); } catch { }

        var host = this.FindControl<StackPanel>("ColumnsHost");
        var overlay = Overlay;
        string? targetStatus = _dragHoverColumn?.Tag as string;

        if (_dragging && string.IsNullOrEmpty(targetStatus))
        {
            // по X относительно самой KanbanView (координата стабильна)
            try
            {
                var pView = e.GetPosition(this);
                if (host != null)
                {
                    Border? best = null; double bestScore = double.MaxValue;
                    foreach (var child in host.Children.OfType<Border>())
                    {
                        var tl = child.TranslatePoint(new Point(0, 0), this);
                        if (tl == null) continue;
                        var left = tl.Value.X;
                        var right = left + child.Bounds.Width;
                        // попадание по X — приоритет
                        if (pView.X >= left && pView.X <= right) { best = child; break; }
                        var cx = left + child.Bounds.Width / 2;
                        var dx = Math.Abs(pView.X - cx);
                        if (dx < bestScore) { bestScore = dx; best = child; }
                    }
                    if (best != null) targetStatus = best.Tag as string;
                }
            }
            catch { }
        }
        if (_dragging && string.IsNullOrEmpty(targetStatus) && host != null)
        {
            try
            {
                var pHost = e.GetPosition(host);
                Border? best = null; double bestDx = double.MaxValue;
                foreach (var child in host.Children.OfType<Border>())
                {
                    var tl = child.TranslatePoint(new Point(0, 0), host);
                    if (tl == null) continue;
                    var cx = tl.Value.X + child.Bounds.Width / 2;
                    var dx = Math.Abs(pHost.X - cx);
                    if (dx < bestDx) { bestDx = dx; best = child; }
                }
                if (best != null) targetStatus = best.Tag as string;
            }
            catch { }
        }
        if (_dragging && string.IsNullOrEmpty(targetStatus) && overlay != null)
            targetStatus = FindColumnAt(e.GetPosition(overlay))?.Tag as string;

        var cardId = _dragCardId;
        var wasDragging = _dragging;

        CancelCardDragVisuals();

        if (wasDragging)
        {
            var board = _vm?.CurrentBoard;
            var item = board?.Items.FirstOrDefault(i => i.Id == cardId);
            if (item != null && !string.IsNullOrEmpty(targetStatus))
            {
                var cur = item.Status ?? StatusConstants.Todo;
                if (cur != targetStatus)
                {
                    item.Status = targetStatus;
                    item.UpdatedAt = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds();
                    _vm?.MarkDirty();
                    _vm?.SaveCurrentBoard(showStatus: false);
                    if (_vm != null) _vm.StatusText = Loc.F("kanban_moved", Loc.StatusTitle(targetStatus));
                }
                else if (_vm != null) _vm.StatusText = "";
            }
            else if (_vm != null && wasDragging)
            {
                _vm.StatusText = Loc.T("kanban_drop_hint");
            }
            Render();
        }
        e.Handled = wasDragging;
    }

    private void CancelCardDrag()
    {
        CancelCardDragVisuals();
    }

    private void CancelCardDragVisuals()
    {
        _swayTimer.Stop();
        _swayTimer.Tick -= OnSwayTick;
        if (_dragGhost != null) { Overlay?.Children.Remove(_dragGhost); _dragGhost = null; }
        if (_dragSourceCard != null) _dragSourceCard.Opacity = 1;
        HighlightColumn(null);
        _dragging = false; _dragCardId = null; _dragFromStatus = null; _dragSourceCard = null; _dragHoverColumn = null;
    }

    private void OnSwayTick(object? sender, EventArgs e)
    {
        _swayAngle += (_swayTarget - _swayAngle) * 0.18;
        _swayTarget *= 0.86;
        if (_dragGhost?.RenderTransform is TransformGroup tg && tg.Children.Count > 0 && tg.Children[0] is RotateTransform rt)
            rt.Angle = _swayAngle;
    }

    private Border? FindColumnAt(Point posInOverlay)
    {
        var host = this.FindControl<StackPanel>("ColumnsHost");
        var overlay = Overlay;
        if (host == null || overlay == null) return null;

        var posInThis = overlay.TranslatePoint(posInOverlay, this) ?? posInOverlay;
        foreach (var child in host.Children.OfType<Border>())
        {
            var local = this.TranslatePoint(posInThis, child);
            if (local == null) continue;
            if (new Rect(child.Bounds.Size).Contains(local.Value)) return child;
        }

        foreach (var child in host.Children.OfType<Border>())
        {
            var local = overlay.TranslatePoint(posInOverlay, child);
            if (local == null) continue;
            if (new Rect(child.Bounds.Size).Contains(local.Value)) return child;
        }

        // надёжный fallback: по горизонтальной позиции в хосте колонок
        var posInHost = overlay.TranslatePoint(posInOverlay, host) ?? this.TranslatePoint(posInThis, host);
        if (posInHost != null)
        {
            Border? best = null;
            var bestDist = double.MaxValue;
            foreach (var child in host.Children.OfType<Border>())
            {
                var tl = child.TranslatePoint(new Point(0, 0), host);
                if (tl == null) continue;
                var cx = tl.Value.X + child.Bounds.Width / 2;
                var dx = Math.Abs(posInHost.Value.X - cx);
                if (dx < bestDist) { bestDist = dx; best = child; }
            }
            if (best != null && bestDist < best.Bounds.Width * 1.5) return best;
        }
        return null;
    }

    private void HighlightColumn(string? statusId)
    {
        var host = this.FindControl<StackPanel>("ColumnsHost");
        if (host == null) return;
        foreach (var child in host.Children.OfType<Border>())
        {
            var isTarget = statusId != null && child.Tag as string == statusId;
            child.BorderBrush = isTarget ? GetBrush("AppAccent") : GetBrush("AppBorderSoft");
            child.Background = isTarget ? new SolidColorBrush(Color.FromArgb(0x18, 0x4c, 0x8d, 0xff)) : GetBrush("AppPanel2");
        }
        _dragHoverColumn = statusId != null ? host.Children.OfType<Border>().FirstOrDefault(b => b.Tag as string == statusId) : null;
    }

    private static IBrush GetBrush(string key)
    {
        if (Application.Current?.Resources.TryGetValue(key, out var v) == true && v is IBrush b)
            return b;
        return Brushes.Transparent;
    }
}


