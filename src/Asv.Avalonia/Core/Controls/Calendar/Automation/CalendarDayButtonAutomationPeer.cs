using Avalonia.Automation.Peers;
using Avalonia.Automation.Provider;
using Avalonia.Controls;
using Avalonia.VisualTree;

namespace Asv.Avalonia;

/// <summary>
/// Exposes a calendar day as a selectable item to UI Automation clients.
/// </summary>
/// <param name="button">The day button represented by this peer.</param>
public sealed class CalendarDayButtonAutomationPeer(CalendarDayButton button)
    : ButtonAutomationPeer(button),
        ISelectionItemProvider
{
    private Calendar? Calendar => button.FindAncestorOfType<Calendar>();

    /// <summary>
    /// Gets a value indicating whether the represented day is selected.
    /// </summary>
    public bool IsSelected => button.IsSelected;

    /// <summary>
    /// Gets the selection provider of the containing calendar, if available.
    /// </summary>
    public ISelectionProvider? SelectionContainer =>
        Calendar is { } calendar ? GetOrCreate(calendar) as ISelectionProvider : null;

    /// <summary>
    /// Selects the represented day in the month view.
    /// </summary>
    public void Select() => Update(false);

    /// <summary>
    /// Selects the day, preserving existing dates in multiple-range mode.
    /// </summary>
    public void AddToSelection() => Update(true);

    /// <summary>
    /// Removes the represented day from the selection.
    /// </summary>
    public void RemoveFromSelection()
    {
        if (GetSelectionTarget() is (var calendar, var date))
        {
            calendar.Selection.RemoveDay(date);
        }
    }

    private void Update(bool append)
    {
        if (
            GetSelectionTarget() is (var calendar, var date)
            && (!append || !calendar.Selection.Contains(date))
        )
        {
            calendar.Selection.Choose(date, calendar.Anchor, append: append);
        }
    }

    private (Calendar Calendar, DateTime Date)? GetSelectionTarget()
    {
        EnsureEnabled();
        return
            button.IsEffectivelyVisible
            && Calendar is { DisplayMode: CalendarMode.Month } calendar
            && button.DataContext is DateTime date
            ? (calendar, date)
            : null;
    }

    /// <inheritdoc/>
    protected override string GetClassNameCore() => nameof(CalendarDayButton);
}
