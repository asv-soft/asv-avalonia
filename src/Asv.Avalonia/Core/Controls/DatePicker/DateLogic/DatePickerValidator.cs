using System.Globalization;

namespace Asv.Avalonia;

/// <summary>Shared calendar rules for typed input and picker selections.</summary>
internal static class DatePickerValidator
{
    private static readonly Lazy<DateOnly> JapaneseMinimum = new(FindJapaneseMinimum);

    /// <summary>Shares the same hidden components between exact parsing and date resolution.</summary>
    public static DateOnly GetSourceDate(
        (DateOnly? Selected, DateOnly? Default) dates,
        DateOnly? today = null
    ) => dates.Selected ?? dates.Default ?? today ?? DateOnly.FromDateTime(DateTime.Today);

    /// <summary>Returns the first day for which the calendar can supply all date components.</summary>
    public static DateOnly GetMinimum(Calendar calendar) =>
        calendar is JapaneseCalendar
            ? JapaneseMinimum.Value
            : DateOnly.FromDateTime(calendar.MinSupportedDateTime);

    /// <summary>
    /// Platform era data can start later than the Japanese calendar's declared minimum.
    /// Probe once, since reading the year or formatting a day without an era throws.
    /// </summary>
    private static DateOnly FindJapaneseMinimum()
    {
        var calendar = new JapaneseCalendar();
        var day = calendar.MinSupportedDateTime;
        while (true)
        {
            try
            {
                calendar.GetEra(day);
                return DateOnly.FromDateTime(day);
            }
            catch (ArgumentOutOfRangeException)
            {
                day = day.AddDays(1);
            }
        }
    }

    /// <summary>Checks the calendar's representable range before reading its components.</summary>
    public static bool IsSupported(DateOnly date, Calendar calendar) =>
        date >= GetMinimum(calendar)
        && date <= DateOnly.FromDateTime(calendar.MaxSupportedDateTime);

    /// <summary>
    /// Applies a parsed date or converter result in the calendar used to display it.
    /// A single calendar month can span two Gregorian months.
    /// </summary>
    public static bool TryResolve(
        DateOnly source,
        DateOnly input,
        DateParts parts,
        Calendar calendar,
        out DateOnly result
    )
    {
        if (
            !IsSupported(input, calendar)
            || (parts != DateParts.All && !IsSupported(source, calendar))
        )
        {
            result = default;
            return false;
        }

        var value = input.ToDateTime(TimeOnly.MinValue);
        return TryResolve(
            source,
            parts,
            (calendar.GetDayOfMonth(value), calendar.GetMonth(value), calendar.GetYear(value)),
            calendar,
            calendar.GetEra(value),
            out result
        );
    }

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
    ) =>
        TryResolve(
            GetSourceDate((selectedDate, defaultDate), today),
            parts,
            components,
            CultureInfo.InvariantCulture.Calendar,
            Calendar.CurrentEra,
            out result
        );

    private static bool TryResolve(
        DateOnly source,
        DateParts parts,
        (int? Day, int? Month, int? Year) components,
        Calendar calendar,
        int era,
        out DateOnly result
    )
    {
        result = default;
        if (parts == DateParts.None || (parts & ~DateParts.All) != 0)
        {
            return false;
        }

        try
        {
            var basis = source.ToDateTime(TimeOnly.MinValue);
            var day = parts.HasFlag(DateParts.Day) ? components.Day : calendar.GetDayOfMonth(basis);
            var month = parts.HasFlag(DateParts.Month)
                ? components.Month
                : calendar.GetMonth(basis);
            var year = parts.HasFlag(DateParts.Year) ? components.Year : calendar.GetYear(basis);
            if (day is null || month is null || year is null)
            {
                return false;
            }

            var yearEra = parts.HasFlag(DateParts.Year) ? era : calendar.GetEra(basis);
            var resolved = calendar.ToDateTime(
                year.Value,
                month.Value,
                day.Value,
                0,
                0,
                0,
                0,
                yearEra
            );
            if (
                calendar.GetYear(resolved) != year
                || (yearEra != Calendar.CurrentEra && calendar.GetEra(resolved) != yearEra)
            )
            {
                return false;
            }

            result = DateOnly.FromDateTime(resolved);
            return true;
        }
        catch (ArgumentOutOfRangeException)
        {
            return false;
        }
    }

    /// <summary>
    /// Combines the day and clock time before applying the offset. At the UTC range
    /// boundaries, midnight may be out of range even when the final instant is valid.
    /// </summary>
    /// <returns>Null if the resulting UTC instant cannot be represented.</returns>
    public static DateTimeOffset? CreateDateTimeOffset(DateOnly day, DateTimeOffset? source)
    {
        var time = TimeOnly.FromTimeSpan(source?.TimeOfDay ?? TimeSpan.Zero);
        var local = day.ToDateTime(time);
        var offset = source?.Offset ?? TimeZoneInfo.Local.GetUtcOffset(local);
        try
        {
            return new DateTimeOffset(local, offset);
        }
        catch (ArgumentOutOfRangeException)
        {
            return null;
        }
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
