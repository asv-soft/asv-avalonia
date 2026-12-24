using Avalonia.Automation;
using Avalonia.Automation.Peers;
using Avalonia.Automation.Provider;
using Avalonia.VisualTree;

namespace Asv.Avalonia;

/// <summary>
/// Exposes calendar selection and its formatted value to UI Automation clients.
/// </summary>
public sealed class CalendarAutomationPeer
    : ControlAutomationPeer,
        ISelectionProvider,
        IValueProvider
{
    private readonly Calendar _calendar;

    /// <summary>
    /// Initializes a new instance of the <see cref="CalendarAutomationPeer"/> class.
    /// </summary>
    /// <param name="calendar">The calendar represented by this peer.</param>
    public CalendarAutomationPeer(Calendar calendar)
        : base(calendar)
    {
        _calendar = calendar;
        calendar.SelectedDatesChanged += (_, _) =>
        {
            RaisePropertyChangedEvent(SelectionPatternIdentifiers.SelectionProperty, null, null);
            RaisePropertyChangedEvent(ValuePatternIdentifiers.ValueProperty, null, null);
        };
    }

    /// <summary>
    /// Gets a value indicating whether the current selection mode allows multiple days.
    /// </summary>
    public bool CanSelectMultiple => _calendar.Selection.IsRange;

    /// <summary>
    /// Gets a value indicating whether the calendar requires a nonempty selection.
    /// </summary>
    public bool IsSelectionRequired => false;

    /// <summary>
    /// Gets a value indicating whether the formatted value is read-only.
    /// </summary>
    public bool IsReadOnly => true;

    /// <summary>
    /// Gets all selected dates as text separated by the culture's list separator.
    /// </summary>
    /// <remarks>
    /// Dates use the culture's short date format. Dates outside the active calendar's
    /// supported range use the invariant <c>yyyy-MM-dd</c> format.
    /// </remarks>
    public string Value =>
        string.Join(
            _calendar.Culture.TextInfo.ListSeparator + " ",
            _calendar.SelectedDates.Select(d => _calendar.Strategy.FormatDate(d, "d"))
        );

    /// <summary>
    /// Returns automation peers for the selected day buttons currently visible in the calendar.
    /// </summary>
    /// <remarks>
    /// Use <see cref="Value"/> for a formatted list that includes selected dates outside the view.
    /// </remarks>
    /// <returns>One peer for each visible selected day, or an empty list.</returns>
    public IReadOnlyList<AutomationPeer> GetSelection() =>
        _calendar
            .GetVisualDescendants()
            .OfType<CalendarDayButton>()
            .Where(day => day.IsEffectivelyVisible && day.IsSelected)
            .Select(GetOrCreate)
            .ToArray();

    /// <summary>
    /// Throws <see cref="NotSupportedException"/> because the calendar value is read-only.
    /// </summary>
    /// <param name="value">The text supplied by the automation client.</param>
    /// <exception cref="NotSupportedException">The calendar does not accept a text value.</exception>
    public void SetValue(string? value) => throw new NotSupportedException();

    /// <inheritdoc/>
    protected override AutomationControlType GetAutomationControlTypeCore() =>
        AutomationControlType.Calendar;

    /// <inheritdoc/>
    protected override string GetClassNameCore() => nameof(Calendar);
}
