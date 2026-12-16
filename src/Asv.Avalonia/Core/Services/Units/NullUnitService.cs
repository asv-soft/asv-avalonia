namespace Asv.Avalonia;

public class NullUnitService : IUnitService
{
    #region Static

    public static NullUnitService Instance { get; } = new();

    #endregion

    private readonly Lock _lock = new();

    private readonly IUnit _altitude = new AltitudeUnit(
        DesignTime.Configuration,
        [new AltitudeMeterUnitItem(), new AltitudeFeetUnitItem()]
    );
    private readonly IUnit _latitude = new LatitudeUnit(
        DesignTime.Configuration,
        [new LatitudeDmsUnitItem(), new LatitudeDegreeUnitItem()]
    );
    private readonly IUnit _longitude = new LongitudeUnit(
        DesignTime.Configuration,
        [new LongitudeDmsUnitItem(), new LongitudeDegreeUnitItem()]
    );
    private readonly IUnit _angle = new AngleUnit(
        DesignTime.Configuration,
        [new AngleDegreeUnitItem(), new AngleDmsUnitItem()]
    );
    private readonly IUnit _frequency = new FrequencyUnit(
        DesignTime.Configuration,
        [
            new FrequencyHertzUnitItem(),
            new FrequencyGigahertzUnitItem(),
            new FrequencyMegahertzUnitItem(),
            new FrequencyKilohertzUnitItem(),
        ]
    );
    private readonly IUnit _meter = new DistanceUnit(
        DesignTime.Configuration,
        [new DistanceMeterUnitItem(), new DistanceNauticalMileUnitItem()]
    );
    private readonly IUnit _velocity = new VelocityUnit(
        DesignTime.Configuration,
        [new VelocityMetersPerSecondUnitItem(), new VelocityKilometersPerHourUnitItem()]
    );
    private readonly IUnit _timeSpan = new TimeSpanUnit(
        DesignTime.Configuration,
        [new TimeSpanSecondUnitItem(), new TimeSpanHourMinuteSecondUnitItem()]
    );
    private readonly IUnit _throttle = new ThrottleUnit(
        DesignTime.Configuration,
        [new ThrottlePercentUnitItem(), new ThrottleNormalizedUnitItem()]
    );
    private readonly IUnit _dataSize = new DataSizeUnit(
        DesignTime.Configuration,
        [
            new DataSizeByteUnitItem(),
            new DataSizeKilobyteUnitItem(),
            new DataSizeMegabyteUnitItem(),
            new DataSizeGigabyteUnitItem(),
            new DataSizeTerabyteUnitItem(),
        ]
    );
    private readonly IUnit _dataRate = new DataRateUnit(
        DesignTime.Configuration,
        [
            new DataRateBytePerSecondUnitItem(),
            new DataRateKilobytePerSecondUnitItem(),
            new DataRateMegabytePerSecondUnitItem(),
            new DataRateGigabytePerSecondUnitItem(),
            new DataRateTerabytePerSecondUnitItem(),
        ]
    );

    private readonly Dictionary<string, IUnit> _units;

    private NullUnitService()
    {
        _units = new Dictionary<string, IUnit>([
            new(_altitude.UnitId, _altitude),
            new(_latitude.UnitId, _latitude),
            new(_longitude.UnitId, _longitude),
            new(_angle.UnitId, _angle),
            new(_frequency.UnitId, _frequency),
            new(_meter.UnitId, _meter),
            new(_velocity.UnitId, _velocity),
            new(_timeSpan.UnitId, _timeSpan),
            new(_throttle.UnitId, _throttle),
            new(_dataSize.UnitId, _dataSize),
            new(_dataRate.UnitId, _dataRate),
        ]);
    }

    public IReadOnlyDictionary<string, IUnit> Units => _units;

    public void Extend(IUnit unit)
    {
        using (_lock.EnterScope())
        {
            if (Units.ContainsKey(unit.UnitId))
            {
                return;
            }

            _units.TryAdd(unit.UnitId, unit);
        }
    }
}
