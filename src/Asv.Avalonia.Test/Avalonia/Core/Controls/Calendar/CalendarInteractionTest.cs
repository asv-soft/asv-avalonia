using System;
using System.Collections.ObjectModel;
using System.ComponentModel;
using Avalonia;
using Avalonia.Automation.Peers;
using Avalonia.Automation.Provider;
using Avalonia.Controls;
using Avalonia.Data;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Input;
using Avalonia.Threading;
using Xunit;

namespace Asv.Avalonia.Test;

public class CalendarInteractionTest
{
    [AvaloniaTheory]
    [InlineData(CalendarSelectionMode.SingleDate)]
    [InlineData(CalendarSelectionMode.None)]
    public void SelectedDates_ProgrammaticDays_AppearAcrossPeriods(CalendarSelectionMode mode)
    {
        // Arrange
        var march = new DateTime(2027, 3, 9);
        var april = new DateTime(2028, 4, 30, 13, 0, 0);
        using var view = new CalendarView(march);
        var calendar = view.Calendar;
        calendar.SelectionMode = mode;
        var dates = new List<DateTime> { march.AddHours(1), march.AddHours(2), april };

        // Act
        calendar.SelectedDates = dates;
        var peer = (CalendarAutomationPeer)ControlAutomationPeer.CreatePeerForElement(calendar);

        var daySelected = view.Day(9).IsSelected;
        var selection = peer.GetSelection();
        var value = peer.Value;
        calendar.DisplayMode = CalendarMode.Year;
        var marchSelected = view.Period(3).Classes.Contains(":selected");
        calendar.DisplayDate = april;
        var aprilSelected = view.Period(4).Classes.Contains(":selected");
        calendar.DisplayMode = CalendarMode.Decade;
        var firstYearSelected = view.Period(2027).Classes.Contains(":selected");
        var secondYearSelected = view.Period(2028).Classes.Contains(":selected");

        calendar.DisplayDate = march;
        calendar.DisplayMode = CalendarMode.Month;
        view.Click(view.Day(12));

        // Assert
        Assert.True(daySelected);
        Assert.Single(selection);
        Assert.Contains(april.ToString("d", calendar.Culture), value);
        Assert.True(marchSelected);
        Assert.True(aprilSelected);
        Assert.True(firstYearSelected);
        Assert.True(secondYearSelected);
        Assert.Same(dates, calendar.SelectedDates);
        Assert.Equal(
            mode == CalendarSelectionMode.None
                ? new[] { march.AddHours(1), march.AddHours(2), april }
                : new[] { march.AddDays(3) },
            dates
        );
    }

    [AvaloniaFact]
    public void DataContext_ChangedByTapObserver_DoesNotResumeOutgoingGesture()
    {
        // Arrange
        static DateTime D(int day) => new(2027, 3, day);
        using var view = new CalendarView(D(5));
        var calendar = view.Calendar;
        var previous = new Calendar { DisplayDate = D(5) };
        var incoming = new Calendar { DisplayDate = D(10), SelectedDate = D(10) };
        calendar.SelectionMode = CalendarSelectionMode.SingleRange;
        calendar.DataContext = previous;
        using var date = calendar.Bind(
            Calendar.SelectedDateProperty,
            new Binding(nameof(Calendar.SelectedDate))
        );
        using var display = calendar.Bind(
            Calendar.DisplayDateProperty,
            new Binding(nameof(Calendar.DisplayDate))
        );
        calendar.SelectedDatesChanged += (_, _) =>
        {
            if (calendar.DataContext == previous)
            {
                calendar.DataContext = incoming;
            }
        };

        // Act
        view.Click(view.Day(5));
        var previousDate = previous.SelectedDate;
        var afterSwitch = calendar.SelectedDates.ToArray();
        var incomingDisplay = incoming.DisplayDate;
        view.Click(view.Day(12));

        // Assert
        Assert.Equal(D(5), previousDate);
        Assert.Equal(D(10), Assert.Single(afterSwitch));
        Assert.Equal(D(10), incomingDisplay);
        Assert.Equal(D(12), Assert.Single(calendar.SelectedDates));
        Assert.Equal(D(12), incoming.SelectedDate);
    }

    [AvaloniaTheory]
    [InlineData(CalendarSelectionMode.MultipleRange)]
    [InlineData(CalendarSelectionMode.None)]
    public void DataContext_DateBoundBeforeMode_UsesIncomingSelection(CalendarSelectionMode mode)
    {
        // Arrange
        var first = new Calendar { SelectionMode = mode };
        var next = new Calendar { SelectedDate = new DateTime(2027, 3, 20) };
        var calendar = new Calendar { DataContext = first };
        using var dateBinding = calendar.Bind(
            Calendar.SelectedDateProperty,
            new Binding(nameof(Calendar.SelectedDate)) { Mode = BindingMode.TwoWay }
        );
        using var modeBinding = calendar.Bind(
            Calendar.SelectionModeProperty,
            new Binding(nameof(Calendar.SelectionMode))
        );

        // Act
        calendar.DataContext = next;

        // Assert
        Assert.Null(first.SelectedDate);
        Assert.Equal(new DateTime(2027, 3, 20), next.SelectedDate);
        Assert.Equal(next.SelectedDate, calendar.SelectedDate);
        Assert.Equal(next.SelectedDate, Assert.Single(calendar.SelectedDates));
    }

    [AvaloniaTheory]
    [InlineData(CalendarSelectionMode.MultipleRange, 5, 20, 15)]
    [InlineData(CalendarSelectionMode.MultipleRange, 22, 10, 10)]
    [InlineData(CalendarSelectionMode.SingleDate, 5, 20, 15)]
    [InlineData(CalendarSelectionMode.SingleDate, 22, 10, 10)]
    public void DataContext_BoundStartChanges_ExpandsOnlyForIncomingDate(
        CalendarSelectionMode oldMode,
        int previous,
        int incoming,
        int expectedStart
    )
    {
        // Arrange
        var calendar = new Calendar
        {
            DataContext = new
            {
                SelectionMode = oldMode,
                SelectedDate = new DateTime(2027, 3, previous),
                DisplayDateStart = (DateTime?)null,
            },
        };
        using var mode = calendar.Bind(
            Calendar.SelectionModeProperty,
            new Binding("SelectionMode")
        );
        using var date = calendar.Bind(
            Calendar.SelectedDateProperty,
            new Binding("SelectedDate") { Mode = BindingMode.OneWay }
        );
        using var start = calendar.Bind(
            Calendar.DisplayDateStartProperty,
            new Binding("DisplayDateStart")
        );

        // Act
        calendar.DataContext = new
        {
            SelectionMode = CalendarSelectionMode.SingleDate,
            SelectedDate = new DateTime(2027, 3, incoming),
            DisplayDateStart = (DateTime?)new DateTime(2027, 3, 15),
        };

        // Assert
        Assert.Equal(new DateTime(2027, 3, expectedStart), calendar.DisplayDateStart);
        Assert.Equal(new DateTime(2027, 3, incoming), Assert.Single(calendar.SelectedDates));
        Assert.Equal(calendar.SelectedDate, calendar.SelectedDates[0]);
    }

    [AvaloniaTheory]
    [InlineData(CalendarSelectionMode.MultipleRange)]
    [InlineData(CalendarSelectionMode.SingleDate)]
    public void DataContext_NarrowerCultureAfterDate_PreservesAcceptedDateUntilNextSelection(
        CalendarSelectionMode mode
    )
    {
        // Arrange
        var first = new Calendar { SelectionMode = mode, SelectedDate = new DateTime(2027, 3, 5) };
        var calendar = new Calendar { DataContext = first };
        var japanese = new System.Globalization.CultureInfo("ja-JP");
        japanese.DateTimeFormat.Calendar = new System.Globalization.JapaneseCalendar();
        var incoming = new DateTime(1800, 3, 20);
        using var modeBinding = calendar.Bind(
            Calendar.SelectionModeProperty,
            new Binding(nameof(Calendar.SelectionMode))
        );
        using var dateBinding = calendar.Bind(
            Calendar.SelectedDateProperty,
            new Binding(nameof(Calendar.SelectedDate)) { Mode = BindingMode.OneWay }
        );
        using var cultureBinding = calendar.Bind(
            Calendar.CultureProperty,
            new Binding(nameof(Calendar.Culture))
        );

        // Act
        calendar.DataContext = new
        {
            SelectionMode = CalendarSelectionMode.SingleDate,
            SelectedDate = incoming,
            Culture = japanese,
        };
        var date = calendar.SelectedDate;
        var dates = calendar.SelectedDates.ToArray();
        var next = new DateTime(2027, 3, 10);
        calendar.SelectedDates[0] = next;

        // Assert
        Assert.Same(japanese, calendar.Culture);
        Assert.Equal(incoming, date);
        Assert.Equal(incoming, Assert.Single(dates));
        Assert.Equal(next, Assert.Single(calendar.SelectedDates));
    }

    [AvaloniaFact]
    public void DataContext_IncomingDateOutsideBounds_ExpandsStartAndAcceptsNextModel()
    {
        // Arrange
        var first = new Calendar
        {
            SelectionMode = CalendarSelectionMode.MultipleRange,
            SelectedDate = new DateTime(2027, 3, 5),
        };
        var outside = new Calendar { SelectedDate = new DateTime(2027, 2, 1) };
        var next = new Calendar { SelectedDate = new DateTime(2027, 3, 20) };
        var calendar = new Calendar
        {
            DisplayDateStart = new DateTime(2027, 3, 1),
            DataContext = first,
        };
        using var modeBinding = calendar.Bind(
            Calendar.SelectionModeProperty,
            new Binding(nameof(Calendar.SelectionMode))
        );
        using var dateBinding = calendar.Bind(
            Calendar.SelectedDateProperty,
            new Binding(nameof(Calendar.SelectedDate)) { Mode = BindingMode.TwoWay }
        );

        // Act
        calendar.DataContext = outside;
        var retained = calendar.SelectedDate;
        var dates = calendar.SelectedDates.ToArray();
        calendar.DataContext = next;

        // Assert
        Assert.Equal(outside.SelectedDate, retained);
        Assert.Equal(retained, calendar.DisplayDateStart);
        Assert.Equal(retained, Assert.Single(dates));
        Assert.Equal(new DateTime(2027, 2, 1), outside.SelectedDate);
        Assert.Equal(next.SelectedDate, Assert.Single(calendar.SelectedDates));
    }

    [AvaloniaFact]
    public void DataContext_DisabledModelSuppliesDate_UsesSelection()
    {
        // Arrange
        var calendar = new Calendar
        {
            DataContext = new
            {
                SelectionMode = CalendarSelectionMode.MultipleRange,
                SelectedDate = (DateTime?)null,
            },
        };
        using var modeBinding = calendar.Bind(
            Calendar.SelectionModeProperty,
            new Binding(nameof(Calendar.SelectionMode))
        );
        using var dateBinding = calendar.Bind(
            Calendar.SelectedDateProperty,
            new Binding(nameof(Calendar.SelectedDate)) { Mode = BindingMode.OneWay }
        );

        // Act
        calendar.DataContext = new
        {
            SelectionMode = CalendarSelectionMode.None,
            SelectedDate = (DateTime?)new DateTime(2027, 3, 5),
        };

        // Assert
        Assert.Equal(CalendarSelectionMode.None, calendar.SelectionMode);
        Assert.Equal(new DateTime(2027, 3, 5), calendar.SelectedDate);
        Assert.Equal(calendar.SelectedDate, Assert.Single(calendar.SelectedDates));
    }

    [AvaloniaFact]
    public void SelectionMode_SameDataContext_PreservesBoundSelection()
    {
        // Arrange
        var model = new Calendar { SelectedDate = new DateTime(2027, 3, 5) };
        var calendar = new Calendar
        {
            SelectionMode = CalendarSelectionMode.MultipleRange,
            DataContext = model,
        };
        using var binding = calendar.Bind(
            Calendar.SelectedDateProperty,
            new Binding(nameof(Calendar.SelectedDate)) { Mode = BindingMode.TwoWay }
        );

        // Act
        calendar.SelectionMode = CalendarSelectionMode.SingleDate;

        // Assert
        Assert.Equal(new DateTime(2027, 3, 5), model.SelectedDate);
        Assert.Equal(model.SelectedDate, calendar.SelectedDate);
        Assert.Equal(calendar.SelectedDate, Assert.Single(calendar.SelectedDates));
    }

    [AvaloniaTheory]
    [InlineData(15)]
    [InlineData(null)]
    public void SelectedDate_TwoWayBindingCorrectsInput_PublishesOnlyFinalSelection(int? day)
    {
        // Arrange
        using var view = new CalendarView(new DateTime(2027, 3, 1));
        var calendar = view.Calendar;
        var previous = new DateTime(2027, 3, 5);
        DateTime? corrected = day.HasValue ? new DateTime(2027, 3, day.Value) : null;
        var model = new CorrectingModel(corrected) { Date = previous };
        using var binding = calendar.Bind(
            Calendar.SelectedDateProperty,
            new Binding(nameof(model.Date)) { Source = model, Mode = BindingMode.TwoWay }
        );
        var changes = new List<SelectionChangedEventArgs>();
        calendar.SelectedDatesChanged += (_, e) => changes.Add(e);

        // Act
        view.Click(view.Day(10));

        // Assert
        Assert.Equal(corrected, model.Date);
        Assert.Equal(corrected, calendar.SelectedDate);
        DateTime[] expected = corrected is { } date ? [date] : [];
        Assert.Equal(expected, calendar.SelectedDates);
        Assert.False(view.Day(10).IsSelected);
        Assert.Equal(corrected.HasValue, view.Day(15).IsSelected);
        var change = Assert.Single(changes);
        Assert.Equal(previous, Assert.Single(change.RemovedItems.Cast<DateTime>()));
        Assert.Equal(expected, change.AddedItems.Cast<DateTime>());
    }

    [AvaloniaTheory]
    [InlineData(15)]
    [InlineData(null)]
    public void SelectedDate_AfterBindingCorrection_AcceptsNextModelUpdate(int? day)
    {
        // Arrange
        using var view = new CalendarView(new DateTime(2027, 3, 1));
        var calendar = view.Calendar;
        var previous = new DateTime(2027, 3, 5);
        DateTime? corrected = day.HasValue ? new DateTime(2027, 3, day.Value) : null;
        var model = new CorrectingModel(corrected) { Date = previous };
        using var binding = calendar.Bind(
            Calendar.SelectedDateProperty,
            new Binding(nameof(model.Date)) { Source = model, Mode = BindingMode.TwoWay }
        );
        view.Click(view.Day(10));

        // Act
        model.Date = previous;

        // Assert
        Assert.Equal(previous, Assert.Single(calendar.SelectedDates));
    }

    [AvaloniaFact]
    public void SelectedDate_PreviousDateRestoredDuringSelection_PublishesNoChanges()
    {
        // Arrange
        using var view = new CalendarView(new DateTime(2027, 3, 1));
        var calendar = view.Calendar;
        var previous = new DateTime(2027, 3, 15);
        calendar.SelectedDate = previous;
        calendar.PropertyChanged += (_, e) =>
        {
            if (e.Property == Calendar.SelectedDateProperty && calendar.SelectedDate != previous)
            {
                calendar.SetCurrentValue(Calendar.SelectedDateProperty, previous);
            }
        };
        var changes = 0;
        calendar.SelectedDatesChanged += (_, _) => changes++;

        // Act
        view.Click(view.Day(10));

        // Assert
        Assert.Equal(previous, calendar.SelectedDate);
        Assert.Equal(previous, Assert.Single(calendar.SelectedDates));
        Assert.True(view.Day(15).IsSelected);
        Assert.False(view.Day(10).IsSelected);
        Assert.Equal(0, changes);
    }

    [AvaloniaTheory]
    [InlineData(CalendarSelectionMode.SingleRange, RawInputModifiers.None)]
    [InlineData(CalendarSelectionMode.MultipleRange, RawInputModifiers.Control)]
    public void RangeSelection_ModelCorrectsFirstClick_UsesCorrectedStart(
        CalendarSelectionMode mode,
        RawInputModifiers modifiers
    )
    {
        // Arrange
        using var view = new CalendarView(new DateTime(2027, 3, 1));
        var calendar = view.Calendar;
        calendar.SelectionMode = mode;
        var model = new CorrectingModel(new DateTime(2027, 3, 15));
        using var binding = calendar.Bind(
            Calendar.SelectedDateProperty,
            new Binding(nameof(model.Date)) { Source = model, Mode = BindingMode.TwoWay }
        );

        // Act
        view.Click(view.Day(10), modifiers);
        view.Click(view.Day(17));

        // Assert
        Assert.Equal(new[] { 15, 16, 17 }, calendar.SelectedDates.Select(date => date.Day));
        Assert.Equal(model.Date, calendar.SelectedDates[0]);
    }

    [AvaloniaTheory]
    [InlineData(CalendarSelectionMode.SingleRange)]
    [InlineData(CalendarSelectionMode.MultipleRange)]
    public void ChooseTap_ModelRestoresBlockedDay_NextTapStartsNewRange(CalendarSelectionMode mode)
    {
        // Arrange
        using var view = new CalendarView(new DateTime(2027, 3, 1));
        var calendar = view.Calendar;
        calendar.SelectionMode = mode;
        var blocked = new DateTime(2027, 3, 15);
        calendar.BlackoutDates.Add(new CalendarDateRange(blocked));
        var model = new CorrectingModel(blocked);
        using var binding = calendar.Bind(
            Calendar.SelectedDateProperty,
            new Binding(nameof(model.Date)) { Source = model, Mode = BindingMode.TwoWay }
        );

        // Act
        view.Click(view.Day(10));
        var corrected = calendar.SelectedDate;
        var conflict = calendar.HasInvalidSelection;
        view.Click(view.Day(17));

        // Assert
        Assert.Equal(blocked, corrected);
        Assert.True(conflict);
        Assert.False(calendar.HasInvalidSelection);
        Assert.Equal(17, Assert.Single(calendar.SelectedDates).Day);
        Assert.Equal(calendar.SelectedDate, model.Date);
    }

    [AvaloniaTheory]
    [InlineData(true)]
    [InlineData(false)]
    public void ShiftClick_AfterReplacementOrModeChange_UsesCurrentSelection(bool replace)
    {
        // Arrange
        static DateTime D(int day) => new(2027, 3, day);
        using var view = new CalendarView(D(1));
        var calendar = view.Calendar;
        calendar.SelectionMode = CalendarSelectionMode.MultipleRange;
        view.Click(view.Day(5));
        view.Click(view.Day(7));
        view.Click(view.Day(15), RawInputModifiers.Control);
        calendar.Focus();
        Press(view, Key.Right, RawInputModifiers.Control | RawInputModifiers.Shift);

        if (replace)
        {
            calendar.SelectedDates = new ObservableCollection<DateTime> { D(5), D(6) };
        }
        else
        {
            calendar.SelectionMode = CalendarSelectionMode.SingleRange;
        }

        // Act
        view.Click(view.Day(9), RawInputModifiers.Shift);

        // Assert
        Assert.Equal(Enumerable.Range(5, 5).Select(D), calendar.SelectedDates);
    }

    [AvaloniaFact]
    public void ShiftRight_AfterExternalSelection_ExtendsFromNewDate()
    {
        // Arrange
        using var view = new CalendarView(new DateTime(2027, 3, 1));
        var calendar = view.Calendar;
        calendar.SelectionMode = CalendarSelectionMode.SingleRange;
        view.Click(view.Day(5));
        Press(view, Key.Right, RawInputModifiers.Shift);
        var initialRange = calendar.SelectedDates.Select(day => day.Day).ToArray();

        // Act
        calendar.SelectedDate = new DateTime(2027, 3, 15);
        calendar.DisplayDate = calendar.SelectedDate.Value;
        Press(view, Key.Right, RawInputModifiers.Shift);

        // Assert
        Assert.Equal(new[] { 5, 6 }, initialRange);
        Assert.Equal(new[] { 15, 16 }, calendar.SelectedDates.Select(day => day.Day));
    }

    [AvaloniaFact]
    public void YearNavigation_ArrowKeysWithHiddenMonth_RestoresHebrewLeapMonth()
    {
        // Arrange
        var hebrew = new System.Globalization.HebrewCalendar();
        var culture = new System.Globalization.CultureInfo("he-IL");
        culture.DateTimeFormat.Calendar = hebrew;
        var start = hebrew.ToDateTime(5787, 13, 1, 0, 0, 0, 0);
        using var view = new CalendarView(start);
        var calendar = view.Calendar;
        calendar.Culture = culture;
        calendar.MonthVisible = false;
        view.Click(view.Part<Button>("PART_YearButton"));

        // Act
        Press(view, Key.Right);
        var nextYear = hebrew.GetYear(calendar.DisplayDate);
        Press(view, Key.Left);

        // Assert
        Assert.Equal(5788, nextYear);
        Assert.Equal(start, calendar.DisplayDate);
    }

    [AvaloniaFact]
    public void RightArrow_AfterDayClick_KeepsFocusAndUpdatesBinding()
    {
        // Arrange
        using var view = new CalendarView(new DateTime(2027, 3, 1));
        var calendar = view.Calendar;
        var source = new Calendar();
        using var binding = calendar.Bind(
            Calendar.SelectedDateProperty,
            new Binding(nameof(Calendar.SelectedDate))
            {
                Source = source,
                Mode = BindingMode.TwoWay,
            }
        );

        // Act
        view.Click(view.Day(10));
        var focused = calendar.IsFocused;
        Press(view, Key.Right);

        // Assert
        Assert.True(focused);
        Assert.Equal(11, source.SelectedDate?.Day);
    }

    [AvaloniaFact]
    public void RightArrow_PendingTap_SelectsOneDayAndEndsSequence()
    {
        // Arrange
        using var view = new CalendarView(new DateTime(2027, 3, 1));
        var calendar = view.Calendar;
        calendar.SelectionMode = CalendarSelectionMode.SingleRange;
        view.Click(view.Day(5));

        // Act
        Press(view, Key.Right);
        var afterArrow = calendar.SelectedDates.ToArray();
        var displayDate = calendar.DisplayDate;
        view.Click(view.Day(9));

        // Assert
        Assert.Equal(new DateTime(2027, 3, 6), Assert.Single(afterArrow));
        Assert.Equal(new DateTime(2027, 3, 6), displayDate);
        Assert.Equal(new DateTime(2027, 3, 9), Assert.Single(calendar.SelectedDates));
    }

    [AvaloniaFact]
    public void RightArrow_NextDayBlocked_SkipsToAvailableDay()
    {
        // Arrange
        using var view = new CalendarView(new DateTime(2027, 3, 1));
        var calendar = view.Calendar;
        view.Click(view.Day(11));
        calendar.BlackoutDates.Add(new CalendarDateRange(new DateTime(2027, 3, 12)));

        // Act
        Press(view, Key.Right);

        // Assert
        Assert.Equal(new DateTime(2027, 3, 13), calendar.SelectedDate);
    }

    [AvaloniaFact]
    public void PageNavigation_AfterHomeAndEnd_ChangesDisplayWithoutChangingSelection()
    {
        // Arrange
        using var view = new CalendarView(new DateTime(2027, 3, 1));
        var calendar = view.Calendar;
        view.Click(view.Day(13));

        // Act
        Press(view, Key.End);
        var lastDay = calendar.SelectedDate;
        Press(view, Key.PageDown);
        var nextMonth = calendar.DisplayDate;
        var afterPageDown = calendar.SelectedDate;
        Press(view, Key.Home);
        var firstDay = calendar.SelectedDate;
        Press(view, Key.PageUp);

        // Assert
        Assert.Equal(31, lastDay?.Day);
        Assert.Equal(new DateTime(2027, 4, 30), nextMonth);
        Assert.Equal(new DateTime(2027, 3, 31), afterPageDown);
        Assert.Equal(1, firstDay?.Day);
        Assert.Equal(new DateTime(2027, 3, 1), calendar.DisplayDate);
        Assert.Equal(new DateTime(2027, 4, 1), calendar.SelectedDate);
    }

    [AvaloniaTheory]
    [InlineData(true, CalendarMode.Year)]
    [InlineData(false, CalendarMode.Decade)]
    public void ControlArrows_MonthVisibility_SkipHiddenLevelsAndReturnToDays(
        bool monthVisible,
        CalendarMode expected
    )
    {
        // Arrange
        using var view = new CalendarView(new DateTime(2027, 3, 1));
        var calendar = view.Calendar;
        view.Click(view.Day(10));
        calendar.MonthVisible = monthVisible;

        // Act
        Press(view, Key.Up, RawInputModifiers.Control);
        var upperLevel = calendar.DisplayMode;
        Press(view, Key.Down, RawInputModifiers.Control);

        // Assert
        Assert.Equal(expected, upperLevel);
        Assert.Equal(CalendarMode.Month, calendar.DisplayMode);
    }

    [AvaloniaFact]
    public void ControlDown_YearShortcutFromDays_OpensMonthsWithoutSelecting()
    {
        // Arrange
        using var view = new CalendarView(new DateTime(2027, 3, 10));
        var calendar = view.Calendar;
        view.Click(view.Part<Button>("PART_YearButton"));

        // Act
        Press(view, Key.Down, RawInputModifiers.Control);

        // Assert
        Assert.Equal(CalendarMode.Year, calendar.DisplayMode);
        Assert.Null(calendar.SelectedDate);
    }

    [AvaloniaFact]
    public void ControlUp_AlreadyAtYearGrid_PreservesReturnToMonths()
    {
        // Arrange
        using var view = new CalendarView(new DateTime(2027, 3, 10));
        view.Click(view.Part<Button>("PART_MonthButton"));
        view.Click(view.Part<Button>("PART_YearButton"));

        // Act
        Press(view, Key.Up, RawInputModifiers.Control);
        view.Click(view.Period(2028));

        // Assert
        Assert.Equal(CalendarMode.Year, view.Calendar.DisplayMode);
        Assert.Equal(2028, view.Calendar.DisplayDate.Year);
    }

    [AvaloniaTheory]
    [InlineData(Key.Enter)]
    [InlineData(Key.Space)]
    public void Confirm_MonthGridWithDaysHidden_SelectsDisplayedMonth(Key key)
    {
        // Arrange
        using var view = new CalendarView(new DateTime(2027, 3, 10));
        var calendar = view.Calendar;
        view.Click(view.Day(10));
        calendar.DayVisible = false;
        Press(view, Key.Down);

        // Act
        Press(view, key);

        // Assert
        Assert.Equal(new DateTime(2027, 6, 10), calendar.SelectedDate);
        Assert.Equal(CalendarMode.Year, calendar.DisplayMode);
    }

    [AvaloniaFact]
    public void ShiftPageDown_SingleRange_ExtendsSelectionAcrossMonths()
    {
        // Arrange
        using var view = new CalendarView(new DateTime(2027, 3, 1));
        var calendar = view.Calendar;
        calendar.SelectionMode = CalendarSelectionMode.SingleRange;
        view.Click(view.Day(5));

        // Act
        Press(view, Key.PageDown, RawInputModifiers.Shift);

        // Assert
        Assert.Equal(new DateTime(2027, 3, 5), calendar.SelectedDate);
        Assert.Equal(new DateTime(2027, 4, 5), calendar.DisplayDate);
        Assert.Equal(32, calendar.SelectedDates.Count);
        Assert.Equal(calendar.DisplayDate, calendar.SelectedDates[^1]);
    }

    [AvaloniaFact]
    public void DownArrow_SelectionDisabled_BrowsesOneWeekWithoutSelecting()
    {
        // Arrange
        using var view = new CalendarView(new DateTime(2027, 3, 10));
        var calendar = view.Calendar;
        calendar.SelectionMode = CalendarSelectionMode.None;
        calendar.Focus();

        // Act
        Press(view, Key.Down);

        // Assert
        Assert.Equal(new DateTime(2027, 3, 17), calendar.DisplayDate);
        Assert.Empty(calendar.SelectedDates);
    }

    [AvaloniaFact]
    public void ShiftRight_BoundSingleRange_PreservesFirstDateAndAcceptsModelChanges()
    {
        // Arrange
        using var view = new CalendarView(new DateTime(2027, 3, 1));
        var calendar = view.Calendar;
        var source = new Calendar();
        using var binding = calendar.Bind(
            Calendar.SelectedDateProperty,
            new Binding(nameof(Calendar.SelectedDate))
            {
                Source = source,
                Mode = BindingMode.TwoWay,
            }
        );
        calendar.MonthVisible = false;
        calendar.SelectionMode = CalendarSelectionMode.SingleRange;
        view.Click(view.Day(5));

        // Act
        Press(view, Key.Right, RawInputModifiers.Shift);
        var count = calendar.SelectedDates.Count;
        var first = source.SelectedDate;
        source.SelectedDate = new DateTime(2027, 3, 15);

        // Assert
        Assert.Equal(2, count);
        Assert.Equal(5, first?.Day);
        Assert.Equal(15, calendar.SelectedDate?.Day);
    }

    [AvaloniaFact]
    public void AutomationSelect_AfterRetemplating_ExposesSelectionAndValue()
    {
        // Arrange
        using var view = new CalendarView(new DateTime(2027, 3, 1));
        var calendar = view.Calendar;
        var peer = ControlAutomationPeer.CreatePeerForElement(calendar);
        var provider = (ISelectionProvider)peer;
        var count = 0;
        calendar.SelectedDatesChanged += (_, _) => count++;
        var template = calendar.Template;
        calendar.Template = null;
        calendar.ApplyTemplate();
        calendar.Template = template;
        view.Layout();
        var day = ControlAutomationPeer.CreatePeerForElement(view.Day(10));
        var selection = (ISelectionItemProvider)day;

        // Act
        selection.Select();

        // Assert
        Assert.Equal(1, count);
        Assert.True(selection.IsSelected);
        Assert.Same(provider, selection.SelectionContainer);
        Assert.Same(day, Assert.Single(provider.GetSelection()));
        Assert.Contains("2027", day.GetName());
        Assert.False(
            string.IsNullOrWhiteSpace(Assert.IsAssignableFrom<IValueProvider>(peer).Value)
        );
    }

    [AvaloniaFact]
    public void AutomationRemove_WithNeighborBlocked_ClearsSelectionAndLeavesNeighborDisabled()
    {
        // Arrange
        using var view = new CalendarView(new DateTime(2027, 3, 1));
        var calendar = view.Calendar;
        var provider = (ISelectionProvider)ControlAutomationPeer.CreatePeerForElement(calendar);
        var selection = (ISelectionItemProvider)
            ControlAutomationPeer.CreatePeerForElement(view.Day(10));
        selection.Select();

        // Act
        calendar.BlackoutDates.Add(new CalendarDateRange(new DateTime(2027, 3, 11)));
        var neighborEnabled = ControlAutomationPeer.CreatePeerForElement(view.Day(11)).IsEnabled();
        selection.RemoveFromSelection();

        // Assert
        Assert.False(neighborEnabled);
        Assert.Empty(provider.GetSelection());
    }

    [AvaloniaFact]
    public void AutomationInvoke_DayHiddenBeforeDispatch_IgnoresQueuedClick()
    {
        // Arrange
        using var view = new CalendarView(new DateTime(2027, 3, 1));
        var calendar = view.Calendar;
        var day = (IInvokeProvider)ControlAutomationPeer.CreatePeerForElement(view.Day(9));

        // Act
        Dispatcher.UIThread.Post(day.Invoke);
        calendar.DayVisible = false;
        view.Layout();

        // Assert
        Assert.Empty(calendar.SelectedDates);
        Assert.Null(calendar.SelectedDate);
    }

    [AvaloniaTheory]
    [InlineData(true)]
    [InlineData(false)]
    public void AutomationInvoke_CachedHiddenDay_CannotChangeSelection(bool adjacent)
    {
        // Arrange
        using var view = new CalendarView(new DateTime(2027, 3, 1));
        var calendar = view.Calendar;
        calendar.ShowAdjacentMonthDays = true;
        var target = adjacent ? new DateTime(2027, 4, 1) : new DateTime(2027, 3, 9);
        var button = view.Days.Single(day => Equals(day.DataContext, target));
        var peer = (IInvokeProvider)ControlAutomationPeer.CreatePeerForElement(button);
        if (adjacent)
        {
            calendar.ShowAdjacentMonthDays = false;
        }
        else
        {
            calendar.DisplayMode = CalendarMode.Year;
        }

        // Act
        peer.Invoke();
        view.Layout();

        // Assert
        Assert.Empty(calendar.SelectedDates);
        Assert.Null(calendar.SelectedDate);
        Assert.Equal(new DateTime(2027, 3, 1), calendar.DisplayDate);
    }

    [AvaloniaFact]
    public void Automation_CachedAdjacentDayProviders_CannotChangeSelectionAfterHidingDays()
    {
        // Arrange
        using var view = new CalendarView(new DateTime(2027, 3, 1));
        var calendar = view.Calendar;
        calendar.SelectionMode = CalendarSelectionMode.MultipleRange;
        calendar.ShowAdjacentMonthDays = true;
        var selected = new DateTime(2027, 4, 1);
        calendar.SelectedDates.Add(selected);
        ISelectionItemProvider Provider(DateTime date) =>
            (ISelectionItemProvider)
                ControlAutomationPeer.CreatePeerForElement(
                    view.Days.Single(day => Equals(day.DataContext, date))
                );
        var selectedPeer = Provider(selected);
        var unselectedPeer = Provider(selected.AddDays(1));
        calendar.ShowAdjacentMonthDays = false;
        view.Layout();
        var changes = 0;
        calendar.SelectedDatesChanged += (_, _) => changes++;

        // Act
        selectedPeer.RemoveFromSelection();
        unselectedPeer.Select();
        unselectedPeer.AddToSelection();

        // Assert
        Assert.Equal(0, changes);
        Assert.Equal(selected, Assert.Single(calendar.SelectedDates));
    }

    [AvaloniaFact]
    public void MouseWheel_WithAndWithoutControl_ChangesMonthThenDisplayMode()
    {
        // Arrange
        using var view = new CalendarView(new DateTime(2027, 3, 1));
        var calendar = view.Calendar;

        // Act
        view.Window.MouseWheel(view.Center(view.Day(10)), new Vector(0, -1));
        var nextMonth = calendar.DisplayDate.Month;
        view.Window.MouseWheel(
            view.Center(view.Day(10)),
            new Vector(0, -1),
            RawInputModifiers.Control
        );

        // Assert
        Assert.Equal(4, nextMonth);
        Assert.Equal(CalendarMode.Year, calendar.DisplayMode);
    }

    [AvaloniaFact]
    public void SelectedDates_SingleRangeAdd_PreservesExistingRange()
    {
        // Arrange
        using var view = new CalendarView(new DateTime(2027, 3, 1));
        var calendar = view.Calendar;
        calendar.DisplayMode = CalendarMode.Year;
        calendar.SelectionMode = CalendarSelectionMode.SingleRange;
        calendar.SelectRange(new DateTime(2027, 4, 1), new DateTime(2027, 4, 4));

        // Act
        calendar.SelectedDates.Add(new DateTime(2027, 4, 8));

        // Assert
        Assert.Equal(new[] { 1, 2, 3, 4, 8 }, calendar.SelectedDates.Select(d => d.Day));
    }

    [AvaloniaFact]
    public void SelectedDate_OutsideSupportedCalendar_ExpandsLimitAndKeepsAutomationValue()
    {
        // Arrange
        var display = new DateTime(2027, 3, 10);
        using var view = new CalendarView(display);
        var calendar = view.Calendar;
        var culture = new System.Globalization.CultureInfo("ja-JP");
        var japanese = new System.Globalization.JapaneseCalendar();
        culture.DateTimeFormat.Calendar = japanese;
        calendar.Culture = culture;
        calendar.DisplayDateStart = display;
        var outside = new DateTime(1800, 3, 20);
        var peer = (CalendarAutomationPeer)ControlAutomationPeer.CreatePeerForElement(calendar);

        // Act
        calendar.SelectedDate = outside;
        calendar.SelectedDates.Add(display);
        var initialDisplay = calendar.DisplayDate;
        var value = peer.Value;
        calendar.DisplayDate = outside;

        // Assert
        Assert.Equal(outside, calendar.DisplayDateStart);
        Assert.Null(calendar.DisplayDateEnd);
        Assert.Equal(display, initialDisplay);
        Assert.Equal(new[] { outside, display }, calendar.SelectedDates);
        Assert.False(calendar.HasInvalidSelection);
        Assert.Equal(
            "1800-03-20" + culture.TextInfo.ListSeparator + " " + display.ToString("d", culture),
            value
        );

        Assert.Equal(japanese.MinSupportedDateTime.Date, calendar.DisplayDate);
    }

    [AvaloniaFact]
    public void Culture_NarrowerCalendar_PreservesExternalDateUntilNextSelection()
    {
        // Arrange
        using var view = new CalendarView(new DateTime(2027, 3, 1));
        var c = view.Calendar;
        c.SelectedDate = new DateTime(1400, 1, 1);
        c.DayVisible = false;
        var culture = new System.Globalization.CultureInfo("he-IL");
        culture.DateTimeFormat.Calendar = new System.Globalization.HebrewCalendar();

        // Act
        c.Culture = culture;
        var previous = c.SelectedDate;
        var periods = view.Periods;
        view.Click(periods[0]);

        // Assert
        Assert.Equal(1400, previous?.Year);
        Assert.NotEmpty(periods);
        Assert.True(c.SelectedDate >= culture.DateTimeFormat.Calendar.MinSupportedDateTime);
    }

    [AvaloniaFact]
    public void FirstDayOfWeek_CultureChanged_PreservesExplicitOverride()
    {
        // Arrange
        var c = new Calendar { Culture = new System.Globalization.CultureInfo("en-GB") };
        var initial = c.FirstDayOfWeek;

        // Act
        c.FirstDayOfWeek = DayOfWeek.Wednesday;
        c.Culture = new System.Globalization.CultureInfo("en-US");

        // Assert
        Assert.Equal(DayOfWeek.Monday, initial);
        Assert.Equal(DayOfWeek.Wednesday, c.FirstDayOfWeek);
    }

    [AvaloniaTheory]
    [InlineData(3, false, true)]
    [InlineData(12, true, false)]
    public void AdjacentDayClick_HiddenDatePartWouldChange_IgnoresClick(
        int month,
        bool monthVisible,
        bool yearVisible
    )
    {
        // Arrange
        using var view = new CalendarView(new DateTime(2027, month, 1));
        var c = view.Calendar;
        c.MonthVisible = monthVisible;
        c.YearVisible = yearVisible;
        c.ShowAdjacentMonthDays = true;
        var adjacent = view.Days[^1];

        // Act
        view.Click(adjacent);

        // Assert
        Assert.Contains(":inactive", adjacent.Classes);
        Assert.False(adjacent.IsEnabled);
        Assert.Null(c.SelectedDate);
        Assert.Equal(month, c.DisplayDate.Month);
    }

    [AvaloniaFact]
    public void Culture_SameNameWithJapaneseCalendar_UpdatesEraHeader()
    {
        // Arrange
        using var view = new CalendarView(new DateTime(1989, 1, 7));
        var c = view.Calendar;
        c.Culture = new System.Globalization.CultureInfo("ja-JP");
        var japanese = new System.Globalization.CultureInfo("ja-JP");
        japanese.DateTimeFormat.Calendar = new System.Globalization.JapaneseCalendar();

        // Act
        c.Culture = japanese;

        // Assert
        Assert.Contains("昭和", view.Part<Button>("PART_YearButton").Content?.ToString());
    }

    [AvaloniaTheory]
    [InlineData(true, RawInputModifiers.Control)]
    [InlineData(false, RawInputModifiers.Control)]
    [InlineData(true, RawInputModifiers.Shift)]
    [InlineData(false, RawInputModifiers.Shift)]
    public void RangeSelection_AfterCalendarChange_PreservesUnrepresentableDaysOnlyWhenAppending(
        bool days,
        RawInputModifiers modifiers
    )
    {
        // Arrange
        using var view = new CalendarView(new DateTime(2027, 3, 1));
        var c = view.Calendar;
        c.SelectionMode = CalendarSelectionMode.MultipleRange;
        c.SelectedDate = new DateTime(1400, 3, 10);
        c.DayVisible = days;
        var culture = new System.Globalization.CultureInfo("he-IL");
        culture.DateTimeFormat.Calendar = new System.Globalization.HebrewCalendar();
        c.Culture = culture;

        // Act
        view.Click(days ? view.Days[2] : view.Periods[1], modifiers);

        // Assert
        var append = modifiers == RawInputModifiers.Control;
        if (append)
        {
            Assert.Equal(new DateTime(1400, 3, 10), c.SelectedDates[0]);
        }
        var selected = c.SelectedDates.Skip(append ? 1 : 0).ToArray();
        Assert.NotEmpty(selected);
        Assert.All(selected, date => Assert.True(date.Year > 2025));
    }

    [AvaloniaFact]
    public void FirstDayOfWeek_OverrideCleared_FollowsCultureAgain()
    {
        // Arrange
        var c = new Calendar { Culture = new System.Globalization.CultureInfo("en-GB") };
        c.FirstDayOfWeek = DayOfWeek.Wednesday;

        // Act
        c.ClearValue(Calendar.FirstDayOfWeekProperty);
        var restored = c.FirstDayOfWeek;
        c.Culture = new System.Globalization.CultureInfo("en-US");

        // Assert
        Assert.Equal(DayOfWeek.Monday, restored);
        Assert.Equal(DayOfWeek.Sunday, c.FirstDayOfWeek);
    }

    private static void Press(
        CalendarView view,
        Key key,
        RawInputModifiers modifiers = RawInputModifiers.None
    )
    {
        view.Window.KeyPress(key, modifiers, PhysicalKey.None, null);
        view.Window.KeyRelease(key, modifiers, PhysicalKey.None, null);
        view.Layout();
    }

    private sealed class CorrectingModel(DateTime? correction) : INotifyPropertyChanged
    {
        public event PropertyChangedEventHandler? PropertyChanged;

        public DateTime? Date
        {
            get;
            set
            {
                field = value?.Day == 10 ? correction : value;
                PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(Date)));
            }
        }
    }
}
