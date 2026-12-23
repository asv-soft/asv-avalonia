using System.Globalization;
using Avalonia.Controls;

namespace Asv.Avalonia;

internal sealed class CalendarContext
{
    private CalendarStrategy _strategy;
    private CalendarPeriod _displayRange = new(DateTime.MinValue, DateTime.MaxValue);
    private CalendarPeriod _bounds;

    internal CalendarContext(CultureInfo culture)
    {
        _strategy = CalendarStrategy.Create(culture);
        _bounds = _strategy.SupportedRange;
    }

    internal CultureInfo Culture => _strategy.Culture;

    internal CalendarStrategy Strategy
    {
        get
        {
            EnsureCurrentCalendar();
            return _strategy;
        }
    }

    internal CalendarPeriod Bounds
    {
        get
        {
            EnsureCurrentCalendar();
            return _bounds;
        }
    }

    internal CalendarBlackoutDatesCollection BlackoutDates { get; } = new();
    internal bool DayVisible { get; private set; } = true;
    internal bool MonthVisible { get; private set; } = true;
    internal bool YearVisible { get; private set; } = true;
    internal CalendarMode DetailMode =>
        DayVisible ? CalendarMode.Month
        : MonthVisible ? CalendarMode.Year
        : CalendarMode.Decade;

    internal event Action? CalendarChanged;

    internal void SetCulture(CultureInfo culture)
    {
        _strategy = CalendarStrategy.Create(culture);
        UpdateBounds();
    }

    internal void EnsureCurrentCalendar()
    {
        // DateTimeFormat.Calendar can change without replacing the CultureInfo instance.
        if (!_strategy.IsCurrent)
        {
            SetCulture(Culture);
            CalendarChanged?.Invoke();
        }
    }

    internal void SetBounds(DateTime? start, DateTime? end)
    {
        _displayRange = new CalendarPeriod(start ?? DateTime.MinValue, end ?? DateTime.MaxValue);
        UpdateBounds();
    }

    private void UpdateBounds()
    {
        var supported = _strategy.SupportedRange;
        _bounds = new CalendarPeriod(
            supported.Clamp(_displayRange.Start),
            supported.Clamp(_displayRange.End)
        );
    }

    internal void SetVisibleParts(bool day, bool month, bool year)
    {
        DayVisible = day;
        MonthVisible = month;
        YearVisible = year;
    }

    internal bool IsAllowed(DateTime date) =>
        Bounds.Contains(date) && !BlackoutDates.Contains(date);

    internal bool IsPeriodAvailable(CalendarPeriod period) => FirstAvailableDate(period).HasValue;

    internal DateTime? FirstAvailableDate(CalendarPeriod period)
    {
        var bounds = Bounds;
        return bounds.Intersects(period)
            ? BlackoutDates.FindAvailableDate(bounds.Clamp(period.Start), bounds.Clamp(period.End))
            : null;
    }

    internal bool IsEntirePeriodAvailable(CalendarPeriod period) =>
        Bounds.Contains(period)
        && !BlackoutDates.Any(range =>
            period.Intersects(new CalendarPeriod(range.Start, range.End))
        );

    internal bool MatchesVisibleParts(DateTime day, DateTime anchor) =>
        (YearVisible || Strategy.GetYear(day) == Strategy.GetYear(anchor))
        && (
            MonthVisible
            || Strategy.GetMonth(day) == Strategy.GetMonth(Strategy.WithYear(anchor, day))
        );

    internal bool CanChooseDay(DateTime day, DateTime anchor) =>
        IsAllowed(day) && MatchesVisibleParts(day, anchor);

    internal DateTime Clamp(DateTime date, DateTime? selectedDate)
    {
        var strategy = Strategy;
        date = strategy.SupportedRange.Clamp(date);
        if (selectedDate is { } selected && Bounds.Contains(selected))
        {
            if (!YearVisible)
            {
                date = strategy.WithYear(date, selected);
            }
            if (!MonthVisible)
            {
                date = strategy.WithDay(strategy.WithYear(selected, date), strategy.GetDay(date));
            }
        }
        return Bounds.Clamp(date);
    }

    internal DateTime ResolvePeriod(
        DateTime date,
        CalendarMode mode,
        DateTime display,
        DateTime anchor
    ) =>
        mode == CalendarMode.Decade
            ? Strategy.WithYear(MonthVisible ? display : anchor, date)
            : Strategy.WithDay(date, Strategy.GetDay(DayVisible ? display : anchor));
}
