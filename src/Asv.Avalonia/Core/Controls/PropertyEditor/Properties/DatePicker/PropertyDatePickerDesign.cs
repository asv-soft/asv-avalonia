/*
using Material.Icons;
using R3;

namespace Asv.Avalonia;

/// <summary>Supplies a date and a local model for the Property Editor preview.</summary>
public sealed class PropertyDatePickerDesign : PropertyCalendarPickerReactive<DateOnly>
{
    public PropertyDatePickerDesign()
        : base(
            DesignTime.Id.TypeId,
            new ReactiveProperty<DateOnly?>(DateOnly.FromDateTime(DateTime.Today)),
            enableUndo: false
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
*/
