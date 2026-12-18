using Avalonia;
using Avalonia.VisualTree;
using R3;

namespace Asv.Avalonia;

/// <summary>
/// Binds a picker to a matching historical property while the picker is attached.
/// Direct R3 updates preserve kind and offset changes that a two-way binding can skip.
/// </summary>
public static class HistoricalDatePicker
{
    public static readonly AttachedProperty<IViewModel?> PropertyProperty =
        AvaloniaProperty.RegisterAttached<DatePickerBase, IViewModel?>(
            "Property",
            typeof(HistoricalDatePicker)
        );

    private static readonly AttachedProperty<IDisposable?> SubscriptionProperty =
        AvaloniaProperty.RegisterAttached<DatePickerBase, IDisposable?>(
            "Subscription",
            typeof(HistoricalDatePicker)
        );

    static HistoricalDatePicker()
    {
        PropertyProperty.Changed.AddClassHandler<DatePickerBase>(
            (picker, change) =>
            {
                picker.AttachedToVisualTree -= OnAttached;
                picker.DetachedFromVisualTree -= OnDetached;
                Unbind(picker);
                picker.ResetEdit(clearValue: change.NewValue is null);
                if (change.NewValue is IViewModel property)
                {
                    picker.AttachedToVisualTree += OnAttached;
                    picker.DetachedFromVisualTree += OnDetached;
                    if (picker.IsAttachedToVisualTree())
                    {
                        Bind(picker, property);
                    }
                }
            }
        );
    }

    public static IViewModel? GetProperty(DatePickerBase picker) =>
        picker.GetValue(PropertyProperty);

    public static void SetProperty(DatePickerBase picker, IViewModel? value) =>
        picker.SetValue(PropertyProperty, value);

    private static void OnAttached(object? sender, VisualTreeAttachmentEventArgs e)
    {
        if (sender is DatePickerBase picker && GetProperty(picker) is { } property)
        {
            Bind(picker, property);
        }
    }

    private static void OnDetached(object? sender, VisualTreeAttachmentEventArgs e)
    {
        if (sender is DatePickerBase picker)
        {
            Unbind(picker);
        }
    }

    private static void Unbind(DatePickerBase picker)
    {
        picker.GetValue(SubscriptionProperty)?.Dispose();
        picker.ClearValue(SubscriptionProperty);
    }

    private static void Bind(DatePickerBase picker, IViewModel property)
    {
        var subscription = (picker, property) switch
        {
            (DatePickerForDateOnly, HistoricalDatePickerProperty<DateOnly> date) => BindValue(
                picker,
                DatePickerForDateOnly.ValueProperty,
                date
            ),
            (DatePickerForDateTime, HistoricalDatePickerProperty<DateTime> date) => BindValue(
                picker,
                DatePickerForDateTime.ValueProperty,
                date
            ),
            (DatePickerForDateTimeOffset, HistoricalDatePickerProperty<DateTimeOffset> date) =>
                BindValue(picker, DatePickerForDateTimeOffset.ValueProperty, date),
            (DatePartPicker, HistoricalDatePickerProperty<int> part) => BindValue(
                picker,
                DatePartPicker.ValueProperty,
                part
            ),
            _ => throw new ArgumentException(
                $"The historical property must match the value type of {picker.GetType().Name}.",
                nameof(property)
            ),
        };
        picker.SetValue(SubscriptionProperty, subscription);
    }

    /// <summary>
    /// Read each source at delivery time. A nested notification can replace the
    /// proposed value before the original notification reaches this binding.
    /// </summary>
    private static IDisposable BindValue<T>(
        DatePickerBase picker,
        AvaloniaProperty<T?> target,
        HistoricalDatePickerProperty<T> property
    )
        where T : struct
    {
        var binding = Disposable.Combine(
            property.ViewValue.Subscribe(_ => picker.SetValue(target, property.ViewValue.Value)),
            picker
                .GetPropertyChangedObservable(target)
                .ToObservable()
                .Subscribe(_ => property.ViewValue.Value = (T?)picker.GetValue(target))
        );
        if (picker is not CalendarPickerBase calendar)
        {
            return binding;
        }

        calendar.ResolvingDate += property.ApplyPending;
        return Disposable.Combine(
            binding,
            Disposable.Create(() => calendar.ResolvingDate -= property.ApplyPending)
        );
    }
}
