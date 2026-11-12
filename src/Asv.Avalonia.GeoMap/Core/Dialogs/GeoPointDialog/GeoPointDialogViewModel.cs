using Asv.Common;
using Asv.Modeling;
using R3;

namespace Asv.Avalonia.GeoMap;

public class GeoPointDialogViewModel : DialogViewModelBase
{
    public const string DialogId = $"{BaseId}-geopoint";

    private const double DefaultStep = 1;

    private sealed class StepLayout
    {
        public string? Text { get; init; }
        public string? UnitItemId { get; init; }
    }

    private readonly ReactiveProperty<double> _altitude;
    private readonly ReactiveProperty<double> _latitude;
    private readonly ReactiveProperty<double> _longitude;
    private readonly ReactiveProperty<double> _step;
    private bool _isSyncingCenterGeoPoint;
    private bool _isSyncingFields;
    private bool _isLoadingStep;

    public GeoPointDialogViewModel()
        : this(NullUnitService.Instance, NullMapService.Instance)
    {
        DesignTime.ThrowIfNotDesignMode();
    }

    public GeoPointDialogViewModel(IUnitService unitService, IMapService mapService)
        : base(DialogId)
    {
        ArgumentNullException.ThrowIfNull(unitService);
        ArgumentNullException.ThrowIfNull(mapService);

        CurrentProvider = mapService
            .CurrentProvider.ToReadOnlyBindableReactiveProperty<ITileProvider>()
            .DisposeItWith(Disposable);

        var distanceUnit = unitService.GetRequiredUnitOfType<DistanceUnit>(DistanceUnit.Id);
        _latitude = new ReactiveProperty<double>(GeoPoint.Zero.Latitude).DisposeItWith(Disposable);
        _longitude = new ReactiveProperty<double>(GeoPoint.Zero.Longitude).DisposeItWith(
            Disposable
        );
        _altitude = new ReactiveProperty<double>(GeoPoint.Zero.Altitude).DisposeItWith(Disposable);
        _step = new ReactiveProperty<double>(
            distanceUnit.CurrentUnitItem.Value.ToSi(DefaultStep)
        ).DisposeItWith(Disposable);

        FieldsEditor = new PropertyEditorViewModel("fields")
            .SetRoutableParent(this)
            .DisposeItWith(Disposable);

        LatitudeProperty = new PropertyUnitReactive(
            "latitude",
            unitService.GetRequiredUnitOfType<LatitudeUnit>(LatitudeUnit.Id),
            _latitude,
            format: "F7"
        )
        {
            Header = Avalonia.RS.Latitude_Name,
            ShortHeader = Avalonia.RS.Latitude_ShortName,
            Icon = Material.Icons.MaterialIconKind.Latitude,
        };
        FieldsEditor.ItemsSource.Add(LatitudeProperty);

        LongitudeProperty = new PropertyUnitReactive(
            "longitude",
            unitService.GetRequiredUnitOfType<LongitudeUnit>(LongitudeUnit.Id),
            _longitude,
            format: "F7"
        )
        {
            Header = Avalonia.RS.Longitude_Name,
            ShortHeader = Avalonia.RS.Longitude_ShortName,
            Icon = Material.Icons.MaterialIconKind.Longitude,
        };
        FieldsEditor.ItemsSource.Add(LongitudeProperty);

        AltitudeProperty = new PropertyUnitReactive(
            "altitude",
            unitService.GetRequiredUnitOfType<AltitudeUnit>(AltitudeUnit.Id),
            _altitude,
            format: "F2"
        )
        {
            Header = Avalonia.RS.Altitude_Name,
            ShortHeader = Avalonia.RS.Altitude_ShortName,
            Icon = Material.Icons.MaterialIconKind.Altimeter,
        };
        FieldsEditor.ItemsSource.Add(AltitudeProperty);

        StepProperty = new PropertyUnitWithLooseValueReactive(
            "step",
            distanceUnit,
            _step,
            validator: stepInSi =>
                stepInSi > 0 && double.IsFinite(stepInSi)
                    ? null
                    : new UnitException(RS.GeoPointDialogStep_PositiveRequired)
        )
        {
            Header = RS.GeoPointDialogViewModel_Step,
            ShortHeader = RS.GeoPointDialogViewModel_Step,
            Description = Avalonia.RS.Distance_Description,
            Icon = Material.Icons.MaterialIconKind.ArrowAll,
        };
        FieldsEditor.ItemsSource.Add(StepProperty);

        CenterGeoPoint = new BindableReactiveProperty<GeoPoint>(GeoPoint.Zero).DisposeItWith(
            Disposable
        );

        CenterGeoPoint
            .Skip(1)
            .Where(_ => !_isSyncingCenterGeoPoint)
            .ObserveOnUIThreadDispatcher()
            .Subscribe(_ =>
            {
                ApplyValueToFields(
                    new GeoPoint(
                        CenterGeoPoint.Value.Latitude,
                        CenterGeoPoint.Value.Longitude,
                        ReadPendingUnitPropertyValue(
                            AltitudeProperty,
                            AltitudeProperty.Unit.CurrentUnitItem.Value,
                            _altitude.Value
                        )
                    )
                );
            })
            .DisposeItWith(Disposable);

        _latitude.Skip(1).Subscribe(_ => ApplyFieldsToCenter()).DisposeItWith(Disposable);
        _longitude.Skip(1).Subscribe(_ => ApplyFieldsToCenter()).DisposeItWith(Disposable);
        _altitude.Skip(1).Subscribe(_ => ApplyFieldsToCenter()).DisposeItWith(Disposable);

        Observable
            .CombineLatest(
                LatitudeProperty.ObservePropertyChanged(property => property.HasValidationErrors),
                LongitudeProperty.ObservePropertyChanged(property => property.HasValidationErrors),
                AltitudeProperty.ObservePropertyChanged(property => property.HasValidationErrors),
                (latitudeHasErrors, longitudeHasErrors, altitudeHasErrors) =>
                    !latitudeHasErrors && !longitudeHasErrors && !altitudeHasErrors
            )
            .Subscribe(isValid => IsValid.Value = isValid)
            .DisposeItWith(Disposable);

        MoveCommand = Observable
            .CombineLatest(
                IsValid,
                StepProperty.ObservePropertyChanged(property => property.HasValidationErrors),
                (isValid, stepHasErrors) => isValid && !stepHasErrors
            )
            .ToReactiveCommand<MoveDirection>(Move)
            .DisposeItWith(Disposable);

        RegisterStepLayout();
    }

    public PropertyEditorViewModel FieldsEditor { get; }
    public PropertyUnitViewModel LatitudeProperty { get; }
    public PropertyUnitViewModel LongitudeProperty { get; }
    public PropertyUnitViewModel AltitudeProperty { get; }
    public PropertyUnitWithLooseValueViewModel StepProperty { get; }
    public IReadOnlyBindableReactiveProperty<ITileProvider> CurrentProvider { get; }
    public BindableReactiveProperty<GeoPoint> CenterGeoPoint { get; }

    public ReactiveCommand<MoveDirection> MoveCommand { get; }

    public void ApplyValueToFields(GeoPoint value)
    {
        _isSyncingFields = true;
        try
        {
            LatitudeProperty.Cancel();
            LongitudeProperty.Cancel();
            AltitudeProperty.Cancel();

            _latitude.Value = value.Latitude;
            _longitude.Value = value.Longitude;
            _altitude.Value = value.Altitude;
        }
        finally
        {
            _isSyncingFields = false;
        }

        ApplyValueToCenter(value);
    }

    public GeoPoint GetResult()
    {
        return new GeoPoint(
            ReadPendingUnitPropertyValue(
                LatitudeProperty,
                LatitudeProperty.Unit.CurrentUnitItem.Value,
                _latitude.Value
            ),
            ReadPendingUnitPropertyValue(
                LongitudeProperty,
                LongitudeProperty.Unit.CurrentUnitItem.Value,
                _longitude.Value
            ),
            ReadPendingUnitPropertyValue(
                AltitudeProperty,
                AltitudeProperty.Unit.CurrentUnitItem.Value,
                _altitude.Value
            )
        );
    }

    private void Move(MoveDirection moveDirection)
    {
        if (StepProperty.HasValidationErrors)
        {
            return;
        }

        var stepInSi = ReadPendingUnitPropertyValue(
            StepProperty,
            StepProperty.CurrentUnitItem.Value,
            _step.Value
        );
        if (stepInSi > 0 && double.IsFinite(stepInSi))
        {
            ApplyValueToFields(GeoPointMoveHelper.Step(GetResult(), stepInSi, moveDirection));
        }
    }

    private void RegisterStepLayout()
    {
        var layout = Layout
            .Register<StepLayout>("Step", LoadStepLayoutAsync)
            .DisposeItWith(Disposable);
        _step
            .Skip(1)
            .Where(_ => !_isLoadingStep && !StepProperty.HasValidationErrors)
            .Select(_ => new StepLayout
            {
                Text = StepProperty.Text.Value,
                UnitItemId = StepProperty.CurrentUnitItem.Value.UnitItemId,
            })
            .SubscribeAwait(layout.SaveAsync)
            .DisposeItWith(Disposable);
        Layout.LoadWhenRootAttached(RootTracking).DisposeItWith(Disposable);
    }

    private async ValueTask LoadStepLayoutAsync(StepLayout step, CancellationToken cancel)
    {
        if (
            step.UnitItemId is null
            || !StepProperty.Unit.AvailableUnits.TryGetValue(step.UnitItemId, out var unitItem)
            || !unitItem.ValidateValue(step.Text).IsSuccess
        )
        {
            return;
        }

        var stepInSi = unitItem.ParseToSi(step.Text);
        if (stepInSi <= 0 || !double.IsFinite(stepInSi))
        {
            return;
        }

        _isLoadingStep = true;
        try
        {
            using (StepProperty.Undo.SuppressChangePublication())
            {
                StepProperty.TrySetUnit(step.UnitItemId);
                StepProperty.Text.Value = step.Text;
                await StepProperty.ApplyFromUser(cancel);
            }
        }
        finally
        {
            _isLoadingStep = false;
        }
    }

    private void ApplyFieldsToCenter()
    {
        if (_isSyncingFields)
        {
            return;
        }

        ApplyValueToCenter(new GeoPoint(_latitude.Value, _longitude.Value, _altitude.Value));
    }

    private void ApplyValueToCenter(GeoPoint value)
    {
        _isSyncingCenterGeoPoint = true;
        try
        {
            CenterGeoPoint.Value = value;
        }
        finally
        {
            _isSyncingCenterGeoPoint = false;
        }
    }

    private static double ReadPendingUnitPropertyValue(
        PropertyTextBoxViewModel property,
        IUnitItem unitItem,
        double fallback
    )
    {
        if (property.IsSync || property.Text.HasErrors)
        {
            return fallback;
        }

        try
        {
            return unitItem.ParseToSi(property.Text.Value);
        }
        catch
        {
            return fallback;
        }
    }

    public override void ApplyDialog(ContentDialog dialog)
    {
        ArgumentNullException.ThrowIfNull(dialog);

        IsValid
            .ObserveOnUIThreadDispatcher()
            .Subscribe(isValid => dialog.IsPrimaryButtonEnabled = isValid)
            .DisposeItWith(Disposable);
    }

    public override IEnumerable<IViewModel> GetChildren()
    {
        yield return FieldsEditor;
    }
}
