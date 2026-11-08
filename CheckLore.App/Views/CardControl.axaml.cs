using System;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Media;
using Avalonia.VisualTree;
using CheckLore.App.ViewModels;
using Fluid.Avalonia.Acrylic;

namespace CheckLore.App.Views;

public partial class CardControl : UserControl
{
    public static bool GlowEnabled { get; set; } = true;
    public static bool GlowGradientEnabled { get; set; }

    private Border? _root;
    private AcrylicInteractiveSurface? _glass;
    private Border? _resizeHandle;
    private bool _resizing;
    private Point _resizeStart;
    private double _startW;
    private double _startH;
    private bool _perfMode;

    private Action? _themeHandler;

    public CardControl()
    {
        InitializeComponent();

        _root = this.FindControl<Border>("CardRoot");
        _glass = this.FindControl<AcrylicInteractiveSurface>("CardGlass");
        _resizeHandle = this.FindControl<Border>("ResizeHandle");

        DataContextChanged += (_, _) => ApplyState();
        DoubleTapped += OnDoubleTapped;

        if (_resizeHandle != null)
        {
            _resizeHandle.PointerPressed += OnResizePressed;
            _resizeHandle.PointerMoved += OnResizeMoved;
            _resizeHandle.PointerReleased += OnResizeReleased;
        }

        _themeHandler = () => Avalonia.Threading.Dispatcher.UIThread.Post(ApplyState);
        Services.ThemeService.ThemeChanged += _themeHandler;
        DetachedFromVisualTree += (_, _) => { if (_themeHandler != null) Services.ThemeService.ThemeChanged -= _themeHandler; };
        AttachedToVisualTree += (_, _) => { if (_themeHandler != null) { Services.ThemeService.ThemeChanged -= _themeHandler; Services.ThemeService.ThemeChanged += _themeHandler; } ApplyState(); };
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

        bool glassOn = IsGlassEnabled();

        // custom bg / glass transparency
        if (vm.CustomBackground is { } custom)
            _root.Background = custom;
        else if (glassOn && !_perfMode)
            _root.Background = Brushes.Transparent;
        else if (glassOn && _perfMode)
        {
            // Упрощённый вид во время drag/resize (плавность) — близкий к стеклу, без шейдера
            var (tint, bd) = vm.IsNote ? ("#55FFD43B", "#66FFD43B")
                : vm.IsParagraph ? ("#554DABF7", "#664DABF7")
                : vm.IsTome ? ("#55B197FC", "#66B197FC")
                : vm.IsLink ? ("#55F783AC", "#66F783AC")
                : vm.IsImage ? ("#5538D9A9", "#6638D9A9")
                : ("#55303848", "#66FFFFFF");
            try { _root.Background = Brush.Parse(tint); } catch { }
            try { _root.BorderBrush = Brush.Parse(bd); } catch { }
            try { _root.BoxShadow = default; } catch { }
        }
        else
            _root.ClearValue(Border.BackgroundProperty);

        if (_glass != null)
            _glass.IsVisible = glassOn && !_perfMode;

        // Стеклянный слой: типовая тонировка
        if (_glass != null && glassOn && !_perfMode)
        {
            var (tint, surface) = vm.IsNote ? ("#66FFD43B", "#28FFD43B")
                : vm.IsParagraph ? ("#664DABF7", "#284DABF7")
                : vm.IsTome ? ("#66B197FC", "#28B197FC")
                : vm.IsLink ? ("#66F783AC", "#28F783AC")
                : vm.IsImage ? ("#6638D9A9", "#2838D9A9")
                : ("#66303848", "#28303848");
            if (vm.CustomBackground is ISolidColorBrush scb)
            {
                var c = scb.Color;
                tint = $"#{(byte)Math.Min(255, c.A * 0.6 + 50):X2}{c.R:X2}{c.G:X2}{c.B:X2}";
                surface = $"#{(byte)Math.Min(255, c.A * 0.3 + 25):X2}{c.R:X2}{c.G:X2}{c.B:X2}";
            }
            try { _glass.TintColor = Color.Parse(tint); } catch { }
            try { _glass.SurfaceColor = Color.Parse(surface); } catch { }
            try { _glass.Saturation = 1.12; } catch { }
            try { _root.BorderBrush = Brushes.Transparent; } catch { }
            try { _root.BoxShadow = default; } catch { }
        }

        // Свечение
        if (GlowEnabled)
        {
            var (border, glow, _hover) = vm.IsNote ? ("#B3FFD43B", "#66FFD43B", "#88FFD43B")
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
                if (_glass != null && glassOn)
                {
                    try { _glass.BorderBrush = new LinearGradientBrush { StartPoint = new RelativePoint(0, 0, RelativeUnit.Relative), EndPoint = new RelativePoint(1, 1, RelativeUnit.Relative), GradientStops = { new GradientStop(Color.Parse(c1), 0), new GradientStop(Color.Parse(c2), 1) } }; } catch { }
                    try { _glass.ShadowEnabled = true; _glass.ShadowColor = Color.Parse(gs); _glass.ShadowOpacity = 0.55; } catch { }
                }
                else
                {
                    try { _root.BorderBrush = new LinearGradientBrush { StartPoint = new RelativePoint(0, 0, RelativeUnit.Relative), EndPoint = new RelativePoint(1, 1, RelativeUnit.Relative), GradientStops = { new GradientStop(Color.Parse(c1), 0), new GradientStop(Color.Parse(c2), 1) } }; } catch { try { _root.BorderBrush = Brush.Parse(border); } catch { } }
                    try { _root.BoxShadow = BoxShadows.Parse($"0 2 8 0 #40000000, 0 0 12 3 {gs}"); } catch { }
                }
            }
            else if (_glass != null && glassOn)
            {
                try { _glass.BorderBrush = Brush.Parse(border); } catch { }
                try { _glass.ShadowEnabled = true; _glass.ShadowColor = Color.Parse(glow); _glass.ShadowOpacity = 0.45; } catch { }
            }
            else
            {
                try { _root.BorderBrush = Brush.Parse(border); } catch { }
                try { _root.BoxShadow = BoxShadows.Parse($"0 2 8 0 #40000000, 0 0 10 2 {glow}"); } catch { }
            }
        }
        else if (!glassOn)
        {
            _root.ClearValue(Border.BorderBrushProperty);
            try { _root.BoxShadow = BoxShadows.Parse("0 2 8 0 #40000000"); } catch { }
        }
    }

    public void SetPerfMode(bool perf)
    {
        if (_perfMode == perf) return;
        _perfMode = perf;
        ApplyState();
    }

    private static bool IsGlassEnabled()
    {
        try
        {
            if (Application.Current?.Resources.TryGetResource("GlassEnabled", Avalonia.Styling.ThemeVariant.Default, out var v) == true && v is bool b)
                return b;
        }
        catch { }
        try
        {
            if (Application.Current?.Resources["GlassEnabled"] is bool b2) return b2;
        }
        catch { }
        return false;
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
        SetPerfMode(true);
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
        SetPerfMode(false);
        e.Pointer.Capture(null);
        e.Handled = true;

        FindCanvas()?.MarkChanged();
    }
}
