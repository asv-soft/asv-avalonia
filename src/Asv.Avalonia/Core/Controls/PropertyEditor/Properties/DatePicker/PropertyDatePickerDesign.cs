using Material.Icons;
using R3;

namespace Asv.Avalonia;

/// <summary>Supplies a date and a local model for the Property Editor preview.</summary>
public sealed class PropertyDatePickerDesign : PropertyDatePickerReactive<DateOnly>
{
    public PropertyDatePickerDesign()
        : base(
            DesignTime.Id.TypeId,
            _ =>
                DatePickerPropertyCore.Create(
                    new ReactiveProperty<DateOnly?>(DateOnly.FromDateTime(DateTime.Today)),
                    null,
                    "Value"
                )
        )
    {
        DesignTime.ThrowIfNotDesignMode();
        Core.Model.AddTo(ref DisposableBag);
        Header = "Departure date";
        ShortHeader = "Date";
        Icon = MaterialIconKind.Calendar;
        IconColor = AsvColorKind.Info3;
    }
}
