using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Controls.Metadata;

namespace Asv.Avalonia;

/// <summary>
/// Represents a month or year in a <see cref="CalendarItem"/> grid.
/// </summary>
/// <remarks>
/// The data context is the first date of the represented period. The <c>:unavailable</c>
/// pseudo-class marks periods containing a selected date that falls in a blackout range.
/// </remarks>
[PseudoClasses(":selected", ":inactive", ":unavailable")]
public sealed class CalendarButton : Button
{
    internal void Update(Calendar owner, CalendarPeriodCell cell)
    {
        IsVisible = cell.Period.HasValue;
        if (cell.Period is not { } period)
        {
            return;
        }

        DataContext = period.Start;
        Content = cell.Label;
        IsEnabled = owner.PeriodEnabled(period);
        var conflict =
            owner.HasInvalidSelection
            && owner.SelectedDates.Any(date =>
                period.Contains(date) && owner.BlackoutDates.Contains(date)
            );
        PseudoClasses.Set(":unavailable", conflict);
        AutomationProperties.SetHelpText(this, conflict ? RS.Calendar_PeriodConflict : null);
        PseudoClasses.Set(":current", period.Contains(owner.DisplayDate));
        PseudoClasses.Set(":inactive", cell.IsAdjacent);
        PseudoClasses.Set(":selected", owner.SelectedDates.Any(period.Contains));
    }
}
