using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;

namespace Asv.Avalonia;

/// <summary>
/// Provides the previous and current dates for <see cref="Calendar.DisplayDateChanged"/>.
/// </summary>
/// <param name="removedDate">The previous display date.</param>
/// <param name="addedDate">The new display date.</param>
public sealed class CalendarDateChangedEventArgs(DateTime removedDate, DateTime addedDate)
    : EventArgs
{
    /// <summary>
    /// Gets the previous display date.
    /// </summary>
    public DateTime RemovedDate { get; } = removedDate;

    /// <summary>
    /// Gets the new display date.
    /// </summary>
    public DateTime AddedDate { get; } = addedDate;
}

public partial class Calendar
{
    private readonly CalendarNavigation _navigation;
    private DateTime? _anchor;
    private bool _navigating;
    private CalendarMode _returnMode;

    /// <summary>
    /// Occurs when <see cref="DisplayDate"/> changes.
    /// </summary>
    public event EventHandler<CalendarDateChangedEventArgs>? DisplayDateChanged;

    /// <summary>
    /// Occurs when <see cref="DisplayMode"/> changes.
    /// </summary>
    public event EventHandler<CalendarModeChangedEventArgs>? DisplayModeChanged;

    private CalendarMode Detail => Context.DetailMode;

    internal bool CanStep => _navigation.CanStep(DisplayMode);

    internal DateTime Anchor =>
        _anchor
        ?? (
            SelectedDate is { } selected && Context.Bounds.Contains(selected)
                ? selected
                : DisplayDate
        );

    private DateTime ClampDisplayDate(DateTime date) => Context.Clamp(date, SelectedDate);

    internal DateTime? Step(int direction)
    {
        Context.EnsureCurrentCalendar();
        return _navigation.Step(DisplayDate, DisplayMode, Anchor, SelectedDate, direction);
    }

    internal void Browse(DateTime date)
    {
        _anchor ??= Anchor;
        _navigating = true;
        try
        {
            SetCurrentValue(DisplayDateProperty, date);
        }
        finally
        {
            _navigating = false;
        }
    }

    internal void Open(CalendarMode mode)
    {
        if (mode == DisplayMode)
        {
            return;
        }

        if (mode == CalendarMode.Decade)
        {
            _returnMode = DisplayMode;
        }

        SetCurrentValue(DisplayModeProperty, mode);
    }

    internal bool PeriodEnabled(CalendarPeriod period) => PeriodTarget(period).HasValue;

    private DateTime? PeriodTarget(CalendarPeriod period)
    {
        var target = Context.ResolvePeriod(period.Start, DisplayMode, DisplayDate, Anchor);
        if (!YearVisible && Strategy.GetYear(target) != Strategy.GetYear(Anchor))
        {
            return null;
        }

        if (DisplayMode == Detail && SelectionMode != CalendarSelectionMode.None)
        {
            if (SelectionMode == CalendarSelectionMode.MultipleRange)
            {
                return Context.IsAllowed(target) ? target : Context.FirstAvailableDate(period);
            }

            return Selection.CanSelectPeriod(period, target) ? target : null;
        }

        // With no month grid, choosing a year must open the anchor month.
        if (DisplayMode == CalendarMode.Decade && !MonthVisible && DayVisible)
        {
            period = Strategy.GetMonthPeriod(target);
        }

        return Context.Bounds.Intersects(period) ? Context.Bounds.Clamp(target) : null;
    }

    private DateTime? PeriodTarget(DateTime date) =>
        PeriodTarget(
            DisplayMode == CalendarMode.Decade
                ? Strategy.GetYearPeriod(date)
                : Strategy.GetMonthPeriod(date)
        );

    internal void EnterPeriod(DateTime date, KeyModifiers modifiers)
    {
        if (!Strategy.SupportedRange.Contains(date) || PeriodTarget(date) is not { } target)
        {
            return;
        }

        if (DisplayMode == Detail)
        {
            Choose(target, modifiers);
            return;
        }

        var context = DataContext;
        Browse(target);

        if (ReferenceEquals(context, DataContext))
        {
            Open(_navigation.GetChildMode(DisplayMode, _returnMode));
        }
    }

    private void NavigationChanged(AvaloniaPropertyChangedEventArgs change)
    {
        if (
            change.Property == DayVisibleProperty
            || change.Property == MonthVisibleProperty
            || change.Property == YearVisibleProperty
        )
        {
            Context.SetVisibleParts(DayVisible, MonthVisible, YearVisible);
            Selection.ResetRange();
            _anchor = null;
            SetCurrentValue(DisplayModeProperty, Detail);
            SetCurrentValue(DisplayDateProperty, ClampDisplayDate(DisplayDate));
        }
        else if (change.Property == DisplayModeProperty)
        {
            if (!_navigation.IsModeVisible(DisplayMode))
            {
                SetCurrentValue(DisplayModeProperty, Detail);
                return;
            }

            NotifyDisplayModeChanged(change.GetOldValue<CalendarMode>());
        }
        else if (change.Property == DisplayDateProperty)
        {
            if (!_navigating)
            {
                _anchor = null;
            }
            NotifyDisplayDateChanged(change.GetOldValue<DateTime>());
        }
        else if (change.Property == SelectedDateProperty || change.Property == CultureProperty)
        {
            _anchor = null;
            if (!YearVisible || !MonthVisible)
            {
                SetCurrentValue(DisplayDateProperty, ClampDisplayDate(DisplayDate));
            }
        }
    }

    private void NotifyDisplayDateChanged(DateTime oldDate)
    {
        if (oldDate != DisplayDate)
        {
            DisplayDateChanged?.Invoke(this, new(oldDate, DisplayDate));
        }
    }

    private void NotifyDisplayModeChanged(CalendarMode oldMode)
    {
        if (oldMode != DisplayMode)
        {
            DisplayModeChanged?.Invoke(this, new(oldMode, DisplayMode));
        }
    }
}
