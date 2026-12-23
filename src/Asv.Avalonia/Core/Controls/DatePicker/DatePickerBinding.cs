/*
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
        IReadOnlyBindableReactiveProperty<T?> value
    )
        where T : struct =>
        value.AsObservable().Subscribe(_ => picker.SetValue(target, value.Value));

    internal static Observable<T?> ObserveValue<T>(
        this DatePickerBase picker,
        AvaloniaProperty<T?> target
    )
        where T : struct =>
        picker
            .GetPropertyChangedObservable(target)
            .ToObservable()
            .Select(_ => (T?)picker.GetValue(target));
}
*/
