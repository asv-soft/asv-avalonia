using System.Globalization;
using Avalonia.Controls;
using Avalonia.Data.Converters;
using Material.Icons;
using R3;

namespace Asv.Avalonia;

/// <summary>
/// Edits a nullable date with a <see cref="CalendarDatePicker"/> and optional undo history.
/// </summary>
public sealed class PropertyCalendarDatePickerReactive
    : PropertyDatePickerReactiveBase<DateTime>,
        ISupportCancel
{
    private DateTime? _selectedDate;

    public PropertyCalendarDatePickerReactive()
        : this(new ReactiveProperty<DateTime?>(DateTime.Today))
    {
        DesignTime.ThrowIfNotDesignMode();
        Header = "Calendar date picker";
        ShortHeader = "Calendar";
        Icon = MaterialIconKind.Calendar;
        IconColor = AsvColorKind.Info3;
    }

    private PropertyCalendarDatePickerReactive(ReactiveProperty<DateTime?> designValue)
        : this(DesignTime.Id.TypeId, designValue, enableUndo: false)
    {
        designValue.AddTo(ref DisposableBag);
    }

    public PropertyCalendarDatePickerReactive(
        string id,
        ReactiveProperty<DateTime?> model,
        bool enableUndo = true
    )
        : base(id, enableUndo, undo => DatePickerPropertyCore.Create(model, undo, "Value"))
    {
        ApplyFromUserCommand = new ReactiveCommand(_ => ApplyFromUser()).AddTo(ref DisposableBag);
        Value.Skip(1).Subscribe(_ => Cancel()).AddTo(ref DisposableBag);
        _selectedDate = Value.Value;
    }

    public CalendarDatePickerFormat SelectedDateFormat { get; init; } =
        CalendarDatePickerFormat.Short;
    public string CustomDateFormatString { get; init; } = "d";
    public IValueConverter? TextConverter { get; init; }
    public string? PlaceholderText { get; init; }
    public bool UseFloatingPlaceholder { get; init; }
    public DayOfWeek FirstDayOfWeek { get; init; } =
        CultureInfo.CurrentCulture.DateTimeFormat.FirstDayOfWeek;
    public bool IsTodayHighlighted { get; init; }
    public DateTime? DisplayDateStart { get; init; }
    public DateTime? DisplayDateEnd { get; init; }
    public IReadOnlyList<CalendarDateRange> BlackoutDates { get; init; } = [];

    /// <summary>Gets a value indicating whether the picker has no unconfirmed changes.</summary>
    public bool IsSync
    {
        get;
        private set => SetField(ref field, value);
    } = true;

    /// <summary>Confirms the draft when the user clicks the pencil.</summary>
    public ReactiveCommand ApplyFromUserCommand { get; }

    /// <summary>
    /// Keeps the picker's selection as a draft until confirmation. An excluded date
    /// can appear empty without clearing the model shared with another editor.
    /// </summary>
    /// <remarks>
    /// The constructor initializes the backing field directly so the setter does
    /// not cache excluded dates before the object initializer supplies the ranges.
    /// </remarks>
    internal DateTime? SelectedDate
    {
        get => GetVisibleDate(_selectedDate);
        set
        {
            SetField(ref _selectedDate, value);
            IsSync = !HasPendingDate;
        }
    }

    private bool HasPendingDate => SelectedDate?.Date != GetVisibleDate(Value.Value)?.Date;

    internal void UpdateEditState(bool pendingText) => IsSync = !pendingText && !HasPendingDate;

    /// <summary>
    /// Commits the final day once. Earlier model updates must run first so a stale
    /// draft cannot overwrite a newer value waiting for the UI thread.
    /// </summary>
    public void ApplyFromUser() => Core.Dispatch(CommitDraft);

    private void CommitDraft()
    {
        if (IsSync || IsBusy || IsDisposed)
        {
            return;
        }

        if (HasPendingDate)
        {
            Core.Edit(SelectedDate);
        }
        Cancel();
    }

    /// <summary>Restores the latest committed value without adding an undo entry.</summary>
    public void Cancel() => SelectedDate = Value.Value;

    private DateTime? GetVisibleDate(DateTime? value) =>
        value is { } date
        && ExcludedDates.Any(range => date.Date >= range.Start.Date && date.Date <= range.End.Date)
            ? null
            : value;

    /// <summary>
    /// Gets the blackout ranges, including days outside the display bounds.
    /// The native picker can expand those bounds when the user types a date.
    /// </summary>
    internal IReadOnlyList<CalendarDateRange> ExcludedDates => field ??= GetExcludedDates();

    private IReadOnlyList<CalendarDateRange> GetExcludedDates()
    {
        var ranges = new List<CalendarDateRange>(BlackoutDates);
        if (DisplayDateStart is { } start && start.Date > DateTime.MinValue)
        {
            ranges.Add(new CalendarDateRange(DateTime.MinValue, start.Date.AddDays(-1)));
        }

        if (DisplayDateEnd is { } end && end.Date < DateTime.MaxValue.Date)
        {
            ranges.Add(new CalendarDateRange(end.Date.AddDays(1), DateTime.MaxValue.Date));
        }
        return ranges;
    }
}
