using System;
using System.Globalization;
using Avalonia.Data.Converters;
using CheckLore.App.Services;

namespace CheckLore.App.Converters;

public sealed class TypeEqualsConverter : IValueConverter
{
    public object Convert(object? value, Type targetType, object? parameter, CultureInfo culture)
        => value?.ToString() == parameter?.ToString();

    public object ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture)
        => throw new NotSupportedException();
}

public sealed class StatusToColorConverter : IValueConverter
{
    public object Convert(object? value, Type targetType, object? parameter, CultureInfo culture)
    {
        var status = value?.ToString() ?? "";
        return status switch
        {
            "todo"        => "#6b7280",
            "in_progress" => "#3b82f6",
            "done"        => "#16a34a",
            "cancelled"   => "#b91c1c",
            _             => "#8b5cf6",
        };
    }

    public object ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture)
        => throw new NotSupportedException();
}

public sealed class StringNotEmptyConverter : IValueConverter
{
    public object Convert(object? value, Type targetType, object? parameter, CultureInfo culture)
        => !string.IsNullOrWhiteSpace(value?.ToString());

    public object ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture)
        => throw new NotSupportedException();
}

public sealed class StatusToLabelConverter : IValueConverter
{
    public object Convert(object? value, Type targetType, object? parameter, CultureInfo culture)
    {
        var status = value?.ToString() ?? "";
        return status switch
        {
            "todo"        => Loc.T("status_todo").ToUpperInvariant(),
            "in_progress" => Loc.T("status_in_progress").ToUpperInvariant(),
            "done"        => Loc.T("status_done").ToUpperInvariant(),
            "cancelled"   => Loc.T("status_cancelled").ToUpperInvariant(),
            _             => status.ToUpperInvariant(),
        };
    }

    public object ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture)
        => throw new NotSupportedException();
}
