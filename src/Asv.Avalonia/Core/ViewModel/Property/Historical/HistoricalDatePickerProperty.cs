using R3;

namespace Asv.Avalonia;

public sealed class HistoricalDatePickerProperty(
    string id,
    ReactiveProperty<DateTimeOffset?> modelValue
)
    : HistoricalDatePickerPropertyBase<DateTimeOffset>(
        id,
        undo => DatePickerPropertyCore.Create(modelValue, undo, "default")
    ) { }
