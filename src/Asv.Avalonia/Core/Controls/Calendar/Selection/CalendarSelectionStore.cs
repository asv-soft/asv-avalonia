using System.Collections;
using System.Collections.ObjectModel;
using System.Collections.Specialized;
using Avalonia.Collections;
using Avalonia.Threading;

namespace Asv.Avalonia;

internal sealed class CalendarSelectionStore
{
    private readonly Func<bool>? _canRefreshSource;
    private readonly HashSet<DateTime> _days = [];
    private DateTime[] _snapshot = [];
    private IDisposable? _subscription;
    private object? _notifyingSource;
    private SelectionUpdate? _update;

    private sealed class SelectionUpdate(DateTime[] original)
    {
        public DateTime[] Original { get; } = original;
        public DateTime[]? PendingWrite { get; set; }
        public bool IsRunning { get; set; }
        public bool IsWriting { get; set; }
        public bool RefreshPending { get; set; }
        public object? PostedWriteToken { get; set; }
    }

    internal CalendarSelectionStore(Func<bool>? canRefreshSource = null)
    {
        _canRefreshSource = canRefreshSource;
        Subscribe();
    }

    internal IList<DateTime> SelectedDates { get; private set; } =
        new ObservableCollection<DateTime>();
    internal bool HasLocalSource { get; private set; } = true;
    internal IList<DateTime> EffectiveDates => _update?.PendingWrite ?? SelectedDates;

    // A suspended update can also be an interrupted recovery with a stale snapshot.
    internal bool IsSnapshotCurrent =>
        _update is null or { IsRunning: true, IsWriting: false, PendingWrite: null };

    internal bool IsRefreshPending => _update is { RefreshPending: true };
    internal ReadOnlySpan<DateTime> Snapshot => _snapshot;
    internal DateTime? SelectedDate => _snapshot.Length == 0 ? null : _snapshot[0].Date;

    internal event Action? Applying;
    internal event Action? Synchronizing;
    internal event Action<DateTime[], DateTime[]>? Changed;

    /// <summary>
    /// Captures a snapshot of the selection.
    /// </summary>
    /// <param name="source">The list of selected dates.</param>
    /// <returns>An array in source order, including duplicates.</returns>
    /// <remarks>
    /// Enumerates the source because some writable views do not support
    /// <see cref="ICollection{T}.CopyTo"/>.
    /// </remarks>
    internal static DateTime[] CaptureDates(IList<DateTime> source)
    {
        var dates = new DateTime[source.Count];
        var index = 0;
        foreach (var date in source)
        {
            dates[index++] = date;
        }
        return dates;
    }

    internal bool Contains(DateTime date) => _days.Contains(date.Date);

    internal static void ValidateSource(IList<DateTime> source)
    {
        if (source is { IsReadOnly: true } or IList { IsFixedSize: true })
        {
            throw new NotSupportedException("SelectedDates requires a writable, resizable list.");
        }
    }

    internal bool SetSource(IList<DateTime> source, bool isLocal)
    {
        if (ReferenceEquals(source, SelectedDates))
        {
            return false;
        }

        ValidateSource(source);
        _subscription?.Dispose();
        HasLocalSource = isLocal;
        SelectedDates = source;
        Subscribe();
        return true;
    }

    internal bool RequestInvalidation()
    {
        if (_update is not { IsRunning: true } update)
        {
            return true;
        }
        if (!update.IsWriting)
        {
            update.RefreshPending = true;
        }
        return false;
    }

    internal void RefreshFromSource() => Apply(null);

    internal void Replace(DateTime[] dates) => Apply(dates);

    private void Subscribe() =>
        _subscription = (SelectedDates as INotifyCollectionChanged)?.WeakSubscribe(OnListChanged);

    private void OnListChanged(object? sender, NotifyCollectionChangedEventArgs e)
    {
        if (_update is not { IsWriting: true } && ReferenceEquals(sender, SelectedDates))
        {
            Dispatcher.UIThread.VerifyAccess();
            var previous = _notifyingSource;
            _notifyingSource = sender;
            try
            {
                if (_canRefreshSource?.Invoke() != false)
                {
                    RefreshFromSource();
                }
            }
            finally
            {
                _notifyingSource = previous;
            }
        }
    }

    /// <summary>
    /// Reconciles the selection with the source and publishes a single change
    /// that includes any synchronous corrections.
    /// </summary>
    /// <param name="dates">The dates to write, or <see langword="null"/> to read the source.</param>
    private void Apply(DateTime[]? dates)
    {
        Applying?.Invoke();
        if (_update is { IsRunning: true } running)
        {
            running.PendingWrite = dates;
            running.RefreshPending = true;
            return;
        }

        var update = _update ??= new SelectionUpdate(_snapshot);
        update.IsRunning = true;
        update.PostedWriteToken = null;
        update.PendingWrite = dates;
        try
        {
            Reconcile(update);
        }
        catch
        {
            // A list mutation can succeed before an observer throws.
            // Refresh the accepted state before publishing.
            Reconcile(update);
            throw;
        }
        finally
        {
            update.IsRunning = false;
            if (update.RefreshPending)
            {
                // An observer interrupted even the recovery pass. Keep only the
                // original snapshot for the next edit, never the failed request.
                update.RefreshPending = false;
                update.PendingWrite = null;
            }
            else if (update.PostedWriteToken == null)
            {
                _update = null;
                Publish(update.Original);
            }
        }
    }

    private void Reconcile(SelectionUpdate update)
    {
        do
        {
            update.RefreshPending = false;
            if (update.PendingWrite is { } requested)
            {
                if (ReferenceEquals(SelectedDates, _notifyingSource))
                {
                    // ObservableCollection can reject reentrant writes with multiple subscribers.
                    PostWrite(update);
                    return;
                }
                Write(update, requested);
                if (update.RefreshPending)
                {
                    continue;
                }
            }

            _snapshot = CaptureDates(SelectedDates);
            _days.Clear();
            foreach (var entry in _snapshot)
            {
                _days.Add(entry.Date);
            }

            Synchronizing?.Invoke();
        } while (update.RefreshPending);
    }

    private void Publish(DateTime[] previous)
    {
        if (!Snapshot.SequenceEqual(previous))
        {
            Changed?.Invoke(Difference(previous, _snapshot), Difference(_snapshot, previous));
        }
    }

    private static DateTime[] Difference(DateTime[] source, DateTime[] other)
    {
        var remaining = new Dictionary<DateTime, int>();
        foreach (var date in other)
        {
            remaining[date] = remaining.GetValueOrDefault(date) + 1;
        }

        var difference = new List<DateTime>();
        foreach (var date in source)
        {
            if (remaining.TryGetValue(date, out var count) && count > 0)
            {
                remaining[date] = count - 1;
            }
            else
            {
                difference.Add(date);
            }
        }
        return difference.ToArray();
    }

    private void PostWrite(SelectionUpdate update)
    {
        // A newer edit may defer another correction within the same update.
        var token = new object();
        update.PostedWriteToken = token;
        Dispatcher.UIThread.Post(() =>
        {
            if (_update?.PostedWriteToken == token)
            {
                Apply(_update.PendingWrite);
            }
        });
    }

    private void Write(SelectionUpdate update, DateTime[] dates)
    {
        // Defer observer corrections until the list has left CollectionChanged.
        update.IsWriting = true;
        try
        {
            var target = SelectedDates;
            for (var i = 0; i < dates.Length && !update.RefreshPending; i++)
            {
                if (i == target.Count)
                {
                    target.Add(dates[i]);
                }
                else if (target[i] != dates[i])
                {
                    target[i] = dates[i];
                }
            }
            while (target.Count > dates.Length && !update.RefreshPending)
            {
                // Remove by position to preserve duplicates. Some views only expose
                // positional removal through the non-generic IList contract.
                if (target is IList list)
                {
                    list.RemoveAt(target.Count - 1);
                }
                else
                {
                    target.RemoveAt(target.Count - 1);
                }
            }
        }
        finally
        {
            update.IsWriting = false;

            // Keep any newer request made by a collection observer.
            if (!update.RefreshPending)
            {
                update.PendingWrite = null;
            }
        }
    }
}
