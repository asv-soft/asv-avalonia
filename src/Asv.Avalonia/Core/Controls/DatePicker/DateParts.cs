namespace Asv.Avalonia;

/// <summary>
/// Specifies which components of a calendar date the user can edit.
/// Components outside the selection retain their values from the source date.
/// </summary>
[Flags]
public enum DateParts
{
    /// <summary>The empty mask cannot resolve a date.</summary>
    None = 0,

    Day = 1,
    Month = 2,
    Year = 4,
    DayMonth = Day | Month,
    MonthYear = Month | Year,
    DayYear = Day | Year,
    All = Day | Month | Year,
}
