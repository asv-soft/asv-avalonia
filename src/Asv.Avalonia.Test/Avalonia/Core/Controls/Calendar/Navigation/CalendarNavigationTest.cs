using System;
using System.Collections;
using System.Globalization;
using System.Linq;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Data;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Input;
using Avalonia.VisualTree;
using Xunit;

namespace Asv.Avalonia.Test;

public class CalendarNavigationTest
{
    [Theory]
    [InlineData(true, true, true, CalendarMode.Year)]
    [InlineData(true, true, false, CalendarMode.Year)]
    [InlineData(true, false, true, CalendarMode.Decade)]
    [InlineData(true, false, false, CalendarMode.Month)]
    [InlineData(false, true, true, CalendarMode.Decade)]
    [InlineData(false, true, false, CalendarMode.Year)]
    [InlineData(false, false, true, CalendarMode.Decade)]
    public void GetParentMode_VisibleParts_ReturnsNearestLevelAndAllowsRoundTrip(
        bool day,
        bool month,
        bool year,
        CalendarMode expected
    )
    {
        // Arrange
        var context = new CalendarContext(CultureInfo.InvariantCulture);
        var navigation = new CalendarNavigation(context);
        context.SetVisibleParts(day, month, year);

        // Act
        var parent = navigation.GetParentMode(context.DetailMode);
        var child = navigation.GetChildMode(parent);

        // Assert
        Assert.Equal(expected, parent);
        Assert.Equal(context.DetailMode, child);
    }

    [Fact]
    public void Step_HiddenYear_StopsAtDecember()
    {
        // Arrange
        var context = new CalendarContext(CultureInfo.InvariantCulture);
        context.SetVisibleParts(day: true, month: true, year: false);
        var navigation = new CalendarNavigation(context);
        var date = new DateTime(2027, 12, 10);

        // Act
        var next = navigation.Step(date, CalendarMode.Month, date, null, 1);

        // Assert
        Assert.Null(next);
    }

    [Fact]
    public void Step_PartialLastDecade_ClampsOnceThenStops()
    {
        // Arrange
        var context = new CalendarContext(CultureInfo.InvariantCulture);
        var end = new DateTime(2032, 5, 10);
        context.SetBounds(null, end);
        var navigation = new CalendarNavigation(context);
        var date = new DateTime(2027, 3, 10);

        // Act
        var lastPage = navigation.Step(date, CalendarMode.Decade, date, null, 1);
        var afterLast = navigation.Step(end, CalendarMode.Decade, date, null, 1);

        // Assert
        Assert.Equal(end, lastPage);
        Assert.Null(afterLast);
    }

    [Theory]
    [InlineData(-1)]
    [InlineData(1)]
    public void Move_BlackoutAtDateLimit_StopsBeforeOverflow(int direction)
    {
        // Arrange
        var context = new CalendarContext(CultureInfo.InvariantCulture);
        var navigation = new CalendarNavigation(context);
        var edge = direction < 0 ? DateTime.MinValue : DateTime.MaxValue.Date;
        context.BlackoutDates.Add(new CalendarDateRange(edge));

        // Act
        var blocked = navigation.Move(edge.AddDays(-direction), CalendarMode.Month, direction);
        var outside = navigation.Move(edge, CalendarMode.Month, direction);

        // Assert
        Assert.Null(blocked);
        Assert.Null(outside);
    }

    [Theory]
    [InlineData(-1)]
    [InlineData(1)]
    [InlineData(-7)]
    [InlineData(7)]
    public void Move_OverlappingBlackouts_ReachesFirstFreeDayAtLimitWithoutScanningDays(int offset)
    {
        // Arrange
        var context = new CalendarContext(CultureInfo.InvariantCulture);
        var navigation = new CalendarNavigation(context);
        var start = new DateTime(2027, 3, 1);
        var end = new DateTime(2127, 3, 1);
        context.SetBounds(start, end);
        var source = new CountingRanges
        {
            new(start.AddDays(1), new DateTime(2080, 1, 1)),
            new(new DateTime(2070, 1, 1), end.AddDays(-1)),
        };
        context.BlackoutDates.SetSource(source);
        var reads = source.Reads;

        // Act
        var next = navigation.Move(offset < 0 ? end : start, CalendarMode.Month, offset);

        // Assert
        Assert.Equal(offset < 0 ? start : end, next);
        Assert.InRange(source.Reads - reads, 1, 10);
    }

    [Theory]
    [InlineData(CalendarMode.Month, 2024, 2, 1, 2024, 2, 29)]
    [InlineData(CalendarMode.Year, 2024, 1, 1, 2024, 12, 31)]
    [InlineData(CalendarMode.Decade, 2020, 2, 29, 2029, 2, 28)]
    public void GetPeriodBoundary_LeapDay_ReturnsFirstAndLastGridPositions(
        CalendarMode mode,
        int startYear,
        int startMonth,
        int startDay,
        int endYear,
        int endMonth,
        int endDay
    )
    {
        // Arrange
        var navigation = new CalendarNavigation(new CalendarContext(CultureInfo.InvariantCulture));
        var date = new DateTime(2024, 2, 29);

        // Act
        var start = navigation.GetPeriodBoundary(date, mode, null, start: true);
        var end = navigation.GetPeriodBoundary(date, mode, null, start: false);

        // Assert
        Assert.Equal(new DateTime(startYear, startMonth, startDay), start);
        Assert.Equal(new DateTime(endYear, endMonth, endDay), end);
    }

    [AvaloniaTheory]
    [InlineData(true, true, true)]
    [InlineData(true, true, false)]
    [InlineData(true, false, true)]
    [InlineData(true, false, false)]
    [InlineData(false, true, true)]
    [InlineData(false, true, false)]
    [InlineData(false, false, true)]
    public void DateSelection_VisiblePartCombinations_UsesOnlyVisibleLevels(
        bool day,
        bool month,
        bool year
    )
    {
        // Arrange
        using var view = new CalendarView(new DateTime(2024, 2, 29));
        var c = view.Calendar;

        // Act
        c.DayVisible = day;
        c.MonthVisible = month;
        c.YearVisible = year;
        var initialMode = c.DisplayMode;
        if (year)
        {
            if (day || month)
            {
                view.Click(view.Part<Button>("PART_YearButton"));
            }

            view.Click(view.Period(2025));
        }
        if (!day && month)
        {
            view.Click(view.Period(2));
        }
        var beforeDayClick = c.SelectedDate;
        if (day)
        {
            view.Click(view.Day(22));
        }

        // Assert
        Assert.Equal(
            day ? CalendarMode.Month
                : month ? CalendarMode.Year
                : CalendarMode.Decade,
            initialMode
        );
        if (day)
        {
            Assert.Null(beforeDayClick);
        }

        Assert.Equal(
            new DateTime(
                year ? 2025 : 2024,
                2,
                day ? 22
                    : year ? 28
                    : 29
            ),
            c.SelectedDate
        );
    }

    [AvaloniaTheory]
    [InlineData(Key.Home)]
    [InlineData(Key.End)]
    public void Navigation_CalendarReplacedBeforeKeyPress_UsesSupportedMonth(Key key)
    {
        // Arrange
        var outside = new DateTime(1400, 1, 1);
        using var view = new CalendarView(outside);
        var calendar = view.Calendar;
        calendar.Culture = new CultureInfo("he-IL");
        calendar.SelectedDate = outside;
        var hebrew = new HebrewCalendar();
        calendar.Culture.DateTimeFormat.Calendar = hebrew;

        // Act
        Press(view, key);

        // Assert
        Assert.InRange(
            calendar.DisplayDate,
            hebrew.MinSupportedDateTime,
            hebrew.MaxSupportedDateTime
        );
        Assert.Equal(calendar.DisplayDate, Assert.Single(calendar.SelectedDates));
    }

    [AvaloniaFact]
    public void YearButton_HiddenMonthOutsideBounds_DisablesYearForClickAndKeyboard()
    {
        // Arrange
        using var view = new CalendarView(new DateTime(2027, 3, 5));
        var calendar = view.Calendar;
        calendar.SelectedDate = calendar.DisplayDate;
        calendar.MonthVisible = false;
        calendar.DisplayDateStart = new DateTime(2026, 6, 1);
        view.Click(view.Part<Button>("PART_YearButton"));
        var year = view.Period(2026);

        // Act
        Press(view, Key.Left);
        var afterArrow = calendar.DisplayDate;
        view.Click(year);

        // Assert
        Assert.False(year.IsEnabled);
        Assert.Equal(new DateTime(2027, 3, 5), afterArrow);
        Assert.Equal(afterArrow, calendar.DisplayDate);
        Assert.Equal(CalendarMode.Decade, calendar.DisplayMode);
    }

    [AvaloniaTheory]
    [InlineData(Key.Left)]
    [InlineData(Key.Right)]
    public void YearShortcut_PartialHiddenMonth_OpensAvailableDays(Key key)
    {
        // Arrange
        using var view = new CalendarView(new DateTime(2027, 3, 5));
        var calendar = view.Calendar;
        calendar.SelectedDate = calendar.DisplayDate;
        calendar.MonthVisible = false;
        calendar.DisplayDateStart = new DateTime(2026, 3, 15);
        calendar.DisplayDateEnd = new DateTime(2028, 3, 1);
        view.Click(view.Part<Button>("PART_YearButton"));

        // Act
        Press(view, key);
        Press(view, Key.Enter);

        // Assert
        var expected = key == Key.Left ? new DateTime(2026, 3, 15) : new DateTime(2028, 3, 1);
        Assert.Equal(expected, calendar.DisplayDate);
        Assert.Equal(CalendarMode.Month, calendar.DisplayMode);
        Assert.True(view.Day(expected.Day).IsEnabled);
    }

    [AvaloniaTheory]
    [InlineData(false, Key.Left, 2027, 2, 15, 14)]
    [InlineData(false, Key.Right, 2027, 4, 1, 2)]
    [InlineData(true, Key.Left, 2026, 6, 1, 214)]
    [InlineData(true, Key.Right, 2028, 1, 1, 31)]
    public void ArrowAndEnter_PartialPeriod_SelectsAvailableDatesInMultipleRange(
        bool years,
        Key key,
        int year,
        int month,
        int day,
        int count
    )
    {
        // Arrange
        using var view = new CalendarView(new DateTime(2027, 3, 5));
        var calendar = view.Calendar;
        calendar.DisplayDateStart = years ? new DateTime(2026, 6, 1) : new DateTime(2027, 2, 15);
        calendar.DisplayDateEnd = years ? new DateTime(2028, 1, 31) : new DateTime(2027, 4, 2);
        calendar.DayVisible = false;
        calendar.MonthVisible = !years;
        calendar.SelectionMode = CalendarSelectionMode.MultipleRange;

        // Act
        Press(view, key);
        Press(view, Key.Enter);

        // Assert
        var first = new DateTime(year, month, day);
        Assert.Equal(count, calendar.SelectedDates.Count);
        Assert.Equal(first, calendar.SelectedDates[0]);
        Assert.Equal(first.AddDays(count - 1), calendar.SelectedDates[^1]);
    }

    [AvaloniaTheory]
    [InlineData(CalendarSelectionMode.SingleRange)]
    [InlineData(CalendarSelectionMode.MultipleRange)]
    public void Arrow_DisabledMonth_SkipsToPreviousEnabledMonth(CalendarSelectionMode mode)
    {
        // Arrange
        using var view = new CalendarView(new DateTime(2027, 3, 5));
        var calendar = view.Calendar;
        calendar.DayVisible = false;
        calendar.SelectionMode = mode;
        var end = mode == CalendarSelectionMode.SingleRange ? 1 : 28;
        calendar.BlackoutDates.Add(
            new CalendarDateRange(new DateTime(2027, 2, 1), new DateTime(2027, 2, end))
        );

        // Act
        Press(view, Key.Left);

        // Assert
        Assert.False(view.Period(2).IsEnabled);
        Assert.Equal(new DateTime(2027, 1, 5), calendar.DisplayDate);
    }

    [AvaloniaTheory]
    [InlineData(CalendarSelectionMode.SingleRange, Key.Right, 4, 5)]
    [InlineData(CalendarSelectionMode.MultipleRange, Key.Right, 4, 5)]
    [InlineData(CalendarSelectionMode.SingleRange, Key.Down, 6, 9)]
    [InlineData(CalendarSelectionMode.MultipleRange, Key.Down, 6, 9)]
    public void Arrow_BlockedPeriods_SkipsInNavigationDirection(
        CalendarSelectionMode mode,
        Key key,
        int blocked,
        int expected
    )
    {
        // Arrange
        using var view = new CalendarView(new DateTime(2027, 3, 5));
        var calendar = view.Calendar;
        calendar.SelectionMode = mode;
        calendar.DayVisible = false;
        calendar.DisplayDateStart = new DateTime(2027, 1, 1);
        calendar.DisplayDateEnd = new DateTime(2027, 12, 31);
        foreach (var month in Enumerable.Range(1, 12).Where(m => m != 3 && m != expected))
        {
            var first = new DateTime(2027, month, 1);
            calendar.BlackoutDates.Add(
                mode == CalendarSelectionMode.SingleRange
                    ? new CalendarDateRange(first.AddDays(4))
                    : new CalendarDateRange(first, first.AddMonths(1).AddDays(-1))
            );
        }
        view.Layout();
        var blockedEnabled = view.Period(blocked).IsEnabled;
        var targetEnabled = view.Period(expected).IsEnabled;

        // Act
        Press(view, key);

        // Assert
        Assert.False(blockedEnabled);
        Assert.True(targetEnabled);
        Assert.Equal(new DateTime(2027, expected, 5), calendar.DisplayDate);
        Assert.Empty(calendar.SelectedDates);
    }

    [AvaloniaFact]
    public void Arrow_DisabledLastMonth_DoesNotSearchNextGrid()
    {
        // Arrange
        var november = new DateTime(2027, 11, 5);
        using var view = new CalendarView(november);
        var calendar = view.Calendar;
        calendar.DayVisible = false;
        calendar.SelectionMode = CalendarSelectionMode.SingleRange;
        calendar.BlackoutDates.Add(new CalendarDateRange(new DateTime(2027, 12, 5)));

        // Act
        Press(view, Key.Right);

        // Assert
        Assert.Equal(november, calendar.DisplayDate);
    }

    [AvaloniaFact]
    public void PageDown_DisabledMonthInNextYear_BrowsesLikeNextButton()
    {
        // Arrange
        using var view = new CalendarView(new DateTime(2027, 3, 5));
        var calendar = view.Calendar;
        calendar.DayVisible = false;
        calendar.SelectionMode = CalendarSelectionMode.SingleRange;
        calendar.BlackoutDates.Add(new CalendarDateRange(new DateTime(2028, 3, 1)));

        // Act
        Press(view, Key.PageDown);

        // Assert
        Assert.Equal(new DateTime(2028, 3, 5), calendar.DisplayDate);
        Assert.False(view.Period(3).IsEnabled);
        Assert.Empty(calendar.SelectedDates);
    }

    [AvaloniaFact]
    public void YearButton_FromDayGrid_ShowsDecadeWithAdjacentYears()
    {
        // Arrange
        using var view = new CalendarView(new DateTime(2027, 3, 8));
        var calendar = view.Calendar;
        calendar.SelectedDate = calendar.DisplayDate;

        // Act
        view.Click(view.Part<Button>("PART_YearButton"));

        // Assert
        Assert.Equal(12, view.Periods.Length);
        Assert.Contains(":inactive", view.Period(2019).Classes);
        Assert.Contains(":inactive", view.Period(2030).Classes);
    }

    [AvaloniaFact]
    public void EnterPeriod_DataContextChangedDuringBrowse_PreservesIncomingDisplayMode()
    {
        // Arrange
        using var view = new CalendarView(new DateTime(2027, 3, 5));
        var calendar = view.Calendar;
        var initial = new NavigationModel { Mode = CalendarMode.Year };
        var incoming = new NavigationModel { Mode = CalendarMode.Decade };
        calendar.DataContext = initial;
        using var mode = BindDisplayMode(calendar);
        calendar.DisplayDateChanged += (_, _) => calendar.DataContext = incoming;

        // Act
        view.Click(view.Period(4));

        // Assert
        Assert.Same(incoming, calendar.DataContext);
        Assert.Equal(CalendarMode.Decade, calendar.DisplayMode);
        Assert.Equal(CalendarMode.Decade, incoming.Mode);
    }

    [AvaloniaFact]
    public void EnterPeriod_TwoWayDisplayDateChangesParent_PreservesIncomingDisplayMode()
    {
        // Arrange
        using var view = new CalendarView(new DateTime(2027, 3, 5));
        var calendar = view.Calendar;
        var incoming = new NavigationModel
        {
            Mode = CalendarMode.Decade,
            Display = new DateTime(2027, 3, 15),
        };
        var initial = new NavigationModel
        {
            Mode = CalendarMode.Year,
            Display = calendar.DisplayDate,
            DisplayChanged = () => view.Window.DataContext = incoming,
        };
        view.Window.DataContext = initial;
        using var mode = BindDisplayMode(calendar);
        using var display = calendar.Bind(
            Calendar.DisplayDateProperty,
            new Binding(nameof(NavigationModel.Display)) { Mode = BindingMode.TwoWay }
        );

        // Act
        view.Click(view.Period(4));

        // Assert
        Assert.Equal(new DateTime(2027, 4, 5), initial.Display);
        Assert.Same(incoming, calendar.DataContext);
        Assert.Equal(CalendarMode.Decade, calendar.DisplayMode);
        Assert.Equal(CalendarMode.Decade, incoming.Mode);
    }

    [AvaloniaFact]
    public void YearClick_FromDayGrid_ReturnsToDaysWithoutChangingSelection()
    {
        // Arrange
        using var view = new CalendarView(new DateTime(2027, 3, 8));
        var calendar = view.Calendar;
        calendar.SelectedDate = calendar.DisplayDate;
        view.Click(view.Part<Button>("PART_YearButton"));

        // Act
        view.Click(view.Period(2029));

        // Assert
        Assert.Equal(new DateTime(2029, 3, 8), calendar.DisplayDate);
        Assert.Equal(2027, calendar.SelectedDate?.Year);
        Assert.Equal(CalendarMode.Month, calendar.DisplayMode);
    }

    [AvaloniaFact]
    public void YearClick_FromMonthGrid_ReturnsToMonthsBeforeDays()
    {
        // Arrange
        using var view = new CalendarView(new DateTime(2027, 3, 8));
        var calendar = view.Calendar;
        calendar.SelectedDate = calendar.DisplayDate;
        view.Click(view.Part<Button>("PART_YearButton"));
        view.Click(view.Period(2029));
        view.Click(view.Part<Button>("PART_MonthButton"));
        view.Click(view.Part<Button>("PART_YearButton"));

        // Act
        view.Click(view.Period(2028));
        var modeAfterYearClick = calendar.DisplayMode;
        view.Click(view.Period(6));

        // Assert
        Assert.Equal(CalendarMode.Year, modeAfterYearClick);
        Assert.Equal(6, calendar.DisplayDate.Month);
        Assert.Equal(CalendarMode.Month, calendar.DisplayMode);
    }

    [AvaloniaFact]
    public void SingleRange_MonthContainsBlackout_StopsBeforeWholeMonth()
    {
        // Arrange
        using var view = new CalendarView(new DateTime(2026, 3, 10));
        var calendar = view.Calendar;
        calendar.DayVisible = false;
        calendar.BlackoutDates.Add(new CalendarDateRange(new DateTime(2026, 7, 1)));
        calendar.SelectionMode = CalendarSelectionMode.SingleRange;

        // Act
        view.Click(view.Period(6));
        view.Click(view.Period(8));

        // Assert
        Assert.False(view.Period(7).IsEnabled);
        Assert.Equal(30, calendar.SelectedDates.Count);
        Assert.All(calendar.SelectedDates, date => Assert.Equal(6, date.Month));
    }

    [AvaloniaTheory]
    [InlineData(false, 30)]
    [InlineData(true, 364)]
    public void PeriodSelection_BlackoutInsidePeriod_OnlyMultipleRangeAllowsPartialSelection(
        bool years,
        int expectedCount
    )
    {
        // Arrange
        using var view = new CalendarView(new DateTime(2026, 3, 10));
        var calendar = view.Calendar;
        calendar.DayVisible = false;
        calendar.BlackoutDates.Add(new CalendarDateRange(new DateTime(2026, 7, 1)));
        calendar.MonthVisible = !years;
        calendar.SelectionMode = CalendarSelectionMode.SingleRange;
        var period = years ? 2026 : 7;

        // Act
        var enabledForSingleRange = view.Period(period).IsEnabled;
        calendar.SelectionMode = CalendarSelectionMode.MultipleRange;
        view.Click(view.Period(period));

        // Assert
        Assert.False(enabledForSingleRange);
        Assert.Equal(expectedCount, calendar.SelectedDates.Count);
        Assert.DoesNotContain(new DateTime(2026, 7, 1), calendar.SelectedDates);
    }

    [AvaloniaFact]
    public void SingleRange_MonthHidden_IncludesDaysBetweenYears()
    {
        // Arrange
        using var view = new CalendarView(new DateTime(2026, 3, 1));
        var c = view.Calendar;
        c.MonthVisible = false;
        c.SelectionMode = CalendarSelectionMode.SingleRange;

        // Act
        view.Click(view.Day(10));
        view.Click(view.Part<Button>("PART_NextButton"));
        view.Click(view.Day(12));

        // Assert
        Assert.Equal(368, c.SelectedDates.Count);
    }

    [AvaloniaFact]
    public void DisplayDate_CalendarBoundaries_RendersDaysMonthsAndYears()
    {
        // Arrange
        using var view = new CalendarView(new DateTime(2026, 3, 1));
        var c = view.Calendar;
        var calendars = CultureInfo
            .GetCultures(CultureTypes.SpecificCultures)
            .SelectMany(culture => culture.OptionalCalendars.Select(cal => (culture, cal)))
            .DistinctBy(x => x.cal.GetType())
            .ToList();
        var results = new List<(DateTime Date, DateTime[] Days, int Months, int Years)>();

        // Act
        foreach (var (culture, cal) in calendars)
        {
            c.DisplayMode = CalendarMode.Month;
            c.Culture = WithCalendar(culture.Name, cal);
            foreach (
                var date in new[] { cal.MinSupportedDateTime.Date, cal.MaxSupportedDateTime.Date }
            )
            {
                c.DisplayDate = date;
                var days = view.Days.Select(day => day.DataContext).OfType<DateTime>().ToArray();
                c.DisplayMode = CalendarMode.Year;
                var months = view.Periods.Length;
                c.DisplayMode = CalendarMode.Decade;
                results.Add((date, days, months, view.Periods.Length));
                c.DisplayMode = CalendarMode.Month;
            }
        }

        // Assert
        Assert.NotEmpty(results);
        Assert.All(
            results,
            result =>
            {
                Assert.Contains(result.Date, result.Days);
                Assert.True(result.Months > 0);
                Assert.True(result.Years > 0);
            }
        );
    }

    [AvaloniaFact]
    public void MonthGrid_HebrewLeapYear_ShowsThirteenMonthsInFiveRows()
    {
        // Arrange
        using var view = new CalendarView(new DateTime(2026, 3, 1));
        var calendar = view.Calendar;
        var hebrew = new HebrewCalendar();
        calendar.Culture = WithCalendar("he-IL", hebrew);
        calendar.DisplayDate = hebrew.ToDateTime(5787, 13, 1, 0, 0, 0, 0);

        // Act
        calendar.DisplayMode = CalendarMode.Year;

        // Assert
        Assert.Equal(13, view.Periods.Length);
        Assert.Equal(5, view.Part<Grid>("PART_YearView").RowDefinitions.Count);
    }

    [AvaloniaFact]
    public void YearButtons_HiddenHebrewLeapMonth_RestoreMonthAfterRoundTrip()
    {
        // Arrange
        using var view = new CalendarView(new DateTime(2026, 3, 1));
        var calendar = view.Calendar;
        var hebrew = new HebrewCalendar();
        calendar.Culture = WithCalendar("he-IL", hebrew);
        calendar.DisplayDate = hebrew.ToDateTime(5787, 13, 1, 0, 0, 0, 0);
        calendar.DisplayMode = CalendarMode.Year;
        calendar.MonthVisible = false;

        // Act
        view.Click(view.Part<Button>("PART_NextButton"));
        var commonYearMonth = hebrew.GetMonth(calendar.DisplayDate);
        view.Click(view.Part<Button>("PART_PreviousButton"));

        // Assert
        Assert.Equal(12, commonYearMonth);
        Assert.Equal(13, hebrew.GetMonth(calendar.DisplayDate));
    }

    [AvaloniaFact]
    public void Culture_FromHebrewToJapanese_ShowsBothErasInTransitionYear()
    {
        // Arrange
        using var view = new CalendarView(new DateTime(2026, 3, 1));
        var calendar = view.Calendar;
        var hebrew = new HebrewCalendar();
        calendar.Culture = WithCalendar("he-IL", hebrew);
        calendar.DisplayDate = hebrew.ToDateTime(5787, 13, 1, 0, 0, 0, 0);
        calendar.MonthVisible = false;
        calendar.MonthVisible = true;

        // Act
        calendar.Culture = WithCalendar("ja-JP", new JapaneseCalendar());
        calendar.DisplayDate = new DateTime(1989, 1, 7);
        var header = view.Part<Button>("PART_YearButton").Content?.ToString();
        view.Click(view.Day(8));
        var selected = calendar.SelectedDate;
        calendar.DisplayMode = CalendarMode.Decade;
        var label = view.Period(1989).Content?.ToString();

        // Assert
        Assert.Contains("昭和", header);
        Assert.Equal(new DateTime(1989, 1, 8), selected);
        Assert.Contains("昭和", label);
        Assert.Contains("平成", label);
    }

    [AvaloniaFact]
    public void VisibleParts_HiddenFieldsChange_PreservesPartsFromLastSelection()
    {
        // Arrange
        using var view = new CalendarView(new DateTime(2027, 3, 1));
        var c = view.Calendar;
        c.SelectedDate = new DateTime(2024, 2, 29);

        // Act
        c.MonthVisible = false;
        var month = c.DisplayDate.Month;
        view.Click(view.Day(10));
        var withHiddenMonth = c.SelectedDate;

        c.MonthVisible = true;
        c.YearVisible = false;
        c.DisplayDate = new DateTime(2030, 5, 1);
        view.Click(view.Day(20));
        var withHiddenYear = c.SelectedDate;
        c.DayVisible = false;
        c.BlackoutDates.Add(new CalendarDateRange(new DateTime(2027, 6, 20)));

        // Assert
        Assert.Equal(2, month);
        Assert.Equal(new DateTime(2027, 2, 10), withHiddenMonth);
        Assert.Equal(new DateTime(2027, 5, 20), withHiddenYear);
        Assert.False(view.Period(6).IsEnabled);
    }

    private static IDisposable BindDisplayMode(Calendar calendar) =>
        calendar.Bind(
            Calendar.DisplayModeProperty,
            new Binding(nameof(NavigationModel.Mode)) { Mode = BindingMode.TwoWay }
        );

    private static void Press(CalendarView view, Key key)
    {
        view.Calendar.Focus();
        view.Window.KeyPress(key, RawInputModifiers.None, PhysicalKey.None, null);
        view.Window.KeyRelease(key, RawInputModifiers.None, PhysicalKey.None, null);
        view.Layout();
    }

    private static CultureInfo WithCalendar(string name, System.Globalization.Calendar calendar)
    {
        var culture = new CultureInfo(name);
        culture.DateTimeFormat.Calendar = calendar;
        return culture;
    }

    private sealed class NavigationModel
    {
        public CalendarMode Mode { get; set; }
        public Action? DisplayChanged { get; init; }
        public DateTime Display
        {
            get;
            set
            {
                field = value;
                DisplayChanged?.Invoke();
            }
        }
    }

    private sealed class CountingRanges : List<CalendarDateRange>, IList
    {
        public int Reads { get; private set; }

        object? IList.this[int index]
        {
            get
            {
                Reads++;
                return this[index];
            }
            set => throw new NotSupportedException();
        }
    }
}
