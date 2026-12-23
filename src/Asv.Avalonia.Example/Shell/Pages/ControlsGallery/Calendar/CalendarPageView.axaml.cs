using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Data;
using Avalonia.Data.Converters;

namespace Asv.Avalonia.Example;

public partial class CalendarPageView : UserControl
{
    // Replacing ItemsSource briefly clears SelectedItem before the new sample is selected.
    public static IValueConverter SampleConverter { get; } =
        new FuncValueConverter<object?, object?>(
            sample => sample,
            sample => sample ?? BindingOperations.DoNothing
        );

    public CalendarPageView() => InitializeComponent();

    private void LayoutChanged(object? sender, SizeChangedEventArgs e)
    {
        ArgumentNullException.ThrowIfNull(sender);

        var narrow = e.NewSize.Width < 766;
        Panels.Margin = new Thickness(narrow ? 8 : 16);
        ((ScrollViewer)sender).HorizontalScrollBarVisibility =
            e.NewSize.Width < 356 ? ScrollBarVisibility.Auto : ScrollBarVisibility.Disabled;
        Grid.SetColumn(Settings, narrow ? 0 : 1);
        Grid.SetRow(Settings, narrow ? 1 : 0);
        Settings.Width = narrow ? double.NaN : 334;
    }
}
