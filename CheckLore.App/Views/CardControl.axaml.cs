using System;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Media;
using Avalonia.VisualTree;
using CheckLore.App.ViewModels;

namespace CheckLore.App.Views;

public partial class CardControl : UserControl
{
    public static bool GlowEnabled { get; set; } = true;
    public static bool GlowGradientEnabled { get; set; }

    private Border? _root;
    private Border? _resizeHandle;
    private bool _resizing;
    private Point _resizeStart;
    private double _startW;
    private double _startH;

    public CardControl()
    {
        InitializeComponent();

        _root = this.FindControl<Border>("CardRoot");
        _resizeHandle = this.FindControl<Border>("ResizeHandle");

        DataContextChanged += (_, _) => ApplyState();
        DoubleTapped += OnDoubleTapped;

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

        Classes.Set("type-note", vm.IsNote);
        Classes.Set("type-paragraph", vm.IsParagraph);
        Classes.Set("type-tome", vm.IsTome);
        Classes.Set("type-link", vm.IsLink);
        Classes.Set("type-image", vm.IsImage);
        Classes.Set("glow-on", GlowEnabled);
        Classes.Set("glow-gradient", GlowEnabled && GlowGradientEnabled);

        if (_root is null) return;

        if (vm.CustomBackground is { } custom)
            _root.Background = custom;
        else
            _root.ClearValue(Border.BackgroundProperty);
    }

    public void SetSelected(bool selected)
    {
        if (DataContext is CardItemVm vm) vm.IsSelected = selected;
    }

    private BoardCanvas? FindCanvas() => this.FindAncestorOfType<BoardCanvas>();

    private async void OnDoubleTapped(object? sender, TappedEventArgs e)
    {
        if (DataContext is not CardItemVm vm) return;
        var canvas = FindCanvas();
        if (canvas == null) return;
        e.Handled = true;
        await canvas.OpenItemAsync(vm);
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

        vm.Model.W = Math.Max(80, _startW + (pos.X - _resizeStart.X) / zoom);
        vm.Model.H = Math.Max(40, _startH + (pos.Y - _resizeStart.Y) / zoom);
        vm.Model.AutoSize = false;
        vm.SyncSize();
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
