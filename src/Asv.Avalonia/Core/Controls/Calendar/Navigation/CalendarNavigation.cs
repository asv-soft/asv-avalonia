using Avalonia.Controls;

namespace Asv.Avalonia;

internal sealed class CalendarNavigation(CalendarContext context)
{
    internal bool IsModeVisible(CalendarMode mode) =>
        mode switch
        {
            CalendarMode.Month => context.DayVisible,
            CalendarMode.Year => context.MonthVisible,
            CalendarMode.Decade => context.YearVisible || context.DetailMode == CalendarMode.Decade,
            _ => true,
        };

    internal CalendarMode GetParentMode(CalendarMode mode) =>
        mode switch
        {
            CalendarMode.Month when context.MonthVisible => CalendarMode.Year,
            CalendarMode.Month or CalendarMode.Year when context.YearVisible => CalendarMode.Decade,
            _ => mode,
        };

    internal CalendarMode GetChildMode(CalendarMode mode, CalendarMode? returnMode = null)
    {
        if (
            mode == CalendarMode.Decade
            && context.MonthVisible
            && returnMode is null or CalendarMode.Year
        )
        {
            return CalendarMode.Year;
        }

        return context.DetailMode;
    }

    internal bool CanStep(CalendarMode mode) =>
        mode == CalendarMode.Decade
        || context.YearVisible
        || (mode == CalendarMode.Month && context.MonthVisible);

    internal DateTime? Step(
        DateTime date,
        CalendarMode mode,
        DateTime anchor,
        DateTime? selectedDate,
        int direction
    )
    {
        if (!CanStep(mode))
        {
            return null;
        }

        var strategy = context.Strategy;
        var next = mode switch
        {
            CalendarMode.Month when context.MonthVisible => strategy.AddMonths(date, direction),
            CalendarMode.Decade => strategy.AddYears(date, 10 * direction)
                ?? (direction > 0 ? context.Bounds.End : context.Bounds.Start),
            _ => strategy.AddYears(date, direction),
        };

        if (
            next is not { } target
            || (!context.YearVisible && strategy.GetYear(target) != strategy.GetYear(anchor))
        )
        {
            return null;
        }

        if (mode == CalendarMode.Decade)
        {
            var result = context.Clamp(target, selectedDate);
            return strategy.GetYear(result) / 10 == strategy.GetYear(date) / 10 ? null : result;
        }

        if (!context.MonthVisible)
        {
            target = strategy.WithYear(anchor, target);
        }

        var period = GetDisplayPeriod(target, mode);
        return period.Intersects(context.Bounds) ? context.Clamp(target, selectedDate) : null;
    }

    internal DateTime? Move(DateTime date, CalendarMode mode, int offset) =>
        mode switch
        {
            CalendarMode.Month => MoveDay(date, offset),
            CalendarMode.Year => context.Strategy.AddMonths(date, offset),
            _ => context.Strategy.AddYears(date, offset),
        };

    internal DateTime GetPeriodBoundary(
        DateTime date,
        CalendarMode mode,
        DateTime? selectedDate,
        bool start
    )
    {
        DateTime target;
        if (mode == CalendarMode.Decade)
        {
            var strategy = context.Strategy;
            var offset = (start ? 0 : 9) - (strategy.GetYear(date) % 10);
            target =
                strategy.AddYears(date, offset)
                ?? (start ? context.Bounds.Start : context.Bounds.End);
        }
        else
        {
            var period = GetDisplayPeriod(date, mode);
            target = start ? period.Start : period.End;
        }

        return context.Clamp(target, selectedDate);
    }

    internal DateTime? ResolveTarget(DateTime? target, CalendarMode mode, DateTime anchor)
    {
        if (target is not { } date)
        {
            return null;
        }

        if (mode == CalendarMode.Decade && !context.MonthVisible)
        {
            date = context.Strategy.WithYear(anchor, date);
        }

        return context.Bounds.Contains(date) && context.MatchesVisibleParts(date, anchor)
            ? date
            : null;
    }

    private CalendarPeriod GetDisplayPeriod(DateTime date, CalendarMode mode) =>
        mode == CalendarMode.Year
            ? context.Strategy.GetYearPeriod(date)
            : context.Strategy.GetMonthPeriod(date);

    private DateTime? MoveDay(DateTime date, int offset)
    {
        var bounds = context.Bounds;
        if (offset < (bounds.Start - date).Days || offset > (bounds.End - date).Days)
        {
            return null;
        }

        var next = date.AddDays(offset);
        var limit = offset < 0 ? bounds.Start : bounds.End;
        return context.BlackoutDates.FindAvailableDate(next, limit);
    }
}
