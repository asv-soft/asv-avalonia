using System.Collections.ObjectModel;
using System.ComponentModel;
using Avalonia;
using Avalonia.Automation;
using Avalonia.Automation.Peers;
using Avalonia.Automation.Provider;
using Avalonia.Controls;
using Avalonia.Controls.Shapes;
using Avalonia.Data;
using Avalonia.Headless.XUnit;
using Avalonia.Input;
using Avalonia.Styling;
using Avalonia.VisualTree;
using Xunit;

namespace Asv.Avalonia.Test;

public class CalendarBlackoutTest
{
    private static readonly DateTime Day = new(2027, 3, 9);

    private sealed class SourceModel : INotifyPropertyChanged
    {
        public event PropertyChangedEventHandler? PropertyChanged;
        public ObservableCollection<CalendarDateRange>? Dates { get; private set; }

        public void Publish(ObservableCollection<CalendarDateRange> dates)
        {
            Dates = dates;
            PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(Dates)));
        }
    }

    [AvaloniaTheory]
    [InlineData(true)]
    [InlineData(false)]
    public void BlackoutDatesSource_LocalEntriesExist_RejectsBeforeChangeAndAllowsRetry(bool empty)
    {
        // Arrange
        var calendar = new Calendar();
        var local = calendar.BlackoutDates;
        var blocked = new CalendarDateRange(Day);
        local.Add(blocked);
        var source = new ObservableCollection<CalendarDateRange>();
        if (!empty)
        {
            source.Add(new CalendarDateRange(Day.AddDays(1)));
        }
        var notifications = 0;
        local.CollectionChanged += (_, _) => notifications++;

        // Act
        var error = Record.Exception(() =>
        {
            calendar.BlackoutDatesSource = source;
        });
        source.Add(new CalendarDateRange(Day.AddDays(2)));
        var rejected = calendar.BlackoutDatesSource;
        var original = local.ToArray();
        var beforeRetry = notifications;
        local.Clear();
        calendar.BlackoutDatesSource = source;

        // Assert
        Assert.IsType<InvalidOperationException>(error);
        Assert.Null(rejected);
        Assert.Same(blocked, Assert.Single(original));
        Assert.Equal(0, beforeRetry);
        Assert.Same(local, calendar.BlackoutDates);
        Assert.Same(source, calendar.BlackoutDatesSource);
        Assert.Equal(source.ToArray(), local);
        Assert.True(local.IsReadOnly);
    }

    [AvaloniaFact]
    public void BlackoutDatesSource_BindingRetriesAfterClear_UsesSameSource()
    {
        // Arrange
        var calendar = new Calendar();
        calendar.BlackoutDates.Add(new CalendarDateRange(Day));
        var model = new SourceModel();
        var source = new ObservableCollection<CalendarDateRange>();
        using var binding = calendar.Bind(
            Calendar.BlackoutDatesSourceProperty,
            new Binding(nameof(model.Dates)) { Source = model, Mode = BindingMode.OneWay }
        );

        // Act
        model.Publish(source);
        var rejected = calendar.BlackoutDatesSource;
        calendar.BlackoutDates.Clear();
        model.Publish(source);

        // Assert
        Assert.Null(rejected);
        Assert.Same(source, calendar.BlackoutDatesSource);
        Assert.True(calendar.BlackoutDates.IsReadOnly);
        Assert.Throws<InvalidOperationException>(() => calendar.BlackoutDates.AddDatesInPast());
        Assert.Throws<InvalidOperationException>(() => calendar.BlackoutDates.Clear());
    }

    [AvaloniaFact]
    public void BlackoutDatesSource_SharedThenReplaced_DetachesOnlyPreviousSource()
    {
        // Arrange
        var dates = new ObservableCollection<CalendarDateRange>();
        var first = new Calendar { SelectedDate = Day, BlackoutDatesSource = dates };
        var second = new Calendar { BlackoutDatesSource = dates, SelectedDate = Day.AddDays(1) };
        var changes = new List<bool>();
        first.PropertyChanged += (_, e) =>
        {
            if (e.Property == Calendar.HasInvalidSelectionProperty)
            {
                changes.Add(first.HasInvalidSelection);
            }
        };

        // Act
        dates.Add(new CalendarDateRange(Day));
        var otherConflict = second.HasInvalidSelection;
        dates.Add(new CalendarDateRange(Day.AddDays(1)));
        first.BlackoutDatesSource = new[] { new CalendarDateRange(Day.AddDays(2)) };
        var previousChanges = 0;
        first.BlackoutDates.CollectionChanged += (_, _) => previousChanges++;
        dates.RemoveAt(0);
        var detachedChanges = previousChanges;
        first.BlackoutDatesSource = dates.Where(_ => true);
        var copied = first.BlackoutDates.ToArray();
        first.BlackoutDatesSource = null;
        first.BlackoutDates.Add(new CalendarDateRange(Day.AddDays(3)));

        // Assert
        Assert.False(otherConflict);
        Assert.True(second.HasInvalidSelection);
        Assert.Equal([true, false], changes);
        Assert.Equal(0, detachedChanges);
        Assert.Equal(Day.AddDays(1), Assert.Single(copied).Start);
        Assert.False(first.BlackoutDates.IsReadOnly);
        Assert.Equal(Day.AddDays(3), Assert.Single(first.BlackoutDates).Start);
        Assert.Equal(Day, first.SelectedDate);
    }

    [AvaloniaTheory]
    [InlineData(true)]
    [InlineData(false)]
    public void SelectedDate_BindingAndBlackoutInEitherOrder_ShowsConflict(bool sourceFirst)
    {
        // Arrange
        var calendar = new Calendar();
        var model = new Calendar { SelectedDate = Day };
        CalendarDateRange[] dates = [new(Day)];
        if (sourceFirst)
        {
            calendar.BlackoutDatesSource = dates;
        }

        // Act
        using var binding = calendar.Bind(
            Calendar.SelectedDateProperty,
            new Binding(nameof(model.SelectedDate)) { Source = model, Mode = BindingMode.TwoWay }
        );
        if (!sourceFirst)
        {
            calendar.BlackoutDatesSource = dates;
        }

        // Assert
        Assert.Equal(Day, model.SelectedDate);
        Assert.Equal(Day, Assert.Single(calendar.SelectedDates));
        Assert.True(calendar.HasInvalidSelection);
    }

    [AvaloniaTheory]
    [InlineData(true)]
    [InlineData(false)]
    public void SelectedDates_BlockedDayBeyondEnd_ExpandsAndTracksConflict(bool blackoutFirst)
    {
        // Arrange
        static DateTime D(int day) => new(2027, 3, day);
        var calendar = new Calendar { DisplayDate = D(10), DisplayDateEnd = D(15) };
        var changes = 0;
        calendar.SelectedDatesChanged += (_, _) => changes++;
        if (blackoutFirst)
        {
            calendar.BlackoutDates.Add(new CalendarDateRange(D(20)));
        }

        // Act
        calendar.SelectedDates = new ObservableCollection<DateTime> { D(20).AddHours(1), D(2) };
        if (!blackoutFirst)
        {
            calendar.BlackoutDates.Add(new CalendarDateRange(D(20)));
        }

        var invalid = calendar.HasInvalidSelection;
        var marked = calendar.Classes.Contains(":invalid-selection");
        var start = calendar.DisplayDateStart;
        var end = calendar.DisplayDateEnd;
        var display = calendar.DisplayDate;
        var changesBeforeClear = changes;

        calendar.BlackoutDates.Clear();

        // Assert
        Assert.True(invalid);
        Assert.True(marked);
        Assert.Null(start);
        Assert.Equal(D(20), end);
        Assert.Equal(D(10), display);
        Assert.Equal(1, changesBeforeClear);
        Assert.False(calendar.HasInvalidSelection);
        Assert.DoesNotContain(":invalid-selection", calendar.Classes);
        Assert.Equal(1, changes);
        Assert.Equal(new[] { D(20).AddHours(1), D(2) }, calendar.SelectedDates);
    }

    [AvaloniaTheory]
    [InlineData(CalendarSelectionMode.None)]
    [InlineData(CalendarSelectionMode.SingleDate)]
    public void SelectedDates_BlockedTail_UsesDayRegardlessOfMode(CalendarSelectionMode mode)
    {
        // Arrange
        using var view = new CalendarView(Day);
        var calendar = view.Calendar;
        calendar.SelectionMode = mode;
        calendar.BlackoutDates.Add(new CalendarDateRange(Day));
        var dates = new ObservableCollection<DateTime>
        {
            Day.AddMonths(-1),
            Day.AddHours(7),
            Day.AddHours(9),
        };

        // Act
        calendar.SelectedDates = dates;

        var dayUnavailable = view.Day(9).Classes.Contains(":unavailable");
        var invalid = calendar.HasInvalidSelection;
        calendar.DisplayMode = CalendarMode.Year;
        var monthUnavailable = view.Period(3).Classes.Contains(":unavailable");
        dates.RemoveAt(1);
        var stillInvalid = calendar.HasInvalidSelection;
        dates.RemoveAt(1);

        // Assert
        Assert.True(dayUnavailable);
        Assert.True(invalid);
        Assert.True(monthUnavailable);
        Assert.True(stillInvalid);
        Assert.False(calendar.HasInvalidSelection);
        Assert.DoesNotContain(":unavailable", view.Period(3).Classes);
    }

    [AvaloniaFact]
    public void SelectedDates_BlockedIndividualEdits_PreserveFirstDateAndConflict()
    {
        // Arrange
        var calendar = new Calendar { SelectionMode = CalendarSelectionMode.MultipleRange };
        calendar.BlackoutDates.Add(new CalendarDateRange(Day, Day.AddDays(2)));
        var dates = calendar.SelectedDates;

        // Act
        dates.Add(Day);
        dates.Insert(0, Day.AddDays(1));
        dates[1] = Day.AddDays(2);
        dates.RemoveAt(0);
        calendar.SelectRange(Day.AddDays(3), Day);

        // Assert
        Assert.Equal([Day.AddDays(2), Day.AddDays(3)], dates.ToArray());
        Assert.Equal(Day.AddDays(2), calendar.SelectedDate);
        Assert.True(calendar.HasInvalidSelection);
    }

    [AvaloniaFact]
    public void SelectedDate_CorrectionRestoresNowBlockedDate_UpdatesConflictWithoutSelectionEvent()
    {
        // Arrange
        using var view = new CalendarView(Day);
        var calendar = view.Calendar;
        calendar.SelectedDate = Day;
        var changes = 0;
        calendar.SelectedDatesChanged += (_, _) => changes++;
        calendar.PropertyChanged += (_, change) =>
        {
            if (
                change.Property == Calendar.SelectedDateProperty
                && calendar.SelectedDate == Day.AddDays(1)
            )
            {
                calendar.BlackoutDates.Add(new CalendarDateRange(Day));
                calendar.SetCurrentValue(Calendar.SelectedDateProperty, Day);
            }
        };

        // Act
        view.Click(view.Day(10));

        // Assert
        Assert.Equal(Day, Assert.Single(calendar.SelectedDates));
        Assert.Equal(0, changes);
        Assert.True(calendar.HasInvalidSelection);
        Assert.Contains(":invalid-selection", calendar.Classes);
        Assert.Contains(":unavailable", view.Day(9).Classes);
    }

    [AvaloniaTheory]
    [InlineData(CalendarSelectionMode.SingleRange, 1, 0)]
    [InlineData(CalendarSelectionMode.SingleRange, -1, 0)]
    [InlineData(CalendarSelectionMode.MultipleRange, 1, 2)]
    [InlineData(CalendarSelectionMode.MultipleRange, -1, 2)]
    public void SelectRange_BlockedStart_RespectsModeAndDirection(
        CalendarSelectionMode mode,
        int direction,
        int count
    )
    {
        // Arrange
        var calendar = new Calendar { SelectionMode = mode };
        calendar.BlackoutDates.Add(new CalendarDateRange(Day));

        // Act
        calendar.SelectRange(Day, Day.AddDays(2 * direction));

        // Assert
        Assert.Equal(
            Enumerable.Range(1, count).Select(i => Day.AddDays(i * direction)),
            calendar.SelectedDates
        );
        Assert.False(calendar.HasInvalidSelection);
    }

    [AvaloniaTheory]
    [InlineData(CalendarSelectionMode.SingleRange, 4)]
    [InlineData(CalendarSelectionMode.MultipleRange, 3)]
    public void ChooseTap_PartiallyBlockedStartingMonth_RespectsSelectionMode(
        CalendarSelectionMode mode,
        int firstMonth
    )
    {
        // Arrange
        using var view = new CalendarView(Day);
        var calendar = view.Calendar;
        calendar.SelectionMode = mode;
        calendar.DayVisible = false;
        view.Click(view.Period(3));

        // Act
        calendar.BlackoutDates.Add(new CalendarDateRange(Day));
        var conflict = calendar.HasInvalidSelection;
        var marked = view.Period(3).Classes.Contains(":unavailable");
        view.Click(view.Period(4));

        // Assert
        Assert.True(conflict);
        Assert.True(marked);
        Assert.Equal(firstMonth, calendar.SelectedDates[0].Month);
        Assert.Equal(4, calendar.SelectedDates[^1].Month);
        Assert.False(calendar.HasInvalidSelection);
    }

    [AvaloniaFact]
    public void ControlClick_PendingAdditionalRangeBlocked_RestartsAtNextClick()
    {
        // Arrange
        using var view = new CalendarView(Day);
        var calendar = view.Calendar;
        calendar.SelectionMode = CalendarSelectionMode.MultipleRange;
        view.Click(view.Day(5));
        view.Click(view.Day(6));
        view.Click(view.Day(9), RawInputModifiers.Control);

        // Act
        calendar.BlackoutDates.Add(new CalendarDateRange(Day));
        view.Click(view.Day(12), RawInputModifiers.Control);

        // Assert
        Assert.Equal(new[] { 5, 6, 9, 12 }, calendar.SelectedDates.Select(day => day.Day));
        Assert.True(calendar.HasInvalidSelection);
    }

    [AvaloniaTheory]
    [InlineData(CalendarSelectionMode.SingleDate)]
    [InlineData(CalendarSelectionMode.SingleRange)]
    public void BlackoutDates_FocusedSelection_KeepsOutlineAndRejectsBlockedInput(
        CalendarSelectionMode mode
    )
    {
        // Arrange
        using var view = new CalendarView(Day);
        var calendar = view.Calendar;
        calendar.SelectionMode = mode;
        calendar.SelectedDate = Day;
        if (mode == CalendarSelectionMode.SingleRange)
        {
            calendar.SelectRange(Day, Day.AddDays(1));
        }
        var original = calendar.SelectedDates.ToArray();
        calendar.Focus(NavigationMethod.Tab);
        calendar.BlackoutDates.Add(new CalendarDateRange(Day, Day.AddDays(2)));
        var blocked = view.Day(11);
        var peer = (ISelectionItemProvider)ControlAutomationPeer.CreatePeerForElement(blocked);

        // Act
        view.Click(blocked);
        var error = Record.Exception(peer.Select);
        var marked = view.Day(9).GetVisualDescendants().OfType<Ellipse>().Single().IsVisible;
        calendar.DisplayDate = Day.AddMonths(1);
        view.Layout();

        // Assert
        Assert.IsType<ElementNotEnabledException>(error);
        Assert.Equal(original, calendar.SelectedDates);
        Assert.True(marked);
        Assert.True(calendar.HasInvalidSelection);
        Assert.DoesNotContain(view.Days, day => day.Classes.Contains(":unavailable"));
    }

    [AvaloniaTheory]
    [InlineData(false)]
    [InlineData(true)]
    public void BlackoutDates_ConflictsAcrossMonths_MarkOnlyAffectedCells(bool dark)
    {
        // Arrange
        using var view = new CalendarView(Day);
        view.Window.RequestedThemeVariant = dark ? ThemeVariant.Dark : ThemeVariant.Light;
        var calendar = view.Calendar;
        calendar.SelectionMode = CalendarSelectionMode.MultipleRange;
        calendar.SelectRange(Day.AddDays(-1), Day.AddDays(1));
        calendar.SelectedDates.Add(Day.AddMonths(1));
        calendar.BlackoutDates.Add(new CalendarDateRange(Day.AddDays(4)));
        calendar.BlackoutDates.Add(new CalendarDateRange(Day));
        calendar.BlackoutDates.Add(new CalendarDateRange(Day.AddMonths(1)));
        view.Layout();

        // Act
        var day = view.Day(9);
        var outline = day.GetVisualDescendants().OfType<Ellipse>().Single();
        var marked = outline.IsVisible;
        var help = AutomationProperties.GetHelpText(day);
        var continuous = day.Classes.Contains(":left") && day.Classes.Contains(":right");
        calendar.DisplayMode = CalendarMode.Year;
        var march = view.Period(3);
        var marchMarked = march.Classes.Contains(":unavailable");
        var navigable = march.IsEnabled;
        calendar.BlackoutDates.RemoveAt(1);
        var marchCleared = !march.Classes.Contains(":unavailable");
        var aprilMarked = view.Period(4).Classes.Contains(":unavailable");
        calendar.DisplayMode = CalendarMode.Decade;
        var yearMarked = view.Period(2027).Classes.Contains(":unavailable");
        calendar.BlackoutDates.RemoveAt(1);

        // Assert
        Assert.True(marked);
        Assert.False(string.IsNullOrEmpty(help));
        Assert.True(continuous);
        Assert.True(marchMarked);
        Assert.True(navigable);
        Assert.True(marchCleared);
        Assert.True(aprilMarked);
        Assert.True(yearMarked);
        Assert.DoesNotContain(":unavailable", view.Period(2027).Classes);
        Assert.False(calendar.HasInvalidSelection);
    }
}
