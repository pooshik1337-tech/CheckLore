using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;

namespace CheckLore.App.Views;

public sealed class DragGhostWindow : Window
{
    private readonly Border _border;
    private readonly TextBlock _text;

    public DragGhostWindow(string title)
    {
        WindowDecorations = WindowDecorations.None;
        Background = Brushes.Transparent;
        TransparencyLevelHint = new[] { WindowTransparencyLevel.Transparent };
        Topmost = true;
        ShowInTaskbar = false;
        CanResize = false;
        SizeToContent = SizeToContent.WidthAndHeight;
        ShowActivated = false;
        Focusable = false;
        IsHitTestVisible = false;

        _text = new TextBlock
        {
            Text = title,
            Foreground = GetAppBrush("AppText", Brushes.White),
            FontSize = 13,
            FontWeight = FontWeight.SemiBold,
            TextWrapping = TextWrapping.Wrap,
            MaxWidth = 240,
        };

        _border = new Border
        {
            Background = GetAppBrush("AppPanel2", new SolidColorBrush(Color.Parse("#2f2f2f"))),
            BorderBrush = GetAppBrush("AppAccent", new SolidColorBrush(Color.Parse("#4c8dff"))),
            BorderThickness = new Thickness(1.5),
            CornerRadius = new CornerRadius(8),
            Padding = new Thickness(12, 10),
            MinWidth = 180,
            MaxWidth = 280,
            MinHeight = 60,
            BoxShadow = new BoxShadows(new BoxShadow { Blur = 20, OffsetY = 10, Color = Color.FromArgb(0x55, 0, 0, 0) }),
            Child = _text,
            IsHitTestVisible = false,
        };

        Content = _border;
    }

    public void MoveToScreen(PixelPoint cursorScreen, int offsetX = 14, int offsetY = 14)
    {
        Position = new PixelPoint(cursorScreen.X + offsetX, cursorScreen.Y + offsetY);
    }

    public void SetTitle(string title) => _text.Text = title;

    private static IBrush GetAppBrush(string key, IBrush fallback)
    {
        if (Application.Current?.Resources.TryGetValue(key, out var v) == true && v is IBrush b) return b;
        return fallback;
    }
}
