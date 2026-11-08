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

        // custom bg
        if (vm.CustomBackground is { } custom)
            _root.Background = custom;
        else
            _root.ClearValue(Border.BackgroundProperty);

        // Свечение напрямую (надёжнее стилей)
        if (GlowEnabled)
        {
            var (border, glow, glowHover) = vm.IsNote ? ("#B3FFD43B", "#66FFD43B", "#88FFD43B")
                : vm.IsParagraph ? ("#B34DABF7", "#664DABF7", "#884DABF7")
                : vm.IsTome ? ("#B3B197FC", "#66B197FC", "#88B197FC")
                : vm.IsLink ? ("#B3F783AC", "#66F783AC", "#88F783AC")
                : vm.IsImage ? ("#B338D9A9", "#6638D9A9", "#8838D9A9")
                : ("#66FFFFFF", "#33FFFFFF", "#55FFFFFF");

            if (GlowGradientEnabled)
            {
                var (c1, c2, gs) = vm.IsNote ? ("#F6D365", "#FDA085", "#80FDA085")
                    : vm.IsParagraph ? ("#4FACFE", "#00F2FE", "#8000F2FE")
                    : vm.IsTome ? ("#A18CD1", "#FBC2EB", "#80FBC2EB")
                    : vm.IsLink ? ("#FF9A9E", "#FECFEF", "#80FECFEF")
                    : vm.IsImage ? ("#43E97B", "#38F9D7", "#8038F9D7")
                    : ("#88CCFF", "#CC88FF", "#6688CCFF");
                try
                {
                    _root.BorderBrush = new Avalonia.Media.LinearGradientBrush
                    {
                        StartPoint = new Avalonia.RelativePoint(0, 0, Avalonia.RelativeUnit.Relative),
                        EndPoint = new Avalonia.RelativePoint(1, 1, Avalonia.RelativeUnit.Relative),
                        GradientStops = { new Avalonia.Media.GradientStop(Avalonia.Media.Color.Parse(c1), 0), new Avalonia.Media.GradientStop(Avalonia.Media.Color.Parse(c2), 1) }
                    };
                }
                catch { try { _root.BorderBrush = Avalonia.Media.Brush.Parse(border); } catch { } }
                try { _root.BoxShadow = Avalonia.Media.BoxShadows.Parse($"0 2 8 0 #40000000, 0 0 12 3 {gs}"); } catch { }
            }
            else
            {
                try { _root.BorderBrush = Avalonia.Media.Brush.Parse(border); } catch { }
                try { _root.BoxShadow = Avalonia.Media.BoxShadows.Parse($"0 2 8 0 #40000000, 0 0 10 2 {glow}"); } catch { }
            }
        }
        else
        {
            // сброс к стилям по типу
            _root.ClearValue(Border.BorderBrushProperty);
            try { _root.BoxShadow = Avalonia.Media.BoxShadows.Parse("0 2 8 0 #40000000"); } catch { }
        }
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
