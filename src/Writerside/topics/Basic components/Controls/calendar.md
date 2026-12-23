# Calendar

`Asv.Avalonia.Calendar` lets users choose dates in the calendar system of their culture.
You can show a Japanese era, offer a Hebrew leap month, or hide the day grid to let users
choose whole months. Your view model still works with `DateTime` values.

## Try a range with a blocked day

Open **Controls gallery → Calendar** and click **Try a range with a blocked day**.
The calendar selects March 5–17, 2027, skipping March 11. The selection contains 12 days.

<img src="calendar.png" dark-src="calendar_dark.png" alt="Calendar gallery showing two selected ranges separated by the blocked day March 11" thumbnail="true"/>

Select **Block March 9, 2027**. The count stays at 12 and a warning appears.
Blocking a date prevents new user selections but preserves existing entries so the user
can review the conflict. Clear the checkbox to remove the warning.

To create the same initial selection in code, add the blackout date before calling
`SelectRange`. The example assumes the application loads the [Asv.Avalonia theme](project-setup.md).

```c#
using System;
using System.Globalization;
using Avalonia.Controls;
using Calendar = Asv.Avalonia.Calendar;

var start = new DateTime(2027, 3, 5);
var calendar = new Calendar
{
    Culture = new CultureInfo("en-US"),
    DisplayDate = start,
    SelectionMode = CalendarSelectionMode.MultipleRange,
};

calendar.BlackoutDates.Add(new CalendarDateRange(new DateTime(2027, 3, 11)));
calendar.SelectRange(start, new DateTime(2027, 3, 17));
```

Change the mode to `SingleRange` and run the example again. The selection now ends
on March 10 because a single range must be continuous.

## Bind the selection

Use `SelectedDate` for a single nullable date. For ranges, bind `SelectedDates` to a writable
list. This example also binds the unavailable dates and shows a warning when a selected day
becomes unavailable.

```xml
<UserControl xmlns="https://github.com/avaloniaui"
             xmlns:x="http://schemas.microsoft.com/winfx/2006/xaml"
             xmlns:asv="clr-namespace:Asv.Avalonia;assembly=Asv.Avalonia"
             xmlns:local="using:Example"
             x:DataType="local:ScheduleViewModel">
    <StackPanel Spacing="8">
        <asv:Calendar x:Name="ScheduleCalendar"
                      DisplayDate="2027-03-05"
                      SelectionMode="MultipleRange"
                      SelectedDates="{Binding Dates}"
                      BlackoutDatesSource="{Binding BlockedDates}" />
        <TextBlock IsVisible="{Binding #ScheduleCalendar.HasInvalidSelection}"
                   Text="A selected day is unavailable." />
    </StackPanel>
</UserControl>
```

Set the view's `DataContext` to an instance of this view model.

```c#
using System;
using System.Collections.ObjectModel;
using Avalonia.Controls;

namespace Example;

public sealed class ScheduleViewModel
{
    public ObservableCollection<DateTime> Dates { get; } = [];

    public ObservableCollection<CalendarDateRange> BlockedDates { get; } =
        [new CalendarDateRange(new DateTime(2027, 3, 11))];
}
```

The calendar edits the supplied `IList<DateTime>` in place. Use an observable collection
for live updates on the UI thread. For a plain list, replace the list and notify the binding
when external changes need to appear. Arrays and read-only lists are unsupported.

- `SelectedDate` reflects the first entry, ignoring its time. Assigning a different date
  replaces the selection. Assigning `null` clears it.
- To restore a range from a saved layout, save and restore the entire `SelectedDates` list
  in order. If you bind both properties, a new scalar value can overwrite the incoming list.
- Use either local `BlackoutDates` or `BlackoutDatesSource`. Clear local ranges before
  attaching a source. While a source is attached, edit the source collection.

## Choose how ranges work

| SelectionMode | User interaction |
|---|---|
| `None` | Browse without changing the selection. |
| `SingleDate` | Select one day. This is the default. |
| `SingleRange` | Replace the selection with one continuous range. Stop at the first unavailable day. |
| `MultipleRange` | Skip unavailable days. Hold Ctrl to add another range. |

Drag across days or click the two endpoints. Set `AllowTapRangeSelection="False"` to
disable the two-click gesture. Changing the mode preserves the existing selection.

`SelectRange(start, end)` includes both endpoints and supports reverse order.
In `MultipleRange` it appends available days in traversal order and skips dates already
selected. It throws `InvalidOperationException` if the resulting selection does not fit
the mode. Large ranges materialize one entry per day on the UI thread.

**Validate dates supplied by your application.** Direct edits to `SelectedDates` preserve
order, duplicates and times in every mode. They can include blocked days. The calendar
highlights dates by day and reports blackout conflicts through `HasInvalidSelection`.
Explicit `DisplayDateStart` and `DisplayDateEnd` limits expand to include selected dates
and stay expanded after the selection is cleared.

## Change the calendar system and visible parts

Use `Culture.DateTimeFormat.Calendar` to choose the calendar system. For example,
to display the start of the Reiwa era on the calendar created above, use the following code.

```c#
var japanese = new CultureInfo("ja-JP");
japanese.DateTimeFormat.Calendar = new JapaneseCalendar();
calendar.Culture = japanese;
calendar.DisplayDate = new DateTime(2019, 5, 1);
```

Changing `DisplayDate` moves the view without selecting a day. If the new calendar
cannot display a selected date, the date remains in the list. The first column follows
the culture unless you set `FirstDayOfWeek` explicitly.

| Goal | Settings |
|---|---|
| Start on the month grid | `DisplayMode="Year"` |
| Start on the year grid | `DisplayMode="Decade"` |
| Choose months as the smallest unit | `DayVisible="False"` |
| Choose years as the smallest unit | `DayVisible="False" MonthVisible="False"` |
| Stay within the active year | `YearVisible="False"` |
| Show adjacent days in the existing weeks | `ShowAdjacentMonthDays="True"` |

When users select whole months or years in range mode, `SingleRange` requires fully
available periods. `MultipleRange` includes only the available days in each period.

Use the arrow keys to move, Page Up and Page Down to browse, and Ctrl+Up to open
a broader view. Press Enter or Space to open the highlighted period or select it at
the most detailed visible level.
