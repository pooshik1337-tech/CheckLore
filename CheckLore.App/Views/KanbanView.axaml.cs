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
using CheckLore.App.Services;
using CheckLore.App.ViewModels;
using CheckLore.Core.Models;

namespace CheckLore.App.Views;

public partial class KanbanView : UserControl
{
    private static readonly StatusDefinition[] BaseStatuses =
    {
        new() { Id = "todo",        Label = "TODO",      Title = "К выполнению", Color = "#6b7280" },
        new() { Id = "in_progress", Label = "В работе",  Title = "В работе",     Color = "#3b82f6" },
        new() { Id = "done",        Label = "Готово",    Title = "Готово",       Color = "#16a34a" },
        new() { Id = "cancelled",   Label = "Отменено",  Title = "Отменено",     Color = "#b91c1c" },
    };

    private MainWindowViewModel? _vm;

    public KanbanView()
    {
        InitializeComponent();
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
            Render();
            var outer = this.FindControl<ScrollViewer>("OuterScroll");
            if (outer != null)
            {
                outer.RemoveHandler(InputElement.PointerWheelChangedEvent, OnOuterWheel);
                outer.AddHandler(InputElement.PointerWheelChangedEvent, OnOuterWheel, RoutingStrategies.Tunnel);
            }
        };
    }

    private void OnOuterWheel(object? sender, PointerWheelEventArgs e)
    {
        // Вертикальное колесо — прокручиваем колонку под курсором (внешний скролл только горизонтальный)
        if (Math.Abs(e.Delta.Y) <= Math.Abs(e.Delta.X)) return;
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
            break;
        }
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
                .Where(i => i.Type == "note" && i.Hidden != true && (i.Status ?? "todo") == st.Id)
                .OrderByDescending(i => i.UpdatedAt ?? i.CreatedAt ?? 0)
                .ToList();
            host.Children.Add(BuildColumn(board, st, items));
        }
    }

    private static List<StatusDefinition> GetAllStatuses(Board board)
    {
        var list = BaseStatuses.ToList();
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
                    Color = s.Color ?? "#6b7280",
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
                ColumnDefinitions = ColumnDefinitions.Parse("*,Auto"),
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
                    }
                }
            }
        };

        var body = new StackPanel { Spacing = 8, Margin = new Thickness(8), MinHeight = 40, Tag = st.Id };
        if (items.Count == 0)
        {
            body.Children.Add(new TextBlock
            {
                Text = Loc.T("kanban_empty") == "kanban_empty" ? "Пусто" : Loc.T("kanban_empty"),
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
                MaxHeight = 700,
            },
            Tag = st.Id
        };
        DragDrop.SetAllowDrop(dropTarget, true);
        dropTarget.AddHandler(DragDrop.DragOverEvent, OnColumnDragOver);
        dropTarget.AddHandler(DragDrop.DropEvent, OnColumnDrop);
        dropTarget.AddHandler(DragDrop.DragLeaveEvent, OnColumnDragLeave);

        return new Border
        {
            Width = 300,
            Background = GetBrush("AppPanel2"),
            BorderBrush = GetBrush("AppBorderSoft"),
            BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(4),
            ClipToBounds = true,
            VerticalAlignment = VerticalAlignment.Top,
            MaxHeight = 2000,
            Tag = st.Id,
            Child = new Grid
            {
                RowDefinitions = RowDefinitions.Parse("Auto,*"),
                Children = { header, dropTarget }
            }
        };
    }

    private const string CardDragFormat = "checklore-kanban-card";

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
            Cursor = new Cursor(StandardCursorType.Hand),
            Tag = item.Id,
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
                sp.Children.Add(new TextBlock { Text = "до " + item.Deadline, FontSize = 10, Foreground = GetBrush("AppTextFaint") });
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
            ShowCardMenu(card, board, item);
        };

        Point? pressPos = null;
        PointerPressedEventArgs? pressArgs = null;
        card.PointerPressed += (_, e) =>
        {
            if (e.GetCurrentPoint(card).Properties.IsLeftButtonPressed)
            {
                pressPos = e.GetPosition(card);
                pressArgs = e;
            }
        };
        card.PointerMoved += async (_, e) =>
        {
            if (pressPos == null || pressArgs == null) return;
            if (!e.GetCurrentPoint(card).Properties.IsLeftButtonPressed) { pressPos = null; pressArgs = null; return; }
            var pos = e.GetPosition(card);
            if (Math.Abs(pos.X - pressPos.Value.X) < 4 && Math.Abs(pos.Y - pressPos.Value.Y) < 4) return;
            var trigger = pressArgs;
            pressPos = null; pressArgs = null;
            var dt = new DataTransfer();
            dt.Add(DataTransferItem.CreateText(CardDragFormat + ":" + item.Id));
            try { await DragDrop.DoDragDropAsync(trigger, dt, DragDropEffects.Move); } catch { }
        };
        card.PointerReleased += (_, _) => { pressPos = null; pressArgs = null; };

        return card;
    }

    private void ShowCardMenu(Control anchor, Board board, CardItem item)
    {
        var menu = new ContextMenu();
        var statuses = GetAllStatuses(board);
        foreach (var st in statuses)
        {
            var mi = new MenuItem
            {
                Header = (st.Id == (item.Status ?? "todo") ? "✓ " : "   ") + (st.Title ?? st.Label ?? st.Id),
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

    private string? GetDraggedCardId(DragEventArgs e)
    {
        try
        {
            var text = e.DataTransfer.TryGetText();
            if (text != null && text.StartsWith(CardDragFormat + ":", StringComparison.Ordinal))
                return text[(CardDragFormat.Length + 1)..];
        }
        catch { }
        return null;
    }

    private void OnColumnDragOver(object? sender, DragEventArgs e)
    {
        if (GetDraggedCardId(e) == null) { e.DragEffects = DragDropEffects.None; return; }
        e.DragEffects = DragDropEffects.Move;
        if (sender is Border b)
            b.BorderBrush = new SolidColorBrush(Color.Parse("#4c8dff"));
        e.Handled = true;
    }

    private void OnColumnDragLeave(object? sender, DragEventArgs e)
    {
        if (sender is Border b)
            b.BorderBrush = Brushes.Transparent;
    }

    private void OnColumnDrop(object? sender, DragEventArgs e)
    {
        if (sender is Border b) b.BorderBrush = Brushes.Transparent;
        var cardId = GetDraggedCardId(e);
        var statusId = (sender as Control)?.Tag as string;
        if (string.IsNullOrEmpty(cardId) || string.IsNullOrEmpty(statusId)) return;
        var board = _vm?.CurrentBoard;
        if (board == null) return;
        var item = board.Items.FirstOrDefault(i => i.Id == cardId);
        if (item == null) return;
        if ((item.Status ?? "todo") == statusId) return;
        item.Status = statusId;
        item.UpdatedAt = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds();
        _vm?.MarkDirty();
        _vm?.SaveCurrentBoard(showStatus: false);
        Render();
        e.Handled = true;
    }

    private static IBrush GetBrush(string key)
    {
        if (Application.Current?.Resources.TryGetValue(key, out var v) == true && v is IBrush b)
            return b;
        return Brushes.Transparent;
    }
}
