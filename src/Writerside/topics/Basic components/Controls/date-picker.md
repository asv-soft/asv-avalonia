# Date pickers

**Edit the same date in different calendars on one screen.** In Asv.Avalonia, each field
uses its own calendar for typing, validation and navigation. Enter `1403/01/01` in the
Persian field and the Gregorian field selects March 20, 2024. Both bind to one `DateOnly`.

<img src="date-calendars.png" alt="Two Asv calendar grids bound to the same day. March 20, 2024 is selected on the left and Farvardin 1, 1403 on the right." width="652"/>

## Why choose Asv.Avalonia over the built-in pickers?

Avalonia 12.1.4 localizes date labels, but its [DatePicker wheels](https://github.com/AvaloniaUI/Avalonia/blob/12.1.4/src/Avalonia.Controls/DateTimePickers/DatePickerPresenter.cs#L149-L157)
and [CalendarDatePicker grid](https://github.com/AvaloniaUI/Avalonia/blob/12.1.4/src/Avalonia.Controls/Calendar/CalendarItem.cs#L46)
use Gregorian calendar arithmetic. Asv uses the calendar configured on the field's
`CultureInfo`. This also lets users select the thirteenth month of a Hebrew leap year
or enter a Japanese date with its era.

| Task | Avalonia 12.1.4 | Asv.Avalonia |
|---|---|---|
| Edit a date in two calendars | A converter can change the text. The selection grid stays Gregorian. | Assign a different `Culture` to each field. The month boundaries, day numbers and input rules follow that calendar. |
| Store a date or one number | `CalendarDatePicker` stores a `DateTime?` and `DatePicker` stores a `DateTimeOffset?`. | Bind a `DateOnly?` directly or store a single day, month or year as an `int?`. |
| Edit only the year of a timestamp | [Changing the year in DatePicker](https://github.com/AvaloniaUI/Avalonia/blob/12.1.4/src/Avalonia.Controls/DateTimePickers/DatePickerPresenter.cs#L490-L499) can move February 29 to February 28 and reset the time to midnight. | `Parts="Year"` preserves the day, time and offset. Entering a non-leap year for February 29 fails validation. |
| Show a readable date and type a short one | `CalendarDatePicker` exposes a date format and a custom converter. | Set `DisplayFormat` and `EditFormat` independently. Enable `UseRelativeDates` to show Today while the field is idle. |

See [migration limits](#migrating-from-avalonia) if you need native popup events or raw text binding.

## Choose a value type

Choose the control by the value your model stores. A reporting year can be a number on its
own or the editable part of an existing timestamp. Only the second case needs a calendar date.

| Control | Two-way property | What a change preserves |
|---|---|---|
| `DatePickerForDateOnly` | `DateOnly? Value` | Hidden date parts |
| `DatePickerForDateTime` | `DateTime? Value` | Hidden date parts, clock time and `Kind` |
| `DatePickerForDateTimeOffset` | `DateTimeOffset? Value` | Hidden date parts, clock time and UTC offset |
| `DatePartPicker` | `int? Value` | One independent day, month or year |
| `CalendarEditor` | `DateOnly? SelectedDate` | Hidden date parts in a calendar that stays visible |

## Bind a field

Use the Asv.Avalonia theme and declare
`xmlns:asv="clr-namespace:Asv.Avalonia;assembly=Asv.Avalonia"` in your view.
The following example expects a nullable `DateOnly` named `Period` and a nullable
integer named `ManufactureYear`. Both properties must notify the view when they change.

```xml
<StackPanel Spacing="8">
    <asv:DatePickerForDateOnly Value="{Binding Period}"
                               Parts="MonthYear"
                               DisplayFormat="MMMM yyyy"
                               EditFormat="MM/yyyy" />
    <asv:DatePartPicker Value="{Binding ManufactureYear}"
                        Part="Year" Minimum="1990" Maximum="2035"
                        InputMode="PickerOnly" />
</StackPanel>
```

The first field displays a named month and switches to numeric input on focus.
Without `EditFormat`, it keeps `DisplayFormat`. With neither format set, the picker uses
the culture's date order. Use `d` or `D` for a short or long date and `yyyy-MM-dd` for an
explicit pattern. Include every editable component in the input format.

The second field opens a grid of years. `Part` accepts `Day` (1–31), `Month` (1–12) or
`Year` (1–9999). `Minimum` and `Maximum` narrow that range. A month can display its name
and accept its number, full name or abbreviation. The model always receives an integer or null.

## Edit a date

All four fields support `TextAndPicker` (the default), `TextOnly` and `PickerOnly`.
Use `TextOnly` to omit the popup entirely. In `PickerOnly`, clicking the field or pressing
Enter or Space opens the grid. In both popup modes, Alt+Down and Ctrl+Down also open it.

- Each valid change updates `Value` immediately. In a year field, typing `2030` can
  produce `2`, `20`, `203` and `2030` while the text follows your keystrokes.
- Press Enter or leave the field to format valid input or show a validation error.
  Invalid text leaves `Value` unchanged. Escape or opening the picker restores the
  latest accepted value.
- Use the arrows to move focus. Select the heading to move up a level. Click a choice or
  press Enter or Space at the finest level to accept it. Escape cancels navigation.
- Use the clear button or call `Clear()` to set the value to null. Set `IsClearable="False"`
  to prevent clearing through the field.

A change to `Value` from the model replaces the text even while the field has focus.
Edits to a timestamp preserve hidden date parts, time and offset or kind.

For a full date, `Parts` accepts `All`, `DayMonth`, `MonthYear`, `DayYear`, `Day`, `Month`
or `Year`. The popup opens at the finest editable level and skips hidden levels.
Changing only the year of February 29, 2024 to 2025 fails validation and leaves the
original date intact. Use a standalone `DatePartPicker` when a year should be independent
of the month and day.

### Start with an empty value

`DefaultValue` supplies hidden parts and the initial calendar position while the field is
empty. It does not select a date. Without a default, hidden date parts come from today.
For example, set the default day to 1 for a reporting month so that every month is valid.

```c#
var period = new Asv.Avalonia.DatePickerForDateOnly
{
    Parts = Asv.Avalonia.DateParts.MonthYear,
    DefaultValue = new System.DateOnly(2026, 1, 1),
};
```

The timestamp pickers take the time and kind or offset from the current value, then from
the typed default. If both are empty, the first selection uses midnight with
`DateTimeKind.Unspecified` or the system's local offset on the selected day.

### Restrict day selection

Change picker settings and update bound values on the UI thread.

`MinDate` and `MaxDate` include their endpoints. Each pair in `BlackoutDates` excludes both
endpoints and all days between them. These restrictions apply to typing, grid choices and
the Today button. Users can still browse excluded periods.

```c#
var booking = new Asv.Avalonia.DatePickerForDateOnly
{
    MinDate = new System.DateOnly(2026, 4, 1),
    MaxDate = new System.DateOnly(2026, 4, 30),
    BlackoutDates = [(new System.DateOnly(2026, 4, 10), new System.DateOnly(2026, 4, 12))],
};
```

To keep the calendar visible, bind `CalendarEditor.SelectedDate` directly. Its fallback
property is `DefaultDate`. It also accepts `Parts`, the same day restrictions,
`FirstDayOfWeek`, `IsTodayHighlighted` and `IsClearable`.

```xml
<asv:CalendarEditor SelectedDate="{Binding Period}" Parts="MonthYear" />
```

## Change the calendar or the display

Assign a `CultureInfo` to `Culture` to control date formatting, parsing and calendar
navigation. The default is the current culture. Assign a new instance when switching the
calendar or weekday settings. `Culture` is a direct property, so use an assignment or binding.

```c#
var persian = new System.Globalization.CultureInfo("fa-IR")
{
    DateTimeFormat = { Calendar = new System.Globalization.PersianCalendar() },
};
var field = new Asv.Avalonia.DatePickerForDateOnly
{
    Culture = persian,
    DisplayFormat = "yyyy/MM/dd",
};
```

Enter `1403/01/01` in this field to set `Value` to March 20, 2024.
Bind a second field with a Gregorian culture to the same date to see both representations.

Enable `UseRelativeDates` to show yesterday, today and tomorrow for full dates at rest.
The comparison uses the system's local day. Editing still uses an absolute date.
For custom text, supply an `IValueConverter` through `TextConverter`. Its `Convert`
receives a `DateOnly` and returns text. Its `ConvertBack` should return a `DateOnly`
for valid input. A converter takes precedence over patterns and relative labels.

<!--
## Add undo and redo

Both a Historical property and a [Property Editor](property-editor.md) row support undo
and redo. The following view model shares one date across both. The editor owns
its rows. The page owns the model, the Historical property and the editor.

```c#
using System;
using System.Collections.Generic;
using Asv.Avalonia;
using Asv.Common;
using Asv.Modeling;
using R3;

public sealed class ScheduleViewModel : ViewModel
{
    public ScheduleViewModel() : base("schedule")
    {
        var date = new ReactiveProperty<DateOnly?>(new DateOnly(2026, 4, 15))
            .AddTo(ref DisposableBag);
        Departure = HistoricalDatePickerProperty.Create("departure", date)
            .SetRoutableParent(this)
            .DisposeItWith(Disposable);
        Editor = new PropertyEditorViewModel("editor")
            .SetRoutableParent(this)
            .DisposeItWith(Disposable);
        Editor.ItemsSource.Add(new PropertyCalendarPickerReactive<DateOnly>("departure", date)
        {
            Header = "Departure date",
            ShortHeader = "Date",
        });
    }

    public HistoricalDatePickerProperty<DateOnly> Departure { get; }
    public PropertyEditorViewModel Editor { get; }

    public override IEnumerable<IViewModel> GetChildren() => [Departure, Editor];
}
```

Connect the Historical property with the attached property alone. It manages the value
subscription. The editor uses the framework view locator and standard property registrations.

```xml
<StackPanel Spacing="8">
    <asv:DatePickerForDateOnly asv:HistoricalDatePicker.Property="{Binding Departure}" />
    <ContentControl Content="{Binding Editor}" />
</StackPanel>
```

Both fields apply a selection or a click on Clear immediately. Opening the calendar
or number grid commits valid text and discards invalid input. Escape in the popup
cancels navigation and keeps the value committed on opening. Choosing a different
value creates a separate undo entry.

With a Historical property, typing a standalone year one digit at a time can
record `2`, `20`, `203` and `2030`. Each distinct accepted value is an undo step.
Incomplete dates and invalid numbers leave the model unchanged. If the model
already contains the value restored by Undo or Redo, the field can keep that
input. Press Escape to display the current model value.

In the Property Editor, you can also confirm typed text with the pencil or by leaving
the row. Undo and redo replace unconfirmed text with the saved value and keep focus.
For example, if you change the day from 15 to 16, confirm it and then type 17,
Undo shows 15 and Redo shows 16.

For a standalone number use `PropertyDatePartPickerReactive` with a `ReactiveProperty<int?>`
and set `Part`. Both row constructors accept `enableUndo: false`. Give each editor its own
row instance and attach its owner to the [undo and redo](undo-redo.md) routing tree.
-->

## Migrating from Avalonia

Map `DatePicker.SelectedDate` to `DatePickerForDateTimeOffset.Value` and
`CalendarDatePicker.SelectedDate` to `DatePickerForDateTime.Value`. Use `Parts` for
visibility and combine the component formats into one pattern. The grids replace the
wheel interface. The Asv fields do not expose a separate browsed date, raw text binding,
popup state, or the native popup and validation events. Keep the native control if your
application depends on those contracts.

In Avalonia 12.1.4, an ordinary two-way binding can skip a change of `Kind` alone or an
offset change representing the same instant. If the distinction matters, assign the
new timestamp directly to the picker or ensure your binding delivers the change.
