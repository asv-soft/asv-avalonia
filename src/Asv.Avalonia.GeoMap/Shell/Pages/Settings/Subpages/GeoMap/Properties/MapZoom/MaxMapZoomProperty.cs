using Asv.Common;
using Material.Icons;
using R3;

namespace Asv.Avalonia.GeoMap;

public class MaxMapZoomProperty : MapZoomPropertyBase
{
    public const string ViewModelId = "map-max-zoom";

    public MaxMapZoomProperty()
        : this(NullMapService.Instance)
    {
        DesignTime.ThrowIfNotDesignMode();
    }

    public MaxMapZoomProperty(IMapService mapService)
        : base(ViewModelId, mapService.MaxZoom)
    {
        Header = RS.SettingsGeoMapView_MaxZoomProperty_Title;
        Description = RS.SettingsGeoMapView_MaxZoomProperty_Description;
        Icon = MaterialIconKind.MagnifyPlusOutline;
        IconColor = AsvColorKind.Info5;

        mapService
            .MinZoom.Skip(1)
            .ObserveOnUIThreadDispatcher()
            .Select(minZoom => Enumerable.Range(minZoom, IZoomService.MaxZoomLevel - minZoom + 1))
            .Subscribe(SetAvailableValues)
            .DisposeItWith(Disposable);
        SetAvailableValues(
            Enumerable.Range(
                mapService.MinZoom.Value,
                IZoomService.MaxZoomLevel - mapService.MinZoom.Value + 1
            )
        );
        RegisterItemsCleanup();
    }
}
