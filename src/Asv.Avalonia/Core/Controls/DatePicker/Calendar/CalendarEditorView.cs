using System.Globalization;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Input;
using Calendar = System.Globalization.Calendar;

namespace Asv.Avalonia;

/// <summary>Coordinates the header and grids for the three Avalonia calendar modes.</summary>
internal sealed class CalendarEditorView
{
    private readonly TextBlock _header;
    private readonly TextBlock _unavailable;
    private readonly CalendarMonthView _month;
    private readonly UniformGrid _periods;
    private readonly CalendarPeriodCell[] _cells = new CalendarPeriodCell[13];

    public CalendarEditorView(INameScope parts)
    {
        _header = parts.Get<TextBlock>("PART_Header");
        _unavailable = parts.Get<TextBlock>("PART_Unavailable");
        HeaderButton = parts.Get<Button>("PART_HeaderButton");
        PreviousButton = parts.Get<Button>("PART_PreviousButton");
        NextButton = parts.Get<Button>("PART_NextButton");
        TodayButton = parts.Get<Button>("PART_TodayButton");
        ClearButton = parts.Get<Button>("PART_ClearButton");
        _month = new CalendarMonthView(parts);
        _periods = parts.Get<UniformGrid>("PART_Periods");
        for (var i = 0; i < _cells.Length; i++)
        {
            _cells[i] = new CalendarPeriodCell();
        }

        _periods.Children.AddRange(_cells);
    }

    public Button HeaderButton { get; }
    public Button PreviousButton { get; }
    public Button NextButton { get; }
    public Button TodayButton { get; }
    public Button ClearButton { get; }
    public DateOnly? Previous { get; private set; }
    public DateOnly? Next { get; private set; }

    /// <summary>External updates must not substitute another date when the new one is disabled.</summary>
    public Button? FindDate(DateOnly date) =>
        _periods.IsVisible
            ? _cells.FirstOrDefault(cell =>
                cell.IsVisible && cell.IsEnabled && cell.Period.Contains(date)
            )
            : _month.FindDay(date);

    /// <summary>Opening a grid also allows focusing its first available cell or action.</summary>
    public bool FocusDate(DateOnly date, NavigationMethod method)
    {
        var target =
            FindDate(date)
            ?? (
                _periods.IsVisible
                    ? _cells.FirstOrDefault(cell => cell.IsVisible && cell.IsEnabled)
                    : _month.FirstEnabledDay
            );
        target ??= new[]
        {
            HeaderButton,
            NextButton,
            PreviousButton,
            TodayButton,
            ClearButton,
        }.FirstOrDefault(button =>
            button.Focusable && button.IsEffectivelyVisible && button.IsEffectivelyEnabled
        );
        return target?.Focus(method) == true;
    }

    public void Update(CalendarEditor owner, DateOnly date)
    {
        var culture = owner.Culture ?? CultureInfo.CurrentCulture;
        var calendar = culture.DateTimeFormat.Calendar;
        var today = DateOnly.FromDateTime(DateTime.Today);
        var min = calendar.GetMinimumDate().DayNumber;
        var max = DateOnly.FromDateTime(calendar.MaxSupportedDateTime).DayNumber;
        var anchor = DateOnly.FromDayNumber(Math.Clamp(date.DayNumber, min, max));
        _unavailable.IsVisible =
            owner.SelectedDate is { } selected
            && !DatePickerValidator.IsSupported(selected, calendar);
        TodayButton.IsEnabled = owner.TrySelect(today, out _);
        ClearButton.IsEnabled = owner.SelectedDate.HasValue;
        HeaderButton.Focusable = HeaderButton.IsHitTestVisible = owner.ParentMode.HasValue;
        var action =
            owner.ParentMode == CalendarMode.Year
                ? RS.DatePicker_ChooseMonth
                : RS.DatePicker_ChooseYear;
        ToolTip.SetTip(HeaderButton, owner.ParentMode.HasValue ? action : null);

        var showDays = owner.Mode == CalendarMode.Month;
        _month.Show(showDays);
        _periods.IsVisible = !showDays;
        if (showDays)
        {
            var month = new CalendarMonth(anchor, calendar, owner.Parts);
            var title = anchor.ToString("Y", culture);
            _header.Text = culture.TextInfo.ToUpper(title[..1]) + title[1..];
            _month.Update(owner, month, culture, today);
            var byYear = owner.Parts == DateParts.DayYear;
            SetNavigation(
                month.Previous,
                month.Next,
                byYear ? RS.DatePicker_PreviousYear : RS.DatePicker_PreviousMonth,
                byYear ? RS.DatePicker_NextYear : RS.DatePicker_NextMonth
            );
        }
        else
        {
            UpdatePeriods(owner, anchor, culture, today);
        }

        AutomationProperties.SetName(
            HeaderButton,
            owner.ParentMode.HasValue ? $"{_header.Text}, {action}" : _header.Text
        );
    }

    private void UpdatePeriods(
        CalendarEditor owner,
        DateOnly date,
        CultureInfo culture,
        DateOnly today
    )
    {
        var calendar = culture.DateTimeFormat.Calendar;
        var years = owner.Mode == CalendarMode.Decade;
        var periods = years
            ? CalendarPeriod.Decade(date, calendar)
            : CalendarPeriod.Year(date, calendar).Months(calendar).ToList();
        var page = new CalendarPeriod(periods[0].Start, periods[^1].End);
        if (years)
        {
            _header.Text = $"{YearLabel(page.Start)} – {YearLabel(page.End)}";
            SetNavigation(
                page.Previous(calendar),
                page.Next(calendar),
                RS.DatePicker_PreviousDecade,
                RS.DatePicker_NextDecade
            );
            if (Previous is { } previous)
            {
                periods.Insert(0, CalendarPeriod.Year(previous, calendar));
            }
            if (Next is { } next)
            {
                periods.Add(CalendarPeriod.Year(next, calendar));
            }
        }
        else
        {
            _header.Text = YearLabel(date);
            var canBrowse = owner.Parts.HasFlag(DateParts.Year);
            SetNavigation(
                canBrowse ? page.Previous(calendar) : null,
                canBrowse ? page.Next(calendar) : null,
                RS.DatePicker_PreviousYear,
                RS.DatePicker_NextYear
            );
        }

        for (var i = 0; i < _cells.Length; i++)
        {
            var cell = _cells[i];
            cell.IsVisible = i < periods.Count;
            if (!cell.IsVisible)
            {
                continue;
            }

            var period = periods[i];
            var target = owner.GetPeriodTarget(period, calendar);
            var available = target is { } range && HasSelection(owner, range, calendar);
            cell.Content = years ? YearLabel(period.Start) : period.Start.ToString("MMM", culture);
            AutomationProperties.SetName(
                cell,
                years ? YearLabel(period.Start) : period.Start.ToString("Y", culture)
            );
            cell.Update(
                owner,
                period,
                today,
                target?.Start,
                available,
                !page.Contains(period.Start)
            );
        }

        string YearLabel(DateOnly day) =>
            calendar.Eras.Length > 1
                ? day.ToString("gg y", culture)
                : day.ToString("yyyy", culture);
    }

    /// <summary>Unavailable periods remain browsable until the last selection level.</summary>
    private static bool HasSelection(CalendarEditor owner, CalendarPeriod period, Calendar calendar)
    {
        if (period.End < owner.MinDate || period.Start > owner.MaxDate)
        {
            return false;
        }

        if (owner.Mode == owner.SelectionMode)
        {
            return owner.TrySelect(period.Start, out _);
        }

        if (owner.Parts == DateParts.MonthYear)
        {
            return period.Months(calendar).Any(month => owner.TrySelect(month.Start, out _));
        }

        for (var day = period.Start.DayNumber; day <= period.End.DayNumber; day++)
        {
            if (owner.CanSelectDay(DateOnly.FromDayNumber(day)))
            {
                return true;
            }
        }

        return false;
    }

    private void SetNavigation(
        DateOnly? previous,
        DateOnly? next,
        string backLabel,
        string forwardLabel
    )
    {
        Previous = previous;
        Next = next;
        PreviousButton.IsEnabled = previous.HasValue;
        NextButton.IsEnabled = next.HasValue;
        AutomationProperties.SetName(PreviousButton, backLabel);
        AutomationProperties.SetName(NextButton, forwardLabel);
        ToolTip.SetTip(PreviousButton, backLabel);
        ToolTip.SetTip(NextButton, forwardLabel);
    }
}
