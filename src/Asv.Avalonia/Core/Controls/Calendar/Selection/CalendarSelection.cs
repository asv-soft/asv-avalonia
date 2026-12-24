using Avalonia.Controls;
using Avalonia.Data;

namespace Asv.Avalonia;

internal sealed class CalendarSelection
{
    private readonly CalendarContext _context;
    private readonly CalendarRangeBuilder _rangeBuilder;
    private readonly CalendarSelectionStore _store;
    private (CalendarStrategy Strategy, DateTime Date)? _rangeStart;
    private int _gestureVersion;

    internal CalendarSelection(CalendarContext context, Func<bool>? canRefreshSource = null)
    {
        _context = context;
        _rangeBuilder = new CalendarRangeBuilder(context);
        _store = new CalendarSelectionStore(canRefreshSource);
        _store.Applying += () => _rangeStart = null;
        _store.Synchronizing += () => Synchronizing?.Invoke();
        _store.Changed += (removed, added) => Changed?.Invoke(removed, added);
        context.BlackoutDates.CollectionChanged += (_, _) =>
        {
            ValidateRangeStart();
            if (_store.RequestInvalidation())
            {
                Invalidated?.Invoke();
            }
        };
    }

    internal IList<DateTime> SelectedDates => _store.SelectedDates;
    internal bool HasLocalSource => _store.HasLocalSource;
    internal bool IsRefreshPending => _store.IsRefreshPending;
    internal ReadOnlySpan<DateTime> Snapshot => _store.Snapshot;
    internal DateTime? SelectedDate => _store.SelectedDate;

    internal CalendarSelectionMode Mode { get; private set; } = CalendarSelectionMode.SingleDate;
    internal bool IsRange =>
        Mode is CalendarSelectionMode.SingleRange or CalendarSelectionMode.MultipleRange;

    internal DateTime? PendingRangeStart =>
        _rangeStart is { } pending && pending.Strategy == _context.Strategy ? pending.Date : null;

    internal event Action? Synchronizing;
    internal event Action? Invalidated;
    internal event Action<DateTime[], DateTime[]>? Changed;

    internal bool Contains(DateTime date) => _store.Contains(date);

    internal void SetMode(CalendarSelectionMode mode)
    {
        if (Mode != mode)
        {
            Mode = mode;
            ResetRange();
        }
    }

    internal void ResetRange()
    {
        _rangeStart = null;
        _gestureVersion++;
    }

    private void ValidateRangeStart()
    {
        if (PendingRangeStart is not { } start)
        {
            return;
        }

        var available = _context.DayVisible
            ? _context.IsAllowed(start)
            : CanSelectPeriod(_rangeBuilder.GetPeriod(start), start);
        if (!available)
        {
            ResetRange();
        }
    }

    internal void SetSource(IList<DateTime> source, bool isLocal)
    {
        AttachSource(source, isLocal);
        _store.RefreshFromSource();
    }

    internal void AttachSource(IList<DateTime> source, bool isLocal)
    {
        if (_store.SetSource(source, isLocal))
        {
            ResetRange();
        }
    }

    internal void ApplySelection(
        Optional<DateTime?> date,
        List<(DateTime Start, DateTime End)>? ranges
    )
    {
        DateTime[]? requested = date switch
        {
            { HasValue: false } => null,
            { Value: { } day } => [day.Date],
            _ => [],
        };
        if (ranges != null)
        {
            var contextSelection = requested;
            try
            {
                foreach (var (start, end) in ranges)
                {
                    requested = BuildRange(start, end, requested ?? SelectedDates);
                }
            }
            catch (InvalidOperationException)
            {
                // Reject the ranges without discarding the incoming list or scalar input.
                ApplySource(contextSelection);
                throw;
            }
        }

        ApplySource(requested);
    }

    private void ApplySource(DateTime[]? requested)
    {
        if (requested == null)
        {
            _store.RefreshFromSource();
        }
        else
        {
            _store.Replace(requested);
        }
    }

    internal void SetDate(DateTime? value)
    {
        if (!_store.IsSnapshotCurrent || value != SelectedDate)
        {
            _store.Replace(value is { } date ? [date.Date] : []);
        }
    }

    internal void RemoveDay(DateTime date)
    {
        if (Mode == CalendarSelectionMode.None || !Contains(date))
        {
            return;
        }

        var remaining = SelectedDates.Where(entry => entry.Date != date.Date).ToArray();
        if (
            Mode == CalendarSelectionMode.SingleRange
            && remaining.Any(entry => entry.Date < date.Date)
            && remaining.Any(entry => entry.Date > date.Date)
        )
        {
            throw new InvalidOperationException("Removing this day would split the range.");
        }
        _store.Replace(remaining);
    }

    internal void SelectRange(DateTime start, DateTime end) =>
        _store.Replace(BuildRange(start, end));

    private DateTime[] BuildRange(DateTime start, DateTime end, IList<DateTime>? source = null)
    {
        var dates = MergeRange(_rangeBuilder.BuildDays(start, end, Mode), append: true, source);
        if (
            (Mode == CalendarSelectionMode.None && dates.Length > 0)
            || (Mode == CalendarSelectionMode.SingleDate && dates.Length > 1)
        )
        {
            throw new InvalidOperationException("The selection does not fit the current mode.");
        }

        return dates;
    }

    private DateTime[] MergeRange(
        IEnumerable<DateTime> range,
        bool append,
        IList<DateTime>? source = null
    )
    {
        if (!append || Mode != CalendarSelectionMode.MultipleRange)
        {
            return range.ToArray();
        }

        // The current write may include days that have not reached the list or index yet.
        var existing = CalendarSelectionStore.CaptureDates(source ?? _store.EffectiveDates);
        var days = existing.Select(entry => entry.Date).ToHashSet();
        return [.. existing, .. range.Where(day => !days.Contains(day.Date))];
    }

    internal bool CanSelectPeriod(CalendarPeriod period, DateTime target) =>
        Mode switch
        {
            CalendarSelectionMode.SingleDate => _context.IsAllowed(target),
            CalendarSelectionMode.SingleRange => _context.IsEntirePeriodAvailable(period),
            CalendarSelectionMode.MultipleRange => _context.IsPeriodAvailable(period),
            _ => false,
        };

    private bool CanChoose(DateTime date, DateTime anchor)
    {
        if (Mode == CalendarSelectionMode.None)
        {
            return false;
        }

        return _context.DayVisible
            ? _context.CanChooseDay(date, anchor)
            : CanSelectPeriod(_rangeBuilder.GetPeriod(date), date);
    }

    internal bool Choose(
        DateTime date,
        DateTime anchor,
        DateTime? start = null,
        bool append = false
    )
    {
        if (!CanChoose(date, anchor))
        {
            return false;
        }

        var version = _gestureVersion;
        if (IsRange)
        {
            ApplyRange(start ?? date, date, append);
        }
        else
        {
            _store.Replace([date]);
        }

        // A synchronous observer may have moved the control to another record.
        return version == _gestureVersion;
    }

    internal bool ChooseTap(
        DateTime date,
        DateTime anchor,
        DateTime? start = null,
        bool append = false
    )
    {
        start = PendingRangeStart ?? start;
        var beginRange = IsRange && start is null;
        if (!Choose(date, anchor, start, append))
        {
            return false;
        }

        if (beginRange)
        {
            RememberRangeStart(date);
        }

        return true;
    }

    private void RememberRangeStart(DateTime date)
    {
        // Use the corrected date for a single day. With multiple dates the first item
        // can belong to an earlier range, so the tapped date starts the new range.
        var first = SelectedDates.Count <= 1 ? SelectedDate : date;
        _rangeStart = first is { } day ? (_context.Strategy, day) : null;
        ValidateRangeStart();
    }

    private void ApplyRange(DateTime start, DateTime end, bool append)
    {
        var days = _context.DayVisible;
        var range = days
            ? _rangeBuilder.BuildDays(start, end, Mode)
            : _rangeBuilder.BuildPeriods(start, end, Mode);
        var dates = MergeRange(range, append);

        // An unavailable starting day or period leaves the current selection intact.
        if (dates.Length > 0)
        {
            _store.Replace(dates);
        }
    }
}
