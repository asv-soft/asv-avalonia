# Tags

## Overview

`Tag` is a compact templated control that displays a short piece of metadata: an optional icon, an optional bold key,
and an optional value. `TagViewModel` is a small view model for building dynamic tag collections that are rendered
with `Tag` controls through an items control.

The component provides:

- a key–value layout with an optional Material icon;
- status colors via `AsvPalette.Color`: `Error`, `Warning`, `Success`, `Unknown`;
- an info palette of 20 categorical colors: `Info1`–`Info20`;
- animations via `AsvPalette.Animation`: `Blink`, `BlinkOnce`, `Fadein`, `Fadeout`, `FadeinBlink`.

Each part of the tag is optional. The icon is hidden when `Icon` is `null`, the key and the `:` separator are hidden
when `Key` is `null`, and the value text is hidden when `Value` is `null`. The control height is derived from
`FontSize`, so tags scale together with their text.

## Usage

Add the control directly to XAML:

```xml
<UserControl
    xmlns="https://github.com/avaloniaui"
    xmlns:x="http://schemas.microsoft.com/winfx/2006/xaml"
    xmlns:asv="clr-namespace:Asv.Avalonia;assembly=Asv.Avalonia">

    <StackPanel Orientation="Horizontal" Spacing="4">
        <asv:Tag Key="ip" Value="127.0.0.1" />
        <asv:Tag Value="connected" Icon="Lan" asv:AsvPalette.Color="Success" />
        <asv:Tag Value="without icon" Icon="{x:Null}" />
    </StackPanel>
</UserControl>
```

For dynamic collections, fill an `ObservableList<TagViewModel>` and expose a synchronized view:

```C#
public class PortViewModel : ViewModel
{
    private readonly ObservableList<TagViewModel> _tagsSource = [];

    public PortViewModel()
        : base("port")
    {
        _tagsSource.Add(new TagViewModel("ip") { Key = "ip", Value = "127.0.0.1" });
        _tagsSource.Add(new TagViewModel("port") { Key = "port", Value = "7341" });
        _tagsSource.Add(
            new TagViewModel("rx") { Icon = MaterialIconKind.ArrowDownBold, Value = "12kb" }
        );
        _tagsSource.Add(
            new TagViewModel("status") { Value = "connected", Color = AsvColorKind.Success }
        );

        TagsView = _tagsSource.ToNotifyCollectionChangedSlim().DisposeItWith(Disposable);
    }

    public NotifyCollectionChangedSynchronizedViewList<TagViewModel> TagsView { get; }
}
```

Render the collection with an items control and bind the view model color and animation through `AsvPalette`:

```xml
<ItemsControl ItemsSource="{Binding TagsView}">
    <ItemsControl.ItemsPanel>
        <ItemsPanelTemplate>
            <WrapPanel Orientation="Horizontal" />
        </ItemsPanelTemplate>
    </ItemsControl.ItemsPanel>
    <ItemsControl.ItemTemplate>
        <DataTemplate>
            <asv:Tag
                Margin="0,0,4,4"
                Key="{Binding Key}"
                Value="{Binding Value}"
                Icon="{Binding Icon}"
                asv:AsvPalette.Color="{Binding Color}"
                asv:AsvPalette.Animation="{Binding Animation}" />
        </DataTemplate>
    </ItemsControl.ItemTemplate>
</ItemsControl>
```

## Styling

Without any palette color the tag uses the `Info3` colors of the theme palette. Every `AsvColorKind` value sets a matching
foreground and background brush pair from the theme:

- `Error`, `Warning`, `Success`, `Unknown` mark a status;
- `Info1`–`Info20` pick one of 20 categorical colors for grouping and labeling.

`AsvAnimationKind` values change how the tag animates:

| Animation     | Behavior                                    |
|---------------|---------------------------------------------|
| `Blink`       | Blinks indefinitely.                        |
| `BlinkOnce`   | Blinks three times quickly and stops.       |
| `Fadein`      | Fades in from transparent to fully visible. |
| `Fadeout`     | Fades out from visible to transparent.      |
| `FadeinBlink` | Fades in, then blinks three times softly.   |

> The `Design.PreviewWith` section of
> [Tag.axaml](https://github.com/asv-soft/asv-avalonia/blob/main/src/Asv.Avalonia/Core/Controls/Tags/Tag.axaml)
> shows all tag variants: key and value combinations, every palette color, and the animations. Open it in the IDE
> previewer to see the control live.
> {style="note"}

## API {collapsible="true" default-state="collapsed"}

### [Tag](https://github.com/asv-soft/asv-avalonia/blob/main/src/Asv.Avalonia/Core/Controls/Tags/Tag.properties.cs)

A templated control that displays an icon, a key, and a value. Standard `TemplatedControl` properties such as
`FontSize`, `Foreground`, `Background`, `BorderThickness`, and `CornerRadius` apply.

| Property | Type                | Description                                                                                     |
|----------|---------------------|-------------------------------------------------------------------------------------------------|
| `Icon`   | `MaterialIconKind?` | Gets or sets the icon. The default value is `MaterialIconKind.Tag`. `null` hides the icon.      |
| `Key`    | `string?`           | Gets or sets the key text shown in bold before the `:` separator. `null` hides the key part.    |
| `Value`  | `string?`           | Gets or sets the value text. `null` hides the value text.                                       |

### [TagViewModel](https://github.com/asv-soft/asv-avalonia/blob/main/src/Asv.Avalonia/Core/Controls/Tags/TagViewModel.cs)

Provides the data for a single tag in a dynamic collection.

#### `TagViewModel` constructors

| Constructor               | Description                                             |
|---------------------------|---------------------------------------------------------|
| `TagViewModel(string id)` | Initializes a new instance of the `TagViewModel` class. |

| Property    | Type                | Description                                                     |
|-------------|---------------------|-----------------------------------------------------------------|
| `Color`     | `AsvColorKind`      | Gets or sets the palette color applied to the tag.              |
| `Animation` | `AsvAnimationKind`  | Gets or sets the palette animation applied to the tag.          |
| `Key`       | `string?`           | Gets or sets the key text.                                      |
| `Value`     | `string?`           | Gets or sets the value text.                                    |
| `Icon`      | `MaterialIconKind?` | Gets or sets the icon.                                          |
