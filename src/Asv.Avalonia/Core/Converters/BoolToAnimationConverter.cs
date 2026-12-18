using System.Globalization;
using Avalonia.Data;
using Avalonia.Data.Converters;

namespace Asv.Avalonia;

public sealed class BoolToAnimationConverter : IValueConverter
{
    private readonly AsvAnimationKind _animation;

    private BoolToAnimationConverter(AsvAnimationKind animation)
    {
        _animation = animation;
    }

    public static BoolToAnimationConverter Instance { get; } = new(AsvAnimationKind.None);
    public static BoolToAnimationConverter Blink { get; } = new(AsvAnimationKind.Blink);
    public static BoolToAnimationConverter BlinkOnce { get; } = new(AsvAnimationKind.BlinkOnce);
    public static BoolToAnimationConverter Fadein { get; } = new(AsvAnimationKind.Fadein);
    public static BoolToAnimationConverter Fadeout { get; } = new(AsvAnimationKind.Fadeout);
    public static BoolToAnimationConverter FadeinBlink { get; } = new(AsvAnimationKind.FadeinBlink);

    public object Convert(object? value, Type targetType, object? parameter, CultureInfo culture)
    {
        if (value is not true)
        {
            return AsvAnimationKind.None;
        }

        if (_animation != AsvAnimationKind.None)
        {
            return _animation;
        }

        return parameter is AsvAnimationKind animation ? animation : AsvAnimationKind.None;
    }

    public object ConvertBack(
        object? value,
        Type targetType,
        object? parameter,
        CultureInfo culture
    )
    {
        return BindingOperations.DoNothing;
    }
}
