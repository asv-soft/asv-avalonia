using System.Collections;
using System.Collections.Specialized;
using System.ComponentModel;
using Avalonia.Collections;
using Avalonia.Controls;

namespace Asv.Avalonia;

/// <summary>
/// Stores the date ranges that block user selection.
/// </summary>
/// <remarks>
/// While <see cref="Calendar.BlackoutDatesSource"/> is set, the collection exposes that
/// source as a read-only list. Edit the source directly. Attempts to modify this collection
/// in that state throw <see cref="InvalidOperationException"/>.
/// </remarks>
public sealed class CalendarBlackoutDatesCollection
    : IList<CalendarDateRange>,
        IReadOnlyList<CalendarDateRange>,
        INotifyCollectionChanged,
        INotifyPropertyChanged
{
    private readonly AvaloniaList<CalendarDateRange> _local = new()
    {
        Validate = item => ArgumentNullException.ThrowIfNull(item),
    };
    private ItemsSourceView<CalendarDateRange>? _view;

    internal CalendarBlackoutDatesCollection() => _local.CollectionChanged += OnChanged;

    internal IEnumerable<CalendarDateRange>? Source { get; private set; }

    private IReadOnlyList<CalendarDateRange> Items => _view is null ? _local : _view;
    private AvaloniaList<CalendarDateRange> Writable =>
        IsReadOnly
            ? throw new InvalidOperationException("Edit BlackoutDatesSource while it is in use.")
            : _local;

    /// <summary>
    /// Gets a value indicating whether an external source supplies the ranges.
    /// </summary>
    public bool IsReadOnly => _view != null;

    /// <summary>
    /// Gets the number of blackout ranges.
    /// </summary>
    public int Count => Items.Count;

    /// <summary>
    /// Occurs when the ranges change or the calendar switches sources.
    /// </summary>
    public event NotifyCollectionChangedEventHandler? CollectionChanged;

    /// <summary>
    /// Occurs when the count, indexed ranges or read-only state change.
    /// </summary>
    public event PropertyChangedEventHandler? PropertyChanged;

    /// <summary>
    /// Gets or replaces the blackout range at the specified index.
    /// </summary>
    /// <param name="index">The zero-based position of the range.</param>
    public CalendarDateRange this[int index]
    {
        get => Items[index];
        set => Writable[index] = value;
    }

    internal void SetSource(IEnumerable<CalendarDateRange>? source)
    {
        if (source != null && _local.Count != 0)
        {
            throw new InvalidOperationException(
                "Clear BlackoutDates before setting BlackoutDatesSource."
            );
        }

        var next = source == null ? null : ItemsSourceView.GetOrCreate<CalendarDateRange>(source);
        if (next != null)
        {
            for (var i = 0; i < next.Count; i++)
            {
                ArgumentNullException.ThrowIfNull(next[i], nameof(source));
            }
        }

        var wasReadOnly = IsReadOnly;
        if (_view != null)
        {
            _view.CollectionChanged -= OnChanged;
        }

        _view = next;
        Source = source;
        if (_view != null)
        {
            _view.CollectionChanged += OnChanged;
        }

        if (wasReadOnly != IsReadOnly)
        {
            PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(IsReadOnly)));
        }

        OnChanged(this, new NotifyCollectionChangedEventArgs(NotifyCollectionChangedAction.Reset));
    }

    private void OnChanged(object? sender, NotifyCollectionChangedEventArgs e)
    {
        if (
            e.Action
            is NotifyCollectionChangedAction.Add
                or NotifyCollectionChangedAction.Remove
                or NotifyCollectionChangedAction.Reset
        )
        {
            PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(Count)));
        }
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs("Item[]"));
        CollectionChanged?.Invoke(this, e);
    }

    /// <summary>
    /// Appends a blackout range.
    /// </summary>
    /// <param name="item">The range to block.</param>
    public void Add(CalendarDateRange item) => Writable.Add(item);

    /// <summary>
    /// Inserts a blackout range at the specified index.
    /// </summary>
    /// <param name="index">The zero-based insertion position.</param>
    /// <param name="item">The range to insert.</param>
    public void Insert(int index, CalendarDateRange item) => Writable.Insert(index, item);

    /// <summary>
    /// Removes the first matching blackout range.
    /// </summary>
    /// <param name="item">The range to remove.</param>
    /// <returns><see langword="true"/> if a range was removed.</returns>
    public bool Remove(CalendarDateRange item) => Writable.Remove(item);

    /// <summary>
    /// Removes the blackout range at the specified index.
    /// </summary>
    /// <param name="index">The zero-based position of the range to remove.</param>
    public void RemoveAt(int index) => Writable.RemoveAt(index);

    /// <summary>
    /// Moves a blackout range to a new position in the list.
    /// </summary>
    /// <param name="oldIndex">The current zero-based position.</param>
    /// <param name="newIndex">The destination position.</param>
    public void Move(int oldIndex, int newIndex) => Writable.Move(oldIndex, newIndex);

    /// <summary>
    /// Removes all local blackout ranges.
    /// </summary>
    public void Clear() => Writable.Clear();

    /// <summary>
    /// Locates the first matching blackout range.
    /// </summary>
    /// <param name="item">The range to locate.</param>
    /// <returns>The zero-based index of the first match, or -1 if there is no match.</returns>
    public int IndexOf(CalendarDateRange item) => _view?.IndexOf(item) ?? _local.IndexOf(item);

    /// <summary>
    /// Determines whether the collection contains the specified range.
    /// </summary>
    /// <param name="item">The range to locate.</param>
    /// <returns><see langword="true"/> if the range is present.</returns>
    public bool Contains(CalendarDateRange item) => IndexOf(item) >= 0;

    /// <summary>
    /// Copies the blackout ranges to an array starting at the specified array index.
    /// </summary>
    /// <param name="array">The destination array.</param>
    /// <param name="arrayIndex">The zero-based position at which copying starts.</param>
    public void CopyTo(CalendarDateRange[] array, int arrayIndex) =>
        (_view?.Source ?? _local).CopyTo(array, arrayIndex);

    /// <summary>
    /// Enumerates the active blackout ranges.
    /// </summary>
    /// <returns>An enumerator over the blackout ranges.</returns>
    public IEnumerator<CalendarDateRange> GetEnumerator() => Items.GetEnumerator();

    IEnumerator IEnumerable.GetEnumerator() => GetEnumerator();

    /// <summary>
    /// Determines whether the day falls within any blackout range, including its endpoints.
    /// </summary>
    /// <param name="date">The day to check.</param>
    /// <returns><see langword="true"/> if the day is blocked.</returns>
    public bool Contains(DateTime date) => FindRange(date) != null;

    private CalendarDateRange? FindRange(DateTime date)
    {
        for (var i = 0; i < Count; i++)
        {
            var range = this[i];
            if (range.Start.Date <= date.Date && range.End.Date >= date.Date)
            {
                return range;
            }
        }
        return null;
    }

    internal DateTime? FindAvailableDate(DateTime date, DateTime limit)
    {
        var forward = date <= limit;
        while (FindRange(date) is { } range)
        {
            var edge = forward ? range.End.Date : range.Start.Date;
            if (forward ? edge >= limit : edge <= limit)
            {
                return null;
            }
            date = edge.AddDays(forward ? 1 : -1);
        }

        return date;
    }

    /// <summary>
    /// Determines whether a single range has exactly the specified start and end dates.
    /// </summary>
    /// <remarks>
    /// The comparison ignores the time of day. Coverage by several ranges does not count as a match.
    /// </remarks>
    /// <param name="start">The first day of the range.</param>
    /// <param name="end">The last day of the range.</param>
    /// <returns><see langword="true"/> if both endpoints match the same range.</returns>
    public bool Contains(DateTime start, DateTime end) =>
        this.Any(r => r.Start.Date == start.Date && r.End.Date == end.Date);

    /// <summary>
    /// Adds a blackout range covering all dates through yesterday.
    /// </summary>
    /// <remarks>
    /// The end date is determined when the method is called.
    /// </remarks>
    public void AddDatesInPast() =>
        Add(new CalendarDateRange(DateTime.MinValue, DateTime.Today.AddDays(-1)));
}
