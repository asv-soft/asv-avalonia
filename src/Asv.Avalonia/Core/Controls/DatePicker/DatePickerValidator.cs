namespace Asv.Avalonia;

/// <summary>Shared calendar rules for typed input and picker selections.</summary>
internal static class DatePickerValidator
{
    /// <summary>
    /// Resolves editable components into a calendar date. Only hidden components
    /// fall back to the selection, the default date or today, in that order.
    /// </summary>
    /// <returns>
    /// <see langword="false"/> for an invalid mask, incomplete input or an impossible date.
    /// The caller must keep the original value on failure.
    /// </returns>
    public static bool TryResolve(
        DateOnly? selectedDate,
        DateOnly? defaultDate,
        DateParts parts,
        (int? Day, int? Month, int? Year) components,
        out DateOnly result,
        DateOnly? today = null
    )
    {
        result = default;
        if (parts == DateParts.None || (parts & ~DateParts.All) != 0)
        {
            return false;
        }

        var source = selectedDate ?? defaultDate ?? today ?? DateOnly.FromDateTime(DateTime.Today);
        var day = parts.HasFlag(DateParts.Day) ? components.Day : source.Day;
        var month = parts.HasFlag(DateParts.Month) ? components.Month : source.Month;
        var year = parts.HasFlag(DateParts.Year) ? components.Year : source.Year;

        if (year is null or < 1 or > 9999 || month is null or < 1 or > 12)
        {
            return false;
        }

        if (day is null or < 1 || day > DateTime.DaysInMonth(year.Value, month.Value))
        {
            return false;
        }

        result = new DateOnly(year.Value, month.Value, day.Value);
        return true;
    }

    /// <summary>
    /// Checks the inclusive date limits and excludes both endpoints of each blackout range.
    /// </summary>
    public static bool IsAllowed(
        DateOnly date,
        DateOnly? minDate,
        DateOnly? maxDate,
        IReadOnlyList<(DateOnly Start, DateOnly End)> blackoutDates
    )
    {
        if (date < minDate || date > maxDate)
        {
            return false;
        }

        foreach (var (start, end) in blackoutDates)
        {
            if (date >= start && date <= end)
            {
                return false;
            }
        }

        return true;
    }
}
