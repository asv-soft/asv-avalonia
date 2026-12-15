using Avalonia.Controls;

namespace Asv.Avalonia;

internal sealed class DatePickerResources : ResourceDictionary
{
    public DatePickerResources()
    {
        this["StringDatePickerDayText"] = RS.DatePicker_Day;
        this["StringDatePickerMonthText"] = RS.DatePicker_Month;
        this["StringDatePickerYearText"] = RS.DatePicker_Year;
    }
}
