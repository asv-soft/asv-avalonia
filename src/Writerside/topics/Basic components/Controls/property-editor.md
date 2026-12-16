# Property Editor

<img src="guide-property-editor.png" dark-src="guide-property-editor.png" alt="Compact and extended property editors in the controls gallery" thumbnail="true"/>

Open Home → Controls gallery → Property Editor. The gallery shows independent editor instances over shared demo-model values, including unit selectors, switches, sliders, and the extended layout.

`PropertyEditorViewModel` groups heterogeneous property view models into one form. The compact
`PropertyEditorView` and wide `ExtendedPropertyEditorView` render the same property types. Choose the
wide layout when descriptions and labels need a dedicated row; choose the compact layout for a
sidebar or a dense settings panel.

## Registration and presentation

The default `RegisterCore()` path registers the standard controls. When configuring controls
explicitly, include `RegisterPropertyEditor()` in the controls builder callback:

```c#
using Asv.Avalonia;
using Microsoft.Extensions.Hosting;

var builder = Host.CreateApplicationBuilder();
builder.RegisterCore(core =>
    core.RegisterControls(controls => controls.RegisterPropertyEditor()));
```

A custom callback replaces the corresponding default registration list. Register other control
families your application uses as well. `RegisterPropertyEditor()` maps both editor layouts and
the built-in property types to their views.
A custom property type needs its own view-locator mapping.

In a view with the framework view locator configured, present the editor as content:

```xml
<ContentControl Content="{Binding Editor}" />
```

## Connect properties to a model

This complete view-model example uses shared reactive model values. Its editor owns the property
view models; the containing view model owns the editor and model subscriptions.

```c#
using System;
using Asv.Avalonia;
using Asv.Common;
using Asv.Modeling;
using R3;

public sealed class ConnectionSettingsViewModel : ViewModel
{
    private readonly BindableReactiveProperty<string?> _name = new("Receiver");
    private readonly BindableReactiveProperty<bool> _enabled = new(true);

    public ConnectionSettingsViewModel() : base("connection-settings")
    {
        _name.DisposeItWith(Disposable);
        _enabled.DisposeItWith(Disposable);
        Editor = new PropertyEditorViewModel("properties");
        Editor.SetParent(this);
        Editor.DisposeItWith(Disposable);
        Editor.ItemsSource.Add(new PropertyTextBoxReactive(
            "name", _name,
            value => string.IsNullOrWhiteSpace(value)
                ? new ArgumentException("Enter a connection name.")
                : null)
        {
            Header = "Name",
            ShortHeader = "Name",
            Description = "The name shown in the connection list."
        });
        Editor.ItemsSource.Add(new PropertyToggleSwitchReactive("enabled", _enabled)
        {
            Header = "Enabled",
            Description = "Allow this connection to be used."
        });
    }

    public PropertyEditorViewModel Editor { get; }
}
```

Replace the constructor with `new ExtendedPropertyEditorViewModel("properties")` to use the wide
layout. Its outer row keeps the property icon while the inner control suppresses its duplicate
prefix through `PropertyEditorDisplayOptions.ShowPrefixIcon`.

## Choose a property adapter

| Type | Use |
|------|-----|
| `PropertyTextBoxReactive` | Edit a `ReactiveProperty<string?>`, with an optional synchronous validator. |
| `PropertyTextBoxCallback` | Read and write text through asynchronous callbacks and receive external updates through an `Observable<string?>`. |
| `PropertyToggleSwitchReactive` | Edit a reactive Boolean. |
| `PropertySliderReactive` | Edit a reactive number with explicit minimum and maximum. |
| `PropertyComboBoxReactive` | Select an `IHeadlinedViewModel` from `ItemsSource`. |
| `PropertyDatePickerReactive` | Select a date with the native scrolling picker using a `ReactiveProperty<DateTimeOffset?>`. |
| `PropertyCalendarDatePickerReactive` | Type a date or select it from a drop-down calendar using a `ReactiveProperty<DateTime?>`. |
| `PropertyToggleButtonGroupReactive` | Present selection items as a button group. |
| `PropertyUnitReactive` | Edit a numeric model value through an `IUnit`. |
| `PropertyButtonViewModel` | Run an asynchronous action with optional reactive availability. |

`PropertyTextBoxViewModel.Text` is the editable buffer. `ApplyFromUserCommand` submits it;
`CancelCommand` restores the last model text. `IsInEditMode`, `IsSync`, `HasValidationErrors`, and
`ErrorMessage` distinguish editing, synchronization, validation, and operation failures. A callback
adapter's `Refresh(CancellationToken)` performs its read callback; construction does not perform
that read. Supply an update stream for later model changes and perform the initial refresh yourself.

`PropertyUnitReactive(string id, IUnit unit, ReactiveProperty<double> model, ...)` works with the
unit's numeric model representation and validates the SI value. Obtain units from `IUnitService`;
do not implement display conversion by changing the stored model value. See [Unit Service](unit-service.md)
for unit registration and conversion rules.

Text adapters enable text undo by default through `enableUndo`. Unit properties use separate value
and unit undo entries; avoid adding a second text history layer. Attach the editor to the application's
view-model tree so routed operations reach the appropriate controller. See [Undo and Redo](undo-redo.md).

## Choose a date picker

Choose the adapter that matches the native control's `SelectedDate` type. Configure the display
when constructing the property. Both editors accept `null` and include a clear button.

`PropertyDatePickerReactive` updates the model as soon as you confirm a selection in the
native picker or clear the date.

`PropertyCalendarDatePickerReactive` keeps typed, selected, and cleared dates as a local draft.
Click the green pencil, press Enter, or move focus outside the row to apply it. Press Escape
to discard it. Other editors sharing the model see only confirmed changes.

Both editors record one undo entry per confirmed change when undo is enabled.
Programmatic writes to `Value.Value` apply immediately.

```c#
new PropertyDatePickerReactive("month", monthModel)
{
    DayVisible = false,
    MonthFormat = "MMMM",
    YearFormat = "yyyy",
};

new PropertyCalendarDatePickerReactive("deadline", deadlineModel)
{
    SelectedDateFormat = CalendarDatePickerFormat.Custom,
    CustomDateFormatString = "yyyy-MM-dd",
    FirstDayOfWeek = DayOfWeek.Monday,
};
```

The scrolling picker supports `DayFormat`, `MonthFormat`, `YearFormat`, the corresponding
visibility flags, and `MinYear` and `MaxYear`. Hiding part of the date only changes its display.
The calendar supports `Short`, `Long`, and `Custom` formats, `DisplayDateStart`, `DisplayDateEnd`,
and `BlackoutDates`. The calendar editor enforces these limits for typed dates too. If a shared
model supplies a date that this editor excludes, the editor shows an empty selection and leaves
the model and history intact. A custom `TextConverter` takes precedence over the format string.

For standalone historical properties, use `HistoricalDatePickerProperty` for `DateTimeOffset?`
and `HistoricalCalendarDatePickerProperty` for `DateTime?`. Configure the native controls directly.
Pair `CommitOnClose` with an explicit binding trigger so navigating the calendar with the arrow
keys previews a date and Escape cancels the preview.

```xml
<DatePicker SelectedDate="{Binding Date.ViewValue.Value, Mode=TwoWay}" />
<CalendarDatePicker
    asv:CalendarDatePickerHelper.CommitOnClose="True"
    SelectedDate="{Binding CalendarDate.ViewValue.Value, Mode=TwoWay, UpdateSourceTrigger=Explicit}"
/>
```

Changing an existing day preserves its time of day and its offset or `DateTime.Kind`.
Confirming a change or clearing the selection creates one undo entry. Updating the model
directly leaves history unchanged. Pass `enableUndo: false` to disable history in the editor.

## Filter advanced properties

Configure a property's scopes before adding it. An unscoped property is always included. A scoped
property is included when **any** of its scopes appears in the editor's `DisplayScopes` set.

```c#
var advanced = new PropertyToggleSwitchReactive("diagnostics", diagnosticsModel)
{
    Header = "Diagnostics"
};
advanced.DisplayScopes.Add("advanced");
editor.ItemsSource.Add(advanced);
editor.DisplayScopes.Add("advanced"); // Show advanced rows.
editor.DisplayScopes.Remove("advanced"); // Hide them again.
```

Here `diagnosticsModel` is an existing `ReactiveProperty<bool>` and `editor` is the owning editor.
Bind the view to `Items`, the filtered collection, rather than `ItemsSource`. Changing the editor's
scope set refreshes the filter. The current implementation does not subscribe to each property's
scope collection, so do not rely on changing property scopes after insertion to refresh a row.

## Ownership and practical limits

The editor assigns itself as parent of added properties and disposes removed properties. Disposing
the editor clears and disposes its remaining items. Removing a property is therefore a lifetime
operation, not a way to temporarily hide it; use display scopes for that.

Create separate property view-model instances for each editor, even when several editors share the
same reactive model. Do not attach one property instance to two visual trees. Dispose the shared
model at its actual owner, after its editors no longer use it.

`ShowHeader` controls the editor's label presentation. `Header`, `ShortHeader`, `Description`, `Icon`,
`IconColor`, and `Menu` belong to individual properties. Descriptions use the restricted native
[Markdown and Palette](markdown-and-palette.md) syntax. UI presentation state can be restored through
[Layout Persistence](layout-persistence.md); application settings still require an application store.

The running example's **Controls Gallery → Property Editor** demonstrates compact editors sharing
model values, the extended layout, scopes, units, validation, and property error menus. Consult
`PropertyEditorPageViewModel` for a larger composition and `PropertyEditorViewModelTest` for scope
and ownership examples.
