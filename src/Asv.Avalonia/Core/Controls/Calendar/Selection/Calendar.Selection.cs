using System.Collections.ObjectModel;
using System.Diagnostics.CodeAnalysis;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;

namespace Asv.Avalonia;

public partial class Calendar
{
    private IList<DateTime> _publishedDates;

    /// <summary>
    /// Defines the <see cref="SelectedDates"/> property.
    /// </summary>
    public static readonly DirectProperty<Calendar, IList<DateTime>> SelectedDatesProperty =
        AvaloniaProperty.RegisterDirect<Calendar, IList<DateTime>>(
            nameof(SelectedDates),
            calendar => calendar.SelectedDates,
            (calendar, value) => calendar.SelectedDates = value
        );

    /// <summary>
    /// Gets or sets the ordered list of selected dates.
    /// </summary>
    /// <remarks>
    /// The calendar edits the supplied list in place. Assigning <see langword="null"/>
    /// starts a new local observable list. Use an observable collection for live edits
    /// on the UI thread, or replace a plain list to publish external changes.
    /// Programmatic entries keep their order, duplicates and times in every mode.
    /// Highlighting and <see cref="SelectedDate"/> use only the date part.
    /// Use <see cref="Calendar.SelectRange"/>
    /// to construct a range subject to selection rules.
    /// </remarks>
    /// <exception cref="NotSupportedException">The list is read-only or fixed-size.</exception>
    [AllowNull]
    public IList<DateTime> SelectedDates
    {
        get => _update?.Dates ?? Selection.SelectedDates;
        set
        {
            VerifyAccess();
            var dates = value ?? new ObservableCollection<DateTime>();
            if (_update is { } update)
            {
                update.Dates = dates;
                update.IsLocal = value == null;
            }
            else if (!ReferenceEquals(Selection.SelectedDates, dates))
            {
                Selection.SetSource(dates, value == null);
            }
        }
    }

    /// <summary>
    /// Gets the ranges of dates the user cannot select.
    /// </summary>
    /// <remarks>
    /// Edit this collection directly or supply <see cref="BlackoutDatesSource"/>.
    /// A blackout range can cover a single day by using the same start and end date.
    /// </remarks>
    public CalendarBlackoutDatesCollection BlackoutDates => Context.BlackoutDates;

    /// <summary>
    /// Occurs when the selected dates or their order change.
    /// </summary>
    /// <remarks>
    /// Added and removed items include duplicate occurrences and preserve their times.
    /// If only the order changes, both lists are empty. Read <see cref="SelectedDates"/>
    /// for the resulting selection.
    /// The calendar defers corrections made while its own collection change handler runs.
    /// A separate CollectionChanged handler must post its correction to the UI dispatcher
    /// because ObservableCollection can reject writes during notification.
    /// </remarks>
    /// <example>
    /// <code>
    /// dates.CollectionChanged += (_, _) =>
    /// {
    ///     if (dates.Count > 0 &amp;&amp; dates[0] == rejected)
    ///     {
    ///         Dispatcher.UIThread.Post(() =>
    ///         {
    ///             if (ReferenceEquals(calendar.SelectedDates, dates) &amp;&amp;
    ///                 dates.Count > 0 &amp;&amp; dates[0] == rejected)
    ///             {
    ///                 calendar.SelectedDate = replacement;
    ///             }
    ///         });
    ///     }
    /// };
    /// </code>
    /// </example>
    public event EventHandler<SelectionChangedEventArgs>? SelectedDatesChanged;

    /// <summary>
    /// Selects days from the start date through the end date in either direction.
    /// </summary>
    /// <remarks>
    /// In single-range mode, the new range replaces the selection and stops at the first
    /// unavailable day. In multiple-range mode, available days are appended in traversal
    /// order, skipping duplicates. These rules also apply when the day grid is hidden.
    /// Large ranges are materialized on the UI thread and use memory proportional to the
    /// number of selected days.
    /// </remarks>
    /// <param name="start">The first day to consider.</param>
    /// <param name="end">The last day to consider, inclusive.</param>
    /// <exception cref="InvalidOperationException">
    /// The resulting selection is incompatible with the current selection mode.
    /// </exception>
    public void SelectRange(DateTime start, DateTime end)
    {
        VerifyAccess();
        if (_update is { } update)
        {
            (update.Ranges ??= []).Add((start, end));
            return;
        }
        Selection.SelectRange(start, end);
    }

    private void PrepareSelectionBounds(DataContextUpdate update)
    {
        // Ranges requested during reconciliation use the incoming display limits.
        if (DisplayDateStart == null && DisplayDateEnd == null)
        {
            UpdateBounds([]);
        }
        else if (update.Date.HasValue)
        {
            UpdateBounds(update.Date.Value is { } selected ? [selected] : []);
        }
        else
        {
            UpdateBounds(CalendarSelectionStore.CaptureDates(update.Source));
        }
    }

    private void UpdateBounds() => UpdateBounds(Selection.Snapshot);

    private void UpdateBounds(ReadOnlySpan<DateTime> dates)
    {
        var start = DisplayDateStart;
        var end = DisplayDateEnd;
        foreach (var entry in dates)
        {
            var selected = entry.Date;
            if (start?.Date > selected)
            {
                start = selected;
            }
            if (end?.Date < selected)
            {
                end = selected;
            }
        }
        if (start?.Date > end?.Date)
        {
            end = start;
        }

        Context.SetBounds(start, end);

        // Only publish limits once the list and synchronous corrections are final.
        if (_update != null)
        {
            return;
        }
        if (start != DisplayDateStart)
        {
            SetCurrentValue(DisplayDateStartProperty, start);
        }
        else if (end != DisplayDateEnd)
        {
            SetCurrentValue(DisplayDateEndProperty, end);
        }
    }

    private void OnSelectionSynchronizing()
    {
        // A replacement can restore the previous first day during a scalar write.
        var date = Selection.SelectedDate;
        if (SelectedDate != date)
        {
            SetCurrentValue(SelectedDateProperty, date);
        }
        if (!Selection.IsRefreshPending)
        {
            RefreshSelection();
        }
        if (!Selection.IsRefreshPending)
        {
            CompleteDisplay();
        }
    }

    private void RefreshSelection()
    {
        // Incoming blackout dates can arrive before the new selection is attached.
        if (_update != null)
        {
            return;
        }

        if (!ReferenceEquals(_publishedDates, Selection.SelectedDates))
        {
            _anchor = null;
            var previous = _publishedDates;
            _publishedDates = Selection.SelectedDates;
            _item?.CancelPress();
            RaisePropertyChanged(SelectedDatesProperty, previous, _publishedDates);
        }
        UpdateSelectionValidity();

        // An observer may already have replaced the selection behind this snapshot.
        if (_update == null && !Selection.IsRefreshPending)
        {
            UpdateBounds();
            if (_pendingDisplay == null)
            {
                _item?.Refresh();
            }
        }
    }

    private void UpdateSelectionValidity()
    {
        var invalid =
            BlackoutDates.Count > 0 && Selection.SelectedDates.Any(BlackoutDates.Contains);
        PseudoClasses.Set(":invalid-selection", invalid);
        SetAndRaise(HasInvalidSelectionProperty, ref _hasInvalidSelection, invalid);
    }

    private void OnSelectionChanged(DateTime[] removed, DateTime[] added)
    {
        SelectedDatesChanged?.Invoke(
            this,
            new SelectionChangedEventArgs(
                global::Avalonia.Controls.Primitives.SelectingItemsControl.SelectionChangedEvent,
                removed,
                added
            )
            {
                Source = this,
            }
        );
    }

    internal void Choose(DateTime date, KeyModifiers modifiers, DateTime? dragStart = null)
    {
        var anchor = Anchor;
        var start = dragStart ?? (modifiers.HasFlag(KeyModifiers.Shift) ? anchor : (DateTime?)null);
        var append = modifiers.HasFlag(KeyModifiers.Control);
        var accepted =
            dragStart is null && AllowTapRangeSelection
                ? Selection.ChooseTap(date, anchor, start, append)
                : Selection.Choose(date, anchor, start, append);

        if (accepted)
        {
            SetCurrentValue(DisplayDateProperty, date);
        }
    }
}
