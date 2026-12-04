using Material.Icons;
using R3;

namespace Asv.Avalonia;

public class PropertyUnitWithLooseValueDesign : PropertyUnitWithLooseValueViewModel
{
    public PropertyUnitWithLooseValueDesign()
        : base(
            DesignTime.Id.TypeId,
            new DistanceUnit(
                DesignTime.Configuration,
                [new DistanceMeterUnitItem(), new DistanceNauticalMileUnitItem()]
            )
        )
    {
        DesignTime.ThrowIfNotDesignMode();
        Unit.AddTo(ref DisposableBag);
        ShortHeader = "Step";
        Icon = MaterialIconKind.ArrowAll;
        IconColor = AsvColorKind.Info5;
        Header = "Step";
        Description = "Unit property whose numeric text is reinterpreted when switching units.";
        Text.Value = "10";
        Menu.Add(
            new MenuItem("copy_value", "Copy value")
            {
                Icon = MaterialIconKind.ContentCopy,
                Command = DesignTime.EmptyCommand,
            }
        );
        Menu.Add(
            new MenuItem("reset_value", "Reset value")
            {
                Icon = MaterialIconKind.Restore,
                Command = DesignTime.EmptyCommand,
            }
        );
    }

    protected override ValueTask ApplyFromUser(double siValue, CancellationToken cancel)
    {
        return ValueTask.CompletedTask;
    }
}
