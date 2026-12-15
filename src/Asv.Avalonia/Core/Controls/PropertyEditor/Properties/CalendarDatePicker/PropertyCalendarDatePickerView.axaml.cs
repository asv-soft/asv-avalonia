using Avalonia.Controls;

namespace Asv.Avalonia;

public partial class PropertyCalendarDatePickerView : UserControl
{
    public PropertyCalendarDatePickerView()
    {
        InitializeComponent();
        PART_DatePicker.TemplateApplied += (_, _) => ApplyBlackoutDates();
    }

    protected override void OnDataContextBeginUpdate()
    {
        // The incoming selection can be blacked out by the previous editor.
        PART_DatePicker.BlackoutDates?.Clear();
        base.OnDataContextBeginUpdate();
    }

    protected override void OnDataContextEndUpdate()
    {
        base.OnDataContextEndUpdate();
        ApplyBlackoutDates();
    }

    private void ApplyBlackoutDates()
    {
        if (PART_DatePicker.BlackoutDates is not { } dates)
        {
            return;
        }

        dates.Clear();
        if (DataContext is PropertyCalendarDatePickerReactive property)
        {
            foreach (var range in property.ExcludedDates)
            {
                dates.Add(range);
            }
        }
    }
}
