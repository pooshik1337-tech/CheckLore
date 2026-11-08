using System;
using System.Globalization;
using Avalonia.Media;

namespace CheckLore.App.Services;

/// <summary>
/// Цвета в данных Electron записаны в CSS-формате:
/// #RGB, #RGBA, #RRGGBB, #RRGGBBAA, rgb(...), rgba(...).
/// Avalonia Color.Parse для 8-значных строк ожидает #AARRGGBB, поэтому
/// разбираем CSS-порядок сами — иначе карточки становятся зелёными.
/// </summary>
public static class CssColor
{
    public static Color Parse(string? value, Color fallback)
    {
        if (string.IsNullOrWhiteSpace(value)) return fallback;
        var s = value.Trim();

        try
        {
            if (s.StartsWith('#')) return ParseHex(s);
            if (s.StartsWith("rgba(", StringComparison.OrdinalIgnoreCase) ||
                s.StartsWith("rgb(", StringComparison.OrdinalIgnoreCase))
                return ParseRgb(s);
            return Color.Parse(s);
        }
        catch
        {
            return fallback;
        }
    }

    public static IBrush Brush(string? value, string fallback)
        => new SolidColorBrush(Parse(value, Parse(fallback, Colors.Gray)));

    public static Color WithAlpha(Color color, byte alpha)
        => Color.FromArgb(alpha, color.R, color.G, color.B);

    public static Color WithAlpha(string? value, double alpha, Color fallback)
    {
        var c = Parse(value, fallback);
        return Color.FromArgb((byte)Math.Clamp(alpha * 255, 0, 255), c.R, c.G, c.B);
    }

    private static Color ParseHex(string s)
    {
        var hex = s[1..];
        return hex.Length switch
        {
            3 => Color.FromRgb(Nib(hex[0]), Nib(hex[1]), Nib(hex[2])),
            4 => Color.FromArgb(Nib(hex[3]), Nib(hex[0]), Nib(hex[1]), Nib(hex[2])),
            6 => Color.FromRgb(Byte(hex, 0), Byte(hex, 2), Byte(hex, 4)),
            8 => Color.FromArgb(Byte(hex, 6), Byte(hex, 0), Byte(hex, 2), Byte(hex, 4)),
            _ => Color.Parse(s),
        };
    }

    private static Color ParseRgb(string s)
    {
        var open = s.IndexOf('(');
        var close = s.LastIndexOf(')');
        var body = s[(open + 1)..close];
        var parts = body.Split(new[] { ',', '/', ' ' }, StringSplitOptions.RemoveEmptyEntries);
        if (parts.Length < 3) return Colors.Gray;

        byte Channel(string p)
        {
            p = p.Trim();
            if (p.EndsWith('%'))
                return (byte)Math.Clamp(double.Parse(p[..^1], CultureInfo.InvariantCulture) * 2.55, 0, 255);
            return (byte)Math.Clamp(double.Parse(p, CultureInfo.InvariantCulture), 0, 255);
        }

        var r = Channel(parts[0]);
        var g = Channel(parts[1]);
        var b = Channel(parts[2]);
        var a = parts.Length >= 4
            ? (byte)Math.Clamp(double.Parse(parts[3], CultureInfo.InvariantCulture) * 255, 0, 255)
            : (byte)255;
        return Color.FromArgb(a, r, g, b);
    }

    private static byte Nib(char c) => (byte)(Convert.ToInt32(c.ToString(), 16) * 17);

    private static byte Byte(string hex, int index)
        => byte.Parse(hex.Substring(index, 2), NumberStyles.HexNumber, CultureInfo.InvariantCulture);
}
