using System;
using System.Globalization;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Media;
using Avalonia.VisualTree;
using CheckLore.App.ViewModels;

namespace CheckLore.App.Views;

public partial class FrameControl : UserControl
{
    private Control? _frameRoot;
    private Border? _frameBody;
    private Border? _selectionOverlay;
    private Border? _resizeHandle;
    private Button? _collapseButton;
    private Avalonia.Controls.Shapes.Path? _dropHighlight;
    private Border? _frameHeader;
    private bool _dropTarget;
    private string? _dropGeomKey;

    private bool _resizing;
    private Point _resizeStart;
    private double _startW;
    private double _startH;
    private DateTime _lastCollapseClick = DateTime.MinValue;

    public FrameControl()
    {
        InitializeComponent();
        ClipToBounds = false;

        _frameRoot = this.FindControl<Control>("FrameRoot");
        _frameBody = this.FindControl<Border>("FrameBody");
        _selectionOverlay = this.FindControl<Border>("SelectionOverlay");
        _resizeHandle = this.FindControl<Border>("FrameResize");
        _collapseButton = this.FindControl<Button>("CollapseButton");
        _frameHeader = this.FindControl<Border>("FrameHeader");
        _dropHighlight = this.FindControl<Avalonia.Controls.Shapes.Path>("DropHighlight");

        SizeChanged += (_, _) => UpdateDropHighlightGeometry();
        if (_frameHeader != null) _frameHeader.SizeChanged += (_, _) => UpdateDropHighlightGeometry();

        DataContextChanged += (_, _) => ApplyState();
        DoubleTapped += OnControlDoubleTapped;

        if (_resizeHandle != null)
        {
            _resizeHandle.PointerPressed += OnResizePressed;
            _resizeHandle.PointerMoved += OnResizeMoved;
            _resizeHandle.PointerReleased += OnResizeReleased;
        }
    }

    public void ApplyState()
    {
        if (DataContext is not CardItemVm vm) return;
        if (_frameBody != null) _frameBody.IsVisible = !vm.IsCollapsed;
        if (_collapseButton != null) _collapseButton.Content = vm.IsCollapsed ? "▶" : "▼";
        if (_resizeHandle != null) _resizeHandle.IsVisible = !vm.IsCollapsed;
        var empty = this.FindControl<TextBlock>("EmptyHint");
        if (empty != null) empty.IsVisible = !vm.IsCollapsed && vm.FolderPreviewLines.Count == 0;
        UpdateDropHighlightGeometry();

        var header = this.FindControl<Border>("FrameHeader");
        if (header != null)
        {
            if (vm.IsCollapsed)
            {
                header.BorderThickness = new Thickness(1);
                header.CornerRadius = new CornerRadius(8, 10, 8, 8);
            }
            else
            {
                header.BorderThickness = new Thickness(1, 1, 1, 0);
                header.CornerRadius = new CornerRadius(8, 10, 0, 0);
            }
        }
    }

    public void SetSelected(bool selected)
    {
        if (_selectionOverlay != null) _selectionOverlay.IsVisible = selected;
    }

    public void SetDropTarget(bool on)
    {
        _dropTarget = on;
        if (_dropHighlight != null)
        {
            UpdateDropHighlightGeometry();
            _dropHighlight.IsVisible = on;
            _dropHighlight.Opacity = on ? 1 : 0;
        }
    }

    private void UpdateDropHighlightGeometry()
    {
        if (_dropHighlight == null || DataContext is not CardItemVm vm) return;
        try
        {
            var w = Math.Max(40, vm.W);
            var h = Math.Max(26, vm.FrameHeight);
            var tabW = _frameHeader?.Bounds.Width ?? 0;
            if (tabW <= 1) tabW = Math.Min(200, Math.Max(120, w * 0.5));
            tabW = Math.Clamp(tabW, 120, Math.Max(120, w - 12));
            var tabH = 26.0;
            var rBody = 8.0;
            var rTab = 8.0;

            var key = $"{vm.IsCollapsed}:{w:F1}:{h:F1}:{tabW:F1}";
            if (key == _dropGeomKey) return;
            _dropGeomKey = key;

            Geometry geom;
            if (vm.IsCollapsed || h <= tabH + 1)
            {
                var th = Math.Max(26, h);
                var tw = Math.Max(rTab * 2 + 1, tabW);
                geom = Geometry.Parse(string.Format(CultureInfo.InvariantCulture,
                    "M 0,{0} Q 0,0 {0},0 L {1},0 Q {2},0 {2},{0} L {2},{3} Q {2},{4} {1},{4} L {0},{4} Q 0,{4} 0,{3} Z",
                    rTab, tw - rTab, tw, th - rTab, th));
            }
            else
            {
                var tw = Math.Max(rTab * 2 + 1, Math.Min(tabW, w - rBody - 1));
                var bh = Math.Max(tabH + rBody + 1, h);
                var bw = Math.Max(tw + rBody + 1, w);
                geom = Geometry.Parse(string.Format(CultureInfo.InvariantCulture,
                    "M 0,{0} L 0,{1} Q 0,0 {1},0 L {2},0 Q {3},0 {3},{1} L {3},{0} L {4},{0} Q {5},{0} {5},{6} L {5},{7} Q {5},{8} {4},{8} L {9},{8} Q 0,{8} 0,{7} Z",
                    tabH, rTab, tw - rTab, tw, bw - rBody, bw, tabH + rBody, bh - rBody, bh, rBody));
            }
            _dropHighlight.Data = geom;
        }
        catch { }
    }

    private BoardCanvas? FindCanvas() => this.FindAncestorOfType<BoardCanvas>();

    private void OnCollapseClick(object? sender, RoutedEventArgs e)
    {
        if (DataContext is not CardItemVm vm) return;
        _lastCollapseClick = DateTime.UtcNow;
        vm.Model.Collapsed = !(vm.Model.Collapsed ?? false);
        vm.Refresh();
        ApplyState();
        FindCanvas()?.RefreshFolderPreviews();
        FindCanvas()?.MarkChanged();
        e.Handled = true;
    }

    private void OnDeleteClick(object? sender, RoutedEventArgs e)
    {
        if (DataContext is not CardItemVm vm) return;
        FindCanvas()?.DeleteItem(vm.Model);
        e.Handled = true;
    }

    private void OnControlDoubleTapped(object? sender, TappedEventArgs e)
    {
        if (DataContext is not CardItemVm vm) return;
        if ((e.Source as Control)?.FindAncestorOfType<Button>() != null) return;
        if ((e.Source as Control)?.Name == "FrameResize") return;
        if ((DateTime.UtcNow - _lastCollapseClick).TotalMilliseconds < 400) return;
        var canvas = FindCanvas();
        if (canvas == null) return;
        e.Handled = true;
        canvas.OpenFolderWindow(vm.Model);
    }

    private void OnResizePressed(object? sender, PointerPressedEventArgs e)
    {
        if (DataContext is not CardItemVm vm) return;
        if (!e.GetCurrentPoint(this).Properties.IsLeftButtonPressed) return;

        var canvas = FindCanvas();
        if (canvas == null) return;

        _resizing = true;
        _resizeStart = e.GetPosition(canvas);
        _startW = vm.Model.W;
        _startH = vm.Model.H;

        e.Pointer.Capture(_resizeHandle);
        e.Handled = true;
    }

    private void OnResizeMoved(object? sender, PointerEventArgs e)
    {
        if (!_resizing) return;
        if (DataContext is not CardItemVm vm) return;

        var canvas = FindCanvas();
        if (canvas == null) return;

        var pos = e.GetPosition(canvas);
        var zoom = Math.Max(0.01, canvas.ZoomLevel);

        vm.Model.W = Math.Max(180, _startW + (pos.X - _resizeStart.X) / zoom);
        vm.Model.H = Math.Max(28, _startH + (pos.Y - _resizeStart.Y) / zoom);
        vm.Refresh();
        canvas.OnItemGeometryChanged();
        e.Handled = true;
    }

    private void OnResizeReleased(object? sender, PointerReleasedEventArgs e)
    {
        if (!_resizing) return;
        _resizing = false;
        e.Pointer.Capture(null);
        e.Handled = true;

        FindCanvas()?.MarkChanged();
    }
}
