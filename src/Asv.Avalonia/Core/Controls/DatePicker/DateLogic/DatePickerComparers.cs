namespace Asv.Avalonia;

/// <summary>
/// Keeps the picker and its reactive property in sync when only the kind or offset
/// changes. Equal instants can fall on different calendar days.
/// </summary>
internal static class DatePickerComparers
{
    public static IEqualityComparer<DateTime?> DateTime { get; } =
        EqualityComparer<DateTime?>.Create(
            static (left, right) => left == right && left?.Kind == right?.Kind,
            static value => HashCode.Combine(value, value?.Kind)
        );

    public static IEqualityComparer<DateTimeOffset?> DateTimeOffset { get; } =
        EqualityComparer<DateTimeOffset?>.Create(
            static (left, right) => left == right && left?.Offset == right?.Offset,
            static value => HashCode.Combine(value, value?.Offset)
        );
}
