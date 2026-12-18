using Avalonia.Controls;
using Avalonia.Controls.Metadata;

namespace Asv.Avalonia;

/// <summary>Represents a month or year that can be opened for browsing or selected directly.</summary>
[PseudoClasses(":selected", ":inactive", ":today", ":blackout")]
internal sealed class CalendarPeriodCell : Button
{
    public CalendarPeriodCell()
    {
        Classes.Add("period");
    }

    protected override Type StyleKeyOverride => typeof(Button);

    public CalendarPeriod Period { get; private set; }

    /// <summary>The date to open, which may be in a fixed month for day-and-year selection.</summary>
    public DateOnly? Target { get; private set; }

    public void Update(
        CalendarEditor owner,
        CalendarPeriod period,
        DateOnly today,
        DateOnly? target,
        bool available,
        bool adjacent
    )
    {
        Period = period;
        Target = target;
        IsEnabled = target.HasValue && (owner.Mode != owner.SelectionMode || available);
        PseudoClasses.Set(":selected", period.Contains(owner.SelectedDate));
        PseudoClasses.Set(":today", owner.IsTodayHighlighted && period.Contains(today));
        PseudoClasses.Set(":inactive", adjacent);
        PseudoClasses.Set(":blackout", !available);
    }
}
