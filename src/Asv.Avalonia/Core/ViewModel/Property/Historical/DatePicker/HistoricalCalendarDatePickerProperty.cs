using R3;

namespace Asv.Avalonia;

public sealed class HistoricalCalendarDatePickerProperty(
    string id,
    ReactiveProperty<DateTime?> modelValue
)
    : HistoricalDatePickerPropertyBase<DateTime>(
        id,
        undo => DatePickerPropertyCore.Create(modelValue, undo, "default")
    ) { }
