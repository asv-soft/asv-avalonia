namespace Asv.Avalonia;

internal readonly struct CalendarPeriodCell(CalendarPeriod? period, string label, bool isAdjacent)
{
    internal static CalendarPeriodCell Empty => new(null, string.Empty, false);

    internal CalendarPeriod? Period { get; } = period;
    internal string Label { get; } = label;
    internal bool IsAdjacent { get; } = isAdjacent;
}
