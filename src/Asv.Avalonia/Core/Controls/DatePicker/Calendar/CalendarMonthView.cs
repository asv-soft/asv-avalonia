using System.Globalization;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Input;

namespace Asv.Avalonia;

/// <summary>
/// Adapts the month view of Avalonia's <see cref="CalendarItem"/> to the editor's calendar.
/// Each template owns one set of cells that stays in place while browsing.
/// </summary>
internal sealed class CalendarMonthView
{
    private readonly TextBlock _header;
    private readonly TextBlock _unavailable;
    private readonly TextBlock[] _weekdays = new TextBlock[7];
    private readonly CalendarDayCell[] _days = new CalendarDayCell[6 * 7];

    public CalendarMonthView(INameScope parts)
    {
        _header = parts.Get<TextBlock>("PART_Header");
        _unavailable = parts.Get<TextBlock>("PART_Unavailable");
        PreviousButton = parts.Get<Button>("PART_PreviousButton");
        NextButton = parts.Get<Button>("PART_NextButton");
        TodayButton = parts.Get<Button>("PART_TodayButton");
        ClearButton = parts.Get<Button>("PART_ClearButton");

        for (var i = 0; i < _weekdays.Length; i++)
        {
            _weekdays[i] = new TextBlock { Classes = { "weekday" } };
        }

        for (var i = 0; i < _days.Length; i++)
        {
            _days[i] = new CalendarDayCell();
        }

        parts.Get<UniformGrid>("PART_Weekdays").Children.AddRange(_weekdays);
        parts.Get<UniformGrid>("PART_Days").Children.AddRange(_days);
    }

    public Button PreviousButton { get; }
    public Button NextButton { get; }
    public Button TodayButton { get; }
    public Button ClearButton { get; }
    public DateOnly? PreviousMonth { get; private set; }
    public DateOnly? NextMonth { get; private set; }

    /// <summary>Follows the chosen date when a month change reuses the focused cell for a different day.</summary>
    public void FocusDay(DateOnly date, NavigationMethod method) =>
        _days.FirstOrDefault(cell => cell.Date == date)?.Focus(method);

    /// <summary>
    /// Uses day numbers for the grid so cells beyond a calendar boundary can stay empty
    /// without constructing dates outside the supported range. Day zero is a Monday.
    /// </summary>
    public void Update(CalendarEditor owner, DateOnly? displayDate)
    {
        var culture = owner.Culture ?? CultureInfo.CurrentCulture;
        var format = culture.DateTimeFormat;
        var calendar = format.Calendar;
        var today = DateOnly.FromDateTime(DateTime.Today);
        var date =
            displayDate
            ?? DatePickerValidator.GetSourceDate((owner.SelectedDate, owner.DefaultDate), today);
        var min = DatePickerValidator.GetMinimum(calendar).DayNumber;
        var max = DateOnly.FromDateTime(calendar.MaxSupportedDateTime).DayNumber;
        var anchor = DateOnly.FromDayNumber(Math.Clamp(date.DayNumber, min, max));
        var value = anchor.ToDateTime(TimeOnly.MinValue);
        var first = anchor.DayNumber - calendar.GetDayOfMonth(value) + 1;
        var count = calendar.GetDaysInMonth(
            calendar.GetYear(value),
            calendar.GetMonth(value),
            calendar.GetEra(value)
        );
        var next = first + count;
        var title = anchor.ToString("Y", culture);
        _unavailable.IsVisible =
            owner.SelectedDate is { } selected
            && !DatePickerValidator.IsSupported(selected, calendar);
        _header.Text = culture.TextInfo.ToUpper(title[..1]) + title[1..];
        PreviousMonth = first > min ? DateOnly.FromDayNumber(first - 1) : null;
        NextMonth = next <= max ? DateOnly.FromDayNumber(next) : null;
        PreviousButton.IsEnabled = PreviousMonth.HasValue;
        NextButton.IsEnabled = NextMonth.HasValue;
        TodayButton.IsEnabled =
            DatePickerValidator.IsSupported(today, calendar) && owner.IsAllowed(today);
        ClearButton.IsEnabled = owner.SelectedDate.HasValue;

        var start = owner.FirstDayOfWeek ?? format.FirstDayOfWeek;
        UpdateWeekdays(format, start);

        var firstWeekday = (first + (int)DayOfWeek.Monday) % 7;
        var offset = (firstWeekday - (int)start + 7) % 7;
        for (var i = 0; i < _days.Length; i++)
        {
            var number = first - offset + i;
            DateOnly? day = number >= min && number <= max ? DateOnly.FromDayNumber(number) : null;
            _days[i].Update(day, culture, owner, today, number < first || number >= next);
        }
    }

    private void UpdateWeekdays(DateTimeFormatInfo format, DayOfWeek start)
    {
        for (var i = 0; i < _weekdays.Length; i++)
        {
            var weekday = (DayOfWeek)(((int)start + i) % 7);
            _weekdays[i].Text = format.GetShortestDayName(weekday);
            AutomationProperties.SetName(_weekdays[i], format.GetDayName(weekday));
        }
    }
}
