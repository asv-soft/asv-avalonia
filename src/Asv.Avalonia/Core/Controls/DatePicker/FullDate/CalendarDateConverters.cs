using Avalonia.Data.Converters;

namespace Asv.Avalonia;

/// <summary>Projects timestamps to local calendar days without converting time zones.</summary>
internal static class CalendarDateConverters
{
    public static readonly FuncValueConverter<DateTime?, DateOnly?> FromDateTime = new(
        CalendarPickerBase.ToDateOnly
    );

    public static readonly FuncValueConverter<DateTimeOffset?, DateOnly?> FromDateTimeOffset = new(
        value => CalendarPickerBase.ToDateOnly(value?.DateTime)
    );
}
