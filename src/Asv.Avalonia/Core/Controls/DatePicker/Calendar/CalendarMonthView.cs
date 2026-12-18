using System.Globalization;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;

namespace Asv.Avalonia;

/// <summary>Reuses the same weekday labels and day cells while browsing months.</summary>
internal sealed class CalendarMonthView
{
    private readonly UniformGrid _labels;
    private readonly UniformGrid _grid;
    private readonly TextBlock[] _weekdays = new TextBlock[7];
    private readonly CalendarDayCell[] _days = new CalendarDayCell[6 * 7];

    public CalendarMonthView(INameScope parts)
    {
        _labels = parts.Get<UniformGrid>("PART_Weekdays");
        _grid = parts.Get<UniformGrid>("PART_Days");
        for (var i = 0; i < _weekdays.Length; i++)
        {
            _weekdays[i] = new TextBlock { Classes = { "weekday" } };
        }

        for (var i = 0; i < _days.Length; i++)
        {
            _days[i] = new CalendarDayCell();
        }

        _labels.Children.AddRange(_weekdays);
        _grid.Children.AddRange(_days);
    }

    public void Show(bool visible) => _labels.IsVisible = _grid.IsVisible = visible;

    public Button? FindDay(DateOnly date) =>
        _days.FirstOrDefault(cell => cell.Date == date && cell.IsEnabled);

    public Button? FirstEnabledDay =>
        _days.FirstOrDefault(cell => cell.IsEnabled && !cell.Classes.Contains(":inactive"));

    /// <summary>Cells outside the calendar's supported range stay empty.</summary>
    public void Update(
        CalendarEditor owner,
        CalendarMonth month,
        CultureInfo culture,
        DateOnly today
    )
    {
        var format = culture.DateTimeFormat;
        var start = owner.FirstDayOfWeek ?? format.FirstDayOfWeek;
        for (var i = 0; i < _weekdays.Length; i++)
        {
            var weekday = (DayOfWeek)(((int)start + i) % 7);
            _weekdays[i].Text = format.GetShortestDayName(weekday);
            AutomationProperties.SetName(_weekdays[i], format.GetDayName(weekday));
        }

        var min = format.Calendar.GetMinimumDate().DayNumber;
        var max = DateOnly.FromDateTime(format.Calendar.MaxSupportedDateTime).DayNumber;
        var offset = (month.Full.Start.DayOfWeek - start + 7) % 7;
        for (var i = 0; i < _days.Length; i++)
        {
            var number = month.Full.Start.DayNumber - offset + i;
            DateOnly? day = number >= min && number <= max ? DateOnly.FromDayNumber(number) : null;
            _days[i].Update(day, culture, owner, today, month);
        }
    }
}
