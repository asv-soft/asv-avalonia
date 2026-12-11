using Asv.Common;
using Asv.Modeling;
using Material.Icons;
using R3;

namespace Asv.Avalonia.GeoMap;

public sealed class MapInputGestureProperty : PropertyComboBoxViewModel
{
    private readonly IMapInputService _service;

    public MapInputGestureProperty(MapInputAction action, IMapInputService service)
        : base($"map-input-{action}", enableUndo: false)
    {
        ArgumentNullException.ThrowIfNull(service);
        Action = action;
        _service = service;
        Header = GetActionHeader(action);
        Description = GetActionDescription(action);
        Icon = MaterialIconKind.Mouse;

        ItemsSource.DisposeRemovedItems().DisposeItWith(Disposable);

        foreach (var preset in MapInputPresets.GetPresets(action))
        {
            ItemsSource.Add(new PresetItem(preset));
        }

        service
            .Bindings.Skip(1)
            .ObserveOnUIThreadDispatcher()
            .Subscribe(ApplyBindings)
            .DisposeItWith(Disposable);
        ApplyBindings(service.Bindings.CurrentValue);
        Disposable.AddAction(() => ItemsSource.ClearWithItemsDispose());
    }

    public MapInputAction Action { get; }

    protected override ValueTask ApplyFromUser(IHeadlinedViewModel item, CancellationToken cancel)
    {
        cancel.ThrowIfCancellationRequested();
        if (item is not PresetItem preset)
        {
            return ValueTask.CompletedTask;
        }

        if (!_service.TryAssign(Action, preset.Preset, out var conflict))
        {
            var message = conflict is { } action
                ? string.Format(RS.MapInput_Conflict, GetActionHeader(action))
                : RS.MapInput_Unavailable;
            throw new InvalidOperationException(message);
        }

        return ValueTask.CompletedTask;
    }

    internal void RefreshFromService()
    {
        ApplyBindings(_service.Bindings.CurrentValue);
    }

    private void ApplyBindings(MapInputBindings bindings)
    {
        var preset = bindings.Get(Action);
        ApplyValueFromModel(ItemsSource.OfType<PresetItem>().First(item => item.Preset == preset));
    }

    private static string GetActionHeader(MapInputAction action) =>
        action switch
        {
            MapInputAction.Pan => RS.MapInput_Pan_Header,
            MapInputAction.MoveMarkers => RS.MapInput_MoveMarkers_Header,
            MapInputAction.SelectRectangle => RS.MapInput_SelectRectangle_Header,
            MapInputAction.Zoom => RS.MapInput_Zoom_Header,
            _ => throw new ArgumentOutOfRangeException(nameof(action), action, null),
        };

    private static string GetActionDescription(MapInputAction action) =>
        action switch
        {
            MapInputAction.Pan => RS.MapInput_Pan_Description,
            MapInputAction.MoveMarkers => RS.MapInput_MoveMarkers_Description,
            MapInputAction.SelectRectangle => RS.MapInput_SelectRectangle_Description,
            MapInputAction.Zoom => RS.MapInput_Zoom_Description,
            _ => throw new ArgumentOutOfRangeException(nameof(action), action, null),
        };

    private static string GetPresetHeader(MapGesturePreset preset) =>
        preset switch
        {
            MapGesturePreset.None => RS.MapInput_Gesture_None,
            MapGesturePreset.LeftDrag => RS.MapInput_Gesture_LeftDrag,
            MapGesturePreset.ControlLeftDrag => RS.MapInput_Gesture_ControlLeftDrag,
            MapGesturePreset.ShiftLeftDrag => RS.MapInput_Gesture_ShiftLeftDrag,
            MapGesturePreset.AltLeftDrag => RS.MapInput_Gesture_AltLeftDrag,
            MapGesturePreset.MetaLeftDrag => RS.MapInput_Gesture_MetaLeftDrag,
            MapGesturePreset.MiddleDrag => RS.MapInput_Gesture_MiddleDrag,
            MapGesturePreset.ControlMiddleDrag => RS.MapInput_Gesture_ControlMiddleDrag,
            MapGesturePreset.ShiftMiddleDrag => RS.MapInput_Gesture_ShiftMiddleDrag,
            MapGesturePreset.AltMiddleDrag => RS.MapInput_Gesture_AltMiddleDrag,
            MapGesturePreset.MetaMiddleDrag => RS.MapInput_Gesture_MetaMiddleDrag,
            MapGesturePreset.Wheel => RS.MapInput_Gesture_Wheel,
            MapGesturePreset.ControlWheel => RS.MapInput_Gesture_ControlWheel,
            MapGesturePreset.ShiftWheel => RS.MapInput_Gesture_ShiftWheel,
            MapGesturePreset.AltWheel => RS.MapInput_Gesture_AltWheel,
            MapGesturePreset.MetaWheel => RS.MapInput_Gesture_MetaWheel,
            _ => throw new ArgumentOutOfRangeException(nameof(preset), preset, null),
        };

    private sealed class PresetItem : HeadlinedViewModel
    {
        public PresetItem(MapGesturePreset preset)
            : base(preset.ToString())
        {
            Preset = preset;
            Header = GetPresetHeader(preset);
        }

        public MapGesturePreset Preset { get; }
    }
}
