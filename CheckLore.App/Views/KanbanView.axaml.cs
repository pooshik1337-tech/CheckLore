using System;
using System.Collections.Generic;
using System.Linq;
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
        AttachedToVisualTree += (_, _) => Render();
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

        var body = new StackPanel { Spacing = 8, Margin = new Thickness(8) };
        if (items.Count == 0)
        {
            body.Children.Add(new TextBlock
            {
                Text = "Пусто",
                FontSize = 12,
                Foreground = GetBrush("AppTextFaint"),
                Margin = new Thickness(4, 8),
            });
        }
        else
        {
            foreach (var item in items)
                body.Children.Add(BuildCard(board, item));
        }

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
            Child = new Grid
            {
                RowDefinitions = RowDefinitions.Parse("Auto,*"),
                Children =
                {
                    header,
                    new ScrollViewer
                    {
                        [Grid.RowProperty] = 1,
                        VerticalScrollBarVisibility = Avalonia.Controls.Primitives.ScrollBarVisibility.Auto,
                        Content = body,
                        MaxHeight = 700,
                    }
                }
            }
        };
    }

    private Control BuildCard(Board board, CardItem item)
    {
        var title = string.IsNullOrWhiteSpace(item.Title) ? "Заметка" : item.Title!;
        var card = new Border
        {
            Background = GetBrush("AppPanel3"),
            BorderBrush = GetBrush("AppBorderSoft"),
            BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(3),
            Padding = new Thickness(10, 8),
            Cursor = new Cursor(StandardCursorType.Hand),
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
        var del = new MenuItem { Header = "Удалить" };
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

    private static IBrush GetBrush(string key)
    {
        if (Application.Current?.Resources.TryGetValue(key, out var v) == true && v is IBrush b)
            return b;
        return Brushes.Transparent;
    }
}
