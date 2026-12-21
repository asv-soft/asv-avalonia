# Unified date picker requirements

For binding examples, see the [Writerside guide](../src/Writerside/topics/Basic%20components/Controls/date-picker.md).
The [compatibility review](#compatibility-review) tracks the remaining differences from Avalonia.

## Binding approaches

Each field exposes one two-way `Value` property with
a fixed nullable type. All four controls share a field template and editing
workflow. Clearing the value preserves the binding type.

| Control | Type of `Value` | Selection |
| --- | --- | --- |
| `DatePickerForDateOnly` | `DateOnly?` | Any combination of date parts |
| `DatePickerForDateTime` | `DateTime?` | Any combination of date parts |
| `DatePickerForDateTimeOffset` | `DateTimeOffset?` | Any combination of date parts |
| `DatePartPicker` | `int?` | One day, month or year |

All four edit calendar components only. The following examples distinguish
editing the year of an existing date from storing a year as a number.

```xml
<asv:DatePickerForDateTime Value="{Binding RegistrationDate}" Parts="Year" />
<asv:DatePartPicker Value="{Binding ManufactureYear}" Part="Year" />
```

The extra control names keep the binding type explicit. A single control
with several typed properties would require rules for conflicting bindings.
A shared `object?` value with a `ValueKind` selector would defer type checks
to runtime.

## Compatibility baseline

Every use case supported by Avalonia's `DatePicker` or `CalendarDatePicker`
must remain possible. This applies to standalone use, Historical properties
and the compact and extended Property Editors. The gallery illustrates a
subset of those use cases.

Map each supported behavior in the project's Avalonia version to an equivalent
interaction or configuration and a verification case. The prototype adapters
for Avalonia's native pickers were removed in step 11. The typed controls
support both Historical properties and the compact and extended Property Editors.

## Presentation and interaction

Use one compact, themeable editor inspired by Apple's date fields. The existing
two native views expose different editing workflows. A shared field with manual
input and a calendar popup can serve both workflows without scroll wheels.
Keep the control independent of the property framework and its undo history.

- Provide localized empty text, keyboard input, pointer selection, focus
  navigation, accessible labels, validation and cancellation.
- Offer direct day, month and year grids. Open at the relevant level, so a
  year selection takes no detour through months and days.
- Support clearing to `null`, a current-date shortcut, date limits, excluded
  dates, the first day of the week and highlighting today. Apply the same
  constraints to typed values, shortcuts and popup selections.

## Input modes

All four controls inherit `InputMode` from `DatePickerBase`. The mode selects
how users enter a value. The control and its `Parts` or `Part` setting determine
what they can select. Both kinds of picker use the same `DateInputMode`.

| Mode | Full-date controls | `DatePartPicker` |
| --- | --- | --- |
| `TextAndPicker` (default) | Type or use the calendar | Type or use the part grid |
| `TextOnly` | Type without a calendar | Type without a grid |
| `PickerOnly` | Select in the calendar | Select in the part grid |

`TextOnly` must work with no popup or opener in the template. In `PickerOnly`,
the field opens the picker and supports keyboard selection with no free text
entry. Clearing remains governed by `IsClearable` in every mode.

Open the calendar with its button, Alt+Down or Ctrl+Down. In `PickerOnly`,
clicking the field, Enter and Space also open it. Opening commits valid text
and discards invalid input before moving focus into the calendar. Arrow keys
move focus without writing to the model. A click, Enter or Space confirms
a choice on the finest grid. Today and Clear also commit and close the popup.
Escape or an outside click discards navigation and keeps the value as it was
when the calendar opened. Escape and confirmation return focus to the field.

## Standalone numeric components

`DatePartPicker.Value` binds directly to an `int?` in both directions.
`Part` accepts a single `DatePart` and defaults to `Day`. The chevron opens
the corresponding grid without constructing a calendar date.

| Part | Inclusive range | Default field format | Grid |
| --- | --- | --- | --- |
| `Day` | 1–31 | Unpadded number | All 31 days, even in February |
| `Month` | 1–12 | Full month name (`MMMM`) | Localized abbreviations |
| `Year` | 1–9999 | Four digits (`yyyy`) | One decade at a time |

`Minimum` and `Maximum` are optional inclusive limits. They can narrow the
natural range for both input and selection. Changing the part or limits
preserves the model. When the ranges do not overlap, the grid shows an
empty state and nonempty input fails validation.

Use `dd` or `MM` for a two-digit day or month and `MMM` for an abbreviated
month name. Month input accepts a number, a full name or an abbreviation
in the configured culture. For example, selecting April writes `4`.
Arrow keys and decade buttons only navigate. An external value change
closes the grid and discards unconfirmed navigation.

```xml
<asv:DatePartPicker Part="Day" Value="{Binding BillingDay}" InputMode="TextOnly" />
<asv:DatePartPicker Part="Month" Value="{Binding Month}" EditFormat="MM" />
<asv:DatePartPicker Part="Year" Value="{Binding ManufactureYear}"
                    Minimum="1990" Maximum="2035" InputMode="PickerOnly" />
```

## Manual input without a calendar

The three full-date pickers must support a text-only template that omits
the calendar button, `PART_Popup` and `PART_Calendar`. Typing, validation,
clearing, confirmation and cancellation must work without creating a
`CalendarEditor`. Delegating text validation to the popup would break this
contract.

Each typed picker implements the following hook on `CalendarPickerBase`.

```csharp
protected abstract (DateOnly? Selected, DateOnly? Default) GetCalendarDates();
```

The hook reads `Value` and `DefaultValue` on demand. Both text input and the
popup use this projection. The base picker updates the optional calendar
when the template is applied, before focusing it on open and whenever either
value changes. Changing the default preserves pending text.

`DatePickerFormatter` completes partial input before the calendar strategy
parses it. Both typing and calendar selection use `DatePickerValidator.TryResolve`
and `IsAllowed`. The strategy constructs the date from the resolved components.
For calendars with multiple eras, both paths must reject a change of era
caused by normalization.

Only components excluded by `Parts` use the fallback date, in order of precedence from
`Value` to `DefaultValue` to today. A default alone leaves the field empty.
The typed picker applies the resolved day to the original typed value or
its default, preserving time, kind and offset where applicable.

Verify both templates with the same inputs. For example, with `Parts="Year"`
and a value of `2026-04-14T15:30:00+03:00`, entering `2030` must produce
`2030-04-14T15:30:00+03:00`. Excluding that day must prevent the update.
Repeat with an empty value and the original timestamp as `DefaultValue`.
Check that both templates follow the same draft and undo rules below.

## Display and selection are independent

The selectable parts determine what users can change. Display formatting
determines what they see. Preserve culture-aware ordering, localized short
and long dates, individual part formats, custom .NET patterns and custom
text conversion. Supply a localized default when no format is specified.
Use the selected culture's calendar for both editable and hidden parts.
The pickers and standalone calendar expose `Culture` as an Avalonia direct
property. Assign or bind a new `CultureInfo` instance to change the calendar,
first weekday or date formats, even when the culture name stays the same.
Style setters and in-place changes to the current instance are unsupported.
When the input format omits the era, retain the source date's era. Reject
dates that fall outside the implied or explicitly entered era.
Keep the resolved date as a `DateOnly` when exchanging it with the calendar.
For values outside that calendar's range, display a localized unavailable
message and preserve the value. Allow replacement with a supported full date.
Use `EditFormat` on focus when supplied, otherwise retain `DisplayFormat`.
Standalone fields and Property Editor rows keep the text stable during an
edit while `Value` reflects incoming changes. Confirmation applies the input
to the latest value. Escape or leaving an unchanged field displays that value
without recording an edit.
Discard pending input and validation errors when the data context changes,
even if the next object has the same date.

### Relative display

`CalendarPickerBase.UseRelativeDates` defaults to `false`. Each full-date
picker can opt in independently. A resting field with `Parts="All"` shows
a localized label for yesterday, today or tomorrow. The configured `Culture`
selects the label language, falling back to the application UI culture when
unset. Other dates keep the absolute display format.

```xml
<asv:DatePickerForDateTimeOffset Value="{Binding Appointment}"
                                 UseRelativeDates="True"
                                 DisplayFormat="dd.MM.yyyy" />
```

Compare the day shown in the field to the system's local calendar day.
Preserve the stored time, kind and offset. For example, when the system
shows April 14 at 22:30 in UTC+03, an April 15 value with offset UTC+09
reads “Tomorrow”. At local midnight it reads “Today”.

The field refreshes at each local midnight and when reattached. While
editing, show `EditFormat` or the absolute `DisplayFormat` when no edit
format is set. Neither midnight nor switching the option replaces a draft
or validation error, writes to the model or records history.

An explicit `TextConverter` takes precedence. Partial selections retain
their configured formatting. A default without a selected value leaves the
field empty. `DatePartPicker` has no relative display option.

## Values and selection modes

| Selectable parts | Example use |
| --- | --- |
| Day, month and year | Appointment date |
| Month and year | Reporting period |
| Day and month | Annual anniversary |
| Day and year | Change the day and year while keeping the model's month |
| Year | Year of manufacture |
| Month | Recurring seasonal month |
| Day | Monthly payment day, including day 31 |

Support nullable `DateOnly`, `DateTime` and `DateTimeOffset` models. A partial
edit of a full date preserves every unedited part when the result is valid.
For example, changing only the year of April 14, 2026 to 2028 yields April 14,
2028. Reject impossible combinations and leave the original value unchanged.
For example, changing only the year of February 29, 2024 to 2025 or only
the month of January 31 to February must fail without adjusting the day.

`CalendarEditor.Parts` opens the finest editable grid. The header moves up
one editable level, skipping hidden parts. For example, `DayYear` moves
directly between days and years while keeping the month fixed. Only a
selection in the finest grid commits a date. Today also preserves hidden parts.

Date limits and blackout ranges restrict selection. Users can still browse
excluded periods. Dim periods with no valid choices and disable them on the
final grid. Use the configured calendar for month counts, eras and boundaries.
Keep the full weekday layout when an era changes mid-month. Only days in the
displayed era are selectable, including adjacent days. Navigation can cross
the era boundary. With `DayYear`, skip years without the fixed month in both
directions, stopping at the calendar's supported limits.

Preserve the time of day, `DateTime.Kind` and the original offset where
applicable. Support standalone numeric values such as an `int?` year, month
or day without requiring callers to supply a fictitious date.

### Time preservation

Use the time of day, including fractional seconds, from `Value` or, when
empty, from `DefaultValue`. Preserve `DateTime.Kind` and the exact
`DateTimeOffset.Offset` across edits. Read the calendar day at the stored
offset. Reject a date if combining it with the retained time and offset
would put the UTC instant outside the supported range.

When both values are empty, the first edit starts at midnight.
`DatePickerForDateTime` uses `DateTimeKind.Unspecified` because a calendar
selection alone supplies no time zone. `DatePickerForDateTimeOffset` uses
the system's local offset at midnight on the selected date. Applications
that require a specific offset or kind can supply a typed `DefaultValue`.

Both timestamp controls expose `Value` and `DefaultValue` as Avalonia direct
properties. Only `Value` binds two-way by default. Direct assignments compare
the kind or offset as well as the timestamp. Set defaults directly on the
control or bind them there. For example, this empty field opens on April 14.

```xml
<asv:DatePickerForDateTimeOffset DefaultValue="2026-04-14T00:15:00+14:00" />
```

### Reactive updates

When the data context changes, both timestamp pickers explicitly refresh
the bound value after Avalonia finishes rebinding. This prevents a partial
edit from copying the previous object's time, kind or offset into the new
object, even when both timestamps compare equal.

Within the same data context, Avalonia 12.1.4 can suppress a two-way binding
update before it reaches the setter when only the kind changes or the same
instant gets a new offset. For example, `2026-04-14T00:15:00+14:00` becomes
April 13 in UTC.

Historical properties subscribe to the R3 model and dispatch changes to the
UI thread. Create the property with the matching nullable model type
(`DateOnly?`, `DateTime?`, `DateTimeOffset?` or `int?`). The caller owns the
model and the property. Set the routable parent to participate in page history.

```csharp
Date = HistoricalDatePickerProperty.Create("date", model)
    .SetRoutableParent(this)
    .DisposeItWith(Disposable);
```

Bind the property itself in AXAML. The attached property connects both
directions through `ViewValue` and releases the subscriptions when the picker
detaches or the property changes. Do not bind `Value` separately.

```xml
<asv:DatePickerForDateTimeOffset asv:HistoricalDatePicker.Property="{Binding Date}" />
```

The source must emit the update.
With the default R3 comparer, use `OnNext` for a change of kind or offset
alone. For assignments through `model.Value`, configure the source with an
exact comparer or pass `equalityComparer: null` to emit every assignment.

## Property integrations and verification

Historical properties commit accepted user selections directly. Before a
field commits text or a calendar selection, it applies queued model updates.
The edit changes only the editable parts of the latest value. If the resulting
date is impossible or blocked, the model and undo history stay unchanged.

In the Property Editor, choosing a date or a standalone number applies it
immediately. Click a cell or press Enter or Space at the final selection
level. Today and both Clear buttons also apply immediately. Opening the
calendar or number grid commits valid text, including a permitted clear,
and discards invalid input. Navigation alone never applies a change.

Use `PropertyCalendarPickerReactive<T>` for `DateOnly`, `DateTime` or
`DateTimeOffset` with a nullable R3 model. Use `PropertyDatePartPickerReactive`
for a standalone numeric component. The caller owns the model. Pass
`enableUndo: false` to disable history for a property.

```csharp
editor.ItemsSource.Add(new PropertyCalendarPickerReactive<DateOnly>("departure", departure)
{
    Header = "Departure",
    Parts = DateParts.MonthYear,
    DisplayFormat = "MMMM yyyy",
    EditFormat = "MM/yyyy",
});

editor.ItemsSource.Add(new PropertyDatePartPickerReactive("year", year)
{
    Header = "Year of manufacture",
    Part = DatePart.Year,
    Minimum = 1990,
    Maximum = 2050,
});
```

The row's read-only `Value` reflects the latest model value delivered to the
UI thread. To change it from code, update the model passed to the constructor.
Only the text field holds a draft. `IsSync` is false while the user has pending
text. Calling `Cancel()` on a draft restores the latest model value.

Confirmation applies the user's input to the latest model value, including
updates queued before date resolution. Hidden date parts, time, kind and
offset come from that value. If it is empty, the usual default rules apply.
Undo restores the value immediately before confirmation.

Change picker and Property Editor row settings on the UI thread. This includes
defaults, limits, excluded dates and the clearing policy. The reactive model
can still publish value changes from a background thread.

The picker checks the current limits, exclusions and clearing policy when
parsing text. Invalid input stays editable after Enter, a pencil click or
focus loss without changing the model or history. If the model rejects an
edit, the field returns to the last accepted value.

The pencil replaces the status indicator without moving the input field.
Clicking it, pressing Enter in the field or leaving the row confirms valid
text. Escape closes the popup and keeps the value committed on opening.
Typing 16, opening the picker and selecting 17 creates two undo entries
when the original value was 15. Selecting 16 again creates only one.
Escape in the field restores the current model.

Verify that each distinct confirmed edit creates exactly one undo entry when
history is enabled. Cancellation, model refresh, formatting, undo and redo
create none. Exercise shared models, background updates, clearing and restoration,
the seven part combinations, English and Russian display, and both relative
display settings. Include a date rollover without a model change.

## Compatibility review

The baseline is [DatePicker](https://github.com/AvaloniaUI/Avalonia/blob/12.1.4/src/Avalonia.Controls/DateTimePickers/DatePicker.cs)
and [CalendarDatePicker](https://github.com/AvaloniaUI/Avalonia/tree/12.1.4/src/Avalonia.Controls/CalendarDatePicker)
in Avalonia 12.1.4. The tables cover the public members declared by these two controls
and the user interactions they support. Inherited Avalonia properties are outside this inventory.
Each named check is a test method in `Asv.Avalonia.Test`. Manual checks describe migration
criteria. An open item has no equivalent public contract in the Asv pickers.

### DatePicker

| Native scenario | Asv configuration or difference | Check |
|---|---|---|
| Select a nullable timestamp with `SelectedDate` | Bind `DatePickerForDateTimeOffset.Value`. The wall time and offset survive edits. Use `InputMode="PickerOnly"` for selection without typing. | `SelectYear_WithOffsetValueOrDefault_PreservesTimeAndOffset` |
| Show or hide day, month and year with `DayVisible`, `MonthVisible`, `YearVisible` | Select one of the seven nonempty `Parts` combinations. An empty mask is invalid. | `TryResolve_WithSelectedDate_ChangesOnlyEditableParts` and `TryResolve_UnsupportedParts_ReturnsFalse` |
| Format each part with `DayFormat`, `MonthFormat`, `YearFormat` | Combine the tokens in `DisplayFormat` and optionally supply `EditFormat`. For automatic order use the default format or compose a pattern from the culture, as in `DatePickerExample`. Separate format properties and wheel columns are absent. | In the gallery compare numeric and named months in English and Russian, then type a new day. |
| Limit years with `MinYear` and `MaxYear` | Set `MinDate` to January 1 and `MaxDate` to December 31 for Gregorian years. Configure the native default window of 100 years on either side explicitly if required. Tightening limits does not clamp the model. | `IsAllowed_WithBoundsAndBlackouts_IncludesLimitsAndExcludesBlockedDays`. Manually check both endpoints and an existing out-of-range selection. |
| Navigate, accept or dismiss the wheel picker | The grid opens at the finest selectable level. Heading buttons change levels. Arrows move focus. Enter, Space or a click at the finest level accepts. Escape dismisses. There is no separate wheel confirmation step. | `Navigate_WithAllParts_WritesToBindingOnlyWhenDayIsChosen` and `Navigate_WithYearGrid_SkipsExcludedYearsAndCommitsOnlyOnSpace` |

### CalendarDatePicker

| Native scenario | Asv configuration or difference | Check |
|---|---|---|
| Bind `SelectedDate`, type or pick a date | Bind `DatePickerForDateTime.Value` with `TextAndPicker`. For dates without time use `DatePickerForDateOnly`. | `Enter_WithBoundValue_PreservesTimeAndKind` and `Navigate_WithPendingText_CommitsTextThenWaitsForConfirmation` |
| Short, long and custom `SelectedDateFormat` with `CustomDateFormatString` | Set `DisplayFormat` to `d`, `D` or a custom date pattern. Input follows the display pattern unless `EditFormat` is set. | `Focus_WithoutEditFormat_UsesDisplayFormatForInput` and `Focus_WithEditFormat_SwitchesFormatsWithoutUpdatingModel` |
| Convert text with `TextConverter` | Adapt the converter to accept and return `DateOnly` on the date side, including for timestamp fields. | `Enter_WithTextConverter_ChangesOnlySelectedParts` |
| Restrict the range with `DisplayDateStart` and `DisplayDateEnd` | `MinDate` and `MaxDate` restrict selection. A browsing boundary is an open item. Users can still inspect excluded periods. | `Navigate_OutsideSelectionLimits_ShowsDisabledDaysAndAllowsReturn` |
| Reject individual days or ranges with `BlackoutDates` | Assign a list of inclusive `(DateOnly Start, DateOnly End)` pairs. Replace the list to notify the view. | `Enter_WithRestrictedDates_ValidatesResolvedDayBeforeWriting` and `Today_WithExcludedDate_PreservesSelection` |
| Choose `FirstDayOfWeek` or toggle `IsTodayHighlighted` | Use the same properties on the field or `CalendarEditor`. Hiding the highlight keeps the Today action available. | `WeekStart_WithCultureAndOverride_AlignsLabelsAndDays` and `Today_WithHighlightDisabled_StillSelectsToday` |
| Open on a specific month with `DisplayDate` | `DefaultValue` or `CalendarEditor.DefaultDate` sets the initial view for an empty selection. Reading or setting the browsed date independently of a selection is open. | `Clear_WithDefaultDate_ReturnsToDefaultMonthWithoutSelecting`. For independent navigation, try opening another month while retaining a selected day. |
| Read or write `Text` and handle `DateValidationError` | Invalid input stays in the inner text box with `DataValidationErrors`. Public raw-text binding and a validation callback are open. | `Enter_WithInvalidInput_ReportsErrorUntilCorrected`. A consumer cannot bind the rejected string through `Value`. |
| Control `IsDropDownOpen` and observe `CalendarOpened` or `CalendarClosed` | The opener, Alt+Down and Ctrl+Down support interactive use. Programmatic popup control and lifecycle events are open. | `Dismiss_AfterChangingFocus_KeepsTheDateCommittedOnOpen`. Check the public API for a bindable open flag and both events before migrating a popup-driven workflow. |
| Customize `PlaceholderText`, `UseFloatingPlaceholder`, `PlaceholderForeground` and their aliases `Watermark`, `UseFloatingWatermark`, `WatermarkForeground` | The theme supplies localized prompts. Customization requires styling or replacing the template's `PART_TextBox`. There are no equivalent field properties. | Inspect an empty field in each input mode and test any custom theme in both light and dark variants. |

### Shared contracts and reactive integrations

| Scenario | Asv configuration or difference | Check |
|---|---|---|
| Edit dates in a non-Gregorian calendar | The [native wheels](https://github.com/AvaloniaUI/Avalonia/blob/12.1.4/src/Avalonia.Controls/DateTimePickers/DatePickerPresenter.cs#L149-L157) and [native grid](https://github.com/AvaloniaUI/Avalonia/blob/12.1.4/src/Avalonia.Controls/Calendar/CalendarItem.cs#L46) use Gregorian arithmetic. Asv uses the field's calendar for navigation and input. | `Navigate_WithPersianCalendar_ShowsNextMonthWithoutSelecting`, `SelectMonth_InHebrewLeapYear_OffersThirteenMonths` and `TryParse_WithExplicitEra_RespectsEnteredEra` |
| Change only the year of a leap day | The [native year selector](https://github.com/AvaloniaUI/Avalonia/blob/12.1.4/src/Avalonia.Controls/DateTimePickers/DatePickerPresenter.cs#L490-L499) can clamp the day and reset the time. Asv rejects impossible combinations and preserves the timestamp. | `TryResolve_LeapDayInNonLeapYear_RejectsYearChange` and `Enter_WithValueOrDefault_PreservesClockTimeOffsetAndHiddenDate` |
| `Clear()` and nullable selection | `Clear()` sets the value to null when `IsClearable` permits it. | `Clear_AfterEdit_RetainsTwoWayBinding` and `Enter_WithDeletedText_RespectsIsClearable` |
| Observe `SelectedDateChanged` | Observe `ValueProperty` or the model. In a Property Editor row, a calendar choice applies immediately while typed input can remain a draft. | `ChooseDay_InsideCalendar_AppliesOnceBeforeLeaving` and `Pencil_AfterTyping_CommitsOnceWithoutMovingTheField` |
| Set `VerticalContentAlignment` in either picker or `HorizontalContentAlignment` in CalendarDatePicker | Use a template style for the inner text box. The native content alignment properties have no direct field equivalent. | Inspect `PART_TextBox` in the text-only and popup templates after applying the style. |
| Assign values from styles | `Value` and `DefaultValue` on the timestamp fields and `Culture` are direct properties. Bind or assign them on the control. | Inspect the property registrations and run `BindCulture_WithSameNameAndDifferentCalendar_RefreshesTextWithoutChangingDate`. |
| Undo and redo in Historical and both Property Editor layouts | Both integrations apply calendar choices immediately. Reactive property rows also support text drafts. | `Enter_WithSharedDate_CommitsOnceAndRefreshesBothPickersOnUndo`, `Editor_WithAllModelTypes_ResolvesTypedPickers` and `Undo_AfterOpeningAndChoosingAnotherDay_RestoresTypedTimestampThenOriginal` |

The open items above prevent a claim of complete native compatibility. A single independent
numeric part uses `DatePartPicker`. A combination such as month and year currently edits
a complete date with hidden components.
