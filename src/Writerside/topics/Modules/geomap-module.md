# GeoMap module

<img src="guide-geomap.png" dark-src="guide-geomap.png" alt="Map test with annotations and provider selector" thumbnail="true"/>

Open Home → Map test. The example exercises annotations, icon rotation, offsets, and the provider selector. Basemap availability depends on the configured provider and network access.

`Asv.Avalonia.GeoMap` provides tile loading, map controls, geographic markers, map settings, and coordinate dialogs. Register it after the framework core and shell:

```c#
using Asv.Avalonia;
using Asv.Avalonia.GeoMap;

builder.RegisterModuleGeoMap();
```

The default registration includes `IMapService`, `ITileProviderService`, `ITileLoader`, `IZoomService`, memory and file-system tile caches, provider view models, dialogs, and the map settings page.

## Display a map with a marker

Use `MapViewModel` as the data context of `MapView`. The following factory can be called by a page view model that receives `IMapService` through dependency injection:

```c#
using Asv.Avalonia;
using Asv.Avalonia.GeoMap;
using Asv.Common;
using Material.Icons;

static MapViewModel CreateMap(IMapService mapService)
{
    var location = new GeoPoint(56.84, 60.61, 250);
    var map = new MapViewModel("site-map", mapService);
    map.CenterMap.Value = location;
    map.Zoom.Value = 12;
    map.Anchors.Add(new MapAnchor("inspection-site")
    {
        Header = "Inspection site",
        Location = location,
        Icon = MaterialIconKind.MapMarker,
    });
    return map;
}
```

Here, `GeoPoint` contains latitude and longitude in degrees and altitude in meters. Use stable, distinct model identifiers for your map and anchors. Dispose the map with its owning page; the map owns its anchor collection and disposes removed anchors. Change bound collections and properties on the UI thread.

If your page exposes the resulting model as `Map`, embed the view in its AXAML:

```xml
<UserControl xmlns="https://github.com/avaloniaui"
             xmlns:x="http://schemas.microsoft.com/winfx/2006/xaml"
             xmlns:map="clr-namespace:Asv.Avalonia.GeoMap;assembly=Asv.Avalonia.GeoMap">
    <map:MapView DataContext="{Binding Map}" />
</UserControl>
```

Adapt the surrounding control declaration and `x:DataType` to your page. `MapView` binds the center, zoom, rotation, provider, selected anchor, and marker collection. For lower-level composition, use `MapItemsControl`; the implementation of `MapView.axaml` is a working example of its bindings and item templates.

The example application includes **Map test** and a map-controls gallery. Their source is under `Asv.Avalonia.Example/Shell/Pages/MapTestPage` and `ControlsGallery/MapControls`.

## Providers and API keys

The default provider registry includes OpenStreetMap variants, Google, Bing, Yandex, ArcGIS, HERE, Thunderforest, WikiMapia, and an empty provider. This list describes registered implementations; it does not guarantee that every remote service is available or usable without credentials.

Use the map settings page to select a provider and edit credentials for protected providers. `IProtectedTileProvider.ApiKey` is the credential boundary; changing a protected HTTP provider's key resets its error state. `TileProviderSelectorViewModel` supplies the provider-selection UI.

To add your own implementation of `ITileProvider` after module registration:

```c#
builder.ViewModel.RegisterTileProvider<MyTileProvider>();
```

`MyTileProvider` is an application-defined class implementing `ITileProvider`. The registration adds it as a singleton. Inspect `HttpTileProvider`, `ProtectedHttpTileProvider`, and the providers under `Core/Services/ProviderService/Providers` before implementing request URLs and projections.

Tile loading uses memory and file-system caches. A cached tile is not evidence that new network requests succeed. Provider availability, attribution, licensing, quotas, and key requirements remain properties of the selected service; configure them for your deployment.

## Edit a geographic location

The module registers dialogs with `IDialogService`. A page that already receives that service can request a coordinate selection:

```c#
using Asv.Avalonia;
using Asv.Avalonia.GeoMap;
using Asv.Common;

GeoPoint? selected = await dialogs.ShowGeoPointDialogAsync(
    new GeoPoint(56.84, 60.61, 250));

if (selected is { } location)
{
    Map.CenterMap.Value = location;
}
```

The nullable result represents cancellation. For a credential editor, use `ShowEditApiKeyDialogAsync(currentApiKey)` and apply the accepted value to your provider/configuration. Opening the dialog alone does not persist an API key.

See `GeoMapDialogServiceExtensions.cs` for optional icon, status, color, and dialog-size arguments.

## Polygons and polylines

Assign geographic vertices to `IMapAnchor.Polygon` (or `MapItem.Polygon` when using `MapItemsControl`) and set
`IsPolygonClosed` to `true` for a closed polygon or `false` for an open polyline. Use `PolygonPen` and `PolygonFill`
on the anchor or `Pen` and `Fill` on the map item.

**Vertex connection and antimeridian crossing.** Consecutive vertices are connected by straight segments in map
projection coordinates (not great-circle geodesics), always taking the shortest horizontal path across `±180°` (at most
half the world width). If you need a geodesic arc or spherical circle, discretize it into vertices first (as
`MapPreloadTilePlanner.CreateBoundary` does).

**Edges spanning exactly 180° of longitude.** When both horizontal paths are equally short, the polygon and
altitude layers choose the westward path, including for the closing edge. Reversing the vertices can therefore
change the path and the filled region. A closed contour with two such edges can wrap around a pole.

To specify the intended path, insert intermediate vertices so that each step spans less than 180° of longitude.
For example, to draw a rectangle from 90°W to 90°E across Greenwich, add a vertex at 0° longitude on both
the northern and southern edges. To cross the antimeridian instead, use 180° longitude on both edges.

**Vertices on the antimeridian.** For a closed contour, changing the starting vertex while keeping the same
traversal direction preserves the filled region. An edge along the antimeridian follows the neighboring segments.
For example, a rectangle between 170°E and 180° has its boundary on the right, even if the vertices use −180°.
If the path enters and leaves the antimeridian on opposite sides, the shared edge appears on both map edges.
The outline, altitude faces and stems use the same placement.

Both layers skip vertices whose projected coordinates are non-finite and connect the remaining vertices in order.
A non-finite altitude leaves the geographic contour intact.

**Closing a polygon.** You can repeat the first position at the end of the list or let the renderer close the
contour. The repeated position does not add a vertex to the footprint, even if its altitude differs. At least
three projected vertices must remain for the polygon to have a fill. For example, `A → B → A` produces a line
even when A and B are 180° apart and the final A has a different altitude.

**Default winding order and fill side.**
- **Non-polar closed polygons** (contours that do not enclose a pole, including shapes crossing `±180°`) fill
  their bounded interior. Reversing the vertex order preserves the filled region when no edge spans exactly 180°.
- **Polar closed polygons** (contours enclosing a single pole, which wrap `360°` in longitude and split the flat map
  horizontally) use **clockwise (CW) winding** — the interior lies to the right of the directed boundary, matching
  `MapPreloadTilePlanner.CreateBoundary` and clockwise navigation bearings. Traversing westward fills toward the North
  Pole (`+MaxLatitude`); traversing eastward fills toward the South Pole (`-MaxLatitude`).

**Inverted fill.** With `MapItemsControl`, set `MapItem.IsPolygonFillInverted` to `true` to shade the rest of the
map outside a simple closed polygon. For a loop around one pole, this switches the filled side to the opposite pole.
For a bounded loop, the shaded region includes both poles. The outline stays on the original boundary, including
where it crosses the antimeridian. The default `IMapAnchor` template uses the standard fill.

To shade the whole map without an outline, use a closed, inverted `MapItem` with a `Fill` brush and an empty
`Polygon` list. A null polygon or an open path has no fill. The map clips the shading to its projected extent.

**Projection latitude limits.** In projections with a finite latitude bound (`IMapProjection.MaxLatitude`, `±85.0511°`
in `WebMercatorProjection`), vertices outside `±MaxLatitude` are clamped to the projection edge. Outline segments whose
endpoints both exceed the same latitude bound are omitted, while polar fill continues to the projection edge.

### How WorldPath represents a contour

`WorldPath` is an internal geometry helper shared by `PolygonLayer` and `AltitudeLayer`. Each layer builds a
path from the ordered vertices, projection, zoom and tile size. The path projects latitude and longitude at
zero altitude. All positions are in world pixels before screen translation and rotation.

The rounding tolerance scales with `WorldSize`. `WorldPath` snaps projected X coordinates within that
tolerance of the antimeridian to the exact map edge. It uses the same tolerance to resolve half-world
ties westward. A crossing outside that tolerance keeps both pieces, even when one is very short.

- **Fill.** The indexer follows the continuous contour across map copies. At zoom 2 with 256-pixel tiles,
  `WorldSize` is 1024 pixels. A position just east of the right edge can therefore have an unwrapped X greater
  than 1024. `MinCopy` and `MaxCopy` give the inclusive range of copies used for the fill. For a closed ring,
  `path[path.Count]` is the closing point and its X differs from the first X by `WrapCount * WorldSize`.
  `PolygonLayer` uses that signed turn count to choose the fill side and decides when it can reuse the fill
  geometry for the outline.
- **Edges.** `Segments()` returns pieces within one map width, in traversal order. Each piece retains
  `StartIndex` and `EndIndex` into the original input list, plus `StartFraction` and `EndFraction` along the
  projected source edge. A crossing from 170°E to 170°W produces two pieces with fractions 0 to 0.5 and
  0.5 to 1. Both keep the same source indices. The outline and altitude faces use the same split.
- **Vertices.** `VisibleVertices()` emits each original position within the latitude limit on the applicable
  map edge or edges. A split inside an edge creates no extra vertex. At an explicit closure, `IncomingIndex`
  refers to the repeated endpoint and `OutgoingIndex` to the first point. Consumers must read these indices
  against the original list in the same order, including any skipped input positions.

## Altitude display layer

`MapView` provides an optional polygon altitude layer, disabled by default.
Standalone anchor markers do not produce altitude geometry.

```c#
map.ShowAltitudes.Value = true;
map.AltitudePixelsPerMeter.Value = 0.3;
```

Each polygon vertex produces a screen-vertical stem from its geographic position.
Upper endpoints are connected in vertex order. Adjacent stems form filled side
faces. Closed polygons include the final edge back to the first vertex; open
polylines do not. There are no upper endpoint circles.

Outlines use the polygon pen at 50% opacity. Side faces use the same pen brush
at 15% opacity. The layer stroke is a fallback for polygons without a pen.
Map rotation changes base positions but stems always point upwards on screen.

Stem length is `abs(GeoPoint.Altitude) * AltitudePixelsPerMeter`, in
device-independent pixels. This is a visual scale independent of map zoom,
not terrain clearance or a conversion between altitude datums. Non-finite
heights and their adjacent faces are omitted. When a segment crosses the antimeridian, its height is
interpolated at the crossing. Stems outside the projection latitude limits are omitted. Faces follow the same
latitude clipping rules as the outline. Map dragging preserves altitude.

`AltitudeLayer` converts source altitudes to stem lengths and interpolates those lengths using the segment
fractions. For example, a midpoint crossing between −10 m and 20 m at 2 pixels per meter has a height of
30 pixels. At an explicitly repeated position, the incoming face ends at the closing height and the outgoing
face starts at the initial height. The layer draws their overlapping stems once, up to the greater finite height.

Turning the layer off disconnects map, marker and polygon subscriptions and clears
tracked containers. `ShowPolygonAltitudes` remains an optional programmatic filter
and defaults to `true`; the example exposes a single altitude-layer switch.

Use `MapAltitudeToggle` for a round map-toolbar button matching `MapRuler`:

```xml
<map:MapAltitudeToggle
    IsChecked="{Binding MapViewModel.ShowAltitudes.Value, Mode=TwoWay}" />
```

## Map input presets

Open **Settings → Map** to choose a complete gesture for each map action.
Assignments are shared by all maps using the registered `IMapService`, take effect
immediately, and are saved in application configuration.

| Action | Default gesture |
|---|---|
| Pan the map | Left-button drag |
| Move editable markers | Ctrl + left-button drag |
| Rectangle selection | Shift + left-button drag |
| Zoom | Mouse wheel |

For dragging, choose the left or middle mouse button, optionally combined with
Ctrl, Shift, Alt, or Command/Windows. Zoom additionally offers the mouse wheel
with the same modifier choices. Selecting a drag gesture for zoom replaces wheel
zoom: drag upwards to zoom in and downwards to zoom out. Each 40 device-independent
pixels changes the zoom by one level. Trackpad pinch is controlled separately by
`EnableTouchpadGestures` and remains available even when no zoom preset is assigned.

An exact gesture cannot be assigned to two actions. The editor rejects the change,
shows which action already uses that gesture, and keeps the previous assignment.
For example, to use **Shift + left-button drag** for zoom, first change rectangle
selection to **Alt + left-button drag** or **Unassigned**, then assign Shift to zoom.
Use **Reset map controls** to restore all four defaults. Escape continues to cancel
an active map interaction session and is not changed by these pointer presets.

Read-only markers remain fixed. A marker's `CanDragWithoutModifier` opt-in is
preserved, except when the marker-move action is unassigned. Changing input
settings during a drag releases pointer capture and stops the old gesture.

Applications can also configure the shared service directly:

```c#
IMapInputService input = mapService.Input!;
if (!input.TryAssign(MapInputAction.MoveMarkers, MapGesturePreset.AltLeftDrag, out var conflict))
{
    // The previous assignment remains active; inspect conflict for the other action.
}
input.Reset();
```

A custom `IMapService` can omit `Input` and retain the default gestures. For a
standalone `MapItemsControl`, assign its `InputBindings` property directly.

## Preload a map area

Open **Settings → Map → Preload map** in the subpage action bar. The Expanded
dialog starts at the map preview center. Click the map or drag the center marker
to position the circular download area, then set its radius in kilometers.

The preview shows the geographic region. A radius larger than half the distance to the antipode shades
the world except for a smaller circle around that opposite point. For example, a 15,000 km radius centered
at 0° latitude, 90°E leaves a region of about 5,015 km around 0° latitude, 90°W unshaded. The preview
samples the spherical boundary more densely for large circles and computes its intersections with the
projection's latitude limits. Tile selection uses the original center and
radius, so a tile that only partly intersects the shaded region is included.

Enter the maximum radius of **20,015.2 km** to cover the whole map. The outline disappears.
Enter a smaller radius to return to a circular selection. Check the tile count before starting a
download. Each additional zoom level for the whole world contains four times as many tiles as the previous one.

Choose an inclusive minimum/maximum zoom range and select one or more providers.
The estimate counts unique tiles intersecting the circle, using each provider's
supported zoom range. The preview provider and zoom are local to the dialog and
do not change the application's map settings.

**Parallel requests** limits active preload requests across all selected providers.
**Delay between requests** is the minimum interval between request starts for each
provider, shared by all workers. Increasing concurrency does not bypass this delay.

Click **Download** to start. Parameters remain locked while the operation is active.
Progress distinguishes existing cached tiles, newly downloaded and saved tiles,
errors and received bytes. Preloading always saves to the configured map cache,
regardless of the current map display mode.

**Stop**, the close button, Escape and the title-bar close icon cancel outstanding
requests. Closing waits for already downloaded tiles to be saved. Saved files are
kept; starting again skips existing tiles and retries missing ones. A provider or
network error is reported without deleting successfully saved tiles.

Applications can open the same dialog through `IDialogService`:

```c#
MapPreloadProgress? result = await dialogs.ShowMapPreloadDialogAsync(
    new GeoPoint(56.84, 60.61, 0));
```

The result is the last run's progress snapshot, or `null` when no download was
started. Optional appearance parameters follow the other GeoMap dialog extensions;
`sizeMode` defaults to `DialogSizeMode.Expanded`.

For a custom UI, inject `IMapPreloadService`, call `CountTiles` on a background
thread for an estimate, and use `DownloadAsync` with `IProgress<MapPreloadProgress>`
and a cancellation token. Progress callbacks may originate from worker threads;
dispatch bound state changes to the UI thread.
