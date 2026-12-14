using System;
using System.Linq;
using System.Threading.Tasks;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.VisualTree;
using CheckLore.App.Services;
using CheckLore.Core.Models;

namespace CheckLore.App.Views;

public partial class FolderWindow : Window
{
    private readonly CardItem _folder;
    private readonly Board? _board;
    private readonly BoardCanvas _canvas;

    private string? _dragItemId;
    private Point _dragStart;
    private bool _dragging;
    private Border? _dragRow;
    private string _dragTitle = "";
    private bool _extractMode;
    private DragGhostWindow? _ghostWin;

    private enum FolderLayoutMode { LargeIcons, MediumIcons, SmallIcons, List }

    private FolderLayoutMode CurrentLayoutMode => (_folder.FolderLayout ?? "medium").Trim().ToLowerInvariant() switch
    {
        "large" => FolderLayoutMode.LargeIcons,
        "small" => FolderLayoutMode.SmallIcons,
        "list" => FolderLayoutMode.List,
        _ => FolderLayoutMode.MediumIcons
    };

    public FolderWindow() { InitializeComponent();
        CheckLore.App.Services.SpellCheckTextBoxHelper.AttachToWindow(this); _folder = new CardItem(); _canvas = null!; }

    public FolderWindow(CardItem folder, Board? board, BoardCanvas canvas)
    {
        _folder = folder;
        _board = board;
        _canvas = canvas;
        InitializeComponent();

        TitleText.Text = string.IsNullOrWhiteSpace(folder.Title) ? Loc.T("frame_default") : folder.Title;
        HintText.Text = ""; // подсказка убрана
        EmptyText.Text = Loc.T("folder_empty");

        AddHandler(ContextRequestedEvent, OnContextRequested, RoutingStrategies.Tunnel);
        Render();
    }

    public void RefreshContents()
    {
        TitleText.Text = string.IsNullOrWhiteSpace(_folder.Title) ? Loc.T("frame_default") : _folder.Title;
        Render();
    }

    private Panel? ActiveHost => CurrentLayoutMode == FolderLayoutMode.List
        ? this.FindControl<StackPanel>("ItemsList")
        : this.FindControl<WrapPanel>("ItemsHost");

    private void ApplyLayoutChrome()
    {
        var list = this.FindControl<StackPanel>("ItemsList");
        var grid = this.FindControl<WrapPanel>("ItemsHost");
        if (list == null || grid == null) return;
        var isList = CurrentLayoutMode == FolderLayoutMode.List;
        list.IsVisible = isList;
        grid.IsVisible = !isList;
    }

    private void Render()
    {
        var host = ActiveHost;
        if (host == null || _board == null) return;
        ApplyLayoutChrome();
        host = ActiveHost;
        if (host == null) return;
        host.Children.Clear();

        var items = _board.Items.Where(i => i.FolderId == _folder.Id).ToList();
        CountText.Text = Loc.F("folder_items_count", items.Count);
        EmptyText.IsVisible = items.Count == 0;

        var mode = CurrentLayoutMode;
        var isList = mode == FolderLayoutMode.List;
        var (w, h, icon, titleSize, metaSize, pad, margin, showMeta) = mode switch
        {
            FolderLayoutMode.LargeIcons => (220.0, 110.0, 36.0, Math.Max(GetUiFont("AppUiFontSizeL", 15), 16), Math.Max(GetUiFont("AppUiFontSizeS", 12), 12), new Thickness(12, 10), new Thickness(6), true),
            FolderLayoutMode.SmallIcons => (110.0, 72.0, 22.0, Math.Max(GetUiFont("AppUiFontSizeM", 13), 13), Math.Max(GetUiFont("AppUiFontSizeXS", 11), 11), new Thickness(8, 6), new Thickness(4), false),
            FolderLayoutMode.List => (double.NaN, 56.0, 20.0, Math.Max(GetUiFont("AppUiFontSize", 14), 14), Math.Max(GetUiFont("AppUiFontSizeS", 12), 12), new Thickness(10, 8), new Thickness(2, 3), true),
            _ => (160.0, 84.0, 28.0, Math.Max(GetUiFont("AppUiFontSize", 14), 14), Math.Max(GetUiFont("AppUiFontSizeS", 12), 12), new Thickness(10, 8), new Thickness(5), true),
        };

        foreach (var item in items)
        {
            var it = item;
            var title = string.IsNullOrWhiteSpace(it.Title) ? Loc.TypeName(it.Type) : it.Title!;
            var meta = BuildMeta(it);

            var iconPath = new Avalonia.Controls.Shapes.Path
            {
                Data = Geometry.Parse(GetTypeIcon(it)),
                Stroke = GetBrush("AppText", "#ffffff"),
                StrokeThickness = 1.8,
                StrokeLineCap = PenLineCap.Round,
                StrokeJoin = PenLineJoin.Round,
                Fill = Brushes.Transparent,
                Width = icon,
                Height = icon,
                Stretch = Stretch.Uniform,
            };
            var iconBox = new Viewbox
            {
                Width = icon,
                Height = icon,
                VerticalAlignment = isList ? VerticalAlignment.Center : VerticalAlignment.Top,
                Margin = isList ? new Thickness(0) : new Thickness(0, 2, 0, 0),
                Child = iconPath,
            };

            var titleBlock = new TextBlock
            {
                Text = title,
                FontWeight = FontWeight.SemiBold,
                FontSize = titleSize,
                Foreground = GetBrush("AppText", "#ffffff"),
                TextTrimming = TextTrimming.CharacterEllipsis,
                TextWrapping = TextWrapping.NoWrap,
            };

            Control content;
            if (isList)
            {
                var metaBlock = new TextBlock
                {
                    Text = meta,
                    FontSize = metaSize,
                    Foreground = GetBrush("AppTextDim", "#999999"),
                    TextTrimming = TextTrimming.CharacterEllipsis,
                    IsVisible = showMeta && !string.IsNullOrWhiteSpace(meta),
                };
                var textCol = new StackPanel { Spacing = 2, IsHitTestVisible = false, Children = { titleBlock, metaBlock } };
                var g = new Grid { ColumnDefinitions = ColumnDefinitions.Parse("Auto,*"), ColumnSpacing = 10, IsHitTestVisible = false };
                Grid.SetColumn(iconBox, 0); Grid.SetColumn(textCol, 1);
                g.Children.Add(iconBox); g.Children.Add(textCol);
                content = g;
            }
            else
            {
                var metaBlock = new TextBlock
                {
                    Text = meta,
                    FontSize = metaSize,
                    Foreground = GetBrush("AppTextDim", "#999999"),
                    TextTrimming = TextTrimming.CharacterEllipsis,
                    IsVisible = showMeta && !string.IsNullOrWhiteSpace(meta),
                };
                var textCol = new StackPanel { Spacing = 2, IsHitTestVisible = false, HorizontalAlignment = HorizontalAlignment.Stretch, Children = { titleBlock, metaBlock } };
                var g = new Grid { ColumnDefinitions = ColumnDefinitions.Parse("Auto,*"), ColumnSpacing = 8, IsHitTestVisible = false };
                Grid.SetColumn(iconBox, 0); Grid.SetColumn(textCol, 1);
                g.Children.Add(iconBox); g.Children.Add(textCol);
                content = g;
            }

            var row = new Border
            {
                Tag = it.Id,
                Background = GetBrush("AppPanel2", "#2a2a2a"),
                BorderBrush = GetBrush("AppBorderSoft", "#3a3a3a"),
                BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(4),
                Padding = pad,
                Margin = margin,
                Cursor = new Cursor(StandardCursorType.SizeAll),
                HorizontalAlignment = isList ? HorizontalAlignment.Stretch : HorizontalAlignment.Left,
                VerticalAlignment = VerticalAlignment.Top,
                Child = content,
            };
            if (!double.IsNaN(w)) row.Width = w;
            row.Height = h;

            row.PointerPressed += (_, e) => OnItemPressed(row, it.Id, title, e);
            row.PointerMoved += (_, e) => OnItemMoved(row, e);
            row.PointerReleased += (_, e) => OnItemReleased(e);
            row.PointerCaptureLost += (_, _) => CancelDrag();
            row.DoubleTapped += (_, e) =>
            {
                e.Handled = true;
                _ = OpenItemAsync(it.Id);
            };

            host.Children.Add(row);
        }
    }

    private static string BuildMeta(CardItem item)
    {
        var parts = new System.Collections.Generic.List<string>();
        if (!string.IsNullOrWhiteSpace(item.Type))
            parts.Add(GetTypeLabel(item));
        if (!string.IsNullOrWhiteSpace(item.Status)) parts.Add(Loc.StatusTitle(item.Status!));
        if (DeadlineFmt.TryParse(item.Deadline, out var dld)) parts.Add(DeadlineFmt.ToDisplay(dld)); else if (!string.IsNullOrWhiteSpace(item.Deadline)) parts.Add(item.Deadline!);
        var c = (item.Content ?? "").Trim();
        if (c.Length > 0) parts.Add(c.Length > 50 ? c[..50] + "…" : c);
        return string.Join(" · ", parts);
    }

    private static string GetTypeLabel(CardItem item)
    {
        if (item.Type == "tome")
        {
            return (item.TomeType ?? "markdown").Trim().ToLowerInvariant() switch
            {
                "checklist" => Loc.T("tome_type_checklist"),
                "outline" => Loc.T("tome_type_outline"),
                "plain" => Loc.T("tome_type_plain"),
                _ => "MD Markdown",
            };
        }
        return Loc.TypeName(item.Type);
    }

    private static string GetTypeIcon(CardItem item)
    {
        return item.Type switch
        {
            "note" => "M6 2h9l5 5v13a2 2 0 0 1-2 2H6a2 2 0 0 1-2-2V4a2 2 0 0 1 2-2Zm8 1.5V8h4.5 M8 13h8 M8 17h6",
            "paragraph" => "M4 6h16 M4 10h16 M4 14h12 M4 18h8",
            "tome" => (item.TomeType ?? "").ToLowerInvariant() == "checklist"
                ? "M9 11l2 2 4-4 M7 4h8l4 4v12a2 2 0 0 1-2 2H7a2 2 0 0 1-2-2V6a2 2 0 0 1 2-2Z M7 16h10"
                : "M4 19.5A2.5 2.5 0 0 1 6.5 17H20 M6.5 2H20v20H6.5A2.5 2.5 0 0 1 4 19.5v-15A2.5 2.5 0 0 1 6.5 2Z",
            "link" => "M10 13a5 5 0 0 0 7.54.54l3-3a5 5 0 0 0-7.07-7.07l-1.72 1.71 M14 11a5 5 0 0 0-7.54-.54l-3 3a5 5 0 0 0 7.07 7.07l1.71-1.71",
            "image" => "M4 5a2 2 0 0 1 2-2h12a2 2 0 0 1 2 2v14a2 2 0 0 1-2 2H6a2 2 0 0 1-2-2V5Zm4 4a2 2 0 1 0 0-4 2 2 0 0 0 0 4Zm12 7-4-4-7 7 M20 15l-2-2-3 3",
            _ => "M6 2h9l5 5v13a2 2 0 0 1-2 2H6a2 2 0 0 1-2-2V4a2 2 0 0 1 2-2Z"
        };
    }

    private void OnItemPressed(Border row, string itemId, string title, PointerPressedEventArgs e)
    {
        if (!e.GetCurrentPoint(row).Properties.IsLeftButtonPressed) return;
        _dragItemId = itemId;
        _dragRow = row;
        _dragTitle = title;
        _dragStart = e.GetPosition(this);
        _dragging = false;
        _extractMode = false;
        e.Pointer.Capture(row);
        e.Handled = true;
    }

    private void OnItemMoved(Border row, PointerEventArgs e)
    {
        if (_dragItemId == null || _dragRow != row) return;
        var pos = e.GetPosition(this);
        if (!_dragging)
        {
            if (Math.Abs(pos.X - _dragStart.X) < 4 && Math.Abs(pos.Y - _dragStart.Y) < 4) return;
            _dragging = true;
            _dragRow.Opacity = 0.45;
            EnsureGhost(e);
        }

        _extractMode = !IsInsideList(pos);
        UpdateGhostPosition(e);
    }

    private bool IsInsideList(Point posInWindow)
    {
        var host = ActiveHost;
        if (host == null) return false;
        var p = this.TranslatePoint(posInWindow, host);
        if (!p.HasValue) return false;
        var b = host.Bounds;
        return p.Value.X >= -4 && p.Value.Y >= -4 && p.Value.X <= b.Width + 4 && p.Value.Y <= b.Height + 8;
    }

    private void EnsureGhost(PointerEventArgs e)
    {
        if (_ghostWin != null) return;
        try
        {
            _ghostWin = new DragGhostWindow(string.IsNullOrWhiteSpace(_dragTitle) ? "…" : _dragTitle);
            _ghostWin.Show(this);
            UpdateGhostPosition(e);
        }
        catch { _ghostWin = null; }
    }

    private void UpdateGhostPosition(PointerEventArgs e)
    {
        if (_ghostWin == null) return;
        try
        {
            var screen = this.PointToScreen(e.GetPosition(this));
            _ghostWin.MoveToScreen(screen);
        }
        catch { }
    }

    private void RemoveGhost()
    {
        if (_ghostWin != null)
        {
            try { _ghostWin.Close(); } catch { }
            _ghostWin = null;
        }
    }

    private int GetReorderIndex(Point posInWindow)
    {
        var host = ActiveHost;
        if (host == null || _dragRow == null) return -1;
        var rows = host.Children.OfType<Border>().Where(b => b.Tag is string).ToList();
        var from = rows.IndexOf(_dragRow);
        if (from < 0) return -1;
        var p = this.TranslatePoint(posInWindow, host);
        if (!p.HasValue) return from;
        var y = p.Value.Y;
        var to = 0;
        for (int i = 0; i < rows.Count; i++)
        {
            var r = rows[i];
            var top = r.Bounds.Y;
            var mid = top + r.Bounds.Height / 2;
            if (y > mid) to = i + 1;
        }
        to = Math.Clamp(to, 0, rows.Count);
        // convert visual index (excluding dragged conceptually) to index among folder items
        if (to > from) to--;
        return Math.Clamp(to, 0, rows.Count - 1);
    }

    private void OnItemReleased(PointerReleasedEventArgs e)
    {
        if (_dragItemId == null) return;
        var id = _dragItemId;
        var wasDragging = _dragging;
        var extract = _extractMode;
        var pos = e.GetPosition(this);
        PixelPoint screenPos = default;
        try { screenPos = this.PointToScreen(pos); } catch { }
        try { e.Pointer.Capture(null); } catch { }
        RemoveGhost();
        CancelDrag();

        if (!wasDragging) { e.Handled = true; return; }

        if (extract)
        {
            if (_canvas.TryMoveFolderItemToOpenFolderWindow(_folder.Id, id, screenPos))
            {
                Render();
                e.Handled = true;
                return;
            }

            Point? boardPt = null;
            try
            {
                var client = _canvas.PointToClient(screenPos);
                if (client.X >= 0 && client.Y >= 0 && client.X <= _canvas.Bounds.Width && client.Y <= _canvas.Bounds.Height)
                    boardPt = _canvas.ScreenToBoardPoint(client);
            }
            catch { }

            if (boardPt == null)
                boardPt = new Point(_folder.X + _folder.W + 30, _folder.Y + 30);

            _canvas.TakeFromFolder(_folder.Id, id, boardPt.Value);
            Render();
        }
        else
        {
            var targetIndex = GetReorderIndex(pos);
            if (targetIndex >= 0)
                _canvas.ReorderFolderItem(_folder.Id, id, targetIndex);
            Render();
        }

        e.Handled = true;
    }

    private void CancelDrag()
    {
        RemoveGhost();
        if (_dragRow != null) _dragRow.Opacity = 1;
        _dragItemId = null;
        _dragRow = null;
        _dragging = false;
        _extractMode = false;
    }

    private void OnContextRequested(object? sender, ContextRequestedEventArgs e)
    {
        // ПКМ в окне папки — меню создания/вида
        if (_canvas == null) return;
        e.Handled = true;
        ShowWindowContextMenu(this);
    }

    private void SetLayoutMode(string mode)
    {
        _folder.FolderLayout = mode;
        Render();
        _canvas.RefreshFolderPreviews();
        _canvas.MarkChanged();
    }

    private void ShowWindowContextMenu(Control placement)
    {
        var menu = new ContextMenu();

        var view = new MenuItem { Header = Loc.T("folder_view_mode") };
        void AddView(string label, string mode)
        {
            var mi = new MenuItem { Header = label };
            mi.Click += (_, _) => SetLayoutMode(mode);
            view.Items.Add(mi);
        }
        AddView(Loc.T("folder_view_large"), "large");
        AddView(Loc.T("folder_view_medium"), "medium");
        AddView(Loc.T("folder_view_small"), "small");
        AddView(Loc.T("folder_view_list"), "list");
        menu.Items.Add(view);

        var create = new MenuItem { Header = Loc.T("m_add_card") };
        void Add(string label, string type)
        {
            var mi = new MenuItem { Header = label };
            mi.Click += (_, _) => { _canvas.CreateCardInFolder(_folder.Id, type); Render(); };
            create.Items.Add(mi);
        }
        Add(Loc.T("ctx_new_note"), "note");
        Add(Loc.T("ctx_new_para"), "paragraph");
        Add(Loc.T("ctx_new_tome"), "tome");
        Add(Loc.T("tool_checklist"), "checklist");
        Add(Loc.T("ctx_new_link"), "link");
        Add(Loc.T("ctx_new_image"), "image");
        menu.Items.Add(create);

        menu.Open(placement);
    }

    private static IBrush GetBrush(string key, string fallback)
    {
        if (Application.Current?.Resources.TryGetValue(key, out var v) == true && v is IBrush b) return b;
        return new SolidColorBrush(Color.Parse(fallback));
    }

    private static double GetUiFont(string key, double fallback)
    {
        if (Application.Current?.Resources.TryGetValue(key, out var v) == true && v is double d) return d;
        return fallback;
    }

    private void OnTitlePointerPressed(object? sender, PointerPressedEventArgs e)
    {
        if (e.GetCurrentPoint(this).Properties.IsLeftButtonPressed)
        {
            try { BeginMoveDrag(e); } catch { }
        }
    }

    private async Task OpenItemAsync(string itemId)
    {
        try
        {
            await _canvas.EditItemByIdAsync(itemId);
        }
        finally
        {
            Render();
            _canvas.RefreshFolderPreviews();
        }
    }

    private void OnCloseClick(object? sender, RoutedEventArgs e) => Close();
}
