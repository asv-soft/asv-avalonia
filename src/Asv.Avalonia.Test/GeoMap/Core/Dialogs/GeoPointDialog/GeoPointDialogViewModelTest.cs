using Asv.Avalonia.GeoMap;
using Asv.Cfg;
using Avalonia.Headless.XUnit;
using R3;
using Xunit;

namespace Asv.Avalonia.Test;

public sealed class GeoPointDialogViewModelTest
{
    [AvaloniaFact]
    public void IsValid_CorrectedAltitude_WaitsForIndependentRule()
    {
        // Arrange
        var cfg = new InMemoryConfiguration();
        using var latitude = new LatitudeUnit(cfg, [new LatitudeDegreeUnitItem()]);
        using var longitude = new LongitudeUnit(cfg, [new LongitudeDegreeUnitItem()]);
        using var altitude = new AltitudeUnit(cfg, [new AltitudeMeterUnitItem()]);
        using var distance = new DistanceUnit(cfg, [new DistanceMeterUnitItem()]);
        var units = new UnitService([latitude, longitude, altitude, distance]);
        using var dialog = new GeoPointDialogViewModel(units, NullMapService.Instance);
        using var rule = new ReactiveProperty<bool>(true);
        using var registration = dialog.Validation.AddRule(rule);
        var states = new List<bool>();
        using var subscription = dialog.IsValid.Subscribe(states.Add);

        // Act
        dialog.AltitudeProperty.Text.Value = "invalid";
        var validAfterInvalidAltitude = dialog.IsValid.CurrentValue;
        rule.Value = false;
        dialog.AltitudeProperty.Text.Value = "10";
        var validAfterCorrection = dialog.IsValid.CurrentValue;
        rule.Value = true;

        // Assert
        Assert.Same(dialog.Validation.IsValid, dialog.IsValid);
        Assert.False(validAfterInvalidAltitude);
        Assert.False(validAfterCorrection);
        Assert.Equal([true, false, true], states);
    }
}
