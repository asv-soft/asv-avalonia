namespace Asv.Avalonia;

internal readonly record struct CalendarPeriod
{
    internal CalendarPeriod(DateTime start, DateTime end)
    {
        Start = start.Date;
        End = end.Date;
    }

    internal DateTime Start { get; }
    internal DateTime End { get; }
    internal int DaysCount => (End - Start).Days + 1;

    internal bool Contains(DateTime date) => Start <= date.Date && date.Date <= End;

    internal bool Contains(CalendarPeriod other) => Start <= other.Start && other.End <= End;

    internal bool Intersects(CalendarPeriod other) => Start <= other.End && other.Start <= End;

    internal DateTime Clamp(DateTime date) =>
        new(Math.Clamp(date.Date.Ticks, Start.Ticks, End.Ticks));
}
