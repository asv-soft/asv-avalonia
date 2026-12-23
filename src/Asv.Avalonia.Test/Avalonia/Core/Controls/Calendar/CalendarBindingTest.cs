using System.Collections.ObjectModel;
using System.Collections.Specialized;
using System.ComponentModel;
using System.Globalization;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Data;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Input;
using Xunit;

namespace Asv.Avalonia.Test;

public class CalendarBindingTest
{
    private static readonly DateTime First = new(2027, 3, 5);

    [AvaloniaTheory]
    [InlineData(BindingMode.Default)]
    [InlineData(BindingMode.TwoWay)]
    [InlineData(BindingMode.OneWay)]
    public void SelectedDates_OutsideBoundLimits_ExpandsLimitsAndKeepsBindings(BindingMode mode)
    {
        // Arrange
        var model = new Record { Start = D(5), End = D(15) };
        var calendar = new Calendar { DisplayDate = D(10), DataContext = model };
        using var start = calendar.Bind(
            Calendar.DisplayDateStartProperty,
            new Binding(nameof(Record.Start)) { Mode = mode }
        );
        using var end = calendar.Bind(
            Calendar.DisplayDateEndProperty,
            new Binding(nameof(Record.End)) { Mode = mode }
        );

        // Act
        calendar.SelectedDates.Add(D(20));
        calendar.SelectedDates.Add(D(2));
        calendar.SelectedDates.Clear();

        var startAfterClear = calendar.DisplayDateStart;
        var endAfterClear = calendar.DisplayDateEnd;
        var displayAfterClear = calendar.DisplayDate;
        var boundStart = model.Start;
        var boundEnd = model.End;
        model.Start = D(1);
        model.End = D(25);

        // Assert
        Assert.Equal(D(2), startAfterClear);
        Assert.Equal(D(20), endAfterClear);
        Assert.Equal(D(10), displayAfterClear);
        Assert.Equal(mode == BindingMode.OneWay ? D(5) : D(2), boundStart);
        Assert.Equal(mode == BindingMode.OneWay ? D(15) : D(20), boundEnd);
        Assert.Equal(D(1), calendar.DisplayDateStart);
        Assert.Equal(D(25), calendar.DisplayDateEnd);
    }

    [AvaloniaTheory]
    [InlineData(false)]
    [InlineData(true)]
    public void DataContext_SelectionOutsideLimits_ExpandsLimitsBeforeClampingDisplay(bool scalar)
    {
        // Arrange
        var previous = new Record { Dates = [D(1), D(30)], Date = D(1) };
        var calendar = new Calendar { DataContext = previous };
        using var list = BindList(calendar);
        using var date = scalar ? BindDate(calendar) : null;
        using var start = calendar.Bind(
            Calendar.DisplayDateStartProperty,
            new Binding(nameof(Record.Start))
        );
        using var end = calendar.Bind(
            Calendar.DisplayDateEndProperty,
            new Binding(nameof(Record.End))
        );
        using var display = calendar.Bind(
            Calendar.DisplayDateProperty,
            new Binding(nameof(Record.Display)) { Mode = BindingMode.TwoWay }
        );
        var incoming = new Record
        {
            Dates = [D(10), D(20).AddHours(3), D(2)],
            Date = D(12),
            Start = D(5),
            End = D(15),
            Display = D(18),
        };

        // Act
        calendar.DataContext = incoming;

        // Assert
        Assert.Equal(scalar ? D(5) : D(2), incoming.Start);
        Assert.Equal(scalar ? D(15) : D(20), incoming.End);
        Assert.Equal(scalar ? D(15) : D(18), incoming.Display);
        Assert.Equal(incoming.Start, calendar.DisplayDateStart);
        Assert.Equal(incoming.End, calendar.DisplayDateEnd);
        Assert.Equal(incoming.Display, calendar.DisplayDate);
        Assert.Null(previous.Start);
        Assert.Null(previous.End);
    }

    [AvaloniaTheory]
    [InlineData(BindingMode.TwoWay)]
    [InlineData(BindingMode.OneWay)]
    public void DataContext_DisplayOutsideFixedLimit_PublishesOnlyClampedDate(BindingMode mode)
    {
        // Arrange
        var previous = new Record { Display = First.AddDays(12) };
        var incoming = new Record { Display = First };
        var minimum = First.AddDays(10);
        var calendar = new Calendar { DataContext = previous, DisplayDateStart = minimum };
        using var display = calendar.Bind(
            Calendar.DisplayDateProperty,
            new Binding(nameof(Record.Display)) { Mode = mode }
        );
        var changes = new List<DateTime>();
        calendar.PropertyChanged += (_, change) =>
        {
            if (change.Property == Calendar.DisplayDateProperty)
            {
                changes.Add(calendar.DisplayDate);
            }
        };

        // Act
        calendar.DataContext = incoming;

        // Assert
        Assert.Equal(minimum, Assert.Single(changes));
        Assert.Equal(minimum, calendar.DisplayDate);
        Assert.Equal(mode == BindingMode.TwoWay ? minimum : First, incoming.Display);
        Assert.Equal(First.AddDays(12), previous.Display);
    }

    [AvaloniaTheory]
    [InlineData(UpdateSourceTrigger.PropertyChanged)]
    [InlineData(UpdateSourceTrigger.Explicit)]
    [InlineData(UpdateSourceTrigger.LostFocus)]
    public void DataContext_UnchangedDisplayDate_DoesNotForceSourceUpdate(
        UpdateSourceTrigger trigger
    )
    {
        // Arrange
        var minimum = First.AddDays(10);
        var calendar = new Calendar
        {
            DataContext = new Record { Display = minimum },
            DisplayDateStart = minimum,
        };
        using var display = calendar.Bind(
            Calendar.DisplayDateProperty,
            new Binding(nameof(Record.Display))
            {
                Mode = BindingMode.TwoWay,
                UpdateSourceTrigger = trigger,
            }
        );
        var incoming = new Record { Display = First };

        // Act
        calendar.DataContext = incoming;

        // Assert
        Assert.Equal(minimum, calendar.DisplayDate);
        Assert.Equal(First, incoming.Display);
    }

    [AvaloniaFact]
    public void DataContext_PreviouslyClampedDisplay_AcceptsSameValueWithWiderLimits()
    {
        // Arrange
        var minimum = First.AddDays(10);
        var calendar = new Calendar
        {
            DataContext = new Record { Display = minimum, Limit = minimum },
        };
        using var limit = calendar.Bind(
            Calendar.DisplayDateStartProperty,
            new Binding(nameof(Record.Limit))
        );
        using var display = calendar.Bind(
            Calendar.DisplayDateProperty,
            new Binding(nameof(Record.Display)) { Mode = BindingMode.TwoWay }
        );
        var previous = new Record { Display = First, Limit = minimum };
        calendar.DataContext = previous;
        var incoming = new Record { Display = First, Limit = First };

        // Act
        calendar.DataContext = incoming;

        // Assert
        Assert.Equal(First, previous.Display);
        Assert.Equal(First, incoming.Display);
        Assert.Equal(First, calendar.DisplayDateStart);
        Assert.Equal(First, calendar.DisplayDate);
    }

    [AvaloniaFact]
    public void DataContext_PreviouslyExpandedLimit_AcceptsSameDateWithWiderLimits()
    {
        // Arrange
        var previous = new Record { Date = First.AddDays(12), Limit = First.AddDays(10) };
        var calendar = new Calendar { DataContext = previous };
        using var limit = calendar.Bind(
            Calendar.DisplayDateStartProperty,
            new Binding(nameof(Record.Limit))
        );
        using var date = calendar.Bind(
            Calendar.SelectedDateProperty,
            new Binding(nameof(Record.Date)) { Mode = BindingMode.TwoWay }
        );
        previous.Date = First;
        var expandedLimit = previous.Limit;
        var incoming = new Record { Date = First, Limit = First.AddDays(-2) };

        // Act
        calendar.DataContext = incoming;

        // Assert
        Assert.Equal(First, expandedLimit);
        Assert.Equal(First, previous.Date);
        Assert.Equal(First, incoming.Date);
        Assert.Equal(First, calendar.SelectedDate);
        Assert.Equal(First, Assert.Single(calendar.SelectedDates));
        Assert.Equal(incoming.Limit, calendar.DisplayDateStart);
    }

    [AvaloniaFact]
    public void DataContext_LimitRemoved_KeepsLocalDisplayDate()
    {
        // Arrange
        var minimum = First.AddDays(10);
        var calendar = new Calendar { DataContext = new Record { Limit = minimum } };
        using var limit = calendar.Bind(
            Calendar.DisplayDateStartProperty,
            new Binding(nameof(Record.Limit))
        );
        calendar.DisplayDate = First;

        // Act
        calendar.DataContext = new Record();

        // Assert
        Assert.Null(calendar.DisplayDateStart);
        Assert.Equal(minimum, calendar.DisplayDate);
    }

    [AvaloniaFact]
    public void DataContext_LocalDateAssignedDuringUpdate_AppliesSelection()
    {
        // Arrange
        var calendar = new Calendar();
        calendar.DataContextChanged += (_, _) => calendar.SelectedDate = First;

        // Act
        calendar.DataContext = new Record();

        // Assert
        Assert.Equal(First, calendar.SelectedDate);
        Assert.Equal(First, Assert.Single(calendar.SelectedDates));
    }

    [AvaloniaTheory]
    [InlineData(true, BindingMode.OneWay)]
    [InlineData(true, BindingMode.TwoWay)]
    [InlineData(false, BindingMode.OneWay)]
    [InlineData(false, BindingMode.TwoWay)]
    public void DataContext_IndependentBound_ExpandsForOutsideDate(bool lower, BindingMode mode)
    {
        // Arrange
        var initial = new Record { Date = First.AddDays(lower ? 12 : 7) };
        var calendar = new Calendar { DataContext = initial };
        var settings = new Record { Limit = First.AddDays(10) };
        var property = lower ? Calendar.DisplayDateStartProperty : Calendar.DisplayDateEndProperty;
        using var limit = calendar.Bind(
            property,
            new Binding(nameof(Record.Limit)) { Mode = mode, Source = settings }
        );
        using var date = calendar.Bind(
            Calendar.SelectedDateProperty,
            new Binding(nameof(Record.Date)) { Mode = BindingMode.TwoWay }
        );
        var incoming = new Record { Date = lower ? First : First.AddDays(15) };

        // Act
        calendar.DataContext = incoming;

        // Assert
        Assert.Equal(
            mode == BindingMode.OneWay ? First.AddDays(10) : incoming.Date,
            settings.Limit
        );
        Assert.Equal(incoming.Date, calendar.GetValue(property));
        Assert.Equal(incoming.Date, calendar.SelectedDate);
        Assert.Equal(incoming.Date, Assert.Single(calendar.SelectedDates));
        Assert.Equal(lower ? First : First.AddDays(15), incoming.Date);
    }

    [AvaloniaTheory]
    [InlineData(CalendarSelectionMode.SingleRange, false)]
    [InlineData(CalendarSelectionMode.MultipleRange, false)]
    [InlineData(CalendarSelectionMode.SingleRange, true)]
    [InlineData(CalendarSelectionMode.MultipleRange, true)]
    public void DataContext_SameFirstDate_DropsOutgoingRangeAndPendingTap(
        CalendarSelectionMode mode,
        bool pending
    )
    {
        // Arrange
        using var view = new CalendarView(First);
        var calendar = view.Calendar;
        var previous = new Record { Mode = mode };
        var incoming = new Record { Mode = mode };
        calendar.DataContext = previous;
        using var selectionMode = calendar.Bind(
            Calendar.SelectionModeProperty,
            new Binding(nameof(Record.Mode))
        );
        using var date = calendar.Bind(
            Calendar.SelectedDateProperty,
            new Binding(nameof(Record.Date)) { Mode = BindingMode.TwoWay }
        );
        view.Click(view.Day(5));
        if (!pending)
        {
            view.Click(view.Day(9));
        }

        // Act
        calendar.DataContext = incoming;
        var restored = calendar.SelectedDates.ToArray();
        var current = incoming.Date;
        view.Click(view.Day(12));

        // Assert
        Assert.Equal(First, previous.Date);
        Assert.Equal(First, current);
        Assert.Equal(First, Assert.Single(restored));
        Assert.Equal(First.AddDays(7), Assert.Single(calendar.SelectedDates));
    }

    [AvaloniaTheory]
    [InlineData(false)]
    [InlineData(true)]
    public void DataContext_UnboundSelection_PreservesEntireListWithoutEdits(bool supplied)
    {
        // Arrange
        var calendar = new Calendar { SelectionMode = CalendarSelectionMode.SingleRange };
        if (supplied)
        {
            calendar.SelectedDates = new ObservableCollection<DateTime>();
        }
        calendar.SelectRange(D(5), D(7));
        var dates = calendar.SelectedDates;
        var edits = 0;
        ((INotifyCollectionChanged)dates).CollectionChanged += (_, _) => edits++;
        calendar.SelectedDatesChanged += (_, _) => edits++;

        // Act
        calendar.DataContext = new Record();
        calendar.DataContext = new Record();

        // Assert
        Assert.Equal(0, edits);
        Assert.Same(dates, calendar.SelectedDates);
        Assert.Equal(new[] { D(5), D(6), D(7) }, dates);
        Assert.Equal(D(5), calendar.SelectedDate);
    }

    [AvaloniaFact]
    public void DataContext_SeparateNullSource_PreservesLocalListWithoutNewInput()
    {
        // Arrange
        var calendar = new Calendar { DataContext = new Record() };
        using var list = calendar.Bind(
            Calendar.SelectedDatesProperty,
            new Binding(nameof(Record.Dates)) { Source = new Record { Dates = null } }
        );
        var dates = calendar.SelectedDates;
        dates.Add(D(5));

        // Act
        calendar.DataContext = new Record();

        // Assert
        Assert.Same(dates, calendar.SelectedDates);
        Assert.Equal(D(5), calendar.SelectedDate);
    }

    [AvaloniaTheory]
    [InlineData(false, false)]
    [InlineData(true, false)]
    [InlineData(false, true)]
    [InlineData(true, true)]
    public void DataContext_ValidRecords_NeverValidateOutgoingDatesAgainstIncomingBlocks(
        bool datesFirst,
        bool clearInvalid
    )
    {
        // Arrange
        var previous = new Record { Dates = [D(5)] };
        var incoming = new Record { Dates = [D(9)], Blocks = [new CalendarDateRange(D(5))] };
        var calendar = new Calendar { DataContext = previous };
        IDisposable BindBlocks() =>
            calendar.Bind(Calendar.BlackoutDatesSourceProperty, new Binding(nameof(Record.Blocks)));
        using var first = datesFirst ? BindList(calendar) : BindBlocks();
        using var second = datesFirst ? BindBlocks() : BindList(calendar);
        var states = new List<bool>();
        calendar.PropertyChanged += (_, change) =>
        {
            if (change.Property == Calendar.HasInvalidSelectionProperty)
            {
                states.Add(calendar.HasInvalidSelection);
                if (clearInvalid && calendar.HasInvalidSelection)
                {
                    calendar.SelectedDate = null;
                }
            }
        };

        // Act
        calendar.DataContext = incoming;

        var selected = calendar.SelectedDate;
        var validStates = states.ToArray();
        var markedInvalid = calendar.Classes.Contains(":invalid-selection");

        var blocked = new Record { Dates = [D(7)], Blocks = [new CalendarDateRange(D(7))] };
        calendar.DataContext = blocked;
        var blockedStates = states.ToArray();
        var blockedMarkedInvalid = calendar.Classes.Contains(":invalid-selection");
        if (!clearInvalid)
        {
            blocked.Blocks.Clear();
        }

        // Assert
        Assert.Equal(D(5), Assert.Single(previous.Dates));
        Assert.Equal(D(9), Assert.Single(incoming.Dates));
        Assert.Equal(D(9), selected);
        Assert.Empty(validStates);
        Assert.False(markedInvalid);
        Assert.Equal(clearInvalid ? new[] { true, false } : new[] { true }, blockedStates);
        if (!clearInvalid)
        {
            Assert.True(blockedMarkedInvalid);
            Assert.False(calendar.HasInvalidSelection);
        }
    }

    [AvaloniaTheory]
    [InlineData(null, 12)]
    [InlineData(10, 10)]
    public void DataContext_ReplacedFromDisplayModeChanged_UsesLatestDisplayInput(
        int? limit,
        int expected
    )
    {
        // Arrange
        var calendar = new Calendar { DisplayDate = D(5) };
        var middle = new object();
        var last = new object();
        calendar.DataContextChanged += (_, _) =>
        {
            if (calendar.DataContext == middle)
            {
                calendar.DayVisible = false;
            }
            else if (calendar.DataContext == last)
            {
                calendar.DisplayDate = D(12);
                calendar.DisplayDateEnd = limit is { } day ? D(day) : null;
            }
        };
        calendar.DisplayModeChanged += (_, _) =>
        {
            if (calendar.DataContext == middle)
            {
                calendar.DataContext = last;
            }
        };

        // Act
        calendar.DataContext = middle;

        // Assert
        Assert.Same(last, calendar.DataContext);
        Assert.Equal(D(expected), calendar.DisplayDate);
    }

    [AvaloniaTheory]
    [InlineData(2, 4)]
    [InlineData(9, 9)]
    [InlineData(20, 15)]
    public void DataContext_FixedSizeSourceRejected_KeepsPreviousSourceAndDisplayResponsive(
        int day,
        int expected
    )
    {
        // Arrange
        var calendar = new Calendar
        {
            DisplayDateStart = D(4),
            DisplayDateEnd = D(15),
            SelectedDate = D(5),
            DisplayDate = D(5),
        };
        var previous = calendar.SelectedDates;
        calendar.DataContextChanged += (_, _) => calendar.SelectedDates = new[] { D(day) };

        // Act
        var error = Xunit.Record.Exception(() => calendar.DataContext = new Record());
        calendar.DisplayDate = D(day);

        var retained = calendar.SelectedDates;
        var selected = calendar.SelectedDate;
        var displayStart = calendar.DisplayDateStart;
        var displayEnd = calendar.DisplayDateEnd;
        var display = calendar.DisplayDate;
        previous[0] = D(8);

        // Assert
        Assert.IsType<NotSupportedException>(error);
        Assert.Same(previous, retained);
        Assert.Equal(D(5), selected);
        Assert.Equal(D(4), displayStart);
        Assert.Equal(D(15), displayEnd);
        Assert.Equal(D(expected), display);
        Assert.Equal(D(8), calendar.SelectedDate);
    }

    [AvaloniaTheory]
    [InlineData(CalendarSelectionMode.SingleDate, CalendarSelectionMode.SingleRange)]
    [InlineData(CalendarSelectionMode.SingleRange, CalendarSelectionMode.SingleDate)]
    public void DataContext_RejectedList_UsesIncomingSelectionMode(
        CalendarSelectionMode previousMode,
        CalendarSelectionMode incomingMode
    )
    {
        // Arrange
        var calendar = new Calendar { SelectionMode = previousMode, SelectedDate = D(5) };
        var previous = calendar.SelectedDates;
        calendar.DataContextChanged += (_, _) =>
        {
            calendar.SelectionMode = incomingMode;
            calendar.SelectedDates = new[] { D(9) };
        };

        // Act
        var error = Xunit.Record.Exception(() => calendar.DataContext = new Record());
        var rangeError = Xunit.Record.Exception(() => calendar.SelectRange(D(5), D(7)));

        // Assert
        Assert.IsType<NotSupportedException>(error);
        Assert.Same(previous, calendar.SelectedDates);
        Assert.Equal(incomingMode, calendar.SelectionMode);
        if (incomingMode == CalendarSelectionMode.SingleRange)
        {
            Assert.Null(rangeError);
            Assert.Equal([D(5), D(6), D(7)], previous);
        }
        else
        {
            Assert.IsType<InvalidOperationException>(rangeError);
            Assert.Equal(D(5), Assert.Single(previous));
        }
    }

    [AvaloniaFact]
    public void DataContext_RejectedList_ClampsDisplayToNewCalendarBeforeRendering()
    {
        // Arrange
        using var view = new CalendarView(new DateTime(1800, 1, 1));
        var calendar = view.Calendar;
        var culture = new CultureInfo("ar-SA");
        var system = new UmAlQuraCalendar();
        culture.DateTimeFormat.Calendar = system;
        var previous = calendar.SelectedDates;
        calendar.DataContextChanged += (_, _) =>
        {
            calendar.Culture = culture;
            calendar.SelectedDates = new[] { D(9) };
        };

        // Act
        var error = Xunit.Record.Exception(() => calendar.DataContext = new Record());

        var appliedCulture = calendar.Culture;
        var display = calendar.DisplayDate;
        var retained = calendar.SelectedDates;
        calendar.SelectedDate = D(11);
        view.Layout();

        // Assert
        Assert.IsType<NotSupportedException>(error);
        Assert.Same(culture, appliedCulture);
        Assert.Equal(system.MinSupportedDateTime.Date, display);
        Assert.Same(previous, retained);
        Assert.Equal(D(11), Assert.Single(previous));
    }

    [AvaloniaFact]
    public void DataContext_RejectedList_BlackoutObserverCanUseIncomingMode()
    {
        // Arrange
        var calendar = new Calendar { SelectedDate = D(5) };
        var previous = calendar.SelectedDates;
        calendar.DataContextChanged += (_, _) =>
        {
            calendar.BlackoutDates.Add(new CalendarDateRange(D(5)));
            calendar.SelectionMode = CalendarSelectionMode.SingleRange;
            calendar.SelectedDates = new[] { D(9) };
        };
        calendar.PropertyChanged += (_, change) =>
        {
            if (
                change.Property == Calendar.HasInvalidSelectionProperty
                && calendar.HasInvalidSelection
            )
            {
                calendar.SelectRange(D(8), D(9));
            }
        };

        // Act
        var error = Xunit.Record.Exception(() => calendar.DataContext = new Record());

        // Assert
        Assert.IsType<NotSupportedException>(error);
        Assert.Equal([D(8), D(9)], previous);
        Assert.False(calendar.HasInvalidSelection);
        Assert.DoesNotContain(":invalid-selection", calendar.Classes);
    }

    [AvaloniaFact]
    public void DataContext_RejectedList_ValidatesRetainedSelectionAgainstNewBlackouts()
    {
        // Arrange
        using var view = new CalendarView(D(5));
        var calendar = view.Calendar;
        calendar.SelectedDate = D(5);
        var wasEnabled = view.Day(5).IsEnabled;
        var previous = calendar.SelectedDates;
        calendar.DataContextChanged += (_, _) =>
        {
            calendar.BlackoutDates.Add(new CalendarDateRange(D(5)));
            calendar.SelectedDates = new[] { D(9) };
        };

        // Act
        var error = Xunit.Record.Exception(() => calendar.DataContext = new Record());
        var invalid = calendar.HasInvalidSelection;
        var markedInvalid = calendar.Classes.Contains(":invalid-selection");
        view.Layout();

        // Assert
        Assert.IsType<NotSupportedException>(error);
        Assert.Same(previous, calendar.SelectedDates);
        Assert.Equal(D(5), calendar.SelectedDate);
        Assert.True(wasEnabled);
        Assert.True(invalid);
        Assert.True(markedInvalid);
        Assert.False(view.Day(5).IsEnabled);
        Assert.Contains(":unavailable", view.Day(5).Classes);
    }

    [AvaloniaFact]
    public void DataContext_ObserverThrows_NextUpdateEditsOnlyNewList()
    {
        // Arrange
        var previous = new Record { Dates = [D(5)] };
        var incoming = new Record { Dates = [D(9)] };
        var next = new Record { Dates = [D(12)] };
        var calendar = new Calendar { DataContext = previous };
        using var binding = BindList(calendar);
        var rejection = new InvalidOperationException();
        calendar.DataContextChanged += (_, _) =>
        {
            if (calendar.DataContext == incoming)
            {
                throw rejection;
            }
            calendar.SelectedDates.Clear();
        };

        // Act
        var error = Xunit.Record.Exception(() => calendar.DataContext = incoming);
        var attached = calendar.SelectedDates;
        calendar.DataContext = next;

        // Assert
        Assert.IsType<InvalidOperationException>(error);
        Assert.Same(rejection, error);
        Assert.Same(incoming.Dates, attached);
        Assert.Equal(D(5), Assert.Single(previous.Dates));
        Assert.Equal(D(9), Assert.Single(incoming.Dates));
        Assert.Same(next.Dates, calendar.SelectedDates);
        Assert.Empty(next.Dates);
        Assert.Null(calendar.SelectedDate);
    }

    [AvaloniaFact]
    public void DataContext_ReplacedByContextObserver_OnlyEditsLastIncomingList()
    {
        // Arrange
        var previous = new Record { Dates = [D(5)] };
        var intermediate = new Record { Dates = [D(9)] };
        var final = new Record { Dates = [D(12)] };
        var calendar = new Calendar { DataContext = previous };
        using var binding = BindList(calendar);
        calendar.DataContextChanged += (_, _) =>
        {
            if (calendar.DataContext == intermediate)
            {
                calendar.SelectRange(D(20), D(20));
                calendar.DataContext = final;
            }
            else if (calendar.DataContext == final)
            {
                calendar.SelectedDates.Add(D(13));
            }
        };

        // Act
        calendar.DataContext = intermediate;

        // Assert
        Assert.Equal(D(5), Assert.Single(previous.Dates));
        Assert.Equal(D(9), Assert.Single(intermediate.Dates));
        Assert.Same(final, calendar.DataContext);
        Assert.Same(final.Dates, calendar.SelectedDates);
        Assert.Equal(new[] { D(12), D(13) }, calendar.SelectedDates);
        Assert.Equal(D(12), calendar.SelectedDate);
    }

    [AvaloniaFact]
    public void DataContext_ReplacedDuringDisplayModeNormalization_KeepsLastBoundList()
    {
        // Arrange
        var previous = new Record { Dates = [D(5)] };
        var intermediate = new Record { Dates = [D(9)] };
        var final = new Record { Dates = [D(12)] };
        var calendar = new Calendar { DataContext = previous, DisplayMode = CalendarMode.Month };
        using var binding = BindList(calendar);
        var events = new List<EventArgs>();
        calendar.DisplayModeChanged += (_, args) => events.Add(args);
        calendar.SelectedDatesChanged += (_, args) => events.Add(args);
        calendar.DataContextChanged += (_, _) =>
        {
            if (calendar.DataContext == intermediate)
            {
                calendar.DayVisible = false;
            }
        };
        calendar.PropertyChanged += (_, change) =>
        {
            if (
                change.Property == Calendar.DisplayModeProperty
                && calendar.DataContext == intermediate
            )
            {
                calendar.DataContext = final;
            }
        };

        // Act
        calendar.DataContext = intermediate;
        var attached = calendar.SelectedDates;
        var selected = calendar.SelectedDate;
        var contextEvents = events.ToArray();
        calendar.SelectedDate = D(14);

        // Assert
        Assert.Same(final, calendar.DataContext);
        Assert.Same(final.Dates, attached);
        Assert.Equal(D(12), selected);
        Assert.Collection(
            contextEvents,
            args =>
            {
                var mode = Assert.IsType<CalendarModeChangedEventArgs>(args);
                Assert.Equal(CalendarMode.Month, mode.OldMode);
                Assert.Equal(CalendarMode.Year, mode.NewMode);
            },
            args => Assert.IsType<SelectionChangedEventArgs>(args)
        );

        Assert.Equal(D(14), Assert.Single(final.Dates));
        Assert.Equal(D(9), Assert.Single(intermediate.Dates));
    }

    [AvaloniaFact]
    public void DataContext_ReplacedWithoutListBinding_DropsIntermediateRange()
    {
        // Arrange
        var intermediate = new Record();
        var final = new Record { Dates = [D(12)] };
        var calendar = new Calendar();
        calendar.DataContextChanged += (_, _) =>
        {
            if (calendar.DataContext == intermediate)
            {
                calendar.SelectRange(D(20), D(20));
                calendar.DataContext = final;
            }
            else if (calendar.DataContext == final)
            {
                calendar.SelectedDates = final.Dates;
            }
        };

        // Act
        calendar.DataContext = intermediate;

        // Assert
        Assert.Same(final, calendar.DataContext);
        Assert.Same(final.Dates, calendar.SelectedDates);
        Assert.Equal(D(12), Assert.Single(final.Dates));
        Assert.Equal(D(12), calendar.SelectedDate);
    }

    [AvaloniaFact]
    public void DataContext_NullSourceEditedDuringUpdate_KeepsNewLocalList()
    {
        // Arrange
        var previous = new Record { Dates = [D(5), D(6)] };
        using var view = new CalendarView(First);
        view.Window.DataContext = previous;
        var calendar = view.Calendar;
        using var binding = BindList(calendar);
        IList<DateTime>? local = null;
        calendar.DataContextChanged += (_, _) =>
        {
            local = calendar.SelectedDates;
            calendar.SelectedDates.Add(D(9));
        };

        // Act
        view.Window.DataContext = new Record { Dates = null };
        var attached = calendar.SelectedDates;
        var selected = calendar.SelectedDate;
        var entries = calendar.SelectedDates.ToArray();
        calendar.SelectedDates.Clear();

        // Assert
        Assert.Equal(new[] { D(5), D(6) }, previous.Dates);
        Assert.Same(local, attached);
        Assert.Equal(D(9), Assert.Single(entries));
        Assert.Equal(D(9), selected);
        Assert.Null(calendar.SelectedDate);
    }

    [AvaloniaTheory]
    [InlineData(false)]
    [InlineData(true)]
    public void DataContext_ListClearedDuringUpdate_EditsOnlyIncomingSource(bool bound)
    {
        // Arrange
        var previous = new Record { Dates = [D(5), D(6)] };
        var incoming = new Record { Dates = [D(9), D(10)] };
        var calendar = new Calendar { DataContext = previous, SelectedDates = previous.Dates };
        using var binding = bound ? BindList(calendar) : null;
        var changes = new List<SelectionChangedEventArgs>();
        calendar.SelectedDatesChanged += (_, change) => changes.Add(change);
        calendar.DataContextChanged += (_, _) =>
        {
            if (!bound)
            {
                calendar.SelectedDates = incoming.Dates;
            }
            calendar.SelectedDates.Clear();
        };

        // Act
        calendar.DataContext = incoming;

        // Assert
        Assert.Equal(new[] { D(5), D(6) }, previous.Dates);
        Assert.Same(incoming.Dates, calendar.SelectedDates);
        Assert.Empty(incoming.Dates);
        Assert.Null(calendar.SelectedDate);
        var change = Assert.Single(changes);
        Assert.Equal(previous.Dates, change.RemovedItems.Cast<DateTime>());
        Assert.Empty(change.AddedItems);
    }

    [AvaloniaFact]
    public void DataContext_ListReplacedWithSameFirstDay_IsolatesPreviousModel()
    {
        // Arrange
        var previous = new Record { Dates = [D(5), D(6)] };
        var incoming = new Record { Dates = [D(5), D(9)] };
        var calendar = new Calendar { DataContext = previous };
        using var binding = BindList(calendar);
        var changes = new List<SelectionChangedEventArgs>();
        calendar.SelectedDatesChanged += (_, change) => changes.Add(change);
        calendar.DataContextChanged += (_, _) => previous.Dates[0] = D(4);

        // Act
        calendar.DataContext = incoming;
        previous.Dates.Add(D(12));

        // Assert
        Assert.Same(incoming.Dates, calendar.SelectedDates);
        Assert.Equal(new[] { D(5), D(9) }, calendar.SelectedDates);
        Assert.Equal(D(5), calendar.SelectedDate);
        Assert.Equal(new[] { D(4), D(6), D(12) }, previous.Dates);
        var change = Assert.Single(changes);
        Assert.Equal(D(6), Assert.Single(change.RemovedItems));
        Assert.Equal(D(9), Assert.Single(change.AddedItems));
    }

    [AvaloniaTheory]
    [InlineData(true, 5)]
    [InlineData(true, 9)]
    [InlineData(true, null)]
    [InlineData(false, 5)]
    [InlineData(false, 9)]
    [InlineData(false, null)]
    public void DataContext_BothBindings_ApplyFirstScalarToIncomingList(bool listFirst, int? day)
    {
        // Arrange
        var calendar = new Calendar();
        using var first = listFirst ? BindList(calendar) : BindDate(calendar);
        using var last = listFirst ? BindDate(calendar) : BindList(calendar);
        DateTime? date = day is { } value ? D(value) : null;
        var initial = new Record { Dates = [D(5), D(6), D(7)], Date = date };
        var changes = 0;
        calendar.SelectedDatesChanged += (_, _) => changes++;

        // Act
        calendar.DataContext = initial;

        // Assert
        Assert.Same(initial.Dates, calendar.SelectedDates);
        Assert.Equal(date, calendar.SelectedDate);
        Assert.Equal(date, initial.Date);
        Assert.Equal(date.HasValue ? new[] { date.Value } : [], initial.Dates);
        Assert.Equal(date.HasValue ? 1 : 0, changes);
    }

    [AvaloniaTheory]
    [InlineData(true)]
    [InlineData(false)]
    public void DataContext_BothBindings_OnlyDeliveredScalarOverridesIncomingList(bool listFirst)
    {
        // Arrange
        var calendar = new Calendar();
        using var first = listFirst ? BindList(calendar) : BindDate(calendar);
        using var last = listFirst ? BindDate(calendar) : BindList(calendar);
        calendar.DataContext = new Record { Dates = [D(5)], Date = D(5) };
        var changes = new List<DateTime[]>();
        calendar.SelectedDatesChanged += (_, _) => changes.Add(calendar.SelectedDates.ToArray());

        var equal = new Record { Dates = [D(5), D(6), D(7)], Date = D(5) };

        // Act
        calendar.DataContext = equal;
        var attached = calendar.SelectedDates;
        var equalChanges = changes.ToArray();
        var selected = calendar.SelectedDate;

        var different = new Record { Dates = [D(5), D(6), D(7)], Date = D(9) };
        changes.Clear();
        calendar.DataContext = different;
        var differentChanges = changes.ToArray();
        var differentDates = different.Dates.ToArray();
        var previousDate = equal.Date;
        var previousDates = equal.Dates.ToArray();

        var cleared = new Record { Dates = [D(5), D(6), D(7)], Date = null };
        changes.Clear();
        calendar.DataContext = cleared;

        // Assert
        Assert.Same(equal.Dates, attached);
        Assert.Equal(new[] { D(5), D(6), D(7) }, Assert.Single(equalChanges));
        Assert.Equal(D(5), selected);
        Assert.Equal(D(9), Assert.Single(differentDates));
        Assert.Equal(differentDates, Assert.Single(differentChanges));
        Assert.Equal(D(5), previousDate);
        Assert.Equal(new[] { D(5), D(6), D(7) }, previousDates);
        Assert.Empty(Assert.Single(changes));
        Assert.Empty(cleared.Dates);
        Assert.Null(calendar.SelectedDate);
        Assert.Equal(D(9), different.Date);
        Assert.Equal(D(9), Assert.Single(different.Dates));
    }

    [AvaloniaFact]
    public void DataContext_RejectedRange_KeepsIncomingSourceAndSelection()
    {
        // Arrange
        var previous = new Record { Dates = [D(5), D(6)] };
        var incoming = new Record { Dates = [D(9), D(10)] };
        var calendar = new Calendar { DataContext = previous };
        using var list = BindList(calendar);
        var changes = new List<DateTime[]>();
        calendar.SelectedDatesChanged += (_, _) => changes.Add(calendar.SelectedDates.ToArray());
        calendar.DataContextChanged += (_, _) => calendar.SelectRange(D(11), D(12));

        // Act
        var error = Xunit.Record.Exception(() => calendar.DataContext = incoming);
        var attached = calendar.SelectedDates;
        var dates = incoming.Dates.ToArray();
        var selected = calendar.SelectedDate;
        var initialChanges = changes.ToArray();
        incoming.Dates.Move(1, 0);
        var moved = calendar.SelectedDate;
        calendar.SelectedDate = D(14);

        // Assert
        Assert.IsType<InvalidOperationException>(error);
        Assert.Same(incoming, calendar.DataContext);
        Assert.Same(incoming.Dates, attached);
        Assert.Equal(new[] { D(9), D(10) }, dates);
        Assert.Equal(D(9), selected);
        Assert.Equal(dates, Assert.Single(initialChanges));
        Assert.Equal(D(10), moved);
        Assert.Equal(D(14), Assert.Single(incoming.Dates));
        Assert.Equal(new[] { D(5), D(6) }, previous.Dates);
    }

    [AvaloniaFact]
    public void DataContext_RejectedRange_ResetsLocalSelectionForEqualBoundDate()
    {
        // Arrange
        var previous = new Record { Date = D(5) };
        var incoming = new Record { Date = D(5) };
        var calendar = new Calendar { DataContext = previous };
        using var date = BindDate(calendar);
        calendar.SelectedDates.Add(D(6));
        calendar.DataContextChanged += (_, _) => calendar.SelectRange(D(11), D(12));

        // Act
        var error = Xunit.Record.Exception(() => calendar.DataContext = incoming);

        // Assert
        Assert.IsType<InvalidOperationException>(error);
        Assert.Equal(D(5), Assert.Single(calendar.SelectedDates));
        Assert.Equal(D(5), calendar.SelectedDate);
        Assert.Equal(D(5), incoming.Date);
        Assert.Equal(D(5), previous.Date);
    }

    [AvaloniaTheory]
    [InlineData(7)]
    [InlineData(null)]
    public void DataContext_RejectedRange_AppliesDeliveredDateToIncomingList(int? day)
    {
        // Arrange
        DateTime? expected = day is { } value ? D(value) : null;
        var previous = new Record { Dates = [D(5)] };
        var incoming = new Record
        {
            Dates = [D(9), D(10)],
            Date = expected,
            Display = D(7),
        };
        var calendar = new Calendar { DataContext = previous };
        using var list = BindList(calendar);
        using var date = BindDate(calendar);
        using var display = calendar.Bind(
            Calendar.DisplayDateProperty,
            new Binding(nameof(Record.Display))
        );
        var changes = new List<DateTime[]>();
        calendar.SelectedDatesChanged += (_, _) => changes.Add(calendar.SelectedDates.ToArray());
        calendar.PropertyChanged += (_, change) =>
        {
            if (change.Property == Calendar.DisplayDateProperty && calendar.DisplayDate == D(7))
            {
                calendar.SelectRange(D(11), D(12));
            }
        };

        // Act
        var error = Xunit.Record.Exception(() => calendar.DataContext = incoming);

        // Assert
        Assert.IsType<InvalidOperationException>(error);
        Assert.Equal(expected, incoming.Date);
        Assert.Equal(expected, calendar.SelectedDate);
        Assert.Same(incoming.Dates, calendar.SelectedDates);
        Assert.Equal(expected.HasValue ? new[] { expected.Value } : [], incoming.Dates);
        Assert.Equal(incoming.Dates, Assert.Single(changes));
        Assert.Equal(D(5), Assert.Single(previous.Dates));
    }

    [AvaloniaTheory]
    [InlineData(false)]
    [InlineData(true)]
    public void DataContext_RangeAndDirectClear_ApplyInOrder(bool clearLast)
    {
        // Arrange
        var previous = new Record { Dates = [D(5), D(6)] };
        var incoming = new Record { Dates = [D(9), D(10)] };
        var calendar = new Calendar { DataContext = previous };
        using var list = BindList(calendar);
        var changes = new List<DateTime[]>();
        calendar.SelectedDatesChanged += (_, _) => changes.Add(calendar.SelectedDates.ToArray());
        calendar.DataContextChanged += (_, _) =>
        {
            if (clearLast)
            {
                calendar.SelectRange(D(11), D(11));
                calendar.SelectedDate = null;
            }
            else
            {
                calendar.SelectedDate = null;
                calendar.SelectRange(D(11), D(11));
            }
        };

        // Act
        calendar.DataContext = incoming;

        // Assert
        Assert.Equal(new[] { D(5), D(6) }, previous.Dates);
        Assert.Same(incoming.Dates, calendar.SelectedDates);
        Assert.Equal(clearLast ? [] : new[] { D(11) }, incoming.Dates);
        Assert.Equal(clearLast ? null : D(11), calendar.SelectedDate);
        Assert.Equal(incoming.Dates, Assert.Single(changes));
    }

    [AvaloniaFact]
    public void DataContext_MultipleRangesFromDisplayObserver_AppendToIncomingSelection()
    {
        // Arrange
        var previous = new Record { Dates = [D(5)] };
        var incoming = new Record { Dates = [D(9), D(10)], Display = D(9) };
        var calendar = new Calendar
        {
            DataContext = previous,
            SelectionMode = CalendarSelectionMode.MultipleRange,
        };
        using var list = BindList(calendar);
        using var display = calendar.Bind(
            Calendar.DisplayDateProperty,
            new Binding(nameof(Record.Display))
        );
        calendar.DisplayDateChanged += (_, _) =>
        {
            calendar.SelectRange(D(11), D(12));
            calendar.SelectRange(D(15), D(16));
        };
        var changes = new List<DateTime[]>();
        calendar.SelectedDatesChanged += (_, _) => changes.Add(calendar.SelectedDates.ToArray());

        // Act
        calendar.DataContext = incoming;

        // Assert
        Assert.Equal(D(5), Assert.Single(previous.Dates));
        Assert.Equal(new[] { D(9), D(10), D(11), D(12), D(15), D(16) }, incoming.Dates);
        Assert.Equal(incoming.Dates, Assert.Single(changes));
        Assert.Equal(D(9), calendar.SelectedDate);
    }

    [AvaloniaFact]
    public void DataContext_RangesFromContextObserver_UseIncomingModeAndSelection()
    {
        // Arrange
        var previous = new Record { Dates = [D(5), D(6)] };
        var incoming = new Record
        {
            Dates = [D(9), D(10)],
            Mode = CalendarSelectionMode.MultipleRange,
        };
        var calendar = new Calendar { DataContext = previous };
        using var list = BindList(calendar);
        using var mode = calendar.Bind(
            Calendar.SelectionModeProperty,
            new Binding(nameof(Record.Mode))
        );
        var changes = new List<DateTime[]>();
        calendar.SelectedDatesChanged += (_, _) => changes.Add(calendar.SelectedDates.ToArray());
        calendar.DataContextChanged += (_, _) =>
        {
            calendar.SelectRange(D(11), D(11));
            calendar.SelectRange(D(10), D(12));
        };

        // Act
        calendar.DataContext = incoming;

        // Assert
        Assert.Equal(new[] { D(5), D(6) }, previous.Dates);
        Assert.Same(incoming.Dates, calendar.SelectedDates);
        Assert.Equal(new[] { D(9), D(10), D(11), D(12) }, incoming.Dates);
        Assert.Equal(incoming.Dates, Assert.Single(changes));
        Assert.Equal(D(9), calendar.SelectedDate);
    }

    [AvaloniaTheory]
    [InlineData(false, false)]
    [InlineData(true, false)]
    [InlineData(true, true)]
    public void DataContext_SelectionFromObserver_AppliesToIncomingList(
        bool displayObserver,
        bool scalar
    )
    {
        // Arrange
        var previous = new Record { Dates = [D(5), D(6)] };
        var incoming = new Record { Dates = [D(9), D(10)], Display = D(9) };
        var calendar = new Calendar { DataContext = previous };
        using var list = BindList(calendar);
        using var display = calendar.Bind(
            Calendar.DisplayDateProperty,
            new Binding(nameof(Record.Display))
        );
        var changes = new List<DateTime[]>();
        calendar.SelectedDatesChanged += (_, _) => changes.Add(calendar.SelectedDates.ToArray());
        if (displayObserver)
        {
            calendar.PropertyChanged += (_, change) =>
            {
                if (change.Property == Calendar.DisplayDateProperty)
                {
                    if (scalar)
                    {
                        calendar.SelectedDate = D(11);
                    }
                    else
                    {
                        calendar.SelectRange(D(11), D(11));
                    }
                }
            };
        }
        else
        {
            calendar.DataContextChanged += (_, _) => calendar.SelectRange(D(11), D(11));
        }

        // Act
        calendar.DataContext = incoming;

        // Assert
        Assert.Equal(new[] { D(5), D(6) }, previous.Dates);
        Assert.Same(incoming.Dates, calendar.SelectedDates);
        Assert.Equal(D(11), Assert.Single(incoming.Dates));
        Assert.Equal(D(11), calendar.SelectedDate);
        Assert.Equal(incoming.Dates, Assert.Single(changes));
    }

    [AvaloniaFact]
    public void DataContext_ReplacedBySelectionObserver_NotifiesEachSourceOnce()
    {
        // Arrange
        var first = new Record { Dates = [D(5)] };
        var second = new Record { Dates = [D(9)] };
        var last = new Record { Dates = [D(12)] };
        var calendar = new Calendar { DataContext = first };
        using var list = BindList(calendar);
        var sources = new List<(object? Previous, object? Current)>();
        calendar.PropertyChanged += (_, change) =>
        {
            if (change.Property == Calendar.SelectedDatesProperty)
            {
                sources.Add((change.OldValue, change.NewValue));
            }
        };
        calendar.SelectedDatesChanged += (_, _) =>
        {
            if (calendar.DataContext == second)
            {
                calendar.DataContext = last;
            }
        };

        // Act
        calendar.DataContext = second;

        // Assert
        Assert.Same(last.Dates, calendar.SelectedDates);
        Assert.Equal(D(12), calendar.SelectedDate);
        Assert.Equal(2, sources.Count);
        Assert.Same(first.Dates, sources[0].Previous);
        Assert.Same(second.Dates, sources[0].Current);
        Assert.Same(second.Dates, sources[1].Previous);
        Assert.Same(last.Dates, sources[1].Current);
    }

    [AvaloniaTheory]
    [InlineData(false)]
    [InlineData(true)]
    public void DataContext_SelectionObserverChangesNavigation_AppliesVisiblePartsAndDisplay(
        bool limitObserver
    )
    {
        // Arrange
        var calendar = new Calendar
        {
            DataContext = new Record { Date = D(15) },
            DisplayDate = D(10),
            DisplayDateEnd = D(15),
        };
        using var date = BindDate(calendar);
        var dates = new List<CalendarDateChangedEventArgs>();
        var modes = new List<CalendarMode>();
        calendar.DisplayDateChanged += (_, args) => dates.Add(args);
        calendar.DisplayModeChanged += (_, _) => modes.Add(calendar.DisplayMode);
        var property = limitObserver
            ? Calendar.DisplayDateEndProperty
            : Calendar.SelectedDateProperty;
        calendar.PropertyChanged += (_, change) =>
        {
            if (change.Property == property)
            {
                calendar.DayVisible = false;
                if (limitObserver)
                {
                    calendar.DisplayDate = D(17);
                }
            }
        };

        // Act
        calendar.DataContext = new Record { Date = D(20) };
        var display = calendar.DisplayDate;
        var initialDates = dates.ToArray();
        dates.Clear();
        calendar.DisplayDate = D(14);

        // Assert
        Assert.Equal(D(20), calendar.DisplayDateEnd);
        Assert.False(calendar.DayVisible);
        Assert.False(calendar.Context.DayVisible);
        Assert.Equal(CalendarMode.Year, calendar.DisplayMode);
        Assert.Equal(CalendarMode.Year, Assert.Single(modes));
        Assert.Equal(limitObserver ? D(17) : D(10), display);
        if (limitObserver)
        {
            var change = Assert.Single(initialDates);
            Assert.Equal(D(10), change.RemovedDate);
            Assert.Equal(D(17), change.AddedDate);
        }
        else
        {
            Assert.Empty(initialDates);
        }

        var next = Assert.Single(dates);
        Assert.Equal(limitObserver ? D(17) : D(10), next.RemovedDate);
        Assert.Equal(D(14), next.AddedDate);
    }

    [AvaloniaFact]
    public void DataContext_LimitObserverRejectsRange_NavigationRemainsActive()
    {
        // Arrange
        var calendar = new Calendar
        {
            DataContext = new Record { Date = D(15) },
            DisplayDate = D(10),
            DisplayDateEnd = D(15),
        };
        using var date = BindDate(calendar);
        calendar.PropertyChanged += (_, change) =>
        {
            if (change.Property == Calendar.DisplayDateEndProperty)
            {
                calendar.SelectRange(D(7), D(9));
            }
        };

        // Act
        var error = Xunit.Record.Exception(() =>
            calendar.DataContext = new Record { Date = D(20) }
        );

        var changes = new List<CalendarDateChangedEventArgs>();
        calendar.DisplayDateChanged += (_, args) => changes.Add(args);
        calendar.DayVisible = false;
        calendar.DisplayDate = D(14);

        // Assert
        Assert.IsType<InvalidOperationException>(error);
        Assert.Equal(D(20), Assert.Single(calendar.SelectedDates));
        Assert.False(calendar.Context.DayVisible);
        Assert.Equal(CalendarMode.Year, calendar.DisplayMode);
        var next = Assert.Single(changes);
        Assert.Equal(D(10), next.RemovedDate);
        Assert.Equal(D(14), next.AddedDate);
    }

    [AvaloniaTheory]
    [InlineData(false, false)]
    [InlineData(true, false)]
    [InlineData(false, true)]
    public void DataContext_LimitObserverRejectsRange_AppliesNewDisplayBounds(
        bool changeCulture,
        bool synchronizeSelection
    )
    {
        // Arrange
        var initial = changeCulture ? new DateTime(1800, 3, 13) : D(13);
        var previous = new Record { Date = D(15), Start = initial };
        var calendar = new Calendar
        {
            DataContext = previous,
            DisplayDate = initial,
            DisplayDateEnd = D(15),
        };
        using var start = calendar.Bind(
            Calendar.DisplayDateStartProperty,
            new Binding(nameof(Record.Start)) { Mode = BindingMode.OneWay }
        );
        using var date = calendar.Bind(
            Calendar.SelectedDateProperty,
            new Binding(nameof(Record.Date))
            {
                Mode = synchronizeSelection ? BindingMode.TwoWay : BindingMode.OneWay,
            }
        );
        using var culture = calendar.Bind(
            Calendar.CultureProperty,
            new Binding(nameof(Record.Culture))
        );
        var incoming = new Record { Date = D(20), Start = D(18) };
        if (changeCulture)
        {
            incoming.Culture = new CultureInfo("ja-JP");
            incoming.Culture.DateTimeFormat.Calendar = new JapaneseCalendar();
        }
        var changes = new List<CalendarDateChangedEventArgs>();
        var selections = new List<SelectionChangedEventArgs>();
        calendar.SelectedDatesChanged += (_, args) => selections.Add(args);
        calendar.DisplayDateChanged += (_, args) =>
        {
            changes.Add(args);
            if (synchronizeSelection)
            {
                calendar.SetCurrentValue(Calendar.SelectedDateProperty, args.AddedDate);
            }
        };
        InvalidOperationException? rejection = null;
        calendar.PropertyChanged += (_, change) =>
        {
            if (change.Property == Calendar.DisplayDateEndProperty)
            {
                try
                {
                    calendar.SelectRange(D(18), D(19));
                }
                catch (InvalidOperationException ex)
                {
                    rejection = ex;
                    throw;
                }
            }
        };

        // Act
        var error = Xunit.Record.Exception(() => calendar.DataContext = incoming);

        // Assert
        Assert.IsType<InvalidOperationException>(error);
        Assert.Same(rejection, error);
        Assert.Same(incoming.Culture, calendar.Culture);
        var expected = synchronizeSelection ? D(18) : D(20);
        Assert.Equal(expected, incoming.Date);
        Assert.Equal(expected, calendar.SelectedDate);
        Assert.Equal(expected, Assert.Single(calendar.SelectedDates));
        var selection = Assert.Single(selections);
        Assert.Equal(D(15), Assert.Single(selection.RemovedItems));
        Assert.Equal(expected, Assert.Single(selection.AddedItems));
        Assert.Equal(D(18), calendar.DisplayDateStart);
        Assert.Equal(D(20), calendar.DisplayDateEnd);
        Assert.Equal(D(18), calendar.DisplayDate);
        var change = Assert.Single(changes);
        Assert.Equal(initial, change.RemovedDate);
        Assert.Equal(D(18), change.AddedDate);
    }

    [AvaloniaFact]
    public void DataContext_ReplacedByListObserver_ExpandsLimitsOnlyForActiveSource()
    {
        // Arrange
        var previous = new Record { Dates = [D(10)] };
        var incoming = new Record { Dates = [D(9)], End = D(15) };
        var calendar = new Calendar { DataContext = previous };
        using var list = BindList(calendar);
        using var end = calendar.Bind(
            Calendar.DisplayDateEndProperty,
            new Binding(nameof(Record.End))
        );
        calendar.PropertyChanged += (_, change) =>
        {
            if (
                change.Property == Calendar.SelectedDatesProperty
                && calendar.DataContext == previous
            )
            {
                calendar.DataContext = incoming;
            }
        };

        // Act
        previous.Dates = [D(20)];

        // Assert
        Assert.Same(incoming.Dates, calendar.SelectedDates);
        Assert.Equal(D(9), calendar.SelectedDate);
        Assert.Equal(D(15), calendar.DisplayDateEnd);
        Assert.Equal(D(15), incoming.End);
    }

    [AvaloniaFact]
    public void DataContext_DateObserverCorrectsSelection_OnlyEditsIncomingList()
    {
        // Arrange
        var calendar = new Calendar();
        using var date = BindDate(calendar);
        using var list = BindList(calendar);
        var previous = new Record { Dates = [D(5), D(6)], Date = D(5) };
        var incoming = new Record { Dates = [D(9), D(10)], Date = D(9) };
        calendar.DataContext = previous;
        previous.Dates.Add(D(6));
        IList<DateTime>? observed = null;
        var changes = new List<SelectionChangedEventArgs>();
        calendar.SelectedDatesChanged += (_, change) => changes.Add(change);
        calendar.PropertyChanged += (_, change) =>
        {
            if (change.Property == Calendar.SelectedDateProperty && calendar.SelectedDate == D(9))
            {
                observed = calendar.SelectedDates;
                calendar.SelectRange(D(10), D(10));
            }
        };

        // Act
        calendar.DataContext = incoming;

        // Assert
        Assert.Same(incoming.Dates, observed);
        Assert.Equal(new[] { D(5), D(6) }, previous.Dates);
        Assert.Equal(D(5), previous.Date);
        Assert.Equal(D(10), Assert.Single(incoming.Dates));
        Assert.Equal(D(10), incoming.Date);
        Assert.Equal(D(10), calendar.SelectedDate);
        var change = Assert.Single(changes);
        Assert.Equal(new[] { D(5), D(6) }, change.RemovedItems.Cast<DateTime>());
        Assert.Equal(D(10), Assert.Single(change.AddedItems));
    }

    [AvaloniaFact]
    public void DataContext_ReplacedFromCollectionCallback_StopsWriteToPreviousList()
    {
        // Arrange
        var previous = new Record { Dates = [D(5), D(6)] };
        var incoming = new Record { Dates = [D(10), D(11)] };
        var calendar = new Calendar
        {
            DataContext = previous,
            SelectionMode = CalendarSelectionMode.SingleRange,
        };
        using var binding = BindList(calendar);
        previous.Dates.CollectionChanged += (_, _) => calendar.DataContext = incoming;
        var changes = new List<DateTime[]>();
        calendar.SelectedDatesChanged += (_, _) => changes.Add(calendar.SelectedDates.ToArray());

        // Act
        calendar.SelectRange(D(7), D(9));

        // Assert
        Assert.Same(incoming.Dates, calendar.SelectedDates);
        Assert.Equal(new[] { D(7), D(6) }, previous.Dates);
        Assert.Equal(new[] { D(10), D(11) }, Assert.Single(changes));
        Assert.Equal(D(10), calendar.SelectedDate);
    }

    [AvaloniaTheory]
    [InlineData(false)]
    [InlineData(true)]
    public void DataContext_DirectAssignmentsDuringUpdate_ApplyListBeforeNullScalar(bool listFirst)
    {
        // Arrange
        var previous = new ObservableCollection<DateTime> { D(5), D(6) };
        var incoming = new ObservableCollection<DateTime> { D(9), D(10) };
        var calendar = new Calendar { SelectedDates = previous };
        calendar.DataContextChanged += (_, _) =>
        {
            if (listFirst)
            {
                calendar.SelectedDates = incoming;
                calendar.SelectedDate = null;
            }
            else
            {
                calendar.SelectedDate = null;
                calendar.SelectedDates = incoming;
            }
        };

        // Act
        calendar.DataContext = new Record();

        // Assert
        Assert.Same(incoming, calendar.SelectedDates);
        Assert.Empty(incoming);
        Assert.Null(calendar.SelectedDate);
        Assert.Equal(new[] { D(5), D(6) }, previous);
    }

    [AvaloniaFact]
    public void DataContext_NullListAndReattachment_RestoreOnlyCurrentSource()
    {
        // Arrange
        using var view = new CalendarView(First);
        var calendar = view.Calendar;
        using var binding = BindList(calendar);
        var original = new ObservableCollection<DateTime> { D(5), D(6) };
        var model = new Record { Dates = original };
        view.Window.DataContext = model;
        var attached = calendar.SelectedDates;

        // Act
        view.Window.DataContext = new Record { Dates = null };
        var empty = calendar.SelectedDates.ToArray();
        var cleared = calendar.SelectedDate;
        var previousDates = original.ToArray();

        view.Window.DataContext = model;
        var restored = calendar.SelectedDates;
        model.Dates = [D(9), D(10)];
        var replaced = calendar.SelectedDates;
        view.Window.Content = null;
        view.Layout();
        var detachedContext = calendar.DataContext;
        var detachedDates = calendar.SelectedDates.ToArray();
        model.Dates.Add(D(12));
        var detachedDate = calendar.SelectedDate;

        view.Window.Content = calendar;
        view.Layout();
        var reattached = calendar.SelectedDates;
        var entries = reattached.ToArray();
        var changes = 0;
        calendar.SelectedDatesChanged += (_, _) => changes++;
        original.Clear();
        model.Dates.Move(2, 0);

        // Assert
        Assert.Same(original, attached);
        Assert.Empty(empty);
        Assert.Null(cleared);
        Assert.Equal(new[] { D(5), D(6) }, previousDates);
        Assert.Same(original, restored);
        Assert.Same(model.Dates, replaced);
        Assert.Null(detachedContext);
        Assert.Empty(detachedDates);
        Assert.Null(detachedDate);
        Assert.Same(model.Dates, reattached);
        Assert.Equal(new[] { D(9), D(10), D(12) }, entries);
        Assert.Equal(1, changes);
        Assert.Equal(D(12), calendar.SelectedDate);
        Assert.True(view.Day(12).IsSelected);
    }

    [AvaloniaTheory]
    [InlineData(12)]
    [InlineData(14)]
    public void DataContext_ChangedDuringPress_CancelsClickOrDrag(int releaseDay)
    {
        // Arrange
        using var view = new CalendarView(First);
        var calendar = view.Calendar;
        var previous = new Record();
        var incoming = new Record { Date = First.AddDays(2) };
        calendar.SelectionMode = CalendarSelectionMode.SingleRange;
        calendar.DataContext = previous;
        using var date = calendar.Bind(
            Calendar.SelectedDateProperty,
            new Binding(nameof(Record.Date)) { Mode = BindingMode.TwoWay }
        );

        // Act
        view.Window.MouseDown(view.Center(view.Day(12)), MouseButton.Left);
        calendar.DataContext = incoming;
        view.Layout();
        var end = view.Center(view.Day(releaseDay));
        view.Window.MouseMove(end, RawInputModifiers.LeftMouseButton);
        view.Window.MouseUp(end, MouseButton.Left);

        var previousDate = previous.Date;
        var incomingDate = incoming.Date;
        var afterRelease = calendar.SelectedDates.ToArray();
        view.Click(view.Day(15));

        // Assert
        Assert.Equal(First, previousDate);
        Assert.Equal(First.AddDays(2), incomingDate);
        Assert.Equal(incomingDate, Assert.Single(afterRelease));
        Assert.Equal(First.AddDays(10), Assert.Single(calendar.SelectedDates));
        Assert.Equal(calendar.SelectedDate, incoming.Date);
    }

    [AvaloniaFact]
    public void DataContext_HiddenYearAfterBrowsing_UsesIncomingDisplayYear()
    {
        // Arrange
        using var view = new CalendarView(First);
        var calendar = view.Calendar;
        calendar.YearVisible = false;
        calendar.DataContext = new Record();
        using var display = calendar.Bind(
            Calendar.DisplayDateProperty,
            new Binding(nameof(Record.Display)) { Mode = BindingMode.TwoWay }
        );
        view.Click(view.Part<Button>("PART_NextButton"));
        var changes = new List<CalendarDateChangedEventArgs>();
        calendar.DisplayDateChanged += (_, args) => changes.Add(args);

        // Act
        calendar.DataContext = new Record { Display = First.AddYears(1) };
        view.Layout();

        // Assert
        var change = Assert.Single(changes);
        Assert.Equal(First.AddMonths(1), change.RemovedDate);
        Assert.Equal(First.AddYears(1), change.AddedDate);
        Assert.Equal(change.AddedDate, calendar.DisplayDate);
        Assert.True(view.Day(7).IsEnabled);
    }

    [AvaloniaTheory]
    [InlineData(false, "ar-SA", 1900)]
    [InlineData(true, "ar-SA", 1900)]
    [InlineData(false, "ja-JP", 1800)]
    [InlineData(true, "ja-JP", 1800)]
    public void DataContext_WiderCalendar_AcceptsIncomingDatesInEitherOrder(
        bool cultureFirst,
        string name,
        int year
    )
    {
        // Arrange
        using var view = new CalendarView(First);
        var calendar = view.Calendar;
        var culture = new CultureInfo(name);
        culture.DateTimeFormat.Calendar =
            name == "ar-SA" ? new UmAlQuraCalendar() : new JapaneseCalendar();
        calendar.DataContext = new Record { Culture = culture };
        var expected = new DateTime(year, 1, 1);
        var incoming = new Record { Date = expected, Display = expected };
        using var first = cultureFirst
            ? calendar.Bind(Calendar.CultureProperty, new Binding(nameof(Record.Culture)))
            : null;
        using var date = calendar.Bind(
            Calendar.SelectedDateProperty,
            new Binding(nameof(Record.Date)) { Mode = BindingMode.TwoWay }
        );
        using var display = calendar.Bind(
            Calendar.DisplayDateProperty,
            new Binding(nameof(Record.Display)) { Mode = BindingMode.TwoWay }
        );
        using var last = !cultureFirst
            ? calendar.Bind(Calendar.CultureProperty, new Binding(nameof(Record.Culture)))
            : null;

        // Act
        calendar.DataContext = incoming;
        view.Layout();

        // Assert
        Assert.Equal(expected, incoming.Date);
        Assert.Equal(expected, incoming.Display);
        Assert.Equal(expected, calendar.DisplayDate);
        Assert.Equal(expected, calendar.SelectedDate);
        Assert.Equal(expected, Assert.Single(calendar.SelectedDates));
    }

    [AvaloniaTheory]
    [InlineData(false)]
    [InlineData(true)]
    public void DataContext_HiddenDatePart_PreservesBothDisplayDatesAndLevels(bool hideYear)
    {
        // Arrange
        var initial = new Record
        {
            Level = CalendarMode.Decade,
            Display = new DateTime(2026, 2, 7),
        };
        var calendar = new Calendar { DataContext = initial };
        var expected = new DateTime(2028, 4, 20);
        var incoming = new Record
        {
            Date = null,
            Display = expected,
            Year = !hideYear,
            Month = hideYear,
        };
        using var month = calendar.Bind(
            Calendar.MonthVisibleProperty,
            new Binding(nameof(Record.Month))
        );
        using var year = calendar.Bind(
            Calendar.YearVisibleProperty,
            new Binding(nameof(Record.Year))
        );
        using var display = calendar.Bind(
            Calendar.DisplayDateProperty,
            new Binding(nameof(Record.Display)) { Mode = BindingMode.TwoWay }
        );
        using var level = calendar.Bind(
            Calendar.DisplayModeProperty,
            new Binding(nameof(Record.Level)) { Mode = BindingMode.TwoWay }
        );
        using var date = calendar.Bind(
            Calendar.SelectedDateProperty,
            new Binding(nameof(Record.Date)) { Mode = BindingMode.TwoWay }
        );

        // Act
        calendar.DataContext = incoming;

        // Assert
        Assert.Equal(new DateTime(2026, 2, 7), initial.Display);
        Assert.Equal(CalendarMode.Decade, initial.Level);
        Assert.Equal(expected, incoming.Display);
        Assert.Equal(expected, calendar.DisplayDate);
        Assert.Equal(CalendarMode.Month, calendar.DisplayMode);
        Assert.Null(calendar.SelectedDate);
    }

    [AvaloniaTheory]
    [InlineData(true)]
    [InlineData(false)]
    public void DataContext_DisabledRecord_PreservesIncomingDate(bool modeFirst)
    {
        // Arrange
        var previous = new Record();
        var calendar = new Calendar { DataContext = previous };
        var incoming = new Record { Mode = CalendarSelectionMode.None, Date = First.AddDays(3) };
        using var first = modeFirst
            ? calendar.Bind(Calendar.SelectionModeProperty, new Binding(nameof(Record.Mode)))
            : null;
        using var date = calendar.Bind(
            Calendar.SelectedDateProperty,
            new Binding(nameof(Record.Date)) { Mode = BindingMode.TwoWay }
        );
        using var last = !modeFirst
            ? calendar.Bind(Calendar.SelectionModeProperty, new Binding(nameof(Record.Mode)))
            : null;
        var changes = new List<DateTime?>();
        calendar.PropertyChanged += (_, change) =>
        {
            if (change.Property == Calendar.SelectedDateProperty)
            {
                changes.Add(calendar.SelectedDate);
            }
        };

        // Act
        calendar.DataContext = incoming;

        // Assert
        Assert.Equal(First.AddDays(3), Assert.Single(changes));
        Assert.Equal(First, previous.Date);
        Assert.Equal(First.AddDays(3), incoming.Date);
        Assert.Equal(incoming.Date, calendar.GetValue(Calendar.SelectedDateProperty));
        Assert.Equal(incoming.Date, Assert.Single(calendar.SelectedDates));
        Assert.Equal(incoming.Date, calendar.SelectedDate);
    }

    [AvaloniaTheory]
    [InlineData(BindingMode.TwoWay)]
    [InlineData(BindingMode.OneWay)]
    public void DataContext_DisabledRecordOutsideLimits_ExpandsLimit(BindingMode mode)
    {
        // Arrange
        var previous = new Record { Date = null };
        var calendar = new Calendar { DataContext = previous, DisplayDateStart = First };
        using var date = calendar.Bind(
            Calendar.SelectedDateProperty,
            new Binding(nameof(Record.Date)) { Mode = mode }
        );
        using var selectionMode = calendar.Bind(
            Calendar.SelectionModeProperty,
            new Binding(nameof(Record.Mode))
        );
        var outside = First.AddDays(-1);
        var incoming = new Record { Mode = CalendarSelectionMode.None, Date = outside };

        // Act
        calendar.DataContext = incoming;

        // Assert
        Assert.Null(previous.Date);
        Assert.Equal(outside, incoming.Date);
        Assert.Equal(outside, calendar.DisplayDateStart);
        Assert.Equal(outside, calendar.SelectedDate);
        Assert.Equal(outside, Assert.Single(calendar.SelectedDates));
    }

    [AvaloniaFact]
    public void DataContext_ModelReplacesNull_PreservesDisabledSelection()
    {
        // Arrange
        var previous = new Record();
        var calendar = new Calendar { DataContext = previous };
        using var date = calendar.Bind(
            Calendar.SelectedDateProperty,
            new Binding(nameof(Record.Date)) { Mode = BindingMode.TwoWay }
        );
        using var mode = calendar.Bind(
            Calendar.SelectionModeProperty,
            new Binding(nameof(Record.Mode))
        );
        var incoming = new Record
        {
            Mode = CalendarSelectionMode.None,
            Date = First.AddDays(2),
            Fallback = First.AddDays(4),
        };

        // Act
        calendar.DataContext = incoming;

        // Assert
        Assert.Equal(First, previous.Date);
        Assert.Equal(First.AddDays(2), incoming.Date);
        Assert.Equal(incoming.Date, calendar.GetValue(Calendar.SelectedDateProperty));
        Assert.Equal(incoming.Date, calendar.SelectedDate);
        Assert.Equal(incoming.Date, Assert.Single(calendar.SelectedDates));
    }

    [AvaloniaFact]
    public void SelectionMode_SwitchToNone_PreservesTwoWayDateAndRange()
    {
        // Arrange
        var model = new Record();
        var calendar = new Calendar
        {
            DataContext = model,
            SelectionMode = CalendarSelectionMode.SingleRange,
        };
        using var date = calendar.Bind(
            Calendar.SelectedDateProperty,
            new Binding(nameof(Record.Date)) { Mode = BindingMode.TwoWay }
        );
        calendar.SelectRange(First, First.AddDays(4));

        // Act
        calendar.SelectionMode = CalendarSelectionMode.None;

        // Assert
        Assert.Equal(First, model.Date);
        Assert.Equal(First, calendar.GetValue(Calendar.SelectedDateProperty));
        Assert.Equal(First, calendar.SelectedDate);
        Assert.Equal(Enumerable.Range(5, 5), calendar.SelectedDates.Select(entry => entry.Day));
    }

    [AvaloniaFact]
    public void SelectionMode_ReenabledAfterDisabledRecord_PreservesSelection()
    {
        // Arrange
        var calendar = new Calendar { DataContext = new Record() };
        using var mode = calendar.Bind(
            Calendar.SelectionModeProperty,
            new Binding(nameof(Record.Mode))
        );
        using var date = calendar.Bind(
            Calendar.SelectedDateProperty,
            new Binding(nameof(Record.Date)) { Mode = BindingMode.TwoWay }
        );
        var incoming = new Record { Mode = CalendarSelectionMode.None, Date = First.AddDays(3) };
        calendar.DataContext = incoming;

        // Act
        calendar.SetCurrentValue(Calendar.SelectionModeProperty, CalendarSelectionMode.SingleDate);

        // Assert
        Assert.Equal(First.AddDays(3), incoming.Date);
        Assert.Equal(incoming.Date, calendar.SelectedDate);
        Assert.Equal(incoming.Date, Assert.Single(calendar.SelectedDates));
    }

    [AvaloniaFact]
    public void DataContext_CollectionObserverCorrectsIncomingDate_SynchronizesSelectionAndBinding()
    {
        // Arrange
        var previous = new Record();
        var incoming = new Record { Date = First.AddDays(2) };
        var calendar = new Calendar { DataContext = previous };
        using var date = calendar.Bind(
            Calendar.SelectedDateProperty,
            new Binding(nameof(Record.Date)) { Mode = BindingMode.TwoWay }
        );
        var corrected = First.AddDays(4);
        var source = (INotifyCollectionChanged)calendar.SelectedDates;
        source.CollectionChanged += (_, _) =>
            calendar.SetCurrentValue(Calendar.SelectedDateProperty, corrected);

        // Act
        calendar.DataContext = incoming;

        // Assert
        Assert.Equal(First, previous.Date);
        Assert.Equal(corrected, incoming.Date);
        Assert.Equal(corrected, calendar.SelectedDate);
        Assert.Equal(corrected, Assert.Single(calendar.SelectedDates));
    }

    [AvaloniaTheory]
    [InlineData(10, 20, 20, 18)]
    [InlineData(20, 10, 15, 15)]
    public void DataContext_CorrectedSelection_UsesFinalLimitsForDisplay(
        int input,
        int corrected,
        int expectedEnd,
        int expectedDisplay
    )
    {
        // Arrange
        var previous = new Record { Display = D(10) };
        var calendar = new Calendar { DataContext = previous };
        using var date = BindDate(calendar);
        using var end = calendar.Bind(
            Calendar.DisplayDateEndProperty,
            new Binding(nameof(Record.End))
        );
        using var display = calendar.Bind(
            Calendar.DisplayDateProperty,
            new Binding(nameof(Record.Display)) { Mode = BindingMode.TwoWay }
        );
        var source = (INotifyCollectionChanged)calendar.SelectedDates;
        source.CollectionChanged += (_, _) =>
            calendar.SetCurrentValue(Calendar.SelectedDateProperty, D(corrected));
        var incoming = new Record
        {
            Date = D(input),
            End = D(15),
            Display = D(18),
        };

        // Act
        calendar.DataContext = incoming;

        // Assert
        Assert.Equal(D(corrected), Assert.Single(calendar.SelectedDates));
        Assert.Equal(D(expectedEnd), incoming.End);
        Assert.Equal(D(expectedEnd), calendar.DisplayDateEnd);
        Assert.Equal(D(expectedDisplay), incoming.Display);
        Assert.Equal(D(expectedDisplay), calendar.DisplayDate);
    }

    [AvaloniaFact]
    public void DataContext_SeparateDateSource_DropsRangeWithoutEditingSource()
    {
        // Arrange
        var model = new Record();
        var calendar = new Calendar
        {
            DataContext = new object(),
            SelectionMode = CalendarSelectionMode.MultipleRange,
        };
        using var date = calendar.Bind(
            Calendar.SelectedDateProperty,
            new Binding(nameof(Record.Date)) { Source = model, Mode = BindingMode.TwoWay }
        );
        calendar.SelectRange(First, First.AddDays(4));

        // Act
        calendar.DataContext = new object();

        // Assert
        Assert.Equal(First, model.Date);
        Assert.Equal(First, Assert.Single(calendar.SelectedDates));
    }

    [AvaloniaFact]
    public void SelectionMode_DateUpdatedWhileDisabled_UsesUpdatedValue()
    {
        // Arrange
        var calendar = new Calendar { DataContext = new Record() };
        using var mode = calendar.Bind(
            Calendar.SelectionModeProperty,
            new Binding(nameof(Record.Mode))
        );
        using var date = calendar.Bind(
            Calendar.SelectedDateProperty,
            new Binding(nameof(Record.Date)) { Mode = BindingMode.TwoWay }
        );
        var incoming = new Record { Mode = CalendarSelectionMode.None, Date = First.AddDays(3) };
        calendar.DataContext = incoming;
        calendar.DisplayDateStart = First.AddDays(10);
        incoming.Date = First.AddDays(12);

        // Act
        calendar.SetCurrentValue(Calendar.SelectionModeProperty, CalendarSelectionMode.SingleDate);

        // Assert
        Assert.Equal(First.AddDays(12), incoming.Date);
        Assert.Equal(incoming.Date, calendar.SelectedDate);
        Assert.Equal(incoming.Date, calendar.GetValue(Calendar.SelectedDateProperty));
        Assert.Equal(incoming.Date, Assert.Single(calendar.SelectedDates));
        Assert.Equal(First.AddDays(3), calendar.DisplayDateStart);
    }

    [AvaloniaTheory]
    [InlineData(2)]
    [InlineData(3)]
    public void DataContext_DisabledThenOutsideLimit_KeepsExpandedLimit(int day)
    {
        // Arrange
        var calendar = new Calendar { DataContext = new Record(), DisplayDateStart = First };
        using var mode = calendar.Bind(
            Calendar.SelectionModeProperty,
            new Binding(nameof(Record.Mode))
        );
        using var date = calendar.Bind(
            Calendar.SelectedDateProperty,
            new Binding(nameof(Record.Date)) { Mode = BindingMode.TwoWay }
        );
        var disabled = new Record
        {
            Mode = CalendarSelectionMode.None,
            Date = new DateTime(2027, 3, 2),
        };
        calendar.DataContext = disabled;
        var incoming = new Record { Date = new DateTime(2027, 3, day) };

        // Act
        calendar.DataContext = incoming;

        // Assert
        Assert.Equal(D(2), calendar.DisplayDateStart);
        Assert.Equal(D(2), disabled.Date);
        Assert.Equal(D(day), incoming.Date);
        Assert.Equal(D(day), calendar.SelectedDate);
        Assert.Equal(D(day), Assert.Single(calendar.SelectedDates));
    }

    [AvaloniaTheory]
    [InlineData(true)]
    [InlineData(false)]
    public void DataContext_RepeatedInactiveDate_ExpandsIndependentMinimum(bool modeFirst)
    {
        // Arrange
        var calendar = new Calendar { DataContext = new Record() };
        var settings = new Record { Limit = First };
        using var limit = calendar.Bind(
            Calendar.DisplayDateStartProperty,
            new Binding(nameof(Record.Limit)) { Source = settings, Mode = BindingMode.TwoWay }
        );
        using var first = modeFirst
            ? calendar.Bind(Calendar.SelectionModeProperty, new Binding(nameof(Record.Mode)))
            : null;
        using var date = calendar.Bind(
            Calendar.SelectedDateProperty,
            new Binding(nameof(Record.Date)) { Mode = BindingMode.TwoWay }
        );
        using var last = !modeFirst
            ? calendar.Bind(Calendar.SelectionModeProperty, new Binding(nameof(Record.Mode)))
            : null;
        var outside = First.AddDays(-3);
        calendar.DataContext = new Record { Date = outside, Mode = CalendarSelectionMode.None };
        calendar.DataContext = new Record { Date = outside };
        var incoming = new Record { Date = outside };

        // Act
        calendar.DataContext = incoming;

        // Assert
        Assert.Equal(outside, settings.Limit);
        Assert.Equal(outside, calendar.DisplayDateStart);
        Assert.Equal(outside, incoming.Date);
        Assert.Equal(outside, calendar.SelectedDate);
        Assert.Equal(outside, Assert.Single(calendar.SelectedDates));
    }

    [AvaloniaFact]
    public void DisplayMode_DerivedDefaults_UsesVisibleLevelAndPreservesExplicitMode()
    {
        // Arrange
        var month = new MonthGrid();
        var year = new YearGrid();
        var custom = new CustomGrid();

        // Act
        var levels = new[] { month.DisplayMode, year.DisplayMode, custom.DisplayMode };

        // Assert
        Assert.Equal([CalendarMode.Year, CalendarMode.Decade, CalendarMode.Decade], levels);
    }

    [AvaloniaFact]
    public void Refresh_InPlaceCalendarReplacement_ClampsDisplayAndPreservesExternalDate()
    {
        // Arrange
        var outside = new DateTime(1400, 1, 1);
        using var view = new CalendarView(outside);
        var calendar = view.Calendar;
        calendar.Culture = new CultureInfo("he-IL");
        calendar.SelectedDate = outside;
        calendar.DisplayDate = outside;
        var hebrew = new HebrewCalendar();

        // Act
        calendar.Culture.DateTimeFormat.Calendar = hebrew;
        calendar.ShowAdjacentMonthDays = true;
        view.Layout();

        // Assert
        Assert.Equal(outside, calendar.SelectedDate);
        Assert.Equal(hebrew.MinSupportedDateTime.Date, calendar.DisplayDate);
        Assert.True(calendar.Anchor >= hebrew.MinSupportedDateTime);
        Assert.NotEmpty(view.Days);
    }

    [AvaloniaTheory]
    [InlineData("ja-JP", 1700)]
    [InlineData("ar-SA", 1900)]
    [InlineData("ar-SA", 2080)]
    public void Culture_DisplayOutsideSupportedRange_ClampsOnceAndUpdatesWeekdays(
        string name,
        int year
    )
    {
        // Arrange
        var initial = new DateTime(year, 1, 1);
        using var view = new CalendarView(initial);
        var calendar = view.Calendar;
        calendar.Culture = new CultureInfo("ru-RU", useUserOverride: false);
        calendar.ClearValue(Calendar.FirstDayOfWeekProperty);
        var culture = new CultureInfo(name);
        culture.DateTimeFormat.Calendar =
            name == "ar-SA" ? new UmAlQuraCalendar() : new JapaneseCalendar();
        culture.DateTimeFormat.FirstDayOfWeek = DayOfWeek.Sunday;
        var system = culture.DateTimeFormat.Calendar;
        var expected =
            initial < system.MinSupportedDateTime
                ? system.MinSupportedDateTime.Date
                : system.MaxSupportedDateTime.Date;
        var changes = new List<CalendarDateChangedEventArgs>();
        calendar.DisplayDateChanged += (_, change) => changes.Add(change);

        // Act
        calendar.Culture = culture;
        view.Layout();

        // Assert
        Assert.Equal(expected, calendar.DisplayDate);
        var change = Assert.Single(changes);
        Assert.Equal(initial, change.RemovedDate);
        Assert.Equal(expected, change.AddedDate);
        Assert.Equal(DayOfWeek.Sunday, calendar.FirstDayOfWeek);
        var header = Assert.IsType<TextBlock>(view.Part<Grid>("PART_Weekdays").Children[0]);
        Assert.Equal(culture.DateTimeFormat.ShortestDayNames[0], header.Text);
    }

    [AvaloniaFact]
    public void DataContext_IncomingCulture_UpdatesWeekStartAndClampsDisplay()
    {
        // Arrange
        var initial = new DateTime(1700, 1, 1);
        using var view = new CalendarView(initial);
        var calendar = view.Calendar;
        calendar.ClearValue(Calendar.FirstDayOfWeekProperty);
        calendar.DataContext = new Record
        {
            Culture = new CultureInfo("ru-RU", useUserOverride: false),
        };
        using var binding = calendar.Bind(
            Calendar.CultureProperty,
            new Binding(nameof(Record.Culture))
        );
        var incoming = new Record { Culture = new CultureInfo("ja-JP") };
        var system = new JapaneseCalendar();
        incoming.Culture.DateTimeFormat.Calendar = system;
        incoming.Culture.DateTimeFormat.FirstDayOfWeek = DayOfWeek.Sunday;

        // Act
        calendar.DataContext = incoming;
        view.Layout();

        // Assert
        Assert.Same(incoming.Culture, calendar.Culture);
        Assert.Equal(system.MinSupportedDateTime.Date, calendar.DisplayDate);
        Assert.Equal(DayOfWeek.Sunday, calendar.FirstDayOfWeek);
    }

    [AvaloniaTheory]
    [InlineData(-2)]
    [InlineData(7)]
    public void FirstDayOfWeek_UndefinedDay_RejectsBeforeRendering(int day)
    {
        // Arrange
        using var view = new CalendarView(First);

        // Act
        var error = Xunit.Record.Exception(() =>
        {
            view.Calendar.FirstDayOfWeek = (DayOfWeek)day;
        });

        // Assert
        Assert.IsAssignableFrom<ArgumentException>(error);
        Assert.Equal(DayOfWeek.Monday, view.Calendar.FirstDayOfWeek);
    }

    private static DateTime D(int day) => new(2027, 3, day);

    private static IDisposable BindList(Calendar calendar) =>
        calendar.Bind(Calendar.SelectedDatesProperty, new Binding(nameof(Record.Dates)));

    private static IDisposable BindDate(Calendar calendar) =>
        calendar.Bind(Calendar.SelectedDateProperty, new Binding(nameof(Record.Date)));

    private sealed class Record : INotifyPropertyChanged
    {
        public event PropertyChangedEventHandler? PropertyChanged;

        public CalendarSelectionMode Mode { get; set; } = CalendarSelectionMode.SingleDate;
        public ObservableCollection<CalendarDateRange> Blocks { get; init; } = [];
        public ObservableCollection<DateTime>? Dates
        {
            get;
            set
            {
                field = value;
                PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(Dates)));
            }
        }

        public DateTime? Fallback { get; init; }
        public DateTime? Date
        {
            get;
            set
            {
                field = value ?? Fallback;
                PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(Date)));
            }
        } = First;
        public DateTime Display { get; set; } = First;
        public CalendarMode Level { get; set; } = CalendarMode.Month;
        public CultureInfo Culture { get; set; } = CultureInfo.InvariantCulture;
        public bool Month { get; set; } = true;
        public bool Year { get; set; } = true;
        public DateTime? Limit { get; set; }
        public DateTime? Start
        {
            get;
            set
            {
                field = value;
                PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(Start)));
            }
        }
        public DateTime? End
        {
            get;
            set
            {
                field = value;
                PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(End)));
            }
        }
    }

    private sealed class MonthGrid : Calendar
    {
        static MonthGrid() => DayVisibleProperty.OverrideDefaultValue<MonthGrid>(false);
    }

    private sealed class YearGrid : Calendar
    {
        static YearGrid()
        {
            DayVisibleProperty.OverrideDefaultValue<YearGrid>(false);
            MonthVisibleProperty.OverrideDefaultValue<YearGrid>(false);
        }
    }

    private sealed class CustomGrid : Calendar
    {
        static CustomGrid() =>
            DisplayModeProperty.OverrideDefaultValue<CustomGrid>(CalendarMode.Decade);
    }
}
