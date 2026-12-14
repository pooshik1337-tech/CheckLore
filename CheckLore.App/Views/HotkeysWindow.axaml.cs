using System;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Interactivity;
using Avalonia.Layout;
using Avalonia.Media;
using CheckLore.App.Services;

namespace CheckLore.App.Views;

/// <summary>
/// Окно горячих клавиш: комбинации отрисованы «чипами» клавиш
/// (|Ctrl| + |S| — Сохранить) и полностью переключаются RU/EN.
/// </summary>
public partial class HotkeysWindow : Window
{
    private static readonly string[][] BoardRows =
    {
        new[] { "Ctrl", "S" },
        new[] { "Ctrl", "Z", "|", "Ctrl", "Y" },
        new[] { "Ctrl", "A" },
        new[] { "Ctrl", "C", "|", "Ctrl", "V" },
        new[] { "Ctrl", "D" },
        new[] { "Delete" },
        new[] { "Ctrl", "F" },
        new[] { "Ctrl", "Shift", "F" },
        new[] { "Ctrl", "wheel" },
        new[] { "mouse_middle" },
        new[] { "Ctrl", "0" },
        new[] { "Ctrl", "1" },
        new[] { "Ctrl", "mouse_left" },
        new[] { "Esc" },
    };

    private static readonly string[] BoardDesc =
    {
        "hk_save", "hk_undo_redo", "hk_select_all", "hk_copy_paste", "hk_duplicate",
        "hk_delete", "hk_search_board", "hk_search_tomes", "hk_zoom_wheel",
        "hk_pan_middle", "hk_zoom_100", "hk_fit", "hk_link", "hk_escape",
    };

    private static readonly string[] ToolKeys =
    {
        "V", "H", "Z", "N", "P", "B", "K", "L", "R", "I",
    };

    private static readonly string[] ToolDesc =
    {
        "hk_tool_select", "hk_tool_pan", "hk_tool_zoom", "hk_tool_note", "hk_tool_paragraph",
        "hk_tool_tome", "hk_tool_checklist", "hk_tool_link", "hk_tool_frame", "hk_tool_image",
    };

    public HotkeysWindow()
    {
        InitializeComponent();
        CheckLore.App.Services.SpellCheckTextBoxHelper.AttachToWindow(this);
        ApplyLocalization();
        Loc.LanguageChanged += OnLanguageChanged;
        Closed += (_, _) => Loc.LanguageChanged -= OnLanguageChanged;
    }

    private void OnLanguageChanged()
        => Avalonia.Threading.Dispatcher.UIThread.Post(ApplyLocalization);

    private void ApplyLocalization()
    {
        if (this.FindControl<TextBlock>("TitleText") is { } title)
            title.Text = Loc.T("hotkeys_title");
        if (this.FindControl<Button>("CloseBtn") is { } close)
            close.Content = Loc.T("btn_close");
        BuildRows();
    }

    private void BuildRows()
    {
        var host = this.FindControl<StackPanel>("RowsHost");
        if (host == null) return;
        host.Children.Clear();

        AddSection(host, Loc.T("hotkeys_board"));
        for (var i = 0; i < BoardRows.Length; i++)
            AddRow(host, BoardRows[i], Loc.T(BoardDesc[i]));

        AddSection(host, Loc.T("hotkeys_tools"));
        for (var i = 0; i < ToolKeys.Length; i++)
            AddRow(host, new[] { ToolKeys[i] }, Loc.T(ToolDesc[i]));
    }

    private static void AddSection(StackPanel host, string title)
    {
        host.Children.Add(new TextBlock
        {
            Text = title.ToUpperInvariant(),
            FontSize = 11,
            FontWeight = FontWeight.SemiBold,
            Foreground = Brush("AppTextFaint"),
            Margin = new Thickness(2, 14, 0, 6),
        });
    }

    private static void AddRow(StackPanel host, string[] keys, string description)
    {
        var row = new StackPanel
        {
            Orientation = Orientation.Horizontal,
            Spacing = 5,
            Margin = new Thickness(0, 2),
            VerticalAlignment = VerticalAlignment.Center,
        };

        foreach (var key in keys)
        {
            if (key == "|")
            {
                row.Children.Add(new TextBlock
                {
                    Text = "/",
                    FontSize = 12,
                    Foreground = Brush("AppTextFaint"),
                    VerticalAlignment = VerticalAlignment.Center,
                    Margin = new Thickness(3, 0),
                });
                continue;
            }

            row.Children.Add(new Border
            {
                Background = Brush("AppPanel3"),
                BorderBrush = Brush("AppBorderSoft"),
                BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(4),
                Padding = new Thickness(7, 2),
                MinWidth = 24,
                Child = new TextBlock
                {
                    Text = KeyLabel(key),
                    FontSize = 12,
                    FontWeight = FontWeight.SemiBold,
                    Foreground = Brush("AppText"),
                    HorizontalAlignment = HorizontalAlignment.Center,
                },
            });
        }

        row.Children.Add(new TextBlock
        {
            Text = "— " + description,
            FontSize = 13,
            Foreground = Brush("AppTextDim"),
            VerticalAlignment = VerticalAlignment.Center,
            Margin = new Thickness(10, 0, 0, 0),
            TextWrapping = TextWrapping.Wrap,
        });

        host.Children.Add(row);
    }

    private static string KeyLabel(string key) => key switch
    {
        "wheel" => Loc.T("hk_wheel"),
        "mouse_left" => Loc.T("hk_mouse_left"),
        "mouse_middle" => Loc.T("hk_mouse_middle"),
        _ => key,
    };

    private static IBrush Brush(string key)
    {
        if (Application.Current?.Resources.TryGetValue(key, out var v) == true && v is IBrush b)
            return b;
        return Brushes.Transparent;
    }

    private void OnCloseClick(object? sender, RoutedEventArgs e) => Close();
}
