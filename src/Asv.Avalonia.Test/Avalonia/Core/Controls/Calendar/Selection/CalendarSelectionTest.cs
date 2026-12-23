using System;
using System.Collections.ObjectModel;
using System.Collections.Specialized;
using System.ComponentModel;
using System.Globalization;
using System.Linq;
using Avalonia;
using Avalonia.Automation.Peers;
using Avalonia.Automation.Provider;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Input;
using Avalonia.Threading;
using ObservableCollections;
using Xunit;

namespace Asv.Avalonia.Test;

public class CalendarSelectionTest
{
    [AvaloniaFact]
    public void SelectedDates_WritableView_TracksBothDirectionsAndRemovesOnlyTheTail()
    {
        // Arrange
        static DateTime D(int day) => new(2027, 3, day);
        var dates = new ObservableList<DateTime> { D(5), D(6), D(5) };
        using var view = dates.ToWritableNotifyCollectionChanged();
        var calendar = new Calendar
        {
            SelectionMode = CalendarSelectionMode.SingleRange,
            DisplayDateEnd = D(6),
            SelectedDates = view,
        };

        var attached = calendar.SelectedDates;
        var initial = calendar.SelectedDate;

        // Act
        calendar.SelectRange(D(5), D(6));
        DateTime[] range = [.. dates];

        dates[0] = D(9).AddHours(12);
        var selected = calendar.SelectedDate;
        var end = calendar.DisplayDateEnd;
        calendar.SelectionMode = CalendarSelectionMode.MultipleRange;
        calendar.SelectRange(D(6), D(9));
        DateTime[] appended = [.. dates];

        calendar.SelectedDate = D(7);
        DateTime[] single = [.. dates];
        calendar.SelectedDate = null;

        // Assert
        Assert.Same(view, attached);
        Assert.Equal(D(5), initial);
        Assert.Equal([D(5), D(6)], range);
        Assert.Equal(D(9), selected);
        Assert.Equal(D(9), end);
        Assert.Equal([D(9).AddHours(12), D(6), D(7), D(8)], appended);
        Assert.Equal(D(7), Assert.Single(single));
        Assert.Empty(dates);
    }

    [AvaloniaFact]
    public void SelectedDates_WritableView_ContextChangeExpandsLimitsWithoutEditingSource()
    {
        // Arrange
        static DateTime D(int day) => new(2027, 3, day);
        var dates = new ObservableList<DateTime> { D(9), D(4) };
        using var view = dates.ToWritableNotifyCollectionChanged();
        var calendar = new Calendar { DisplayDateStart = D(5), DisplayDateEnd = D(8) };
        calendar.DataContextChanged += (_, _) => calendar.SelectedDates = view;

        // Act
        calendar.DataContext = new object();

        // Assert
        Assert.Same(view, calendar.SelectedDates);
        Assert.Equal([D(9), D(4)], dates);
        Assert.Equal(D(4), calendar.DisplayDateStart);
        Assert.Equal(D(9), calendar.DisplayDateEnd);
    }

    [AvaloniaFact]
    public void SelectedDates_ExternalList_PreservesEntriesAcrossModes()
    {
        // Arrange
        static DateTime D(int day) => new(2027, 3, day);
        var calendar = new Calendar { SelectionMode = CalendarSelectionMode.SingleRange };
        var dates = new ObservableCollection<DateTime> { D(5), D(6), D(7) };

        // Act
        calendar.SelectedDates = dates;
        dates.Add(D(9));
        dates.Add(D(9).AddHours(1));
        calendar.SelectionMode = CalendarSelectionMode.None;

        // Assert
        Assert.Same(dates, calendar.SelectedDates);
        Assert.Equal(new[] { D(5), D(6), D(7), D(9), D(9).AddHours(1) }, calendar.SelectedDates);
        Assert.Equal(D(5), calendar.SelectedDate);
        Assert.False(calendar.HasInvalidSelection);
    }

    [AvaloniaFact]
    public void SelectedDates_EditsAfterDisablingSelection_TracksFirstDayAndReportsMove()
    {
        // Arrange
        static DateTime D(int day) => new(2027, 3, day);
        var dates = new ObservableCollection<DateTime> { D(5), D(6), D(7) };
        var calendar = new Calendar
        {
            SelectionMode = CalendarSelectionMode.SingleRange,
            SelectedDates = dates,
        };
        dates.Add(D(9));
        dates.Add(D(9).AddHours(1));
        calendar.SelectionMode = CalendarSelectionMode.None;

        // Act
        dates.Insert(0, D(3).AddHours(12));
        var inserted = calendar.SelectedDate;
        dates[0] = D(8);
        var replaced = calendar.SelectedDate;
        var changes = new List<SelectionChangedEventArgs>();
        calendar.SelectedDatesChanged += (_, e) => changes.Add(e);
        dates.Move(5, 0);
        var movedDate = calendar.SelectedDate;
        var moveEvents = changes.ToArray();
        dates.RemoveAt(0);
        var removed = calendar.SelectedDate;
        dates.Clear();

        // Assert
        Assert.Equal(D(3), inserted);
        Assert.Equal(D(8), replaced);
        Assert.Equal(D(9), movedDate);
        var moved = Assert.Single(moveEvents);
        Assert.Empty(moved.RemovedItems);
        Assert.Empty(moved.AddedItems);
        Assert.Equal(D(8), removed);
        Assert.Null(calendar.SelectedDate);
    }

    [AvaloniaFact]
    public void SelectedDates_PlainListReplacesObservableList_TracksScalarWrites()
    {
        // Arrange
        static DateTime D(int day) => new(2027, 3, day);
        var dates = new ObservableCollection<DateTime> { D(5) };
        var calendar = new Calendar
        {
            SelectionMode = CalendarSelectionMode.None,
            SelectedDates = dates,
        };
        dates.Clear();
        var plain = new List<DateTime> { D(2).AddHours(1), D(2) };

        // Act
        calendar.SelectedDates = plain;
        var attached = calendar.SelectedDates;
        var selected = calendar.SelectedDate;
        calendar.SelectedDate = D(6);
        var single = plain.ToArray();
        calendar.SelectedDate = null;

        // Assert
        Assert.Same(plain, attached);
        Assert.Equal(D(2), selected);
        Assert.Equal(D(6), Assert.Single(single));
        Assert.Empty(plain);
    }

    [AvaloniaFact]
    public void SelectedDates_ReplacedWithNull_UsesFreshLocalCollection()
    {
        // Arrange
        var calendar = new Calendar();
        var local = calendar.SelectedDates;
        var source = new ObservableCollection<DateTime>();
        calendar.SelectedDates = source;
        var attached = calendar.SelectedDates;

        // Act
        calendar.SelectedDate = new DateTime(2027, 3, 5);
        calendar.SelectedDates = null;
        var retained = source.ToArray();
        source.Add(new DateTime(2027, 3, 6));
        var entries = calendar.SelectedDates.ToArray();
        var selected = calendar.SelectedDate;
        calendar.SelectedDates.Add(new DateTime(2027, 3, 7));

        // Assert
        Assert.NotSame(local, calendar.SelectedDates);
        Assert.NotSame(source, calendar.SelectedDates);
        Assert.NotSame(new Calendar().SelectedDates, calendar.SelectedDates);
        Assert.Same(source, attached);
        Assert.Single(retained);
        Assert.Empty(entries);
        Assert.Null(selected);
        Assert.Equal(7, calendar.SelectedDate?.Day);
    }

    [AvaloniaFact]
    public void SelectedDates_FixedSizeOrReadOnly_RejectsBeforeDetachingCurrentList()
    {
        // Arrange
        var calendar = new Calendar();
        var previous = calendar.SelectedDates;

        // Act
        var fixedSize = Xunit.Record.Exception(() => calendar.SelectedDates = new DateTime[1]);
        var readOnly = Xunit.Record.Exception(() =>
            calendar.SelectedDates = Array.AsReadOnly<DateTime>([])
        );
        previous.Add(new DateTime(2027, 3, 5));

        // Assert
        Assert.IsType<NotSupportedException>(fixedSize);
        Assert.IsType<NotSupportedException>(readOnly);
        Assert.Equal(5, calendar.SelectedDate?.Day);
        Assert.Same(previous, calendar.SelectedDates);
    }

    [AvaloniaFact]
    public void SelectedDate_SelectionDisabledByDefault_AcceptsAssignment()
    {
        // Arrange
        var calendar = new BrowseOnlyCalendar();
        var date = new DateTime(2027, 3, 10);

        // Act
        calendar.SelectedDate = date;

        // Assert
        Assert.Equal(date, calendar.SelectedDate);
        Assert.Equal(date, Assert.Single(calendar.SelectedDates));
    }

    [AvaloniaFact]
    public void DisplayDate_OverriddenBounds_ClampsToConfiguredDates()
    {
        // Arrange
        var calendar = new BrowseOnlyCalendar();
        var date = new DateTime(2027, 3, 10);

        // Act
        calendar.DisplayDate = date.AddYears(-1);
        var lower = calendar.DisplayDate;
        calendar.DisplayDate = date.AddYears(1);

        // Assert
        Assert.Equal(calendar.DisplayDateStart, lower);
        Assert.Equal(calendar.DisplayDateEnd, calendar.DisplayDate);
    }

    [AvaloniaFact]
    public void SelectedDate_MonthHiddenByDefault_UpdatesDisplayedMonth()
    {
        // Arrange
        var calendar = new BrowseOnlyCalendar();
        var date = new DateTime(2027, 3, 10);
        calendar.DisplayDate = new DateTime(2027, 12, 31);
        calendar.SelectionMode = CalendarSelectionMode.SingleDate;

        // Act
        calendar.SelectedDate = date;

        // Assert
        Assert.Equal(date.Month, calendar.DisplayDate.Month);
    }

    [AvaloniaFact]
    public void SelectedDates_RangeAddedAndCleared_ReportsOneDeltaPerOperation()
    {
        // Arrange
        var calendar = new Calendar { SelectionMode = CalendarSelectionMode.MultipleRange };
        var start = new DateTime(2027, 3, 5);
        var changes = new List<SelectionChangedEventArgs>();
        calendar.SelectedDatesChanged += (_, e) => changes.Add(e);

        // Act
        calendar.SelectRange(start, start.AddDays(2));
        calendar.SelectedDates.Clear();

        // Assert
        var expected = new[] { start, start.AddDays(1), start.AddDays(2) };
        Assert.Equal(2, changes.Count);
        Assert.Equal(expected, changes[0].AddedItems.Cast<DateTime>());
        Assert.Equal(expected, changes[1].RemovedItems.Cast<DateTime>());
    }

    [AvaloniaFact]
    public void SelectedDates_DateReplaced_NotifiesOnlyIndexer()
    {
        // Arrange
        var selection = new CalendarSelection(new CalendarContext(CultureInfo.InvariantCulture));
        var dates = selection.SelectedDates;
        dates.Add(new DateTime(2027, 3, 5));
        var changes = new List<string?>();
        var observable = (INotifyPropertyChanged)dates;
        observable.PropertyChanged += (_, e) => changes.Add(e.PropertyName);

        // Act
        dates[0] = new DateTime(2027, 3, 6);

        // Assert
        Assert.Equal("Item[]", Assert.Single(changes));
    }

    [AvaloniaFact]
    public void SelectedDates_EditsSplittingSingleRange_PreserveGaps()
    {
        // Arrange
        using var view = new CalendarView(new DateTime(2027, 3, 1));
        var calendar = view.Calendar;
        calendar.SelectionMode = CalendarSelectionMode.SingleRange;
        var start = new DateTime(2027, 3, 5);
        calendar.SelectRange(start, start.AddDays(4));

        // Act
        calendar.SelectedDates.Remove(start.AddDays(2));
        calendar.SelectedDates[1] = start.AddDays(14);

        // Assert
        Assert.Equal(new[] { 5, 19, 8, 9 }, calendar.SelectedDates.Select(day => day.Day));
        Assert.False(view.Day(7).IsSelected);
        Assert.True(view.Day(19).IsSelected);
    }

    [AvaloniaFact]
    public void AutomationRemove_MiddleOfReverseSingleRange_RejectsOnlyInteriorRemoval()
    {
        // Arrange
        using var view = new CalendarView(new DateTime(2027, 3, 1));
        var calendar = view.Calendar;
        calendar.SelectionMode = CalendarSelectionMode.SingleRange;
        view.Click(view.Day(9));
        view.Click(view.Day(5));
        ISelectionItemProvider Peer(int day) =>
            (ISelectionItemProvider)ControlAutomationPeer.CreatePeerForElement(view.Day(day));
        var peer = Peer(7);

        // Act
        var error = Record.Exception(peer.RemoveFromSelection);
        Peer(9).RemoveFromSelection();
        Peer(5).RemoveFromSelection();

        // Assert
        Assert.IsType<InvalidOperationException>(error);
        Assert.Equal(new[] { 8, 7, 6 }, calendar.SelectedDates.Select(day => day.Day));
        Assert.Equal(8, calendar.SelectedDate?.Day);
        Assert.True(peer.IsSelected);
    }

    [Fact]
    public void SelectRange_ReverseWithBlackout_PreservesOrderAndIgnoresDuplicates()
    {
        // Arrange
        var context = new CalendarContext(CultureInfo.InvariantCulture);
        var selection = new CalendarSelection(context);
        selection.SetMode(CalendarSelectionMode.MultipleRange);
        var start = new DateTime(2027, 3, 15);
        context.BlackoutDates.Add(new CalendarDateRange(start.AddDays(-1)));
        var dates = selection.SelectedDates;
        var notifications = 0;
        selection.Changed += (_, _) => notifications++;

        // Act
        selection.SelectRange(start, start.AddDays(-3));
        selection.SelectRange(start.AddHours(1), start);

        // Assert
        Assert.Equal(new[] { 15, 13, 12 }, dates.Select(day => day.Day));
        Assert.Equal(start, selection.SelectedDate);
        Assert.Equal(1, notifications);
    }

    [AvaloniaTheory]
    [InlineData(CalendarSelectionMode.SingleRange)]
    [InlineData(CalendarSelectionMode.MultipleRange)]
    public void SelectRange_ReverseBlockedDay_RespectsMode(CalendarSelectionMode mode)
    {
        // Arrange
        var calendar = new Calendar { SelectionMode = mode };
        static DateTime D(int day) => new(2027, 3, day);
        calendar.BlackoutDates.Add(new CalendarDateRange(D(7)));

        // Act
        calendar.SelectRange(D(9), D(5));

        // Assert
        Assert.Equal(
            mode == CalendarSelectionMode.SingleRange ? new[] { 9, 8 } : new[] { 9, 8, 6, 5 },
            calendar.SelectedDates.Select(date => date.Day)
        );
    }

    [AvaloniaTheory]
    [InlineData(CalendarSelectionMode.None)]
    [InlineData(CalendarSelectionMode.SingleDate)]
    public void SelectRange_IncompatibleMode_RejectsBeforeChangingSelection(
        CalendarSelectionMode mode
    )
    {
        // Arrange
        var calendar = new Calendar { SelectionMode = mode };
        var day = new DateTime(2027, 3, 5);
        if (mode == CalendarSelectionMode.SingleDate)
        {
            calendar.SelectedDate = day;
        }
        var previous = calendar.SelectedDates.ToArray();
        var changes = 0;
        calendar.SelectedDatesChanged += (_, _) => changes++;

        // Act
        var error = Xunit.Record.Exception(() => calendar.SelectRange(day, day.AddDays(1)));

        // Assert
        Assert.IsType<InvalidOperationException>(error);
        Assert.Equal(previous, calendar.SelectedDates.ToArray());
        Assert.Equal(0, changes);
    }

    [AvaloniaFact]
    public void SelectRange_DaysHidden_AppendsOnlyRequestedDaysInOrder()
    {
        // Arrange
        var context = new CalendarContext(CultureInfo.InvariantCulture);
        context.SetVisibleParts(day: false, month: true, year: true);
        var selection = new CalendarSelection(context);
        selection.SetMode(CalendarSelectionMode.MultipleRange);
        var middle = new DateTime(2027, 3, 15);
        selection.SelectedDates.Add(middle);

        // Act
        selection.SelectRange(middle.AddDays(1).AddHours(1), middle.AddDays(-1));

        // Assert
        Assert.Equal(
            new[] { middle, middle.AddDays(1), middle.AddDays(-1) },
            selection.SelectedDates
        );
        Assert.Equal(middle, selection.SelectedDate);
    }

    [Fact]
    public void Choose_IncompleteStartingMonth_PreservesPreviousSelection()
    {
        // Arrange
        var context = new CalendarContext(CultureInfo.InvariantCulture);
        context.SetVisibleParts(day: false, month: true, year: true);
        var selection = new CalendarSelection(context);
        selection.SetMode(CalendarSelectionMode.SingleRange);
        var previous = new DateTime(2027, 1, 1);
        selection.Choose(previous, previous);
        var start = new DateTime(2027, 2, 1);
        context.BlackoutDates.Add(new CalendarDateRange(start.AddDays(10)));

        // Act
        selection.Choose(new DateTime(2027, 3, 1), previous, start);

        // Assert
        Assert.Equal(31, selection.SelectedDates.Count);
        Assert.Equal(previous, selection.SelectedDate);
        Assert.Equal(previous.AddDays(30), selection.SelectedDates[^1]);
    }

    [AvaloniaFact]
    public void SetMode_DisablingSelection_PreservesDatesAndCancelsGestures()
    {
        // Arrange
        using var view = new CalendarView(new DateTime(2027, 3, 1));
        var calendar = view.Calendar;
        calendar.SelectionMode = CalendarSelectionMode.SingleRange;
        view.Click(view.Day(5));
        view.Window.MouseDown(view.Center(view.Day(9)), MouseButton.Left);

        // Act
        calendar.SelectionMode = CalendarSelectionMode.None;
        calendar.SelectionMode = CalendarSelectionMode.SingleRange;
        view.Window.MouseUp(view.Center(view.Day(12)), MouseButton.Left);

        var afterRelease = calendar.SelectedDates.ToArray();
        view.Click(view.Day(15));

        // Assert
        Assert.Equal(5, Assert.Single(afterRelease).Day);
        Assert.Equal(15, Assert.Single(calendar.SelectedDates).Day);
    }

    [AvaloniaFact]
    public void SetMode_DuringFirstTap_CancelsPendingStart()
    {
        // Arrange
        using var view = new CalendarView(new DateTime(2027, 3, 1));
        var calendar = view.Calendar;
        calendar.SelectionMode = CalendarSelectionMode.SingleRange;
        calendar.SelectedDatesChanged += (_, _) =>
            calendar.SelectionMode = CalendarSelectionMode.MultipleRange;

        // Act
        view.Click(view.Day(5));
        view.Click(view.Day(12));

        // Assert
        Assert.Equal(12, Assert.Single(calendar.SelectedDates).Day);
    }

    [AvaloniaFact]
    public void SelectRange_CollectionObserverAppends_UsesEntireRangeBeingWritten()
    {
        // Arrange
        static DateTime D(int day) => new(2027, 3, day);
        var source = new ObservableCollection<DateTime> { D(5) };
        var calendar = new Calendar
        {
            SelectionMode = CalendarSelectionMode.MultipleRange,
            SelectedDates = source,
        };
        var changes = new List<SelectionChangedEventArgs>();
        calendar.SelectedDatesChanged += (_, e) => changes.Add(e);
        source.CollectionChanged += (_, _) =>
        {
            if (source.Count == 2)
            {
                calendar.SelectRange(D(7), D(8));
            }
        };

        // Act
        calendar.SelectRange(D(7), D(9));

        // Assert
        Assert.Equal(new[] { D(5), D(7), D(8), D(9) }, source);
        var change = Assert.Single(changes);
        Assert.Equal(new[] { D(7), D(8), D(9) }, change.AddedItems.Cast<DateTime>());
        Assert.Empty(change.RemovedItems);
    }

    [AvaloniaFact]
    public void SelectRange_DateObserverAppendsTwice_PreservesBothRanges()
    {
        // Arrange
        static DateTime D(int day) => new(2027, 3, day);
        var calendar = new Calendar
        {
            SelectionMode = CalendarSelectionMode.MultipleRange,
            SelectedDate = D(5),
        };
        var changes = new List<SelectionChangedEventArgs>();
        calendar.SelectedDatesChanged += (_, e) => changes.Add(e);
        calendar.PropertyChanged += (_, e) =>
        {
            if (e.Property == Calendar.SelectedDateProperty)
            {
                calendar.SelectRange(D(11), D(12));
                calendar.SelectRange(D(15), D(16));
            }
        };

        // Act
        calendar.SelectedDates = new ObservableCollection<DateTime> { D(9), D(10) };

        // Assert
        var expected = new[] { D(9), D(10), D(11), D(12), D(15), D(16) };
        Assert.Equal(expected, calendar.SelectedDates);
        Assert.Equal(D(9), calendar.SelectedDate);
        var change = Assert.Single(changes);
        Assert.Equal(expected, change.AddedItems.Cast<DateTime>());
        Assert.Equal(D(5), Assert.Single(change.RemovedItems));
    }

    [AvaloniaTheory]
    [InlineData(true)]
    [InlineData(false)]
    public void SelectRange_RejectedByObserver_RefreshesAcceptedSelectionBeforePublishing(
        bool collectionObserver
    )
    {
        // Arrange
        static DateTime D(int day) => new(2027, 3, day);
        using var view = new CalendarView(D(10));
        var calendar = view.Calendar;
        var source = new ObservableCollection<DateTime> { D(5) };
        calendar.SelectedDates = source;
        calendar.DisplayDateEnd = D(15);
        calendar.BlackoutDates.Add(new CalendarDateRange(D(20)));
        var changes = new List<SelectionChangedEventArgs>();
        var previousSelected = false;
        var currentSelected = false;
        var invalid = false;
        DateTime? end = null;
        calendar.SelectedDatesChanged += (_, e) =>
        {
            previousSelected = view.Day(5).IsSelected;
            currentSelected = view.Day(20).IsSelected;
            invalid = calendar.HasInvalidSelection;
            end = calendar.DisplayDateEnd;
            changes.Add(e);
        };

        if (collectionObserver)
        {
            source.CollectionChanged += (_, _) => calendar.SelectRange(D(10), D(11));
        }
        else
        {
            calendar.PropertyChanged += (_, e) =>
            {
                if (e.Property == Calendar.SelectedDateProperty)
                {
                    calendar.SelectRange(D(10), D(11));
                }
            };
        }

        // Act
        var error = collectionObserver
            ? Xunit.Record.Exception(() => calendar.SelectedDate = D(20))
            : Xunit.Record.Exception(() => source[0] = D(20));

        // Assert
        Assert.False(previousSelected);
        Assert.True(currentSelected);
        Assert.True(invalid);
        Assert.Equal(D(20), end);
        Assert.IsType<InvalidOperationException>(error);
        Assert.Equal(D(20), Assert.Single(source));
        Assert.Equal(D(20), calendar.SelectedDate);
        var change = Assert.Single(changes);
        Assert.Equal(D(5), Assert.Single(change.RemovedItems));
        Assert.Equal(D(20), Assert.Single(change.AddedItems));
    }

    [AvaloniaTheory]
    [InlineData(1, 2)]
    [InlineData(2, 1)]
    [InlineData(2, 0)]
    public void SelectedDatesChanged_DuplicateEntries_CountsOccurrencesInDelta(
        int initial,
        int final
    )
    {
        // Arrange
        static DateTime D(int day) => new(2027, 3, day);
        var day = D(5).AddHours(11);
        var source = new ObservableCollection<DateTime>(Enumerable.Repeat(day, initial));
        var calendar = new Calendar
        {
            SelectionMode = CalendarSelectionMode.MultipleRange,
            SelectedDates = source,
        };
        var changes = new List<SelectionChangedEventArgs>();
        calendar.SelectedDatesChanged += (_, e) => changes.Add(e);

        // Act
        if (final == 0)
        {
            source.Clear();
        }
        else if (final < initial)
        {
            source.RemoveAt(0);
        }
        else
        {
            source.Add(day);
        }

        // Assert
        var change = Assert.Single(changes);
        Assert.Equal(
            Enumerable.Repeat(day, Math.Max(final - initial, 0)),
            change.AddedItems.Cast<DateTime>()
        );
        Assert.Equal(
            Enumerable.Repeat(day, Math.Max(initial - final, 0)),
            change.RemovedItems.Cast<DateTime>()
        );
    }

    [AvaloniaFact]
    public void SelectedDates_ReplacedWithDuplicates_PreservesDeltaOrderAndTimes()
    {
        // Arrange
        var morning = new DateTime(2027, 3, 5, 8, 0, 0);
        var evening = morning.AddHours(10);
        var next = morning.AddDays(1);
        var calendar = new Calendar
        {
            SelectedDates = new List<DateTime> { morning, evening, morning, next },
        };
        var changes = new List<SelectionChangedEventArgs>();
        calendar.SelectedDatesChanged += (_, e) => changes.Add(e);

        // Act
        calendar.SelectedDates = new List<DateTime> { next, next, evening, evening };

        // Assert
        var change = Assert.Single(changes);
        Assert.Equal(new[] { morning, morning }, change.RemovedItems.Cast<DateTime>());
        Assert.Equal(new[] { next, evening }, change.AddedItems.Cast<DateTime>());
    }

    [AvaloniaTheory]
    [InlineData(false)]
    [InlineData(true)]
    public void SelectedDates_IndependentObserver_PostsCorrectionAfterNotification(bool before)
    {
        // Arrange
        static DateTime D(int day) => new(2027, 3, day);
        var source = new ObservableCollection<DateTime>();
        var calendar = new Calendar();
        void Correct(object? sender, NotifyCollectionChangedEventArgs args)
        {
            if (source.Count > 0 && source[0] == D(9))
            {
                Dispatcher.UIThread.Post(() =>
                {
                    if (
                        ReferenceEquals(calendar.SelectedDates, source)
                        && source.Count > 0
                        && source[0] == D(9)
                    )
                    {
                        calendar.SelectedDate = D(10);
                    }
                });
            }
        }

        if (before)
        {
            source.CollectionChanged += Correct;
        }
        calendar.SelectedDates = source;
        if (!before)
        {
            source.CollectionChanged += Correct;
        }

        // Act
        source.Add(D(9));
        var beforeDispatch = source.ToArray();
        Dispatcher.UIThread.RunJobs();

        // Assert
        Assert.Equal(D(9), Assert.Single(beforeDispatch));
        Assert.Equal(D(10), Assert.Single(source));
        Assert.Equal(D(10), calendar.SelectedDate);
    }

    [AvaloniaFact]
    public void SelectedDate_ObserverThrowsTwice_RestoresOriginalDate()
    {
        // Arrange
        static DateTime D(int day) => new(2027, 3, day);
        var source = new ObservableCollection<DateTime> { D(5) };
        var calendar = new Calendar { SelectedDates = source };
        var changes = new List<SelectionChangedEventArgs>();
        calendar.SelectedDatesChanged += (_, e) => changes.Add(e);
        source.CollectionChanged += (_, _) =>
        {
            if (source[0].Day is 9 or 10)
            {
                calendar.SelectedDate = source[0].AddDays(1);
                throw new InvalidOperationException();
            }
        };

        // Act
        var error = Xunit.Record.Exception(() => calendar.SelectedDate = D(9));
        var afterFailure = source.ToArray();
        calendar.SelectedDate = D(5);

        // Assert
        Assert.IsType<InvalidOperationException>(error);
        Assert.Equal(D(10), Assert.Single(afterFailure));
        Assert.Empty(changes);

        Assert.Equal(D(5), calendar.SelectedDate);
        Assert.Equal(D(5), Assert.Single(source));
    }

    [AvaloniaFact]
    public void SetDate_RecoveryInterruptedByObserver_NextEditPublishesFromOriginalSelection()
    {
        // Arrange
        static DateTime D(int day) => new(2027, 3, day);
        var selection = new CalendarSelection(new CalendarContext(CultureInfo.InvariantCulture));
        var source = new ObservableCollection<DateTime> { D(5) };
        selection.SetSource(source, false);
        var changes = new List<(DateTime[] Removed, DateTime[] Added)>();
        selection.Changed += (removed, added) => changes.Add((removed, added));
        selection.Synchronizing += () =>
        {
            if (selection.SelectedDate is { Day: 9 or 10 } day)
            {
                selection.SetDate(day.AddDays(1));
                throw new InvalidOperationException();
            }
        };

        // Act
        var error = Xunit.Record.Exception(() => selection.SetDate(D(9)));
        var afterFailure = source.ToArray();
        var recoveryChanges = changes.ToArray();

        source[0] = D(12);

        // Assert
        Assert.IsType<InvalidOperationException>(error);
        Assert.Equal(D(10), Assert.Single(afterFailure));
        Assert.Empty(recoveryChanges);
        Assert.Equal(D(12), selection.SelectedDate);
        var change = Assert.Single(changes);
        Assert.Equal(D(5), Assert.Single(change.Removed));
        Assert.Equal(D(12), Assert.Single(change.Added));
    }

    [AvaloniaFact]
    public void SelectRange_CollectionObserverCorrectsDate_PublishesFinalSelectionOnce()
    {
        // Arrange
        static DateTime D(int day) => new(2027, 3, day);
        var source = new ObservableCollection<DateTime>();
        var calendar = new Calendar
        {
            SelectionMode = CalendarSelectionMode.SingleRange,
            SelectedDates = source,
        };
        var changes = new List<SelectionChangedEventArgs>();
        calendar.SelectedDatesChanged += (_, e) => changes.Add(e);
        source.CollectionChanged += (_, _) =>
        {
            if (source.Count == 2)
            {
                calendar.SelectedDate = D(9);
            }
        };

        // Act
        calendar.SelectRange(D(5), D(7));

        // Assert
        Assert.Equal(D(9), Assert.Single(source));
        Assert.Equal(D(9), calendar.SelectedDate);
        var change = Assert.Single(changes);
        Assert.Equal(D(9), Assert.Single(change.AddedItems.Cast<DateTime>()));
        Assert.Empty(change.RemovedItems);
    }

    [Fact]
    public void Choose_SameDateAsPendingStart_EndsSequenceWithoutNotification()
    {
        // Arrange
        var selection = new CalendarSelection(new CalendarContext(CultureInfo.InvariantCulture));
        selection.SetMode(CalendarSelectionMode.SingleRange);
        var first = new DateTime(2027, 3, 5);
        var next = first.AddDays(3);
        selection.ChooseTap(first, first);
        var changes = 0;
        selection.Changed += (_, _) => changes++;

        // Act
        selection.Choose(first, first);
        var directChanges = changes;
        selection.ChooseTap(next, first);

        // Assert
        Assert.Equal(0, directChanges);
        Assert.Equal(next, Assert.Single(selection.SelectedDates));
    }

    [Fact]
    public void ChooseTap_SameSourceDuringTapAndRejectedReplacement_PreservesRangeStart()
    {
        // Arrange
        static DateTime D(int day) => new(2027, 3, day);
        var selection = new CalendarSelection(new CalendarContext(CultureInfo.InvariantCulture));
        selection.SetMode(CalendarSelectionMode.SingleRange);
        var source = selection.SelectedDates;
        selection.Changed += (_, _) => selection.SetSource(source, true);

        // Act
        var first = selection.ChooseTap(D(5), D(5));
        var error = Xunit.Record.Exception(() => selection.SetSource(new DateTime[1], false));
        var second = selection.ChooseTap(D(7), D(5));

        // Assert
        Assert.IsType<NotSupportedException>(error);
        Assert.True(first);
        Assert.True(second);
        Assert.Equal([D(5), D(6), D(7)], source);
    }

    [Fact]
    public void ChooseTap_RejectedEndpoint_PreservesPendingStart()
    {
        // Arrange
        var context = new CalendarContext(CultureInfo.InvariantCulture);
        var selection = new CalendarSelection(context);
        selection.SetMode(CalendarSelectionMode.SingleRange);
        var first = new DateTime(2027, 3, 5);
        var blocked = first.AddDays(5);
        context.BlackoutDates.Add(new CalendarDateRange(blocked));
        selection.ChooseTap(first, first);

        // Act
        var blockedAccepted = selection.ChooseTap(blocked, first);
        var accepted = selection.ChooseTap(first.AddDays(2), first);

        // Assert
        Assert.False(blockedAccepted);
        Assert.True(accepted);
        Assert.Equal(new[] { 5, 6, 7 }, selection.SelectedDates.Select(date => date.Day));
    }

    [AvaloniaFact]
    public void Drag_PendingTap_UsesDragStartAndEndsSequence()
    {
        // Arrange
        using var view = new CalendarView(new DateTime(2027, 3, 1));
        var calendar = view.Calendar;
        calendar.SelectionMode = CalendarSelectionMode.SingleRange;
        view.Click(view.Day(5));

        // Act
        view.Window.MouseDown(view.Center(view.Day(12)), MouseButton.Left);
        view.Window.MouseMove(view.Center(view.Day(14)), RawInputModifiers.LeftMouseButton);
        view.Window.MouseUp(view.Center(view.Day(14)), MouseButton.Left);
        var dragged = calendar.SelectedDates.ToArray();
        view.Click(view.Day(17));

        // Assert
        Assert.Equal(new[] { 12, 13, 14 }, dragged.Select(day => day.Day));
        Assert.Equal(17, Assert.Single(calendar.SelectedDates).Day);
    }

    [AvaloniaFact]
    public void ShiftClick_PendingAdditionalRange_CompletesRangeFromLastControlClick()
    {
        // Arrange
        using var view = new CalendarView(new DateTime(2027, 3, 1));
        var calendar = view.Calendar;
        calendar.SelectionMode = CalendarSelectionMode.MultipleRange;
        view.Click(view.Day(5));
        view.Click(view.Day(6));
        view.Click(view.Day(12), RawInputModifiers.Control);

        // Act
        view.Click(view.Day(13), RawInputModifiers.Control | RawInputModifiers.Shift);

        // Assert
        Assert.Equal(new[] { 5, 6, 12, 13 }, calendar.SelectedDates.Select(day => day.Day));
    }

    [AvaloniaFact]
    public void ControlShiftRight_PendingAdditionalRange_ExtendsOnlyLastRange()
    {
        // Arrange
        using var view = new CalendarView(new DateTime(2027, 3, 1));
        var calendar = view.Calendar;
        calendar.SelectionMode = CalendarSelectionMode.MultipleRange;
        view.Click(view.Day(5));
        view.Click(view.Day(7));
        view.Click(view.Day(15), RawInputModifiers.Control);
        calendar.Focus();
        const RawInputModifiers modifiers = RawInputModifiers.Control | RawInputModifiers.Shift;

        // Act
        PressRight(view, modifiers);
        var first = calendar.SelectedDates.ToArray();
        PressRight(view, modifiers);

        // Assert
        Assert.Equal(new[] { 5, 6, 7, 15, 16 }, first.Select(day => day.Day));
        Assert.Equal(new[] { 5, 6, 7, 15, 16, 17 }, calendar.SelectedDates.Select(day => day.Day));
    }

    [AvaloniaTheory]
    [InlineData(true)]
    [InlineData(false)]
    public void ShiftExtension_BlockedSingleRangeStart_PreservesRangeUntilNextTap(bool keyboard)
    {
        // Arrange
        using var view = new CalendarView(new DateTime(2027, 3, 1));
        var calendar = view.Calendar;
        calendar.SelectionMode = CalendarSelectionMode.SingleRange;
        var source = new ObservableCollection<CalendarDateRange>();
        calendar.BlackoutDatesSource = source;
        view.Click(view.Day(5));
        view.Click(view.Day(9));
        source.Add(new CalendarDateRange(new DateTime(2027, 3, 5)));
        calendar.Focus();
        view.Layout();

        // Act
        if (keyboard)
        {
            PressRight(view, RawInputModifiers.Shift);
        }
        else
        {
            view.Click(view.Day(12), RawInputModifiers.Shift);
        }
        var retained = calendar.SelectedDates.ToArray();
        var invalid = calendar.HasInvalidSelection;
        view.Click(view.Day(15));

        // Assert
        Assert.Equal(new[] { 5, 6, 7, 8, 9 }, retained.Select(day => day.Day));
        Assert.True(invalid);
        Assert.Equal(15, Assert.Single(calendar.SelectedDates).Day);
        Assert.False(calendar.HasInvalidSelection);
    }

    [AvaloniaFact]
    public void SelectedDatesChanged_RangeCompleted_ReportsUpdatedHighlight()
    {
        // Arrange
        using var view = new CalendarView(new DateTime(2027, 3, 1));
        var calendar = view.Calendar;
        calendar.SelectionMode = CalendarSelectionMode.SingleRange;
        view.Click(view.Day(10));
        var highlighted = false;
        calendar.SelectedDatesChanged += (_, _) => highlighted = view.Day(12).IsSelected;

        // Act
        view.Click(view.Day(12));

        // Assert
        Assert.True(highlighted);
    }

    [AvaloniaFact]
    public void SelectedDatesChanged_InvalidSelectionCorrected_PublishesOnlyFinalDelta()
    {
        // Arrange
        var calendar = new Calendar();
        var blocked = new DateTime(2027, 3, 9);
        var corrected = blocked.AddDays(1);
        calendar.BlackoutDates.Add(new CalendarDateRange(blocked));
        var changes = new List<SelectionChangedEventArgs>();
        calendar.SelectedDatesChanged += (_, e) => changes.Add(e);
        calendar.PropertyChanged += (_, e) =>
        {
            if (e.Property == Calendar.HasInvalidSelectionProperty && calendar.HasInvalidSelection)
            {
                calendar.SelectedDate = corrected;
            }
        };

        // Act
        calendar.SelectedDate = blocked;

        // Assert
        Assert.Equal(corrected, Assert.Single(calendar.SelectedDates));
        Assert.False(calendar.HasInvalidSelection);
        var change = Assert.Single(changes);
        Assert.Empty(change.RemovedItems);
        Assert.Equal(corrected, Assert.Single(change.AddedItems.Cast<DateTime>()));
    }

    [AvaloniaFact]
    public void SelectedDatesChanged_CollectionObserverCorrectsDate_PublishesOnlyFinalDelta()
    {
        // Arrange
        var previous = new DateTime(2027, 3, 5);
        var calendar = new Calendar { SelectedDate = previous };
        var proposed = new DateTime(2027, 3, 9);
        var corrected = proposed.AddDays(1);
        var changes = new List<SelectionChangedEventArgs>();
        calendar.SelectedDatesChanged += (_, e) => changes.Add(e);
        var observed = new List<DateTime>();
        var source = (INotifyCollectionChanged)calendar.SelectedDates;
        source.CollectionChanged += (_, _) => observed.Add(calendar.SelectedDates[0]);
        source.CollectionChanged += (_, _) =>
        {
            if (calendar.SelectedDate == proposed)
            {
                calendar.SelectedDate = corrected;
            }
        };

        // Act
        calendar.SelectedDate = proposed;

        // Assert
        Assert.Equal(new[] { proposed, corrected }, observed);
        Assert.Equal(corrected, Assert.Single(calendar.SelectedDates));
        var change = Assert.Single(changes);
        Assert.Equal(previous, Assert.Single(change.RemovedItems.Cast<DateTime>()));
        Assert.Equal(corrected, Assert.Single(change.AddedItems.Cast<DateTime>()));
    }

    [AvaloniaFact]
    public void SelectedDate_SourceReplacedDuringWrite_UsesNewListWithSameFirstDay()
    {
        // Arrange
        static DateTime D(int day) => new(2027, 3, day);
        var source = new ObservableCollection<DateTime> { D(5) };
        var replacement = new ObservableCollection<DateTime> { D(5), D(6) };
        var calendar = new Calendar { SelectedDates = source };
        var changes = new List<SelectionChangedEventArgs>();
        calendar.SelectedDatesChanged += (_, e) => changes.Add(e);
        source.CollectionChanged += (_, _) => calendar.SelectedDates = replacement;

        // Act
        calendar.SelectedDate = D(9);

        // Assert
        Assert.Same(replacement, calendar.SelectedDates);
        Assert.Equal(new[] { D(5), D(6) }, replacement);
        Assert.Equal(D(5), calendar.SelectedDate);
        var change = Assert.Single(changes);
        Assert.Equal(D(6), Assert.Single(change.AddedItems.Cast<DateTime>()));
        Assert.Empty(change.RemovedItems);
    }

    [AvaloniaTheory]
    [InlineData(false, false)]
    [InlineData(true, false)]
    [InlineData(false, true)]
    public void SelectedDates_ExternalEditCorrected_AppliesAfterNotificationUnlessSuperseded(
        bool replace,
        bool edit
    )
    {
        // Arrange
        static DateTime D(int day) => new(2027, 3, day);
        var source = new ObservableCollection<DateTime>();
        var calendar = new Calendar { SelectedDates = source };
        var changes = new List<SelectionChangedEventArgs>();
        calendar.SelectedDatesChanged += (_, e) => changes.Add(e);
        var notifications = 0;
        source.CollectionChanged += (_, _) => notifications++;
        calendar.PropertyChanged += (_, e) =>
        {
            if (e.Property == Calendar.SelectedDateProperty && calendar.SelectedDate == D(9))
            {
                calendar.SelectedDate = D(10);
            }
        };

        // Act
        source.Add(D(9));
        var pendingChanges = changes.ToArray();
        var pendingSource = source.ToArray();
        if (replace)
        {
            calendar.SelectedDates = new ObservableCollection<DateTime> { D(12), D(15) };
        }
        else if (edit)
        {
            source[0] = D(11);
        }
        var beforeDispatch = changes.Count;
        Dispatcher.UIThread.RunJobs();

        var firstNotifications = notifications;
        var selected = calendar.SelectedDate;
        var eventCount = changes.Count;
        var sourceDates = source.ToArray();
        var activeDates = calendar.SelectedDates.ToArray();
        Dispatcher.UIThread.RunJobs();

        // Assert
        Assert.Empty(pendingChanges);
        Assert.Equal(D(9), Assert.Single(pendingSource));
        Assert.Equal(replace || edit ? 1 : 0, beforeDispatch);
        var finalDay = edit ? D(11) : D(10);
        var expected = replace ? new[] { D(12), D(15) } : new[] { finalDay };
        Assert.Equal(replace ? 1 : 2, firstNotifications);
        Assert.Equal(replace ? D(9) : finalDay, Assert.Single(sourceDates));
        Assert.Equal(expected, activeDates);
        Assert.Equal(expected[0], selected);
        var change = Assert.Single(changes);
        Assert.Equal(expected, change.AddedItems.Cast<DateTime>());
        Assert.Empty(change.RemovedItems);
        Assert.Equal(eventCount, changes.Count);
        Assert.Equal(sourceDates, source);
        Assert.Equal(activeDates, calendar.SelectedDates);
        Assert.Equal(replace ? 1 : 2, notifications);
    }

    [AvaloniaFact]
    public void SelectedDates_TwoDeferredCorrections_OnlyLatestCallbackWrites()
    {
        // Arrange
        static DateTime D(int day) => new(2027, 3, day);
        var source = new ObservableCollection<DateTime>();
        var calendar = new Calendar { SelectedDates = source };
        var changes = new List<SelectionChangedEventArgs>();
        calendar.SelectedDatesChanged += (_, e) => changes.Add(e);
        calendar.PropertyChanged += (_, e) =>
        {
            if (
                e.Property == Calendar.SelectedDateProperty
                && calendar.SelectedDate is { Day: 9 or 11 } date
            )
            {
                calendar.SelectedDate = date.AddDays(1);
            }
        };

        // Act
        source.Add(D(9));
        DateTime? betweenCallbacks = null;
        Dispatcher.UIThread.Post(() => betweenCallbacks = source[0]);
        source[0] = D(11);
        var pending = changes.ToArray();
        Dispatcher.UIThread.RunJobs();

        // Assert
        Assert.Empty(pending);
        Assert.Equal(D(11), betweenCallbacks);
        Assert.Equal(D(12), Assert.Single(source));
        Assert.Equal(D(12), calendar.SelectedDate);
        var change = Assert.Single(changes);
        Assert.Equal(D(12), Assert.Single(change.AddedItems));
        Assert.Empty(change.RemovedItems);
    }

    [AvaloniaTheory]
    [InlineData(5)]
    [InlineData(8)]
    public void SelectedDates_SourceReplacedDuringPress_CancelsClickOrDrag(int releaseDay)
    {
        // Arrange
        static DateTime D(int day) => new(2027, 3, day);
        using var view = new CalendarView(D(1));
        var calendar = view.Calendar;
        calendar.SelectionMode = CalendarSelectionMode.SingleRange;
        calendar.SelectedDates = new List<DateTime> { D(3) };
        var replacement = new List<DateTime> { D(15), D(16) };

        // Act
        view.Window.MouseDown(view.Center(view.Day(5)), MouseButton.Left);
        calendar.SelectedDates = replacement;
        view.Window.MouseUp(view.Center(view.Day(releaseDay)), MouseButton.Left);

        // Assert
        Assert.Same(replacement, calendar.SelectedDates);
        Assert.Equal(new[] { D(15), D(16) }, replacement);
        Assert.Equal(D(15), calendar.SelectedDate);
    }

    [AvaloniaFact]
    public void SelectedDates_ClearedDuringDateChange_KeepsPropertyInSync()
    {
        // Arrange
        var calendar = new Calendar();
        calendar.PropertyChanged += (_, e) =>
        {
            if (e.Property == Calendar.SelectedDateProperty && calendar.SelectedDate.HasValue)
            {
                calendar.SelectedDates.Clear();
            }
        };
        var changes = 0;
        calendar.SelectedDatesChanged += (_, _) => changes++;

        // Act
        calendar.SelectedDates.Add(new DateTime(2027, 3, 1));

        // Assert
        Assert.Null(calendar.SelectedDate);
        Assert.Empty(calendar.SelectedDates);
        Assert.Equal(0, changes);
    }

    [AvaloniaTheory]
    [InlineData(CalendarSelectionMode.SingleRange)]
    [InlineData(CalendarSelectionMode.MultipleRange)]
    public void PointerSelection_HoverBetweenClicks_PublishesOnlyTwoEndpointChanges(
        CalendarSelectionMode mode
    )
    {
        // Arrange
        using var view = new CalendarView(new DateTime(2026, 3, 1));
        var calendar = view.Calendar;
        calendar.SelectionMode = mode;
        calendar.SelectRange(calendar.DisplayDate, calendar.DisplayDate.AddDays(4));
        var events = 0;
        calendar.SelectedDatesChanged += (_, _) => events++;

        // Act
        view.Click(view.Day(10));
        var first = calendar.SelectedDates.ToArray();
        view.Window.MouseMove(view.Center(view.Day(15)));
        var hovered = calendar.SelectedDates.ToArray();
        var eventsAfterHover = events;
        view.Click(view.Day(20));

        // Assert
        Assert.Equal(new DateTime(2026, 3, 10), Assert.Single(first));
        Assert.Equal(first, hovered);
        Assert.Equal(1, eventsAfterHover);
        Assert.Equal(Enumerable.Range(10, 11), calendar.SelectedDates.Select(d => d.Day));
        Assert.Equal(2, events);
    }

    [AvaloniaFact]
    public void TouchSelection_SecondRange_ReplacesFirstRange()
    {
        // Arrange
        using var view = new CalendarView(new DateTime(2026, 3, 1));
        var calendar = view.Calendar;
        calendar.SelectionMode = CalendarSelectionMode.MultipleRange;

        // Act
        foreach (var day in new[] { 10, 12, 17, 20 })
        {
            var point = view.Center(view.Day(day));
            var pointer = view.Window.TouchBegin(point);
            view.Window.TouchEnd(pointer, point);
        }

        // Assert
        Assert.Equal(Enumerable.Range(17, 4), calendar.SelectedDates.Select(d => d.Day));
    }

    [AvaloniaFact]
    public void ControlClick_SecondRange_PreservesFirstRange()
    {
        // Arrange
        using var view = new CalendarView(new DateTime(2026, 3, 1));
        var calendar = view.Calendar;
        calendar.SelectionMode = CalendarSelectionMode.MultipleRange;
        view.Click(view.Day(10));
        view.Click(view.Day(12));

        // Act
        view.Click(view.Day(17), RawInputModifiers.Control);
        view.Click(view.Day(20), RawInputModifiers.Control);

        // Assert
        Assert.Equal(
            new[] { 10, 11, 12, 17, 18, 19, 20 },
            calendar.SelectedDates.Select(d => d.Day)
        );
    }

    [AvaloniaFact]
    public void DayClick_TapRangeDisabled_SelectsOnlyLastDay()
    {
        // Arrange
        using var view = new CalendarView(new DateTime(2026, 3, 1));
        var calendar = view.Calendar;
        calendar.SelectionMode = CalendarSelectionMode.SingleRange;
        calendar.AllowTapRangeSelection = false;

        // Act
        view.Click(view.Day(5));
        view.Click(view.Day(10));

        // Assert
        Assert.Equal(10, Assert.Single(calendar.SelectedDates).Day);
    }

    [AvaloniaFact]
    public void Drag_TapRangeDisabled_SelectsAllDaysBetweenEndpoints()
    {
        // Arrange
        using var view = new CalendarView(new DateTime(2026, 3, 1));
        var calendar = view.Calendar;
        calendar.SelectionMode = CalendarSelectionMode.SingleRange;
        calendar.AllowTapRangeSelection = false;
        view.Click(view.Day(5));
        view.Click(view.Day(10));

        // Act
        view.Window.MouseDown(view.Center(view.Day(12)), MouseButton.Left);
        view.Window.MouseMove(view.Center(view.Day(17)), RawInputModifiers.LeftMouseButton);
        view.Window.MouseUp(view.Center(view.Day(17)), MouseButton.Left);

        // Assert
        Assert.Equal(Enumerable.Range(12, 6), calendar.SelectedDates.Select(d => d.Day));
    }

    [AvaloniaFact]
    public void DayClick_SelectionDisabled_LeavesSelectionIntact()
    {
        // Arrange
        using var view = new CalendarView(new DateTime(2026, 3, 1));
        var calendar = view.Calendar;
        calendar.SelectionMode = CalendarSelectionMode.SingleRange;
        calendar.AllowTapRangeSelection = false;
        calendar.SelectRange(calendar.DisplayDate.AddDays(11), calendar.DisplayDate.AddDays(16));

        // Act
        calendar.SelectionMode = CalendarSelectionMode.None;
        view.Click(view.Day(7));

        // Assert
        Assert.Equal(Enumerable.Range(12, 6), calendar.SelectedDates.Select(date => date.Day));
    }

    [AvaloniaFact]
    public void SingleRange_BlackoutBetweenEndpoints_StopsBeforeBlockedDayInBothDirections()
    {
        // Arrange
        using var view = new CalendarView(new DateTime(2027, 2, 1));
        var calendar = view.Calendar;
        calendar.BlackoutDates.Add(new CalendarDateRange(new DateTime(2027, 2, 10)));
        calendar.SelectionMode = CalendarSelectionMode.SingleRange;

        // Act
        view.Click(view.Day(5));
        view.Click(view.Day(17));
        var forward = calendar.SelectedDates.Select(d => d.Day).ToArray();
        view.Click(view.Day(17));
        view.Click(view.Day(5));

        // Assert
        Assert.False(view.Day(10).IsEnabled);
        Assert.Equal(Enumerable.Range(5, 5), forward);
        Assert.Equal(Enumerable.Range(11, 7).Reverse(), calendar.SelectedDates.Select(d => d.Day));
    }

    [AvaloniaFact]
    public void MultipleRange_BlackoutBetweenEndpoints_SkipsDayAndMarksBothEdges()
    {
        // Arrange
        using var view = new CalendarView(new DateTime(2027, 2, 1));
        var calendar = view.Calendar;
        calendar.BlackoutDates.Add(new CalendarDateRange(new DateTime(2027, 2, 10)));
        calendar.SelectionMode = CalendarSelectionMode.MultipleRange;

        // Act
        view.Click(view.Day(5));
        view.Click(view.Day(17));

        // Assert
        Assert.Equal(12, calendar.SelectedDates.Count);
        Assert.Contains(":end", view.Day(9).Classes);
        Assert.Contains(":start", view.Day(11).Classes);
        Assert.DoesNotContain(":start", view.Day(8).Classes);
    }

    [AvaloniaFact]
    public void SelectedDates_DuplicateThenFirstDayRemoved_UpdatesSelectedDate()
    {
        // Arrange
        using var view = new CalendarView(new DateTime(2027, 2, 1));
        var calendar = view.Calendar;
        calendar.BlackoutDates.Add(new CalendarDateRange(new DateTime(2027, 2, 10)));
        calendar.SelectionMode = CalendarSelectionMode.MultipleRange;
        view.Click(view.Day(5));
        view.Click(view.Day(17));

        // Act
        calendar.SelectedDates.Add(new DateTime(2027, 2, 5, 12, 0, 0));
        var count = calendar.SelectedDates.Count;
        calendar.SelectedDates.RemoveAt(0);

        // Assert
        Assert.Equal(13, count);
        Assert.True(view.Day(5).IsSelected);
        Assert.Equal(6, calendar.SelectedDate?.Day);
    }

    [AvaloniaFact]
    public void SelectedDate_AssignedThenCleared_ReplacesRangeThenEmptiesCollection()
    {
        // Arrange
        using var view = new CalendarView(new DateTime(2027, 2, 1));
        var calendar = view.Calendar;
        calendar.BlackoutDates.Add(new CalendarDateRange(new DateTime(2027, 2, 10)));
        calendar.SelectionMode = CalendarSelectionMode.MultipleRange;
        view.Click(view.Day(5));
        view.Click(view.Day(17));
        calendar.SelectedDates.RemoveAt(0);

        // Act
        calendar.SelectedDate = new DateTime(2027, 2, 21);
        var replaced = calendar.SelectedDates.ToArray();
        calendar.SelectedDate = null;

        // Assert
        Assert.Equal(21, Assert.Single(replaced).Day);
        Assert.Empty(calendar.SelectedDates);
    }

    [AvaloniaFact]
    public void DisplayBounds_ReverseRange_ExpandToIncludeAllSelectedDays()
    {
        // Arrange
        var calendar = new Calendar { SelectionMode = CalendarSelectionMode.MultipleRange };
        var first = new DateTime(2027, 3, 5);
        var last = first.AddDays(4);
        calendar.SelectRange(last, first);

        // Act
        calendar.DisplayDateStart = first.AddDays(1);
        calendar.DisplayDateEnd = last.AddDays(-1);

        // Assert
        Assert.Equal(first, calendar.DisplayDateStart);
        Assert.Equal(last, calendar.DisplayDateEnd);
        Assert.Equal(last, calendar.SelectedDate);
        Assert.Equal(5, calendar.SelectedDates.Count);
    }

    [AvaloniaFact]
    public void BlackoutDates_ReplacementOverlapsSelection_PreservesSelectionAndMarksConflict()
    {
        // Arrange
        var calendar = new Calendar { SelectionMode = CalendarSelectionMode.MultipleRange };
        var first = new DateTime(2027, 3, 5);
        var last = first.AddDays(4);
        calendar.SelectRange(last, first);
        calendar.DisplayDateStart = first.AddDays(1);
        calendar.DisplayDateEnd = last.AddDays(-1);
        var original = new CalendarDateRange(last.AddDays(1));
        calendar.BlackoutDates.Add(original);
        var changes = 0;
        calendar.BlackoutDates.CollectionChanged += (_, _) => changes++;

        // Act
        calendar.BlackoutDates[0] = new CalendarDateRange(first.AddDays(2));

        // Assert
        Assert.True(calendar.BlackoutDates.Contains(first.AddDays(2)));
        Assert.Equal(1, changes);
        Assert.Contains(":invalid-selection", calendar.Classes);
        Assert.Equal(last, calendar.SelectedDate);
        Assert.Equal(5, calendar.SelectedDates.Count);
    }

    [AvaloniaFact]
    public void TapRange_CalendarChangedInPlace_StartsNewRange()
    {
        // Arrange
        using var view = new CalendarView(new DateTime(2027, 3, 1));
        var calendar = view.Calendar;
        var culture = new CultureInfo("ja-JP");
        calendar.Culture = culture;
        calendar.SelectionMode = CalendarSelectionMode.SingleRange;
        view.Click(view.Day(5));

        // Act
        culture.DateTimeFormat.Calendar = new JapaneseCalendar();
        view.Click(view.Day(10));

        // Assert
        Assert.Equal(new DateTime(2027, 3, 10), Assert.Single(calendar.SelectedDates));
    }

    [AvaloniaFact]
    public void DisplayDate_OutsideBounds_ClampsToNearestEndpoint()
    {
        // Arrange
        using var view = new CalendarView(new DateTime(2026, 3, 1));
        var calendar = view.Calendar;
        var start = new DateTime(2026, 3, 7);

        // Act
        calendar.DisplayDateStart = start;
        calendar.DisplayDateEnd = start.AddDays(5);
        var lower = calendar.DisplayDate;
        calendar.DisplayDate = start.AddMonths(1);

        // Assert
        Assert.Equal(start, lower);
        Assert.Equal(start.AddDays(5), calendar.DisplayDate);
    }

    [AvaloniaFact]
    public void SelectedDate_BeforeAdjustedStart_ExpandsStartAndKeepsDisplay()
    {
        // Arrange
        using var view = new CalendarView(new DateTime(2026, 3, 1));
        var calendar = view.Calendar;
        var start = new DateTime(2026, 3, 7);
        calendar.DisplayDateStart = start;
        calendar.DisplayDateEnd = start.AddDays(5);
        calendar.SelectedDate = start;

        // Act
        calendar.DisplayDateStart = start.AddDays(1);
        var adjustedStart = calendar.DisplayDateStart;
        calendar.SelectedDate = start.AddDays(-1);

        // Assert
        Assert.Equal(start, adjustedStart);
        Assert.Equal(start.AddDays(-1), calendar.DisplayDateStart);
        Assert.Equal(start.AddDays(5), calendar.DisplayDateEnd);
        Assert.Equal(start.AddDays(-1), calendar.SelectedDate);
        Assert.Equal(start, calendar.DisplayDate);
    }

    [AvaloniaFact]
    public void BlackoutDates_AddingSelectedDay_PreservesSelectionAndDisablesDay()
    {
        // Arrange
        using var view = new CalendarView(new DateTime(2026, 3, 1));
        var calendar = view.Calendar;
        var start = new DateTime(2026, 3, 7);
        calendar.DisplayDateStart = start;
        calendar.DisplayDateEnd = start.AddDays(5);
        calendar.SelectedDate = start;
        var changes = 0;
        calendar.SelectedDatesChanged += (_, _) => changes++;

        // Act
        calendar.BlackoutDates.Add(new CalendarDateRange(start));

        // Assert
        Assert.True(view.Day(7).IsSelected);
        Assert.False(view.Day(7).IsEnabled);
        Assert.Contains(":unavailable", view.Day(7).Classes);
        Assert.Equal(start, calendar.SelectedDate);
        Assert.Equal(0, changes);
    }

    [AvaloniaFact]
    public void SelectedDate_AlreadyBlocked_RestoresSelectionWithWarning()
    {
        // Arrange
        var calendar = new Calendar();
        var date = new DateTime(2027, 3, 9);
        calendar.BlackoutDates.Add(new CalendarDateRange(date));

        // Act
        calendar.SelectedDate = date;

        // Assert
        Assert.Equal(date, Assert.Single(calendar.SelectedDates));
        Assert.Contains(":invalid-selection", calendar.Classes);
    }

    [AvaloniaTheory]
    [InlineData(10, 15)]
    [InlineData(25, 10)]
    public void ChooseTap_BlackoutsChanged_ResetsOnlyBlockedStart(int blockedDay, int firstDay)
    {
        // Arrange
        using var view = new CalendarView(new DateTime(2027, 3, 1));
        var calendar = view.Calendar;
        calendar.SelectionMode = CalendarSelectionMode.SingleRange;
        view.Click(view.Day(10));

        // Act
        calendar.BlackoutDates.Add(new CalendarDateRange(new DateTime(2027, 3, blockedDay)));
        var retained = calendar.SelectedDate;
        view.Click(view.Day(15));

        // Assert
        Assert.Equal(new DateTime(2027, 3, 10), retained);
        Assert.Equal(firstDay, calendar.SelectedDates[0].Day);
        Assert.Equal(15, calendar.SelectedDates[^1].Day);
    }

    private static void PressRight(CalendarView view, RawInputModifiers modifiers)
    {
        view.Window.KeyPress(Key.Right, modifiers, PhysicalKey.None, null);
        view.Window.KeyRelease(Key.Right, modifiers, PhysicalKey.None, null);
        view.Layout();
    }

    private sealed class BrowseOnlyCalendar : Calendar
    {
        static BrowseOnlyCalendar()
        {
            SelectionModeProperty.OverrideDefaultValue<BrowseOnlyCalendar>(
                CalendarSelectionMode.None
            );
            MonthVisibleProperty.OverrideDefaultValue<BrowseOnlyCalendar>(false);
            DisplayDateStartProperty.OverrideDefaultValue<BrowseOnlyCalendar>(
                new DateTime(2027, 1, 1)
            );
            DisplayDateEndProperty.OverrideDefaultValue<BrowseOnlyCalendar>(
                new DateTime(2027, 12, 31)
            );
        }
    }
}
