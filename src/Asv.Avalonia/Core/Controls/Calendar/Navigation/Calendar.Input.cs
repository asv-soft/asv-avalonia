using Avalonia.Controls;
using Avalonia.Input;

namespace Asv.Avalonia;

public partial class Calendar
{
    private int Columns => DisplayMode == CalendarMode.Month ? 7 : 3;

    /// <inheritdoc/>
    protected override void OnPointerWheelChanged(PointerWheelEventArgs e)
    {
        base.OnPointerWheelChanged(e);
        if (!e.Handled && e.Delta.Y != 0)
        {
            var up = e.Delta.Y > 0;
            var control = e.KeyModifiers.HasFlag(KeyModifiers.Control);
            var key = control ? (up ? Key.Down : Key.Up) : (up ? Key.PageUp : Key.PageDown);
            e.Handled = Navigate(key, control ? KeyModifiers.Control : KeyModifiers.None);
        }
    }

    /// <inheritdoc/>
    protected override void OnKeyDown(KeyEventArgs e)
    {
        base.OnKeyDown(e);
        if (!e.Handled)
        {
            e.Handled = Navigate(e.Key, e.KeyModifiers);
        }
    }

    private bool Navigate(Key key, KeyModifiers modifiers)
    {
        Context.EnsureCurrentCalendar();
        var control = modifiers.HasFlag(KeyModifiers.Control);
        DateTime? target;
        switch (key)
        {
            case Key.Up when control:
                Open(_navigation.GetParentMode(DisplayMode));
                return true;
            case Key.Down when control:
            case Key.Enter or Key.Space:
                Confirm(modifiers);
                return true;
            case Key.Left or Key.Right or Key.Up or Key.Down:
                target = _navigation.Move(DisplayDate, DisplayMode, ArrowOffset(key));
                break;
            case Key.PageUp or Key.PageDown:
                target = Step(key == Key.PageUp ? -1 : 1);
                break;
            case Key.Home or Key.End:
                target = _navigation.GetPeriodBoundary(
                    DisplayDate,
                    DisplayMode,
                    SelectedDate,
                    start: key == Key.Home
                );
                break;
            default:
                return false;
        }

        ApplyMovement(target, key, modifiers);
        return true;
    }

    private void Confirm(KeyModifiers modifiers)
    {
        if (DisplayMode != Detail)
        {
            if (PeriodTarget(DisplayDate).HasValue)
            {
                Open(_navigation.GetChildMode(DisplayMode));
            }
            return;
        }

        if (modifiers.HasFlag(KeyModifiers.Control))
        {
            return;
        }

        if (DisplayMode == CalendarMode.Month)
        {
            Choose(DisplayDate, modifiers);
            return;
        }

        EnterPeriod(DisplayDate, modifiers);
    }

    private int ArrowOffset(Key key) =>
        key switch
        {
            Key.Left => -1,
            Key.Right => 1,
            Key.Up => -Columns,
            Key.Down => Columns,
            _ => throw new ArgumentOutOfRangeException(nameof(key)),
        };

    private DateTime? FindNextEnabledPeriod(DateTime blocked, Key key)
    {
        // Only skip disabled periods within the grid currently shown.
        var cells = (
            DisplayMode == CalendarMode.Year
                ? CalendarGrid.BuildMonths(Strategy, DisplayDate)
                : CalendarGrid.BuildYears(Strategy, DisplayDate)
        ).ToArray();
        var index = Array.FindIndex(cells, cell => cell.Period?.Contains(blocked) == true);
        if (index < 0)
        {
            return null;
        }

        var step = ArrowOffset(key);
        for (var i = index + step; i >= 0 && i < cells.Length; i += step)
        {
            if (cells[i].Period is { } period && PeriodTarget(period) is { } target)
            {
                return target;
            }
        }
        return null;
    }

    private void ApplyMovement(DateTime? target, Key key, KeyModifiers modifiers)
    {
        var resolved =
            DisplayMode != CalendarMode.Month
            && key is Key.Left or Key.Right or Key.Up or Key.Down
            && target is { } cell
                ? PeriodTarget(cell) ?? FindNextEnabledPeriod(cell, key)
                : _navigation.ResolveTarget(target, DisplayMode, Anchor);
        if (resolved is not { } next)
        {
            return;
        }

        var shift = modifiers.HasFlag(KeyModifiers.Shift);
        if (
            DisplayMode != CalendarMode.Month
            || SelectionMode == CalendarSelectionMode.None
            || (!shift && key is Key.PageUp or Key.PageDown)
        )
        {
            Browse(next);
        }
        else if (shift && Selection.IsRange)
        {
            var append =
                SelectionMode == CalendarSelectionMode.MultipleRange
                && modifiers.HasFlag(KeyModifiers.Control);
            var pending = append ? Selection.PendingRangeStart : null;
            if (Selection.Choose(next, Anchor, pending ?? Anchor, append))
            {
                _anchor = pending ?? _anchor;
                Browse(next);
            }
        }
        else if (Selection.Choose(next, Anchor))
        {
            SetCurrentValue(DisplayDateProperty, next);
        }
    }
}
