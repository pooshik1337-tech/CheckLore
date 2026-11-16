using System;
using Avalonia.Controls;
using Avalonia.Media;

namespace CheckLore.App.Services;

/// <summary>
/// Палитра для выбора цвета связей: серые тона + весь цветовой круг
/// с несколькими уровнями насыщенности и яркости (16 колонок × 13 строк).
/// Сетка подобрана под область палитры ColorPicker (326×264), поэтому
/// ячейки получаются почти квадратными (~20×20) и удобны для клика.
/// </summary>
public sealed class FullColorPalette : IColorPalette
{
    private const int HueCount = 15;
    private const int Rows = 13;

    /// <summary>Колонки: 1 градация серого + 15 оттенков цветового круга.</summary>
    public int ColorCount => HueCount + 1;

    /// <summary>Строки: 7 светлых/насыщенных уровней + 6 затемнённых.</summary>
    public int ShadeCount => Rows;

    public Color GetColor(int colorIndex, int shadeIndex)
    {
        colorIndex = Math.Clamp(colorIndex, 0, ColorCount - 1);
        shadeIndex = Math.Clamp(shadeIndex, 0, ShadeCount - 1);

        // Первая колонка — серый от белого к чёрному.
        if (colorIndex == 0)
        {
            var level = 1.0 - shadeIndex / (double)(ShadeCount - 1);
            var b = (byte)Math.Round(level * 255.0);
            return Color.FromArgb(255, b, b, b);
        }

        var hue = (colorIndex - 1) * 360.0 / HueCount;

        double saturation;
        double value;
        if (shadeIndex < 7)
        {
            // Пастельные → максимально насыщенные оттенки.
            value = 1.0;
            saturation = 0.15 + shadeIndex * (0.85 / 6.0);
        }
        else
        {
            // Затемнённые оттенки.
            saturation = 1.0;
            value = 0.82 - (shadeIndex - 7) * (0.57 / 5.0);
        }

        var rgb = new HsvColor(1.0, hue, saturation, value).ToRgb();
        return Color.FromArgb(255, rgb.R, rgb.G, rgb.B);
    }
}
