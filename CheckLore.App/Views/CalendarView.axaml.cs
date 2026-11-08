using System;
using System.Collections.Generic;
using System.Globalization;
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

public partial class CalendarView : UserControl
{
    private MainWindowViewModel? _vm;
    private DateTime _anchor = DateTime.Today;
    private bool _weekMode;

    public CalendarView()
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
        AttachedToVisualTree += (_, _) => { ApplyLocalization(); Render(); };
        Loc.LanguageChanged += () => Avalonia.Threading.Dispatcher.UIThread.Post(() => { ApplyLocalization(); Render(); });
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

        string[] names = Loc.CurrentLanguage == "en"
            ? new[] { "Mon", "Tue", "Wed", "Thu", "Fri", "Sat", "Sun" }
            : new[] { "Пн", "Вт", "Ср", "Чт", "Пт", "Сб", "Вс" };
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
            host.Children.Add(BuildDayCell(day, day.Month == _anchor.Month, byDate, col, row));
        }
    }

    private void RenderWeek(Grid host, Board board, TextBlock? period)
    {
        var start = StartOfWeek(_anchor);
        var end = start.AddDays(6);
        if (period != null)
            period.Text = $"{start:dd MMM} — {end:dd MMM yyyy}";

        for (var c = 0; c < 7; c++) host.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star), MinWidth = 150 });
        host.RowDefinitions.Add(new RowDefinition(GridLength.Auto));
        host.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star), MinHeight = 300 });

        string[] names = Loc.CurrentLanguage == "en"
            ? new[] { "Mon", "Tue", "Wed", "Thu", "Fri", "Sat", "Sun" }
            : new[] { "Пн", "Вт", "Ср", "Чт", "Пт", "Сб", "Вс" };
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
            host.Children.Add(BuildDayCell(day, true, byDate, c, 1, showDate: false));
        }
    }

    private Control BuildDayCell(DateTime day, bool inMonth, Dictionary<DateTime, List<CardItem>> byDate,
        int col, int row, bool showDate = true)
    {
        var stack = new StackPanel { Spacing = 4, Margin = new Thickness(4) };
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
            foreach (var item in items.Take(6))
            {
                stack.Children.Add(new Border
                {
                    Background = GetBrush("AppPanel3"),
                    BorderBrush = GetBrush("AppBorderSoft"),
                    BorderThickness = new Thickness(1),
                    CornerRadius = new CornerRadius(2),
                    Padding = new Thickness(6, 3),
                    Child = new TextBlock
                    {
                        Text = string.IsNullOrWhiteSpace(item.Title) ? "Заметка" : item.Title,
                        FontSize = 11,
                        Foreground = GetBrush("AppText"),
                        TextTrimming = TextTrimming.CharacterEllipsis,
                    }
                });
            }
            if (items.Count > 6)
                stack.Children.Add(new TextBlock { Text = $"… ещё {items.Count - 6}", FontSize = 10, Foreground = GetBrush("AppTextFaint") });
        }

        var cell = new Border
        {
            BorderBrush = GetBrush("AppBorderSoft"),
            BorderThickness = new Thickness(1),
            Background = day.Date == DateTime.Today ? new SolidColorBrush(Color.FromArgb(0x18, 0x4c, 0x8d, 0xff)) : (GetBrush("AppPanel2")),
            MinHeight = 60,
            Child = stack,
            Opacity = inMonth ? 1.0 : 0.55,
            Margin = new Thickness(0),
        };
        Grid.SetColumn(cell, col);
        Grid.SetRow(cell, row);
        return cell;
    }

    private static Dictionary<DateTime, List<CardItem>> GroupByDeadline(Board board)
    {
        var dict = new Dictionary<DateTime, List<CardItem>>();
        foreach (var item in board.Items)
        {
            if (item.Hidden == true) continue;
            if (string.IsNullOrWhiteSpace(item.Deadline)) continue;
            if (!DateTime.TryParse(item.Deadline, out var d)) continue;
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

    private static IBrush GetBrush(string key)
    {
        if (Application.Current?.Resources.TryGetValue(key, out var v) == true && v is IBrush b)
            return b;
        return Brushes.Transparent;
    }
}
