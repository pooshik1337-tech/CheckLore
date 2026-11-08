using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;

namespace CheckLore.App.Views;

/// <summary>
/// Сетка доски: мелкая — каждые 50 px, крупная — каждые 500 px.
/// </summary>
public sealed class BoardGrid : Control
{
    public static readonly StyledProperty<IBrush?> GridBrushProperty =
        AvaloniaProperty.Register<BoardGrid, IBrush?>(nameof(GridBrush));

    public IBrush? GridBrush
    {
        get => GetValue(GridBrushProperty);
        set => SetValue(GridBrushProperty, value);
    }

    public override void Render(DrawingContext context)
    {
        base.Render(context);

        var brush = GridBrush;
        if (brush is null || Bounds.Width <= 0 || Bounds.Height <= 0) return;

        var minorBrush = WithOpacity(brush, 0.45);
        var majorBrush = WithOpacity(brush, 0.95);

        var minorPen = new Pen(minorBrush, 1);
        var majorPen = new Pen(majorBrush, 1.5);

        const double step = 50;
        const double major = 500;

        for (var x = step; x < Bounds.Width; x += step)
        {
            var pen = x % major == 0 ? majorPen : minorPen;
            context.DrawLine(pen, new Point(x, 0), new Point(x, Bounds.Height));
        }

        for (var y = step; y < Bounds.Height; y += step)
        {
            var pen = y % major == 0 ? majorPen : minorPen;
            context.DrawLine(pen, new Point(0, y), new Point(Bounds.Width, y));
        }
    }

    private static IBrush WithOpacity(IBrush brush, double opacity)
    {
        if (brush is ISolidColorBrush solid)
            return new SolidColorBrush(solid.Color, opacity);
        return brush;
    }
}
