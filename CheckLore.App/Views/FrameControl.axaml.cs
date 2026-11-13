using System;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.VisualTree;
using CheckLore.App.ViewModels;

namespace CheckLore.App.Views;

public partial class FrameControl : UserControl
{
    private Border? _frameRoot;
    private Border? _frameBody;
    private Border? _selectionOverlay;
    private Border? _resizeHandle;
    private Button? _collapseButton;

    private bool _resizing;
    private Point _resizeStart;
    private double _startW;
    private double _startH;
    private DateTime _lastCollapseClick = DateTime.MinValue;

    public FrameControl()
    {
        InitializeComponent();

        _frameRoot = this.FindControl<Border>("FrameRoot");
        _frameBody = this.FindControl<Border>("FrameBody");
        _selectionOverlay = this.FindControl<Border>("SelectionOverlay");
        _resizeHandle = this.FindControl<Border>("FrameResize");
        _collapseButton = this.FindControl<Button>("CollapseButton");

        DataContextChanged += (_, _) => ApplyState();
        var header = this.FindControl<Border>("FrameHeader");
        if (header != null)
            header.DoubleTapped += OnHeaderDoubleTapped;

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
    }

    public void SetSelected(bool selected)
    {
        if (_selectionOverlay != null) _selectionOverlay.IsVisible = selected;
    }

    private BoardCanvas? FindCanvas() => this.FindAncestorOfType<BoardCanvas>();

    private void OnCollapseClick(object? sender, RoutedEventArgs e)
    {
        if (DataContext is not CardItemVm vm) return;
        _lastCollapseClick = DateTime.UtcNow;
        vm.Model.Collapsed = !(vm.Model.Collapsed ?? false);
        vm.Refresh();
        ApplyState();
        FindCanvas()?.RefreshCollapsedFrames();
        e.Handled = true;
    }

    private void OnDeleteClick(object? sender, RoutedEventArgs e)
    {
        if (DataContext is not CardItemVm vm) return;
        FindCanvas()?.DeleteItem(vm.Model);
        e.Handled = true;
    }

    private async void OnHeaderDoubleTapped(object? sender, TappedEventArgs e)
    {
        if (DataContext is not CardItemVm vm) return;
        // Не открываем переименование, если двойной клик пришёл по кнопкам
        // заголовка (свернуть/удалить) или сразу после клика по «стрелке».
        if ((e.Source as Control)?.FindAncestorOfType<Button>() != null) return;
        if ((DateTime.UtcNow - _lastCollapseClick).TotalMilliseconds < 400) return;
        var canvas = FindCanvas();
        if (canvas == null) return;
        e.Handled = true;
        await canvas.RenameFrameAsync(vm.Model);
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
