using System.Globalization;
using Avalonia.Controls;
using Avalonia.Data.Converters;
using Material.Icons;
using R3;

namespace Asv.Avalonia;

public sealed class PropertyCalendarDatePickerReactive : PropertyDatePickerReactiveBase<DateTime>
{
    private DateTime? _date;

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
        Value
            .Subscribe(_ => SetField(ref _date, Value.Value, nameof(SelectedDate)))
            .AddTo(ref DisposableBag);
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

    // Editors sharing a model may have different selectable days.
    internal DateTime? SelectedDate
    {
        get =>
            _date is { } date
            && ExcludedDates.Any(range =>
                date.Date >= range.Start.Date && date.Date <= range.End.Date
            )
                ? null
                : _date;
        set
        {
            if (value != SelectedDate)
            {
                Value.Value = value;
            }
        }
    }

    internal IReadOnlyList<CalendarDateRange> ExcludedDates => field ??= GetExcludedDates();

    private IReadOnlyList<CalendarDateRange> GetExcludedDates()
    {
        // Native display bounds expand on text input. Blackouts also constrain parsing.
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
