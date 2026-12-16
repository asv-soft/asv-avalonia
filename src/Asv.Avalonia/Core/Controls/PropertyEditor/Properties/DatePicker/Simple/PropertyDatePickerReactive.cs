using Material.Icons;
using R3;

namespace Asv.Avalonia;

public sealed class PropertyDatePickerReactive(
    string id,
    ReactiveProperty<DateTimeOffset?> model,
    bool enableUndo = true
)
    : PropertyDatePickerReactiveBase<DateTimeOffset>(
        id,
        enableUndo,
        undo => DatePickerPropertyCore.Create(model, undo, "Value")
    )
{
    public PropertyDatePickerReactive()
        : this(new ReactiveProperty<DateTimeOffset?>(DateTime.Today))
    {
        DesignTime.ThrowIfNotDesignMode();
        Header = "Date picker";
        ShortHeader = "Date";
        Icon = MaterialIconKind.Calendar;
        IconColor = AsvColorKind.Info3;
    }

    private PropertyDatePickerReactive(ReactiveProperty<DateTimeOffset?> designValue)
        : this(DesignTime.Id.TypeId, designValue, enableUndo: false)
    {
        designValue.AddTo(ref DisposableBag);
    }

    public string DayFormat { get; init; } = "%d";
    public string MonthFormat { get; init; } = "MMM";
    public string YearFormat { get; init; } = "yyyy";
    public bool DayVisible { get; init; } = true;
    public bool MonthVisible { get; init; } = true;
    public bool YearVisible { get; init; } = true;

    public DateTimeOffset MinYear { get; init; } =
        new(DateTime.Today.Year - 100, 1, 1, 0, 0, 0, DateTimeOffset.Now.Offset);
    public DateTimeOffset MaxYear { get; init; } =
        new(DateTime.Today.Year + 100, 12, 31, 0, 0, 0, DateTimeOffset.Now.Offset);
}
