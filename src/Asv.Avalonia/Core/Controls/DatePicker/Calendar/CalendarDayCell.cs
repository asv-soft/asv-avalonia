using System.Globalization;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Controls.Metadata;
using Avalonia.Controls.Primitives;

namespace Asv.Avalonia;

/// <summary>
/// Uses the day states of <see cref="CalendarDayButton"/> with a nullable calendar date.
/// The native button's owner and state setters are internal to Avalonia.
/// </summary>
[PseudoClasses(":selected", ":inactive", ":today", ":blackout")]
internal sealed class CalendarDayCell : Button
{
    public CalendarDayCell()
    {
        Classes.Add("day");
    }

    protected override Type StyleKeyOverride => typeof(Button);

    /// <summary>Empty cells preserve the weekday columns at the calendar's boundaries.</summary>
    public DateOnly? Date { get; private set; }

    public void Update(
        DateOnly? date,
        CultureInfo culture,
        CalendarEditor owner,
        DateOnly today,
        CalendarMonth month
    )
    {
        Date = date;
        Content = date?.ToString("%d", culture);
        AutomationProperties.SetName(this, date?.ToString("D", culture) ?? string.Empty);
        IsEnabled = date is { } day && month.Allows(day) && owner.CanSelectDay(day);
        PseudoClasses.Set(":inactive", !month.Full.Contains(date));
        PseudoClasses.Set(":selected", date.HasValue && date == owner.SelectedDate);
        PseudoClasses.Set(":today", owner.IsTodayHighlighted && date == today);
        PseudoClasses.Set(":blackout", date.HasValue && !IsEnabled);
    }
}
