using Asv.Avalonia.GeoMap;
using Asv.Common;
using Avalonia.Media;
using Material.Icons;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using R3;

namespace Asv.Avalonia.Example;

public class MapTestPageViewModel : PageViewModel<MapTestPageViewModel>
{
    public const string PageId = "map_test";
    public const MaterialIconKind PageIcon = MaterialIconKind.TestTube;
    public const AsvColorKind PageIconColor = AsvColorKind.Info10;

    private const int PlaneTrailLength = 100;
    private const double InfinityRadius = 750.0;
    private const double InfinityPhaseStep = Math.PI / 90.0;
    private const int HeavyPolygonPointCount = 100_000;

    private readonly GeoPoint _centerPoint;

    public MapTestPageViewModel()
        : this(
            DesignTime.PageContext,
            NullLoggerFactory.Instance,
            DesignTime.DialogService,
            DesignTime.ExtensionService,
            NullMapService.Instance,
            DesignTime.UnitService
        )
    {
        DesignTime.ThrowIfNotDesignMode();
    }

    public MapTestPageViewModel(
        IPageContext context,
        ILoggerFactory loggerFactory,
        IDialogService dialogService,
        IExtensionService extensionService,
        IMapService mapService,
        IUnitService unitService
    )
        : base(PageId, context, loggerFactory, dialogService, extensionService)
    {
        Header = RS.MapTestPageViewModel_Title;
        Icon = PageIcon;
        IconColor = PageIconColor;

        IsCasesPanelOpen = new BindableReactiveProperty<bool>(true).DisposeItWith(Disposable);

        TileProviderSelectorViewModel = new TileProviderSelectorViewModel(mapService)
            .SetRoutableParent(this)
            .DisposeItWith(Disposable);

        MapViewModel = new MapViewModel("Map", mapService).SetRoutableParent(this);

        _centerPoint = MapViewModel.CenterMap.Value;

        MapViewModel.ShowAltitudes.Value = true;
        MapViewModel.ShowPolygonAltitudes.Value = true;
        MapViewModel.AltitudePixelsPerMeter.Value = 0.3;

        LocalCases =
        [
            CreateCase(
                "editable-circle",
                RS.MapTestPageViewModel_Case_EditableCircle,
                isEnabledByDefault: true,
                (addAnchor, scope) =>
                    CreateEditableAnchorCircle(pointCount: 36, radiusMeters: 1000, addAnchor, scope)
            ),
            CreateCase(
                "reversed-local-circle",
                RS.MapTestPageViewModel_Case_ReversedCircle,
                isEnabledByDefault: false,
                (addAnchor, _) =>
                    AddPreloadCircle(
                        addAnchor,
                        "local-circle-ccw",
                        "Circle CCW (2 km)",
                        _centerPoint.RadialPoint(10000, 135),
                        2,
                        "#43A047",
                        "#3043A047",
                        AsvColorKind.Success,
                        reverse: true
                    )
            ),
            CreateCase(
                "rotation-anchors",
                RS.MapTestPageViewModel_Case_RotationAnchors,
                isEnabledByDefault: true,
                (addAnchor, _) => CreateRotationTestAnchors(addAnchor)
            ),
            CreateCase(
                "animated-plane",
                RS.MapTestPageViewModel_Case_AnimatedPlane,
                isEnabledByDefault: true,
                CreateAnimatedPlane
            ),
            CreateCase(
                "heavy-polygon",
                RS.MapTestPageViewModel_HeavyPolygon,
                isEnabledByDefault: false,
                (addAnchor, _) => CreateHeavyPolygon(addAnchor)
            ),
        ];

        PolarRingEastward = new BindableReactiveProperty<bool>(false).DisposeItWith(Disposable);
        PolarRingResult = new BindableReactiveProperty<string>(string.Empty).DisposeItWith(
            Disposable
        );
        PolarRingCase = CreateCase(
            "polar-ring",
            RS.MapTestPageViewModel_Case_PolarRing,
            isEnabledByDefault: false,
            CreatePolarRing
        );

        GlobalCases =
        [
            CreateCase(
                "antimeridian-closed",
                RS.MapTestPageViewModel_Case_AntimeridianClosed,
                isEnabledByDefault: false,
                (addAnchor, _) => CreateAntimeridianClosedPolygons(addAnchor)
            ),
            CreateCase(
                "antimeridian-open-route",
                RS.MapTestPageViewModel_Case_AntimeridianOpenRoute,
                isEnabledByDefault: false,
                (addAnchor, _) => CreateAntimeridianOpenRoute(addAnchor)
            ),
            CreateCase(
                "north-pole-cap",
                RS.MapTestPageViewModel_Case_NorthPoleCap,
                isEnabledByDefault: false,
                (addAnchor, _) =>
                    AddPreloadCircle(
                        addAnchor,
                        "north-pole-cap",
                        "North Pole (82°N, 1000 km)",
                        new GeoPoint(82, 60, 0),
                        1000,
                        "#8E24AA",
                        "#308E24AA",
                        AsvColorKind.Warning
                    )
            ),
            CreateCase(
                "large-circle-over-pole",
                RS.MapTestPageViewModel_Case_LargeCircleOverPole,
                isEnabledByDefault: false,
                (addAnchor, _) =>
                    AddPreloadCircle(
                        addAnchor,
                        "large-north-pole-circle",
                        "Large circle (55°N, 11500 km)",
                        new GeoPoint(55, 60, 0),
                        11500,
                        "#00ACC1",
                        "#2200ACC1",
                        AsvColorKind.Info10
                    )
            ),
            CreateCase(
                "large-circle-over-pole-reversed",
                RS.MapTestPageViewModel_Case_LargeCircleOverPoleReversed,
                isEnabledByDefault: false,
                (addAnchor, _) =>
                    AddPreloadCircle(
                        addAnchor,
                        "large-circle-over-pole-ccw",
                        "Large circle CCW (fills South)",
                        new GeoPoint(55, 60, 0),
                        11500,
                        "#43A047",
                        "#2243A047",
                        AsvColorKind.Success,
                        reverse: true,
                        markerLocation: new GeoPoint(-55, -120, 0)
                    )
            ),
            CreateCase(
                "south-pole-cap",
                RS.MapTestPageViewModel_Case_SouthPoleCap,
                isEnabledByDefault: false,
                (addAnchor, _) =>
                    AddPreloadCircle(
                        addAnchor,
                        "south-pole-cap",
                        "South Pole (82°S, 1000 km)",
                        new GeoPoint(-82, -120, 0),
                        1000,
                        "#D81B60",
                        "#30D81B60",
                        AsvColorKind.Error
                    )
            ),
            CreateCase(
                "antimeridian-altitude",
                RS.MapTestPageViewModel_Case_AltitudeAntimeridian,
                isEnabledByDefault: false,
                (addAnchor, _) => CreateAntimeridianAltitudePolygon(addAnchor)
            ),
        ];

        MapViewModel.DisposeItWith(Disposable);

        UnitService = unitService;
    }

    public TileProviderSelectorViewModel TileProviderSelectorViewModel { get; }
    public MapViewModel MapViewModel { get; }
    public BindableReactiveProperty<bool> IsCasesPanelOpen { get; }
    public IReadOnlyList<MapTestCaseItem> LocalCases { get; }
    public MapTestCaseItem PolarRingCase { get; }
    public BindableReactiveProperty<bool> PolarRingEastward { get; }
    public BindableReactiveProperty<string> PolarRingResult { get; }
    public IBrush PolarRingFill { get; } = SolidColorBrush.Parse("#704F46E5");
    public IReadOnlyList<MapTestCaseItem> GlobalCases { get; }
    public IUnitService UnitService { get; }

    private MapTestCaseItem CreateCase(
        string id,
        string title,
        bool isEnabledByDefault,
        Action<Action<IMapAnchor>, CompositeDisposable> activate
    )
    {
        return new MapTestCaseItem(id, title, isEnabledByDefault, MapViewModel.Anchors, activate)
            .SetRoutableParent(this)
            .DisposeItWith(Disposable);
    }

    #region Local cases

    private void CreateEditableAnchorCircle(
        int pointCount,
        double radiusMeters,
        Action<IMapAnchor> addAnchor,
        CompositeDisposable scope
    )
    {
        var path = new MapAnchor("editable-anchor-path")
        {
            IsVisible = true,
            IsPolygonClosed = true,
            PolygonFill = SolidColorBrush.Parse("#80FFEBCD"),
        };
        addAnchor(path);

        for (var i = 0; i < pointCount; i++)
        {
            var anchor = new MapAnchor($"editable-anchor-{i}")
            {
                Icon = MaterialIconKind.MapMarker,
                Header = string.Format(RS.MapTestPageViewModel_Anchor_Editable, i),
                IsAnnotationVisible = false,
                CenterY = new VerticalOffset(VerticalOffsetEnum.Bottom, 0),
                Location = _centerPoint
                    .RadialPoint(radiusMeters, 360.0 / pointCount * i)
                    .SetAltitude(300 + (200 * Math.Sin(2 * Math.PI * i / pointCount))),
            };
            if (i % 2 == 0)
            {
                AddDemoMenu(anchor);
            }

            addAnchor(anchor);

            path.Polygon.Add(anchor.Location);
            var index = i;
            anchor
                .ObservePropertyChanged(x => x.Location)
                .Subscribe(location => path.Polygon[index] = location)
                .AddTo(scope);
        }
    }

    private void CreateRotationTestAnchors(Action<IMapAnchor> addAnchor)
    {
        // long annotation text
        AddAnchor(
            addAnchor,
            "long-text",
            MaterialIconKind.InformationOutline,
            RS.MapTestPageViewModel_Anchor_LongText,
            _centerPoint.RadialPoint(400, 0),
            centerY: new VerticalOffset(VerticalOffsetEnum.Bottom, 0)
        );

        // cluster of close anchors
        for (int i = 0; i < 5; i++)
        {
            AddAnchor(
                addAnchor,
                $"cluster-{i}",
                MaterialIconKind.CircleSmall,
                string.Format(RS.MapTestPageViewModel_Anchor_Cluster, i),
                _centerPoint.RadialPoint(50 + (i * 20), 45 + (i * 5))
            );
        }

        // edge anchors
        foreach (
            var (name, bearing) in new[]
            {
                ("North", 0.0),
                ("East", 90.0),
                ("South", 180.0),
                ("West", 270.0),
            }
        )
        {
            AddAnchor(
                addAnchor,
                $"edge-{name.ToLowerInvariant()}",
                MaterialIconKind.ArrowAll,
                string.Format(RS.MapTestPageViewModel_Anchor_Edge, name),
                _centerPoint.RadialPoint(2000, bearing)
            );
        }

        // different CenterX/CenterY offsets
        var offsetConfigs = new (string Name, HorizontalOffset Hx, VerticalOffset Vy)[]
        {
            ("TopLeft", new(HorizontalOffsetEnum.Left, 0), new(VerticalOffsetEnum.Top, 0)),
            ("TopRight", new(HorizontalOffsetEnum.Right, 0), new(VerticalOffsetEnum.Top, 0)),
            ("BottomLeft", new(HorizontalOffsetEnum.Left, 0), new(VerticalOffsetEnum.Bottom, 0)),
            ("BottomRight", new(HorizontalOffsetEnum.Right, 0), new(VerticalOffsetEnum.Bottom, 0)),
            (
                "CenterOffset20",
                new(HorizontalOffsetEnum.Center, 20),
                new(VerticalOffsetEnum.Center, 20)
            ),
        };
        for (var i = 0; i < offsetConfigs.Length; i++)
        {
            var (name, hx, vy) = offsetConfigs[i];
            AddAnchor(
                addAnchor,
                $"offset-{name.ToLowerInvariant()}",
                MaterialIconKind.CrosshairsGps,
                string.Format(RS.MapTestPageViewModel_Anchor_Offset, name),
                _centerPoint.RadialPoint(600, 72.0 * i),
                centerX: hx,
                centerY: vy
            );
        }

        // UseMapRotation comparison
        AddAnchor(
            addAnchor,
            "rotate-with-map",
            MaterialIconKind.Rotate3dVariant,
            RS.MapTestPageViewModel_Anchor_RotatesWithMap,
            _centerPoint.RadialPoint(500, 135),
            useMapRotation: true,
            azimuth: 45
        );

        AddAnchor(
            addAnchor,
            "no-map-rotation",
            MaterialIconKind.Rotate3dVariant,
            RS.MapTestPageViewModel_Anchor_NoMapRotation,
            _centerPoint.RadialPoint(500, 160),
            useMapRotation: false,
            azimuth: 45
        );

        // anchor with extreme azimuth values
        AddAnchor(
            addAnchor,
            "extreme-azimuth",
            MaterialIconKind.CompassOutline,
            RS.MapTestPageViewModel_Anchor_ExtremeAzimuth,
            _centerPoint.RadialPoint(500, 200),
            useMapRotation: true,
            azimuth: 359.9
        );

        // anchor at exact center
        AddAnchor(
            addAnchor,
            "at-center",
            MaterialIconKind.Bullseye,
            RS.MapTestPageViewModel_Anchor_Center,
            _centerPoint
        );
    }

    private void CreateAnimatedPlane(Action<IMapAnchor> addAnchor, CompositeDisposable scope)
    {
        var plane = AddAnchor(
            addAnchor,
            "plane",
            MaterialIconKind.Navigation,
            RS.MapTestPageViewModel_Anchor_Plane,
            _centerPoint,
            useMapRotation: true
        );

        var planeTrail = new MapAnchor("plane-trail")
        {
            IsVisible = false,
            IsPolygonClosed = false,
            PolygonPen = new Pen(SolidColorBrush.Parse("#FF1E88E5"), 2),
        };
        addAnchor(planeTrail);

        var phase = 0.0;
        UpdatePlanePose(plane, _centerPoint, phase, planeTrail);

        Observable
            .Timer(TimeSpan.Zero, TimeSpan.FromMilliseconds(100))
            .ObserveOnUIThreadDispatcher()
            .Subscribe(_ =>
            {
                phase += InfinityPhaseStep;
                UpdatePlanePose(plane, _centerPoint, phase, planeTrail);
            })
            .AddTo(scope);
    }

    private void CreateHeavyPolygon(Action<IMapAnchor> addAnchor)
    {
        var anchor = new MapAnchor("heavy-polygon")
        {
            IsVisible = true,
            IsPolygonClosed = true,
            PolygonPen = new Pen(SolidColorBrush.Parse("#FF4CAF50")),
            PolygonFill = SolidColorBrush.Parse("#404CAF50"),
        };

        var polygonCenter = _centerPoint.RadialPoint(5000, 315);
        const double radius = 10000.0;

        var points = new GeoPoint[HeavyPolygonPointCount];
        for (var i = 0; i < HeavyPolygonPointCount; i++)
        {
            var bearing = 360.0 * i / HeavyPolygonPointCount;
            points[i] = polygonCenter.RadialPoint(radius, bearing);
        }

        anchor.Polygon.AddRange(points);

        addAnchor(anchor);
    }

    #endregion

    #region Global polygon cases

    private void CreatePolarRing(Action<IMapAnchor> addAnchor, CompositeDisposable scope)
    {
        var center = MapViewModel.CenterMap.Value;
        var zoom = MapViewModel.Zoom.Value;
        MapViewModel.CenterMap.Value = GeoPoint.Zero;
        MapViewModel.Zoom.Value = MapViewModel.MinZoom.Value;
        R3.Disposable.Create(() =>
            {
                MapViewModel.CenterMap.Value = center;
                MapViewModel.Zoom.Value = zoom;
            })
            .AddTo(scope);

        const double latitude = 80;
        GeoPoint[] ring =
        [
            new(latitude, -135, 0),
            new(latitude, -45, 0),
            new(latitude, 45, 0),
            new(latitude, 135, 0),
        ];
        var anchor = new MapAnchor("polar-ring-path")
        {
            Icon = null,
            IsReadOnly = true,
            IsPolygonClosed = true,
            PolygonPen = new Pen(SolidColorBrush.Parse("#4F46E5"), 3),
            PolygonFill = PolarRingFill,
        };
        PolarRingEastward
            .Subscribe(eastward =>
            {
                anchor.Polygon.Clear();
                anchor.Polygon.AddRange(eastward ? ring : ring.Reverse().ToArray());
                PolarRingResult.Value = RS.MapTestPageViewModel_Case_PolarRingHint;
            })
            .AddTo(scope);
        addAnchor(anchor);
    }

    private static void CreateAntimeridianClosedPolygons(Action<IMapAnchor> addAnchor)
    {
        AddPolygonAnchor(
            addAnchor,
            "antimeridian-quad",
            "Quad ±180°",
            new GeoPoint(22, 170, 0),
            [
                new GeoPoint(30, 170, 0),
                new GeoPoint(30, -170, 0),
                new GeoPoint(14, -170, 0),
                new GeoPoint(14, 170, 0),
            ],
            isClosed: true,
            strokeHex: "#E53935",
            fillHex: "#38E53935",
            iconColor: AsvColorKind.Error
        );

        AddPreloadCircle(
            addAnchor,
            "antimeridian-circle",
            "Circle ±180° (600 km)",
            new GeoPoint(-10, 179.99, 0),
            600,
            "#1E88E5",
            "#301E88E5",
            AsvColorKind.Info5
        );
    }

    private static void CreateAntimeridianOpenRoute(Action<IMapAnchor> addAnchor)
    {
        AddPolygonAnchor(
            addAnchor,
            "antimeridian-route",
            "Open route ±180°",
            new GeoPoint(65, 179, 0),
            [
                new GeoPoint(64, 165, 0),
                new GeoPoint(65, 179, 0),
                new GeoPoint(65, -178, 0),
                new GeoPoint(62, -165, 0),
            ],
            isClosed: false,
            strokeHex: "#FB8C00",
            fillHex: null,
            iconColor: AsvColorKind.Warning,
            strokeThickness: 3.0
        );
    }

    private static void CreateAntimeridianAltitudePolygon(Action<IMapAnchor> addAnchor)
    {
        AddPolygonAnchor(
            addAnchor,
            "altitude-antimeridian",
            "3D Altitude ±180°",
            new GeoPoint(45, 170, 200),
            [
                new GeoPoint(52, 170, 200),
                new GeoPoint(52, -170, 350),
                new GeoPoint(38, -170, 200),
                new GeoPoint(38, 170, 350),
            ],
            isClosed: true,
            strokeHex: "#00ACC1",
            fillHex: "#2800ACC1",
            iconColor: AsvColorKind.Info5
        );
    }

    #endregion

    #region Helpers

    private static MapAnchor AddAnchor(
        Action<IMapAnchor> addAnchor,
        string id,
        MaterialIconKind icon,
        string title,
        GeoPoint location,
        HorizontalOffset? centerX = null,
        VerticalOffset? centerY = null,
        bool useMapRotation = false,
        double? azimuth = null
    )
    {
        var anchor = new MapAnchor(id)
        {
            Icon = icon,
            Header = title,
            IsReadOnly = true,
            IsAnnotationVisible = true,
            Location = location,
            CenterX = centerX ?? new HorizontalOffset(HorizontalOffsetEnum.Center, 0),
            CenterY = centerY ?? new VerticalOffset(VerticalOffsetEnum.Center, 0),
            UseMapRotation = useMapRotation,
            Azimuth = azimuth ?? 0,
        };

        addAnchor(anchor);
        return anchor;
    }

    private static void AddDemoMenu(MapAnchor anchor)
    {
        anchor.Menu.Add(
            new MenuItem("demo-info", RS.MapTestPageViewModel_Menu_Info)
            {
                Icon = MaterialIconKind.InformationOutline,
            }
        );
        anchor.Menu.Add(
            new MenuItem("demo-action", RS.MapTestPageViewModel_Menu_Action)
            {
                Icon = MaterialIconKind.GestureTapButton,
            }
        );
    }

    private static void UpdatePlanePose(
        MapAnchor plane,
        GeoPoint centerPoint,
        double phase,
        MapAnchor planeTrail
    )
    {
        var sinPhase = Math.Sin(phase);
        var cosPhase = Math.Cos(phase);

        var eastOffset = InfinityRadius * sinPhase;
        var northOffset = InfinityRadius * sinPhase * cosPhase;

        var eastVelocity = InfinityRadius * cosPhase;
        var northVelocity = InfinityRadius * ((cosPhase * cosPhase) - (sinPhase * sinPhase));

        plane.Location = OffsetFromCenter(centerPoint, eastOffset, northOffset);
        plane.Azimuth = Math.Atan2(eastVelocity, northVelocity) * 180.0 / Math.PI;
        plane.Header = string.Format(
            RS.MapTestPageViewModel_Anchor_PlaneAzimuth,
            $"{NormalizeAngle(plane.Azimuth):F0}"
        );

        planeTrail.Polygon.Add(plane.Location);
        while (planeTrail.Polygon.Count > PlaneTrailLength)
        {
            planeTrail.Polygon.RemoveAt(0);
        }
    }

    private static GeoPoint OffsetFromCenter(
        GeoPoint centerPoint,
        double eastOffset,
        double northOffset
    )
    {
        var distance = Math.Sqrt((eastOffset * eastOffset) + (northOffset * northOffset));
        if (distance <= double.Epsilon)
        {
            return centerPoint;
        }

        var azimuth = Math.Atan2(eastOffset, northOffset) * 180.0 / Math.PI;
        return centerPoint.RadialPoint(distance, azimuth);
    }

    private static double NormalizeAngle(double angle)
    {
        var normalized = angle % 360.0;
        return normalized < 0 ? normalized + 360.0 : normalized;
    }

    private static void AddPreloadCircle(
        Action<IMapAnchor> addAnchor,
        string id,
        string header,
        GeoPoint center,
        double radiusKm,
        string strokeHex,
        string fillHex,
        AsvColorKind iconColor,
        bool reverse = false,
        GeoPoint? markerLocation = null
    )
    {
        var points = MapPreloadTilePlanner.CreateBoundary(center, radiusKm);
        if (reverse)
        {
            points = points.Reverse().ToArray();
        }

        AddPolygonAnchor(
            addAnchor,
            id,
            header,
            markerLocation ?? center,
            points,
            isClosed: true,
            strokeHex: strokeHex,
            fillHex: fillHex,
            iconColor: iconColor
        );
    }

    private static void AddPolygonAnchor(
        Action<IMapAnchor> addAnchor,
        string id,
        string header,
        GeoPoint markerLocation,
        IReadOnlyList<GeoPoint> points,
        bool isClosed,
        string strokeHex,
        string? fillHex,
        AsvColorKind iconColor,
        double strokeThickness = 2.0
    )
    {
        var anchor = new MapAnchor(id)
        {
            Header = header,
            Location = markerLocation,
            Icon = MaterialIconKind.MapMarkerRadius,
            IconSize = 30,
            IconColor = iconColor,
            CenterX = new HorizontalOffset(HorizontalOffsetEnum.Center, 0),
            CenterY = new VerticalOffset(VerticalOffsetEnum.Center, 0),
            IsReadOnly = true,
            IsAnnotationVisible = true,
            IsPolygonClosed = isClosed,
            PolygonPen = new Pen(SolidColorBrush.Parse(strokeHex), strokeThickness),
            PolygonFill = fillHex is not null ? SolidColorBrush.Parse(fillHex) : null,
        };

        anchor.Polygon.AddRange(points);

        addAnchor(anchor);
    }

    #endregion

    public override IEnumerable<IViewModel> GetChildren()
    {
        yield return TileProviderSelectorViewModel;
        yield return MapViewModel;

        foreach (var item in LocalCases)
        {
            yield return item;
        }

        yield return PolarRingCase;
        foreach (var item in GlobalCases)
        {
            yield return item;
        }
    }

    protected override void AfterLoadExtensions() { }
}
