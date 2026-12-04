using R3;

namespace Asv.Avalonia;

public class PropertyUnitWithLooseValueReactive : PropertyUnitWithLooseValueViewModel
{
    private readonly ReactiveProperty<double> _model;
    private readonly Func<double, Exception?>? _validator;

    public PropertyUnitWithLooseValueReactive(
        string id,
        IUnit unit,
        ReactiveProperty<double> model,
        Func<double, Exception?>? validator = null,
        string? format = null,
        bool enableValueUndo = true
    )
        : base(id, unit, format, enableValueUndo)
    {
        ArgumentNullException.ThrowIfNull(model);
        _model = model;
        _validator = validator;
        _model
            .Subscribe(
                ApplyValueFromModel,
                x =>
                {
                    if (x.Exception == null)
                    {
                        return;
                    }

                    ApplyErrorFromModel(x.Exception);
                }
            )
            .AddTo(ref DisposableBag);
    }

    protected override Exception? ValidateSiValue(double siValue)
    {
        var result = _validator?.Invoke(siValue);
        if (result is not null)
        {
            return result;
        }

        return base.ValidateSiValue(siValue);
    }

    protected override ValueTask ApplyFromUser(double siValue, CancellationToken cancel)
    {
        _model.OnNext(siValue);
        return ValueTask.CompletedTask;
    }
}
