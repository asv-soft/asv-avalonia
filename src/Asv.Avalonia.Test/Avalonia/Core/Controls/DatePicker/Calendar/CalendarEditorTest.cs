using System.Globalization;
using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Data;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Input;
using Avalonia.VisualTree;
using R3;
using Xunit;

namespace Asv.Avalonia.Test;

public sealed class CalendarEditorTest
{
    private static readonly DateOnly LeapDay = new(2024, 2, 29);

    [AvaloniaFact]
    public void Navigate_WithAllParts_WritesToBindingOnlyWhenDayIsChosen()
    {
        // Arrange
        using var model = new BindableReactiveProperty<DateOnly?>(LeapDay);
        var editor = new CalendarEditor
        {
            Culture = CultureInfo.InvariantCulture,
            DataContext = model,
        };
        editor.Bind(CalendarEditor.SelectedDateProperty, new Binding(nameof(model.Value)));
        using var scene = new Scene(editor);
        var changes = new List<DateOnly?>();
        using var subscription = model.Skip(1).Subscribe(changes.Add);
        var target = new DateOnly(2025, 3, 4);

        // Act
        scene.OpenParent();
        scene.OpenParent();
        scene.Click(scene.Button("PART_NextButton"));
        scene.Click(scene.Button("PART_PreviousButton"));
        scene.Click(scene.Period("2025"));
        scene.Click(scene.Period("Mar"));
        scene.Click(scene.Day(target));

        // Assert
        Assert.Equal(target, Assert.Single(changes));
        Assert.Equal(target, model.Value);
    }

    [AvaloniaFact]
    public void Navigate_WithDayYear_SkipsMonthAndLetsUserReplaceLeapDay()
    {
        // Arrange
        var editor = new CalendarEditor
        {
            Culture = CultureInfo.InvariantCulture,
            Parts = DateParts.DayYear,
            SelectedDate = LeapDay,
        };
        using var scene = new Scene(editor);
        var target = new DateOnly(2025, 2, 28);

        // Act
        scene.OpenParent();
        scene.Click(scene.Period("2025"));
        var original = editor.SelectedDate;
        var adjacentEnabled = scene.Day(target.AddDays(1)).IsEnabled;
        scene.Click(scene.Day(target));

        // Assert
        Assert.Equal(LeapDay, original);
        Assert.False(adjacentEnabled);
        Assert.Equal(target, editor.SelectedDate);
    }

    [AvaloniaFact]
    public void Navigate_WithMonthYear_ChecksHiddenDayInBrowsedYear()
    {
        // Arrange
        var editor = new CalendarEditor
        {
            Culture = CultureInfo.InvariantCulture,
            Parts = DateParts.MonthYear,
            SelectedDate = LeapDay,
        };
        using var scene = new Scene(editor);

        // Act
        scene.OpenParent();
        scene.Click(scene.Period("2025"));
        var original = editor.SelectedDate;
        var februaryEnabled = scene.Period("Feb").IsEnabled;
        scene.Click(scene.Period("Mar"));

        // Assert
        Assert.Equal(LeapDay, original);
        Assert.False(februaryEnabled);
        Assert.Equal(new DateOnly(2025, 3, 29), editor.SelectedDate);
    }

    [AvaloniaFact]
    public void Navigate_WithExcludedMonth_AllowsBrowsingButBlocksSelection()
    {
        // Arrange
        var editor = new CalendarEditor
        {
            Culture = CultureInfo.InvariantCulture,
            Parts = DateParts.DayMonth,
            SelectedDate = LeapDay,
            BlackoutDates = [(new DateOnly(2024, 3, 1), new DateOnly(2024, 3, 31))],
        };
        using var scene = new Scene(editor);

        // Act
        scene.OpenParent();
        var canChangeYear = scene.Button("PART_HeaderButton").Focusable;
        var march = scene.Period("Mar");
        scene.Click(march);
        scene.Click(scene.Day(new DateOnly(2024, 3, 15)));

        // Assert
        Assert.False(canChangeYear);
        Assert.Contains(":blackout", march.Classes);
        Assert.Equal("2024 March", scene.Header);
        Assert.Equal(LeapDay, editor.SelectedDate);
    }

    [AvaloniaFact]
    public void ChangeParts_WhileBrowsing_ResetsToTheFixedMonth()
    {
        // Arrange
        var editor = new CalendarEditor
        {
            Culture = CultureInfo.InvariantCulture,
            SelectedDate = LeapDay,
        };
        using var scene = new Scene(editor);
        scene.OpenParent();
        scene.Click(scene.Button("PART_NextButton"));

        // Act
        editor.Parts = DateParts.Day;
        scene.Flush();
        scene.Click(scene.Day(LeapDay.AddDays(-1)));

        // Assert
        Assert.Empty(scene.Periods);
        Assert.False(scene.Button("PART_HeaderButton").Focusable);
        Assert.False(scene.Button("PART_NextButton").IsEnabled);
        Assert.False(scene.Day(LeapDay.AddDays(1)).IsEnabled);
        Assert.Equal(LeapDay.AddDays(-1), editor.SelectedDate);
    }

    [AvaloniaFact]
    public void Navigate_WithExcludedDecade_KeepsYearsVisibleAndDisabled()
    {
        // Arrange
        var editor = new CalendarEditor
        {
            Culture = CultureInfo.InvariantCulture,
            Parts = DateParts.Year,
            SelectedDate = LeapDay,
            MaxDate = LeapDay,
        };
        using var scene = new Scene(editor);

        // Act
        scene.Click(scene.Button("PART_NextButton"));

        // Assert
        Assert.Equal("2030 – 2039", scene.Header);
        Assert.All(scene.Periods, period => Assert.False(period.IsEnabled));
        Assert.Equal(LeapDay, editor.SelectedDate);
    }

    [AvaloniaFact]
    public void Enter_OnAdjacentYear_RepeatedEnterKeepsTheChosenYear()
    {
        // Arrange
        var editor = new CalendarEditor
        {
            Culture = CultureInfo.InvariantCulture,
            Parts = DateParts.Year,
            SelectedDate = new DateOnly(2024, 2, 14),
        };
        using var scene = new Scene(editor);
        scene.Period("2030").Focus(NavigationMethod.Tab);

        // Act
        scene.Enter();
        scene.Enter();

        // Assert
        Assert.Equal(new DateOnly(2030, 2, 14), editor.SelectedDate);
        Assert.Contains(":focus-visible", scene.Period("2030").Classes);
    }

    [AvaloniaFact]
    public void Today_WithYearOnly_PreservesDefaultMonthAndDay()
    {
        // Arrange
        var editor = new CalendarEditor
        {
            Culture = CultureInfo.InvariantCulture,
            Parts = DateParts.Year,
            DefaultDate = new DateOnly(2001, 5, 10),
        };
        using var scene = new Scene(editor);

        // Act
        scene.Click(scene.Button("PART_TodayButton"));

        // Assert
        Assert.Equal(new DateOnly(DateTime.Today.Year, 5, 10), editor.SelectedDate);
    }

    [AvaloniaTheory]
    [InlineData(DateParts.Month, "Mar", 2024, 3, 29)]
    [InlineData(DateParts.Year, "2028", 2028, 2, 29)]
    public void SelectPeriod_WithOnlyDefaultDate_PreservesHiddenParts(
        DateParts parts,
        string label,
        int year,
        int month,
        int day
    )
    {
        // Arrange
        var editor = new CalendarEditor
        {
            Culture = CultureInfo.InvariantCulture,
            Parts = parts,
            DefaultDate = LeapDay,
        };
        using var scene = new Scene(editor);

        // Act
        var initial = editor.SelectedDate;
        scene.Click(scene.Period(label));

        // Assert
        Assert.Null(initial);
        Assert.Equal(new DateOnly(year, month, day), editor.SelectedDate);
        Assert.Contains(":selected", scene.Period(label).Classes);
    }

    [AvaloniaTheory]
    [InlineData(DateParts.Month, "Feb", 1, 31)]
    [InlineData(DateParts.Year, "2025", 2, 29)]
    public void SelectPeriod_WithImpossibleHiddenDay_DisablesTheChoice(
        DateParts parts,
        string label,
        int month,
        int day
    )
    {
        // Arrange
        var original = new DateOnly(2024, month, day);
        var editor = new CalendarEditor
        {
            Culture = CultureInfo.InvariantCulture,
            Parts = parts,
            SelectedDate = original,
        };
        using var scene = new Scene(editor);

        // Act
        scene.Click(scene.Period(label));

        // Assert
        Assert.False(scene.Period(label).IsEnabled);
        Assert.Equal(original, editor.SelectedDate);
    }

    [AvaloniaFact]
    public void SelectMonth_WithLimitsAndExclusions_ValidatesTheResolvedDay()
    {
        // Arrange
        var march = new DateOnly(2024, 3, 29);
        var editor = new CalendarEditor
        {
            Culture = CultureInfo.InvariantCulture,
            Parts = DateParts.Month,
            SelectedDate = LeapDay,
            MinDate = LeapDay,
            MaxDate = new DateOnly(2024, 5, 28),
            BlackoutDates = [(march, march)],
        };
        using var scene = new Scene(editor);

        // Act
        scene.Click(scene.Period("Apr"));

        // Assert
        Assert.False(scene.Period("Jan").IsEnabled);
        Assert.True(scene.Period("Feb").IsEnabled);
        Assert.False(scene.Period("Mar").IsEnabled);
        Assert.False(scene.Period("May").IsEnabled);
        Assert.Equal(new DateOnly(2024, 4, 29), editor.SelectedDate);
    }

    [AvaloniaFact]
    public void SelectMonth_InHebrewLeapYear_OffersThirteenMonths()
    {
        // Arrange
        var calendar = new HebrewCalendar();
        var culture = new CultureInfo("he-IL");
        culture.DateTimeFormat.Calendar = calendar;
        var editor = new CalendarEditor
        {
            Culture = culture,
            Parts = DateParts.Month,
            SelectedDate = new DateOnly(5784, 1, 6, calendar),
        };
        using var scene = new Scene(editor);

        // Act
        scene.Click(scene.Periods.Last());

        // Assert
        Assert.Equal(13, scene.Periods.Count());
        Assert.Equal(new DateOnly(5784, 13, 6, calendar), editor.SelectedDate);
    }

    [AvaloniaFact]
    public void Enter_AfterModelChangesToBlockedDay_PreservesExternalValue()
    {
        // Arrange
        var original = new DateOnly(2026, 4, 14);
        var blocked = original.AddMonths(1);
        using var model = new BindableReactiveProperty<DateOnly?>(original);
        var editor = new CalendarEditor
        {
            Culture = CultureInfo.InvariantCulture,
            DataContext = model,
            BlackoutDates = [(blocked, blocked)],
        };
        editor.Bind(CalendarEditor.SelectedDateProperty, new Binding(nameof(model.Value)));
        using var scene = new Scene(editor);
        scene.Day(original).Focus(NavigationMethod.Tab);

        // Act
        model.Value = blocked;
        scene.Flush();
        var focused = editor.IsFocused;
        scene.Enter();

        // Assert
        Assert.Equal(blocked, model.Value);
        Assert.True(focused);
        Assert.False(editor.IsTabStop);
    }

    [AvaloniaTheory]
    [InlineData(1)]
    [InlineData(8)]
    public void Navigate_LeftAcrossBlockedWeekend_FocusesFridayBeforeCommitting(int day)
    {
        // Arrange
        var monday = new DateOnly(2026, 6, day);
        var friday = monday.AddDays(-3);
        var editor = new CalendarEditor
        {
            Culture = CultureInfo.InvariantCulture,
            FirstDayOfWeek = DayOfWeek.Monday,
            SelectedDate = monday,
            BlackoutDates = [(monday.AddDays(-2), monday.AddDays(-1))],
        };
        using var scene = new Scene(editor);
        scene.Day(monday).Focus(NavigationMethod.Tab);

        // Act
        scene.Move(Key.Left, PhysicalKey.ArrowLeft);
        var before = editor.SelectedDate;
        var focused = scene.FocusedDay;
        scene.Enter();

        // Assert
        Assert.Equal(monday, before);
        Assert.Equal(friday, focused);
        Assert.Equal(friday, editor.SelectedDate);
    }

    [AvaloniaFact]
    public void Navigate_UpAcrossBlockedWeeks_KeepsTheSameWeekday()
    {
        // Arrange
        var monday = new DateOnly(2026, 6, 1);
        var editor = new CalendarEditor
        {
            Culture = CultureInfo.InvariantCulture,
            FirstDayOfWeek = DayOfWeek.Monday,
            SelectedDate = monday,
            BlackoutDates = [(monday.AddDays(-16), monday.AddDays(-1))],
        };
        using var scene = new Scene(editor);
        scene.Day(monday).Focus(NavigationMethod.Tab);

        // Act
        scene.Move(Key.Up, PhysicalKey.ArrowUp);

        // Assert
        Assert.Equal(monday.AddDays(-21), scene.FocusedDay);
        Assert.Equal(monday, editor.SelectedDate);
    }

    [AvaloniaFact]
    public void Navigate_RightAcrossOverlappingExclusions_FocusesFirstAvailableDay()
    {
        // Arrange
        var june = new DateOnly(2026, 6, 30);
        var editor = new CalendarEditor
        {
            Culture = CultureInfo.InvariantCulture,
            FirstDayOfWeek = DayOfWeek.Monday,
            SelectedDate = june,
            BlackoutDates =
            [
                (june.AddDays(10), june.AddDays(14)),
                (june.AddDays(1), june.AddDays(12)),
            ],
        };
        using var scene = new Scene(editor);
        scene.Day(june).Focus(NavigationMethod.Tab);

        // Act
        scene.Move(Key.Right, PhysicalKey.ArrowRight);

        // Assert
        Assert.Equal(june.AddDays(15), scene.FocusedDay);
        Assert.Equal(june, editor.SelectedDate);
    }

    [AvaloniaTheory]
    [InlineData(DateParts.Day)]
    [InlineData(DateParts.DayYear)]
    [InlineData(DateParts.All)]
    public void Navigate_BeyondMonthOrMinimum_LeavesFocusOnFirstDay(DateParts parts)
    {
        // Arrange
        var monday = new DateOnly(2026, 6, 1);
        var editor = new CalendarEditor
        {
            Culture = CultureInfo.InvariantCulture,
            FirstDayOfWeek = DayOfWeek.Monday,
            SelectedDate = monday,
            Parts = parts,
            MinDate = parts == DateParts.All ? monday.AddDays(-2) : null,
            BlackoutDates = [(monday.AddDays(-2), monday.AddDays(-1))],
        };
        using var scene = new Scene(editor);
        scene.Day(monday).Focus(NavigationMethod.Tab);

        // Act
        scene.Move(Key.Left, PhysicalKey.ArrowLeft);

        // Assert
        Assert.Equal(monday, scene.FocusedDay);
        Assert.Equal(monday, editor.SelectedDate);
    }

    [AvaloniaFact]
    public void Enter_OnAdjacentDay_RepeatedEnterKeepsTheChosenDate()
    {
        // Arrange
        var editor = new CalendarEditor
        {
            Culture = CultureInfo.InvariantCulture,
            SelectedDate = LeapDay,
        };
        using var scene = new Scene(editor);
        var march = LeapDay.AddDays(1);
        scene.Day(march).Focus(NavigationMethod.Tab);

        // Act
        scene.Enter();
        var focused = scene.Day(march).Classes.Contains(":focus-visible");
        scene.Enter();

        // Assert
        Assert.Equal(march, editor.SelectedDate);
        Assert.True(focused);
    }

    [AvaloniaFact]
    public void Click_OnAdjacentDay_SpaceKeepsTheChosenDate()
    {
        // Arrange
        var editor = new CalendarEditor
        {
            Culture = CultureInfo.InvariantCulture,
            SelectedDate = LeapDay,
        };
        using var scene = new Scene(editor);
        var march = LeapDay.AddDays(1);

        // Act
        scene.Click(scene.Day(march));
        var focused = scene.Day(march).IsFocused;
        scene.Space();

        // Assert
        Assert.Equal(march, editor.SelectedDate);
        Assert.True(focused);
    }

    [AvaloniaFact]
    public void ChangeCulture_WithSameNameAndDifferentCalendar_RefreshesHeaderAndDays()
    {
        // Arrange
        var date = new DateOnly(2024, 3, 20);
        var gregorian = new CultureInfo("fa-IR");
        gregorian.DateTimeFormat.Calendar = new GregorianCalendar();
        var persian = new CultureInfo("fa-IR");
        persian.DateTimeFormat.Calendar = new PersianCalendar();
        var editor = new CalendarEditor { Culture = gregorian, SelectedDate = date };
        using var scene = new Scene(editor);

        // Act
        editor.Culture = persian;
        scene.Flush();

        // Assert
        Assert.Equal(date.ToString("Y", persian), scene.Header);
        Assert.Equal("1", scene.Day(date).Content);
        Assert.Equal(date, editor.SelectedDate);
    }

    [AvaloniaFact]
    public void BindCulture_WithSameNameAndDifferentWeekStart_RealignsWeekdays()
    {
        // Arrange
        var sunday = new CultureInfo("en-US");
        sunday.DateTimeFormat.FirstDayOfWeek = DayOfWeek.Sunday;
        var monday = new CultureInfo("en-US");
        monday.DateTimeFormat.FirstDayOfWeek = DayOfWeek.Monday;
        using var model = new BindableReactiveProperty<CultureInfo>(sunday);
        var editor = new CalendarEditor { DataContext = model, SelectedDate = LeapDay };
        editor.Bind(CalendarEditor.CultureProperty, new Binding(nameof(model.Value)));
        using var scene = new Scene(editor);

        // Act
        var initial = scene.FirstDay.DayOfWeek;
        model.OnNext(monday);
        scene.Flush();

        // Assert
        Assert.Equal(DayOfWeek.Sunday, initial);
        Assert.Same(monday, editor.Culture);
        Assert.Equal(DayOfWeek.Monday, scene.FirstDay.DayOfWeek);
        Assert.Equal(monday.DateTimeFormat.GetShortestDayName(DayOfWeek.Monday), scene.FirstLabel);
        Assert.Equal(LeapDay, editor.SelectedDate);
    }

    [AvaloniaFact]
    public void SelectDay_WithCustomButtonTag_UsesTheCalendarDate()
    {
        // Arrange
        var editor = new CalendarEditor { DefaultDate = LeapDay };
        using var scene = new Scene(editor);
        var button = scene.Day(LeapDay);
        button.Tag = "custom";

        // Act
        scene.Click(button);

        // Assert
        Assert.Equal(LeapDay, editor.SelectedDate);
        Assert.Equal("custom", button.Tag);
        Assert.Contains(":selected", button.Classes);
    }

    [AvaloniaFact]
    public void ChangeCulture_WithSelectedDate_UpdatesTheMonthAndRetainsSelection()
    {
        // Arrange
        var date = new DateOnly(2024, 3, 20);
        var editor = new CalendarEditor
        {
            Culture = CultureInfo.InvariantCulture,
            SelectedDate = date,
        };
        using var scene = new Scene(editor);
        var gregorianDay = scene.Day(date).Content;

        // Act
        editor.Culture = CultureInfo.GetCultureInfo("fa-IR");
        scene.Flush();

        // Assert
        Assert.Equal("20", gregorianDay);
        Assert.Equal("1", scene.Day(date).Content);
        Assert.Equal(date, editor.SelectedDate);
        Assert.Contains(":selected", scene.Day(date).Classes);
    }

    [AvaloniaFact]
    public void SelectDay_WithDefaultDate_UpdatesModelAndRetainsBinding()
    {
        // Arrange
        using var model = new BindableReactiveProperty<DateOnly?>(null);
        var editor = new CalendarEditor { DefaultDate = LeapDay, DataContext = model };
        editor.Bind(CalendarEditor.SelectedDateProperty, new Binding(nameof(model.Value)));
        using var scene = new Scene(editor);

        // Act
        var initial = model.Value;
        scene.Click(scene.Day(LeapDay));
        var selected = model.Value;
        model.Value = LeapDay.AddDays(1);
        scene.Flush();

        // Assert
        Assert.Null(initial);
        Assert.Equal(LeapDay, selected);
        Assert.Contains(":selected", scene.Day(LeapDay.AddDays(1)).Classes);
    }

    [AvaloniaTheory]
    [InlineData("ru-RU", DayOfWeek.Monday)]
    [InlineData("en-US", DayOfWeek.Sunday)]
    public void WeekStart_WithCultureAndOverride_AlignsLabelsAndDays(string name, DayOfWeek first)
    {
        // Arrange
        var culture = CultureInfo.GetCultureInfo(name);
        var editor = new CalendarEditor { Culture = culture, SelectedDate = LeapDay };
        using var scene = new Scene(editor);

        // Act
        var firstLabel = scene.FirstLabel;
        var firstDay = scene.FirstDay;
        editor.FirstDayOfWeek = DayOfWeek.Saturday;
        scene.Flush();

        // Assert
        Assert.Equal(culture.DateTimeFormat.GetShortestDayName(first), firstLabel);
        Assert.Equal(first, firstDay.DayOfWeek);
        Assert.Equal(
            culture.DateTimeFormat.GetShortestDayName(DayOfWeek.Saturday),
            scene.FirstLabel
        );
        Assert.Equal(DayOfWeek.Saturday, scene.FirstDay.DayOfWeek);
        Assert.Equal(LeapDay, editor.SelectedDate);
    }

    [AvaloniaFact]
    public void Navigate_WithPersianCalendar_ShowsNextMonthWithoutSelecting()
    {
        // Arrange
        var culture = CultureInfo.GetCultureInfo("fa-IR");
        var newYear = new DateOnly(2024, 3, 20);
        var editor = new CalendarEditor { Culture = culture, SelectedDate = newYear.AddDays(-1) };
        using var scene = new Scene(editor);

        // Act
        scene.Click(scene.Button("PART_NextButton"));

        // Assert
        Assert.Equal(newYear.AddDays(-1), editor.SelectedDate);
        Assert.Equal(newYear.ToString("Y", culture), scene.Header);
        Assert.Equal("1", scene.Day(newYear).Content);
        Assert.Equal(
            newYear.ToString("D", culture),
            AutomationProperties.GetName(scene.Day(newYear))
        );
    }

    [AvaloniaFact]
    public void SelectDay_WithRangeAndExclusions_DisablesOnlyBlockedDays()
    {
        // Arrange
        var editor = new CalendarEditor { SelectedDate = LeapDay };
        using var scene = new Scene(editor);

        // Act
        editor.MinDate = LeapDay.AddDays(-4);
        editor.MaxDate = LeapDay;
        editor.BlackoutDates = [(LeapDay.AddDays(-3), LeapDay.AddDays(-2))];
        scene.Flush();
        scene.Click(scene.Day(LeapDay.AddDays(-2)));

        // Assert
        Assert.False(scene.Day(LeapDay.AddDays(-5)).IsEnabled);
        Assert.True(scene.Day(LeapDay.AddDays(-4)).IsEnabled);
        Assert.False(scene.Day(LeapDay.AddDays(-3)).IsEnabled);
        Assert.False(scene.Day(LeapDay.AddDays(-2)).IsEnabled);
        Assert.True(scene.Day(LeapDay).IsEnabled);
        Assert.Equal(LeapDay, editor.SelectedDate);
    }

    [AvaloniaFact]
    public void Today_WithHighlightDisabled_StillSelectsToday()
    {
        // Arrange
        var today = DateOnly.FromDateTime(DateTime.Today);
        var editor = new CalendarEditor();
        using var scene = new Scene(editor);

        // Act
        var highlighted = scene.Day(today).Classes.Contains(":today");
        editor.IsTodayHighlighted = false;
        scene.Click(scene.Button("PART_TodayButton"));

        // Assert
        Assert.True(highlighted);
        Assert.DoesNotContain(":today", scene.Day(today).Classes);
        Assert.Equal(today, editor.SelectedDate);
    }

    [AvaloniaFact]
    public void Today_WithExcludedDate_PreservesSelection()
    {
        // Arrange
        var today = DateOnly.FromDateTime(DateTime.Today);
        var editor = new CalendarEditor { BlackoutDates = [(today, today)] };
        using var scene = new Scene(editor);

        // Act
        scene.Click(scene.Button("PART_TodayButton"));

        // Assert
        Assert.False(scene.Button("PART_TodayButton").IsEnabled);
        Assert.False(scene.Day(today).IsEnabled);
        Assert.Null(editor.SelectedDate);
    }

    [AvaloniaFact]
    public void SelectDay_InAdjacentMonth_ChangesVisibleMonthAndSelection()
    {
        // Arrange
        var editor = new CalendarEditor
        {
            Culture = CultureInfo.InvariantCulture,
            SelectedDate = LeapDay,
        };
        using var scene = new Scene(editor);
        var march = LeapDay.AddDays(1);

        // Act
        var adjacent = scene.Day(march).Classes.Contains(":inactive");
        scene.Click(scene.Day(march));

        // Assert
        Assert.True(adjacent);
        Assert.Equal(march, editor.SelectedDate);
        Assert.Equal(march.ToString("Y", CultureInfo.InvariantCulture), scene.Header);
        Assert.DoesNotContain(":inactive", scene.Day(march).Classes);
    }

    [AvaloniaFact]
    public void Navigate_OutsideSelectionLimits_ShowsDisabledDaysAndAllowsReturn()
    {
        // Arrange
        var editor = new CalendarEditor
        {
            SelectedDate = LeapDay,
            MinDate = LeapDay,
            MaxDate = LeapDay,
        };
        using var scene = new Scene(editor);

        // Act
        scene.Click(scene.Button("PART_NextButton"));
        var marchEnabled = scene.Day(LeapDay.AddDays(1)).IsEnabled;
        scene.Click(scene.Button("PART_PreviousButton"));
        scene.Click(scene.Button("PART_PreviousButton"));

        // Assert
        Assert.False(marchEnabled);
        Assert.False(scene.Day(new DateOnly(2024, 1, 1)).IsEnabled);
        Assert.Equal(LeapDay, editor.SelectedDate);
    }

    [AvaloniaTheory]
    [InlineData("en-US")]
    [InlineData("ar-SA")]
    [InlineData("fa-IR")]
    public void Navigate_AtCalendarLimits_StopsAtSupportedDates(string name)
    {
        // Arrange
        var culture = CultureInfo.GetCultureInfo(name);
        var calendar = culture.DateTimeFormat.Calendar;
        var first = DateOnly.FromDateTime(calendar.MinSupportedDateTime);
        var last = DateOnly.FromDateTime(calendar.MaxSupportedDateTime);
        var editor = new CalendarEditor { Culture = culture, SelectedDate = first };
        using var scene = new Scene(editor);

        // Act
        var canGoBack = scene.Button("PART_PreviousButton").IsEnabled;
        var firstEnabled = scene.Day(first).IsEnabled;
        editor.SelectedDate = last;
        scene.Flush();

        // Assert
        Assert.False(canGoBack);
        Assert.True(firstEnabled);
        Assert.False(scene.Button("PART_NextButton").IsEnabled);
        Assert.True(scene.Day(last).IsEnabled);
    }

    [AvaloniaFact]
    public void Clear_WithDefaultDate_ReturnsToDefaultMonthWithoutSelecting()
    {
        // Arrange
        var editor = new CalendarEditor
        {
            SelectedDate = LeapDay.AddYears(1),
            DefaultDate = LeapDay,
        };
        using var scene = new Scene(editor);

        // Act
        scene.Click(scene.Button("PART_ClearButton"));

        // Assert
        Assert.Null(editor.SelectedDate);
        Assert.DoesNotContain(":selected", scene.Day(LeapDay).Classes);
    }

    [AvaloniaFact]
    public void SelectDay_WithUnsupportedSelection_ShowsUnavailableUntilReplacement()
    {
        // Arrange
        var culture = CultureInfo.GetCultureInfo("ar-SA");
        var first = DateOnly.FromDateTime(culture.DateTimeFormat.Calendar.MinSupportedDateTime);
        var editor = new CalendarEditor { Culture = culture, SelectedDate = DateOnly.MinValue };
        using var scene = new Scene(editor);

        // Act
        var original = editor.SelectedDate;
        var message = scene.Message;
        scene.Click(scene.Day(first));

        // Assert
        Assert.Equal(DateOnly.MinValue, original);
        Assert.Equal(RS.DatePicker_DateUnavailable, message);
        Assert.Equal(first, editor.SelectedDate);
        Assert.Null(scene.Message);
    }

    [AvaloniaTheory]
    [InlineData(8, 1)]
    [InlineData(7, 8)]
    public void ChooseMonth_AcrossJapaneseEraBoundary_RestrictsDaysToChosenEra(
        int validDay,
        int otherDay
    )
    {
        // Arrange
        var culture = new CultureInfo("ja-JP");
        culture.DateTimeFormat.Calendar = new JapaneseCalendar();
        var original = new DateOnly(1989, 1, validDay);
        var other = new DateOnly(1989, 1, otherDay);
        var editor = new CalendarEditor { Culture = culture, DefaultDate = original };
        using var scene = new Scene(editor);

        // Act
        scene.OpenParent();
        scene.OpenParent();
        scene.Click(scene.Period(original.ToString("gg y", culture)));
        scene.Click(scene.Period(original.ToString("MMM", culture)));
        var otherEnabled = scene.Day(other).IsEnabled;
        scene.Click(scene.Day(other));
        var afterBlockedClick = editor.SelectedDate;
        scene.Click(scene.Day(original));

        // Assert
        Assert.False(otherEnabled);
        Assert.Null(afterBlockedClick);
        Assert.Equal(original, editor.SelectedDate);
    }

    [AvaloniaTheory]
    [InlineData("ja-JP", 2018, 6, 2019)]
    [InlineData("he-IL", 5784, 13, 5787)]
    public void Navigate_WithMissingFixedMonth_SkipsYearsInBothDirections(
        string name,
        int year,
        int month,
        int nextYear
    )
    {
        // Arrange
        var culture = new CultureInfo(name);
        culture.DateTimeFormat.Calendar =
            name == "ja-JP" ? new JapaneseCalendar() : new HebrewCalendar();
        var sourceCalendar =
            name == "ja-JP" ? new GregorianCalendar() : culture.DateTimeFormat.Calendar;
        var original = new DateOnly(year, month, 10, sourceCalendar);
        var next = new DateOnly(nextYear, month, 10, sourceCalendar);
        var editor = new CalendarEditor
        {
            Culture = culture,
            Parts = DateParts.DayYear,
            SelectedDate = original,
        };
        using var scene = new Scene(editor);

        // Act
        scene.Click(scene.Button("PART_NextButton"));
        var nextHeader = scene.Header;
        scene.Click(scene.Button("PART_PreviousButton"));

        // Assert
        Assert.Equal(next.ToString("Y", culture), nextHeader);
        Assert.Equal(original.ToString("Y", culture), scene.Header);
        Assert.Equal(original, editor.SelectedDate);
    }

    [AvaloniaFact]
    public void ShowYears_AtJapaneseCalendarMinimum_ChecksThePreservedMonthAndDay()
    {
        // Arrange
        var culture = new CultureInfo("ja-JP");
        var calendar = new JapaneseCalendar();
        culture.DateTimeFormat.Calendar = calendar;
        var minimum = calendar.GetMinimumDate();
        var original = new DateOnly(1870, 10, 10);
        var candidate = new DateOnly(minimum.Year, original.Month, original.Day);
        var editor = new CalendarEditor
        {
            Culture = culture,
            Parts = DateParts.Year,
            SelectedDate = original,
        };

        // Act
        using var scene = new Scene(editor);
        var firstYear = scene.Periods.First();

        // Assert
        Assert.Equal(minimum.ToString("gg y", culture), firstYear.Content);
        Assert.Equal(candidate >= minimum, firstYear.IsEnabled);
        Assert.Equal(original, editor.SelectedDate);
    }

    [AvaloniaFact]
    public void ShowMonth_AtJapaneseCalendarMinimum_DisplaysOnlyDatesWithAnEra()
    {
        // Arrange
        var culture = new CultureInfo("ja-JP");
        var calendar = new JapaneseCalendar();
        culture.DateTimeFormat.Calendar = calendar;
        var minimum = DateOnly.FromDateTime(calendar.MinSupportedDateTime);
        var editor = new CalendarEditor { Culture = culture, SelectedDate = minimum };

        // Act
        using var scene = new Scene(editor);

        // Assert
        Assert.Equal(minimum, editor.SelectedDate);
        Assert.False(scene.Button("PART_PreviousButton").IsEnabled);
        Assert.True(calendar.GetEra(scene.FirstDay.ToDateTime(TimeOnly.MinValue)) > 0);
        Assert.Equal(
            scene.FirstDay == minimum ? null : RS.DatePicker_DateUnavailable,
            scene.Message
        );
    }

    private sealed class Scene(CalendarEditor editor)
        : UiTestScene(content: editor, themes: [AvaloniaTheme])
    {
        private IEnumerable<Control> Controls => editor.GetVisualDescendants().OfType<Control>();
        private IEnumerable<CalendarDayCell> Days => Controls.OfType<CalendarDayCell>();
        public string? Message =>
            Controls
                .OfType<TextBlock>()
                .SingleOrDefault(x => x.Name == "PART_Unavailable" && x.IsVisible)
                ?.Text;
        public string? Header =>
            Controls.OfType<TextBlock>().Single(x => x.Name == "PART_Header").Text;
        public string? FirstLabel =>
            Controls.OfType<TextBlock>().First(x => x.Classes.Contains("weekday")).Text;
        public DateOnly FirstDay => Days.Select(x => x.Date).OfType<DateOnly>().First();

        public Button Button(string name) => Controls.OfType<Button>().Single(x => x.Name == name);

        public Button Day(DateOnly date) => Days.Single(x => x.Date == date);

        public IEnumerable<Button> Periods =>
            Controls
                .OfType<Button>()
                .Where(x => x.IsEffectivelyVisible && x.Classes.Contains("period"));

        public Button Period(string label) => Periods.Single(x => Equals(x.Content, label));

        public DateOnly? FocusedDay => Days.Single(day => day.IsFocused).Date;

        public void Move(Key key, PhysicalKey physicalKey) => PressKey(key, physicalKey);

        public void Enter() => PressKey(Key.Enter, PhysicalKey.Enter);

        public void OpenParent() => Click(Button("PART_HeaderButton"));

        public void Space() => PressKey(Key.Space, PhysicalKey.Space);

        public void Click(Button button)
        {
            var point = button.TranslatePoint(
                new Point(button.Bounds.Width / 2, button.Bounds.Height / 2),
                Window
            );
            ArgumentNullException.ThrowIfNull(point);
            Window.MouseDown(point.Value, MouseButton.Left);
            Window.MouseUp(point.Value, MouseButton.Left);
            Flush();
        }
    }
}
