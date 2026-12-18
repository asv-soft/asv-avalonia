using Avalonia;
using R3;

namespace Asv.Avalonia;

internal static class DatePickerBinding
{
    /// <summary>
    /// Read each source at delivery time. A nested notification can replace the
    /// proposed value before the original notification reaches this binding.
    /// </summary>
    internal static IDisposable BindValue<T>(
        this DatePickerBase picker,
        AvaloniaProperty<T?> target,
        BindableReactiveProperty<T?> value
    )
        where T : struct
    {
        return Disposable.Combine(
            value.Subscribe(_ => picker.SetValue(target, value.Value)),
            picker
                .GetPropertyChangedObservable(target)
                .ToObservable()
                .Subscribe(_ => value.Value = (T?)picker.GetValue(target))
        );
    }
}
