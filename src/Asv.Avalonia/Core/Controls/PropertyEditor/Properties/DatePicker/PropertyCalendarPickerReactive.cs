/*
using System.Globalization;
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
        : base(id, ValidateModel(model), enableUndo) { }

    private static ReactiveProperty<T?> ValidateModel(ReactiveProperty<T?> model)
    {
        ArgumentNullException.ThrowIfNull(model);
        return
            model
                is ReactiveProperty<DateOnly?>
                    or ReactiveProperty<DateTime?>
                    or ReactiveProperty<DateTimeOffset?>
            ? model
            : throw new NotSupportedException($"Unsupported calendar value type {typeof(T)}.");
    }

    /// <summary>Provides hidden components for the first edit of an empty field.</summary>
    public T? DefaultValue
    {
        get;
        set => SetField(ref field, value, Core.Comparer);
    }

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
*/
