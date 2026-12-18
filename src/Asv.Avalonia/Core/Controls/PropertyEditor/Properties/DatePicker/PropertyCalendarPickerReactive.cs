using System.Globalization;
using Asv.Modeling;
using Avalonia.Data.Converters;
using R3;

namespace Asv.Avalonia;

internal interface ICalendarPickerEditor : IDatePickerEditor
{
    DateParts Parts { get; }
    bool UseRelativeDates { get; }
    DayOfWeek? FirstDayOfWeek { get; }
    bool IsTodayHighlighted { get; }
    DateOnly? MinDate { get; }
    DateOnly? MaxDate { get; }
    IReadOnlyList<(DateOnly Start, DateOnly End)> BlackoutDates { get; }
    IValueConverter? TextConverter { get; }
    object? DefaultValue { get; }
}

/// <summary>Edits calendar parts of a nullable DateOnly, DateTime or DateTimeOffset value.</summary>
public class PropertyCalendarPickerReactive<T>
    : PropertyDatePickerReactive<T>,
        ICalendarPickerEditor
    where T : struct
{
    public PropertyCalendarPickerReactive(
        string id,
        ReactiveProperty<T?> model,
        bool enableUndo = true
    )
        : base(id, undo => CreateCore(model, enableUndo ? undo : null)) { }

    private static DatePickerPropertyCore<T> CreateCore(
        ReactiveProperty<T?> model,
        IUndoController? undo
    )
    {
        ArgumentNullException.ThrowIfNull(model);
        object core = model switch
        {
            ReactiveProperty<DateOnly?> date => DatePickerPropertyCore.Create(date, undo, "Value"),
            ReactiveProperty<DateTime?> time => DatePickerPropertyCore.Create(time, undo, "Value"),
            ReactiveProperty<DateTimeOffset?> offset => DatePickerPropertyCore.Create(
                offset,
                undo,
                "Value"
            ),
            _ => throw new NotSupportedException($"Unsupported calendar value type {typeof(T)}."),
        };
        return (DatePickerPropertyCore<T>)core;
    }

    private protected override bool IsAllowed(T value)
    {
        var day = value switch
        {
            DateOnly date => date,
            DateTime time => DateOnly.FromDateTime(time),
            DateTimeOffset offset => DateOnly.FromDateTime(offset.DateTime),
            _ => throw new NotSupportedException($"Unsupported calendar value type {typeof(T)}."),
        };
        return DatePickerValidator.IsSupported(
                day,
                (Culture ?? CultureInfo.CurrentCulture).DateTimeFormat.Calendar
            ) && DatePickerValidator.IsAllowed(day, MinDate, MaxDate, BlackoutDates);
    }

    /// <summary>Provides hidden components for the first edit of an empty field.</summary>
    public T? DefaultValue
    {
        get;
        set => SetField(ref field, value, Core.Comparer);
    }

    object? ICalendarPickerEditor.DefaultValue => DefaultValue;

    /// <inheritdoc cref="CalendarPickerBase.Parts"/>
    public DateParts Parts
    {
        get;
        set => SetField(ref field, value);
    } = DateParts.All;

    /// <inheritdoc cref="CalendarPickerBase.UseRelativeDates"/>
    public bool UseRelativeDates
    {
        get;
        set => SetField(ref field, value);
    }

    /// <inheritdoc cref="CalendarPickerBase.FirstDayOfWeek"/>
    public DayOfWeek? FirstDayOfWeek
    {
        get;
        set => SetField(ref field, value);
    }

    /// <inheritdoc cref="CalendarPickerBase.IsTodayHighlighted"/>
    public bool IsTodayHighlighted
    {
        get;
        set => SetField(ref field, value);
    } = true;

    /// <inheritdoc cref="CalendarPickerBase.MinDate"/>
    public DateOnly? MinDate
    {
        get;
        set => SetField(ref field, value);
    }

    /// <inheritdoc cref="CalendarPickerBase.MaxDate"/>
    public DateOnly? MaxDate
    {
        get;
        set => SetField(ref field, value);
    }

    /// <inheritdoc cref="CalendarPickerBase.BlackoutDates"/>
    public IReadOnlyList<(DateOnly Start, DateOnly End)> BlackoutDates
    {
        get;
        set => SetField(ref field, value);
    } = [];

    /// <inheritdoc cref="CalendarPickerBase.TextConverter"/>
    public IValueConverter? TextConverter
    {
        get;
        set => SetField(ref field, value);
    }
}
