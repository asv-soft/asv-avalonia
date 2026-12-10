using Asv.Avalonia.GeoMap;
using Asv.Common;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Presenters;
using Avalonia.Controls.Templates;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Input;
using Avalonia.Media;
using Avalonia.Threading;
using Xunit;

namespace Asv.Avalonia.Test;

public class MapInputControlTest
{
    [AvaloniaFact]
    public void Defaults_CtrlMovesMarkerWithoutChangingAltitude_AndShiftSelectsRectangle()
    {
        // Arrange
        using var scene = new Scene();
        var original = scene.Marker.Location;

        // Act & Assert
        scene.Window.MouseDown(new Point(20, 20), MouseButton.Left, RawInputModifiers.Control);
        Assert.Equal(DragState.DragSelection, scene.Map.DragState);
        scene.Window.MouseMove(
            new Point(60, 40),
            RawInputModifiers.LeftMouseButton | RawInputModifiers.Control
        );
        scene.Window.MouseUp(new Point(60, 40), MouseButton.Left, RawInputModifiers.Control);
        Assert.NotEqual(original.Latitude, scene.Marker.Location.Latitude);
        Assert.Equal(300, scene.Marker.Location.Altitude);
        scene.Window.MouseDown(new Point(160, 100), MouseButton.Left, RawInputModifiers.Shift);
        Assert.Equal(DragState.SelectRectangle, scene.Map.DragState);
        scene.Window.MouseMove(
            new Point(5, 5),
            RawInputModifiers.LeftMouseButton | RawInputModifiers.Shift
        );
        scene.Window.MouseUp(new Point(5, 5), MouseButton.Left, RawInputModifiers.Shift);
        Assert.Same(scene.Marker, scene.Map.SelectedItem);
    }

    [AvaloniaFact]
    public void AltPreset_MovesMarker_WhileOldCtrlGestureDoesNot()
    {
        // Arrange
        using var scene = new Scene();
        scene.Map.InputBindings = MapInputBindings.Default with
        {
            MoveMarkers = MapGesturePreset.AltLeftDrag,
        };
        var original = scene.Marker.Location;

        // Act & Assert
        scene.Window.MouseDown(new Point(20, 20), MouseButton.Left, RawInputModifiers.Control);
        Assert.Equal(DragState.DragMap, scene.Map.DragState);
        scene.Window.MouseMove(
            new Point(35, 35),
            RawInputModifiers.LeftMouseButton | RawInputModifiers.Control
        );
        scene.Window.MouseUp(new Point(35, 35), MouseButton.Left, RawInputModifiers.Control);
        Assert.Equal(original, scene.Marker.Location);
        scene.Window.MouseDown(new Point(20, 20), MouseButton.Left, RawInputModifiers.Alt);
        Assert.Equal(DragState.DragSelection, scene.Map.DragState);
        scene.Window.MouseMove(
            new Point(60, 40),
            RawInputModifiers.LeftMouseButton | RawInputModifiers.Alt
        );
        scene.Window.MouseUp(new Point(60, 40), MouseButton.Left, RawInputModifiers.Alt);
        Assert.NotEqual(original.Longitude, scene.Marker.Location.Longitude);
        Assert.Equal(300, scene.Marker.Location.Altitude);
    }

    [AvaloniaFact]
    public void MiddlePan_PreservesPlainLeftMapClickAndDoesNotPanOnLeftDrag()
    {
        // Arrange
        using var scene = new Scene();
        scene.Map.InputBindings = MapInputBindings.Default with
        {
            Pan = MapGesturePreset.MiddleDrag,
        };
        var clicks = 0;
        scene.Map.MapClick += (_, _) => clicks++;
        var center = scene.Map.CenterMap;

        // Act & Assert
        scene.Window.MouseDown(new Point(150, 150), MouseButton.Left);
        scene.Window.MouseUp(new Point(150, 150), MouseButton.Left);
        Assert.Equal(1, clicks);
        scene.Window.MouseDown(new Point(150, 150), MouseButton.Left);
        scene.Window.MouseMove(new Point(200, 180), RawInputModifiers.LeftMouseButton);
        scene.Window.MouseUp(new Point(200, 180), MouseButton.Left);
        Assert.Equal(center, scene.Map.CenterMap);
        Assert.Equal(1, clicks);
        scene.Window.MouseDown(new Point(150, 150), MouseButton.Middle);
        Assert.Equal(DragState.DragMap, scene.Map.DragState);
        scene.Window.MouseMove(new Point(200, 180), RawInputModifiers.MiddleMouseButton);
        scene.Window.MouseUp(new Point(200, 180), MouseButton.Middle);
        Assert.NotEqual(center, scene.Map.CenterMap);
        Assert.Equal(1, clicks);
    }

    [AvaloniaFact]
    public void ShiftDragZoom_ReplacesWheel_AccumulatesVerticalStepsAndStopsOnRelease()
    {
        // Arrange
        using var scene = new Scene();
        scene.Map.InputBindings = MapInputBindings.Default with
        {
            SelectRectangle = MapGesturePreset.AltLeftDrag,
            Zoom = MapGesturePreset.ShiftLeftDrag,
        };
        var center = scene.Map.CenterMap;

        // Act & Assert
        scene.Window.MouseWheel(new Point(150, 150), new Vector(0, 1));
        Assert.Equal(10, scene.Map.Zoom);
        scene.Window.MouseDown(new Point(150, 180), MouseButton.Left, RawInputModifiers.Shift);
        Assert.Equal(DragState.Zoom, scene.Map.DragState);
        scene.Window.MouseMove(
            new Point(150, 160),
            RawInputModifiers.LeftMouseButton | RawInputModifiers.Shift
        );
        Assert.Equal(10, scene.Map.Zoom);
        scene.Window.MouseMove(
            new Point(150, 100),
            RawInputModifiers.LeftMouseButton | RawInputModifiers.Shift
        );
        Assert.Equal(12, scene.Map.Zoom);
        Assert.Equal(center, scene.Map.CenterMap);
        scene.Window.MouseUp(new Point(150, 100), MouseButton.Left, RawInputModifiers.Shift);
        Assert.Equal(DragState.None, scene.Map.DragState);
        scene.Window.MouseMove(new Point(150, 50));
        Assert.Equal(12, scene.Map.Zoom);
    }

    [AvaloniaFact]
    public void ShiftWheelZoom_RequiresShift_AndHonorsWheelDisableAndZoomBounds()
    {
        // Arrange
        using var scene = new Scene();
        scene.Map.InputBindings = MapInputBindings.Default with
        {
            Zoom = MapGesturePreset.ShiftWheel,
        };

        // Act & Assert
        scene.Window.MouseWheel(new Point(150, 150), new Vector(0, 1));
        Assert.Equal(10, scene.Map.Zoom);
        scene.Window.MouseWheel(new Point(150, 150), new Vector(0, 1), RawInputModifiers.Shift);
        Assert.Equal(11, scene.Map.Zoom);
        scene.Map.EnableWheelZoom = false;
        scene.Window.MouseWheel(new Point(150, 150), new Vector(0, 1), RawInputModifiers.Shift);
        Assert.Equal(11, scene.Map.Zoom);
        scene.Map.EnableWheelZoom = true;
        scene.Map.MaxZoom = 11;
        scene.Window.MouseWheel(new Point(150, 150), new Vector(0, 1), RawInputModifiers.Shift);
        Assert.Equal(11, scene.Map.Zoom);
    }

    [AvaloniaFact]
    public void ReadOnlyMarker_DoesNotMoveWithAssignedGesture()
    {
        // Arrange
        using var scene = new Scene();
        scene.Marker.IsReadOnly = true;
        var original = scene.Marker.Location;

        // Act
        scene.Window.MouseDown(new Point(20, 20), MouseButton.Left, RawInputModifiers.Control);
        scene.Window.MouseMove(
            new Point(80, 60),
            RawInputModifiers.LeftMouseButton | RawInputModifiers.Control
        );
        scene.Window.MouseUp(new Point(80, 60), MouseButton.Left, RawInputModifiers.Control);

        // Assert
        Assert.Equal(original, scene.Marker.Location);
    }

    [AvaloniaFact]
    public void ChangingBindingsDuringDrag_ReleasesCaptureAndStopsOldGesture()
    {
        // Arrange
        using var scene = new Scene();
        scene.Window.MouseDown(new Point(150, 150), MouseButton.Left);
        Assert.Equal(DragState.DragMap, scene.Map.DragState);

        // Act & Assert
        scene.Map.InputBindings = MapInputBindings.Default with
        {
            Pan = MapGesturePreset.MiddleDrag,
        };
        Assert.Equal(DragState.None, scene.Map.DragState);
        var center = scene.Map.CenterMap;
        scene.Window.MouseMove(new Point(220, 180), RawInputModifiers.LeftMouseButton);
        scene.Window.MouseUp(new Point(220, 180), MouseButton.Left);
        Assert.Equal(center, scene.Map.CenterMap);
    }

    [AvaloniaFact]
    public void MapViewModels_ReceiveSettingsChanges_AndDisposeTheirSubscriptions()
    {
        // Arrange
        var mapService = new NullMapService();
        using var first = new MapViewModel("first", mapService);
        using var second = new MapViewModel("second", mapService);

        // Act & Assert
        Assert.True(
            mapService.Input.TryAssign(
                MapInputAction.MoveMarkers,
                MapGesturePreset.MetaLeftDrag,
                out _
            )
        );
        Dispatcher.UIThread.RunJobs();
        Assert.Equal(MapGesturePreset.MetaLeftDrag, first.InputBindings.Value.MoveMarkers);
        Assert.Equal(first.InputBindings.Value, second.InputBindings.Value);
        first.Dispose();
        Assert.True(
            mapService.Input.TryAssign(
                MapInputAction.MoveMarkers,
                MapGesturePreset.AltLeftDrag,
                out _
            )
        );
        Dispatcher.UIThread.RunJobs();
        Assert.Equal(MapGesturePreset.MetaLeftDrag, first.InputBindings.Value.MoveMarkers);
        Assert.Equal(MapGesturePreset.AltLeftDrag, second.InputBindings.Value.MoveMarkers);
    }

    [AvaloniaFact]
    public async Task SettingsGesture_ConflictingSelection_RollsBackAndClearsErrorAfterReset()
    {
        // Arrange
        using var service = new MapInputService();
        using var property = new MapInputGestureProperty(MapInputAction.Zoom, service);
        var original = property.SelectedItem.Value;
        var conflicting = property.ItemsSource.Single(item =>
            item.Id.ToString() == MapGesturePreset.ShiftLeftDrag.ToString()
        );

        // Act
        await property.SelectItem(conflicting, TestContext.Current.CancellationToken);
        var selectionAfterConflict = property.SelectedItem.Value;
        var errorAfterConflict = property.ErrorMessage;
        var bindingsAfterConflict = service.Bindings.CurrentValue;

        var assigned = service.TryAssign(MapInputAction.Zoom, MapGesturePreset.AltLeftDrag, out _);
        Dispatcher.UIThread.RunJobs();
        var selectionAfterAssignment = property.SelectedItem.Value;
        var errorAfterAssignment = property.ErrorMessage;

        service.Reset();
        Dispatcher.UIThread.RunJobs();

        // Assert
        Assert.Same(original, selectionAfterConflict);
        Assert.False(string.IsNullOrWhiteSpace(errorAfterConflict));
        Assert.Equal(MapGesturePreset.Wheel, bindingsAfterConflict.Zoom);
        Assert.Equal(MapGesturePreset.ShiftLeftDrag, bindingsAfterConflict.SelectRectangle);
        Assert.True(assigned);
        Assert.Equal(
            MapGesturePreset.AltLeftDrag.ToString(),
            selectionAfterAssignment!.Id.ToString()
        );
        Assert.Null(errorAfterAssignment);
        Assert.Same(original, property.SelectedItem.Value);
        Assert.Null(property.ErrorMessage);
    }

    [AvaloniaFact]
    public async Task SettingsGesture_ReassignedSelectionGesture_AllowsShiftZoomOnOpenMap()
    {
        // Arrange
        var mapService = new NullMapService();
        using var map = new MapViewModel("map", mapService);
        using var selection = new MapInputGestureProperty(
            MapInputAction.SelectRectangle,
            mapService.Input
        );
        using var zoom = new MapInputGestureProperty(MapInputAction.Zoom, mapService.Input);

        // Act
        await selection.SelectItem(
            selection.ItemsSource.Single(item =>
                item.Id.ToString() == MapGesturePreset.AltLeftDrag.ToString()
            ),
            TestContext.Current.CancellationToken
        );
        await zoom.SelectItem(
            zoom.ItemsSource.Single(item =>
                item.Id.ToString() == MapGesturePreset.ShiftLeftDrag.ToString()
            ),
            TestContext.Current.CancellationToken
        );
        Dispatcher.UIThread.RunJobs();

        // Assert
        Assert.Null(selection.ErrorMessage);
        Assert.Null(zoom.ErrorMessage);
        Assert.Equal(MapGesturePreset.AltLeftDrag, map.InputBindings.Value.SelectRectangle);
        Assert.Equal(MapGesturePreset.ShiftLeftDrag, map.InputBindings.Value.Zoom);
        Assert.False(MapInputPresets.MatchesWheel(map.InputBindings.Value.Zoom, KeyModifiers.None));
    }

    [AvaloniaTheory]
    [InlineData(MapInputAction.Zoom)]
    [InlineData(MapInputAction.SelectRectangle)]
    public void PlainLeftDragPreset_PreservesStationaryClicksForMapTools(MapInputAction action)
    {
        // Arrange
        using var scene = new Scene();
        scene.Map.InputBindings = (
            MapInputBindings.Default with
            {
                Pan = MapGesturePreset.MiddleDrag,
            }
        ).With(action, MapGesturePreset.LeftDrag);
        scene.Map.CenterMap = new GeoPoint(54, 54, 0);
        scene.Map.SelectedItem = scene.Marker;
        var center = scene.Map.CenterMap;
        var clicks = 0;
        scene.Map.MapClick += (_, _) => clicks++;

        // Act
        scene.Window.MouseDown(new Point(150, 150), MouseButton.Left);
        scene.Window.MouseUp(new Point(150, 150), MouseButton.Left);

        // Assert
        Assert.Equal(1, clicks);
        Assert.Equal(10, scene.Map.Zoom);
        Assert.Equal(center, scene.Map.CenterMap);
    }

    [AvaloniaFact]
    public void ShiftWheelZoom_AcceptsHorizontalWheelDelta()
    {
        // Arrange
        using var scene = new Scene();
        scene.Map.InputBindings = MapInputBindings.Default with
        {
            Zoom = MapGesturePreset.ShiftWheel,
        };

        // Act & Assert
        scene.Window.MouseWheel(new Point(150, 150), new Vector(1, 0), RawInputModifiers.Shift);
        Assert.Equal(11, scene.Map.Zoom);
        scene.Window.MouseWheel(new Point(150, 150), new Vector(-1, 0), RawInputModifiers.Shift);
        Assert.Equal(10, scene.Map.Zoom);
    }

    private sealed class Scene : UiTestScene
    {
        public Scene()
            : base(width: 400, height: 300, show: false)
        {
            Marker = new MapItem
            {
                Width = 40,
                Height = 40,
                Location = new GeoPoint(53, 53, 300),
                Template = new FuncControlTemplate<MapItem>(
                    (_, _) => new Border { Background = Brushes.Red }
                ),
            };
            Map = new MapItemsControl
            {
                CenterMap = new GeoPoint(53, 53, 0),
                Zoom = 10,
                MinZoom = 1,
                MaxZoom = 19,
                Template = new FuncControlTemplate<MapItemsControl>(
                    (_, scope) =>
                    {
                        var presenter = new ItemsPresenter
                        {
                            Name = "PART_ItemsPresenter",
                            ItemsPanel = new FuncTemplate<Panel?>(() => new Canvas()),
                        };
                        scope.Register(presenter.Name, presenter);
                        return new Border { Background = Brushes.Transparent, Child = presenter };
                    }
                ),
            };
            Map.Items.Add(Marker);
            Window.Content = Map;
            Show();
        }

        public MapItemsControl Map { get; }
        public MapItem Marker { get; }
    }
}
