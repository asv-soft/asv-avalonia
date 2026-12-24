namespace Asv.Avalonia;

internal readonly struct CalendarDayCell(DateTime? date, bool isAdjacent)
{
    internal DateTime? Date { get; } = date;
    internal bool IsAdjacent { get; } = isAdjacent;
}
