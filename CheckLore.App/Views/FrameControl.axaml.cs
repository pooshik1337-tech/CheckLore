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
    private Avalonia.Controls.Shapes.Path? _selectionHighlight;
    private Border? _resizeHandle;
    private Button? _collapseButton;
    private Avalonia.Controls.Shapes.Path? _dropHighlight;
    private Border? _frameHeader;
    private bool _dropTarget;
    private bool _selected;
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
        _selectionHighlight = this.FindControl<Avalonia.Controls.Shapes.Path>("SelectionHighlight");
        _resizeHandle = this.FindControl<Border>("FrameResize");
        _collapseButton = this.FindControl<Button>("CollapseButton");
        _frameHeader = this.FindControl<Border>("FrameHeader");
        _dropHighlight = this.FindControl<Avalonia.Controls.Shapes.Path>("DropHighlight");

        SizeChanged += (_, _) => UpdateDropHighlightGeometry();
        if (_frameHeader != null)
        {
            _frameHeader.SizeChanged += (_, _) =>
            {
                EnsureAutoWidth();
                UpdateDropHighlightGeometry();
            };
        }

        DataContextChanged += (_, _) => ApplyState();
        AddHandler(DoubleTappedEvent, OnControlDoubleTapped, RoutingStrategies.Bubble, handledEventsToo: true);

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
        EnsureAutoWidth();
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

    private void EnsureAutoWidth()
    {
        if (DataContext is not CardItemVm vm) return;
        if (_frameHeader == null) return;

        _frameHeader.Measure(new Size(double.PositiveInfinity, 26));
        var titleRequired = Math.Ceiling(_frameHeader.DesiredSize.Width) + 12; // запас справа от язычка
        titleRequired = Math.Max(180, titleRequired);

        if (vm.Model.FrameWidthManual == true)
        {
            // пользователь задал ширину вручную: сохраняем, но расширяем если название не влезает
            if (vm.Model.W < titleRequired)
            {
                vm.Model.W = titleRequired;
                vm.Refresh();
            }
            return;
        }

        // авто-режим: ширина по названию
        if (Math.Abs(vm.Model.W - titleRequired) > 0.5)
        {
            vm.Model.W = titleRequired;
            vm.Refresh();
        }
    }

    public void SetSelected(bool selected)
    {
        _selected = selected;
        if (_selectionHighlight != null)
        {
            UpdateDropHighlightGeometry();
            _selectionHighlight.IsVisible = selected;
        }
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
            tabW = Math.Max(120, tabW);
            var tabH = 26.0;
            var rBody = 8.0;
            var rTab = 8.0;
            // небольшой inset чтобы обводка совпадала с визуальной границей
            var inset = 0.75;

            var key = $"{vm.IsCollapsed}:{w:F1}:{h:F1}:{tabW:F1}";
            if (key == _dropGeomKey) return;
            _dropGeomKey = key;

            Geometry geom;
            if (vm.IsCollapsed || h <= tabH + 1)
            {
                var th = Math.Max(26, h) - inset;
                var tw = Math.Max(rTab * 2 + 1, tabW) - inset;
                var o = inset;
                var rr = Math.Max(1, rTab - inset);
                geom = Geometry.Parse(string.Format(CultureInfo.InvariantCulture,
                    "M {0},{1} Q {0},{2} {3},{2} L {4},{2} Q {5},{2} {5},{1} L {5},{6} Q {5},{7} {4},{7} L {3},{7} Q {0},{7} {0},{6} Z",
                    o, rr + o, o, rr + o, tw - rr, tw, th - rr, th));
            }
            else
            {
                var tw = Math.Max(rTab * 2 + 1, tabW);
                var bh = Math.Max(tabH + rBody + 1, h);
                var bw = Math.Max(tw + rBody + 1, w);

                // контур с учётом inset для выравнивания stroke по границе
                var o = inset;
                var bw2 = bw - o; var bh2 = bh - o; var tw2 = tw - o;
                var tabH2 = tabH - o;
                var rT = Math.Max(1, rTab - inset);
                var rB = Math.Max(1, rBody - inset);

                geom = Geometry.Parse(string.Format(CultureInfo.InvariantCulture,
                    "M {0},{1} L {0},{2} Q {0},{3} {2},{3} L {4},{3} Q {5},{3} {5},{2} L {5},{1} L {6},{1} Q {7},{1} {7},{8} L {7},{9} Q {7},{10} {6},{10} L {11},{10} Q {0},{10} {0},{9} Z",
                    o,              // 0 x left
                    tabH2,          // 1 y tab bottom
                    rT,             // 2 corner radius offset
                    o,              // 3 y top
                    tw2 - rT,       // 4 tab top-right before curve
                    tw2,            // 5 tab right x
                    bw2 - rB,       // 6 body top-right before curve
                    bw2,            // 7 body right x
                    tabH2 + rB,     // 8 body right under tab
                    bh2 - rB,       // 9 body bottom-right before curve
                    bh2,            // 10 body bottom y
                    rB + o          // 11 body bottom-left after curve
                ));
            }
            _dropHighlight.Data = geom;
            if (_selectionHighlight != null) _selectionHighlight.Data = geom;
        }
        catch { }
    }

    private BoardCanvas? FindCanvas() => this.FindAncestorOfType<BoardCanvas>();

    private void OnCollapseClick(object? sender, RoutedEventArgs e)
    {
        if (DataContext is not CardItemVm vm) return;
        _lastCollapseClick = DateTime.UtcNow;
        var wasCollapsed = vm.Model.Collapsed == true;
        vm.Model.Collapsed = !wasCollapsed;
        vm.Refresh();
        ApplyState();
        var canvas = FindCanvas();
        if (canvas != null)
        {
            canvas.RecomputeExpansionLayout(markChanged: true, vm.Id, wasCollapsed ? "expand" : "collapse");
        }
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

        _frameHeader?.Measure(new Size(double.PositiveInfinity, 26));
        var titleMin = Math.Max(180, Math.Ceiling((_frameHeader?.DesiredSize.Width ?? 120)) + 12);

        vm.Model.W = Math.Max(titleMin, _startW + (pos.X - _resizeStart.X) / zoom);
        vm.Model.H = Math.Max(28, _startH + (pos.Y - _resizeStart.Y) / zoom);
        vm.Model.FrameWidthManual = true;
        vm.Refresh();
        UpdateDropHighlightGeometry();
        canvas.OnItemGeometryChanged();
        e.Handled = true;
    }

    private void OnResizeReleased(object? sender, PointerReleasedEventArgs e)
    {
        if (!_resizing) return;
        _resizing = false;
        e.Pointer.Capture(null);
        e.Handled = true;

        if (DataContext is CardItemVm vm)
        {
            _frameHeader?.Measure(new Size(double.PositiveInfinity, 26));
            var titleRequired = Math.Max(180, Math.Ceiling((_frameHeader?.DesiredSize.Width ?? 120)) + 12);
            if (Math.Abs(vm.Model.W - titleRequired) <= 2)
                vm.Model.FrameWidthManual = false; // вернулись к авто-подгонке
            EnsureAutoWidth();
            vm.Refresh();
            FindCanvas()?.OnItemGeometryChanged();
        }

        FindCanvas()?.MarkChanged();
    }
}
