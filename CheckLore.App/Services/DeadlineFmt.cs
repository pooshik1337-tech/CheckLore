using System;
using System.Globalization;

namespace CheckLore.App.Services;

public static class DeadlineFmt
{
    public const string DisplayFormat = "dd.MM.yyyy";
    public const string StorageFormat = "yyyy-MM-dd";

    public static bool TryParse(string? value, out DateTime date)
    {
        date = default;
        if (string.IsNullOrWhiteSpace(value)) return false;
        var v = value.Trim();
        if (DateTime.TryParseExact(v, DisplayFormat, CultureInfo.InvariantCulture, DateTimeStyles.None, out date))
            return true;
        if (DateTime.TryParseExact(v, StorageFormat, CultureInfo.InvariantCulture, DateTimeStyles.None, out date))
            return true;
        // legacy/fallback
        return DateTime.TryParse(v, CultureInfo.InvariantCulture, DateTimeStyles.AllowWhiteSpaces, out date)
            || DateTime.TryParse(v, CultureInfo.CurrentCulture, DateTimeStyles.AllowWhiteSpaces, out date);
    }

    public static string? ToStorage(DateTime date) => date.ToString(StorageFormat, CultureInfo.InvariantCulture);

    public static string ToDisplay(DateTime date) => date.ToString(DisplayFormat, CultureInfo.InvariantCulture);

    public static string? ToDisplay(string? stored)
    {
        if (string.IsNullOrWhiteSpace(stored)) return null;
        return TryParse(stored, out var d) ? ToDisplay(d) : stored.Trim();
    }
}
