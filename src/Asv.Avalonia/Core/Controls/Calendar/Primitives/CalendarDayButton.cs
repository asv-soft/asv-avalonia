using Avalonia.Automation;
using Avalonia.Automation.Peers;
using Avalonia.Controls;
using Avalonia.Controls.Metadata;

namespace Asv.Avalonia;

/// <summary>
/// Represents a day in the month grid of a <see cref="CalendarItem"/>.
/// </summary>
/// <remarks>
/// The data context is the represented date. A selected day covered by a blackout range
/// has both the <c>:selected</c> and <c>:unavailable</c> pseudo-classes.
/// </remarks>
[PseudoClasses(
    ":selected",
    ":today",
    ":inactive",
    ":start",
    ":end",
    ":left",
    ":right",
    ":range",
    ":unavailable"
)]
public sealed class CalendarDayButton : Button
{
    /// <summary>
    /// Gets a value indicating whether the day is selected.
    /// </summary>
    public bool IsSelected => Classes.Contains(":selected");

    /// <inheritdoc/>
    protected override AutomationPeer OnCreateAutomationPeer() =>
        new CalendarDayButtonAutomationPeer(this);

    internal void Update(Calendar owner, CalendarDayCell cell)
    {
        IsVisible = cell.Date.HasValue;
        if (cell.Date is not { } date)
        {
            return;
        }

        DataContext = date;
        AutomationProperties.SetName(this, owner.Strategy.FormatDate(date, "D"));
        PseudoClasses.Set(":current", date == owner.DisplayDate);
        Content = owner.Strategy.GetDay(date).ToString(owner.Culture);
        IsEnabled = owner.Context.CanChooseDay(date, owner.Anchor);
        var selected = owner.Selection.Contains(date);
        var unavailable = selected && owner.BlackoutDates.Contains(date);
        PseudoClasses.Set(":unavailable", unavailable);
        AutomationProperties.SetHelpText(this, unavailable ? RS.Calendar_Unavailable : null);
        var range = selected && owner.Selection.IsRange;
        var left =
            range
            && date > owner.Context.Bounds.Start
            && owner.Selection.Contains(date.AddDays(-1));
        var right =
            range && date < owner.Context.Bounds.End && owner.Selection.Contains(date.AddDays(1));
        PseudoClasses.Set(":selected", selected);
        PseudoClasses.Set(":range", range);
        PseudoClasses.Set(":start", range && !left);
        PseudoClasses.Set(":end", range && !right);
        PseudoClasses.Set(":left", left);
        PseudoClasses.Set(":right", right);
        PseudoClasses.Set(":today", owner.IsTodayHighlighted && date == DateTime.Today);
        PseudoClasses.Set(":inactive", cell.IsAdjacent);
    }
}
