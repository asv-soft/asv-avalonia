using System.Collections.Frozen;
using Avalonia;
using Avalonia.Data;
using Avalonia.Data.Converters;

namespace Asv.Avalonia;

/// <summary>
/// Attached properties that synchronize <see cref="AsvColorKind"/>, <see cref="AsvAnimationKind"/>,
/// and <see cref="AsvSizeKind"/> with lowercase CSS classes on any <see cref="StyledElement"/>.
/// </summary>
public sealed class AsvPalette
{
    private static readonly FrozenDictionary<AsvColorKind, string> ColorClasses =
        Enum.GetValues<AsvColorKind>()
            .Where(static color => color != AsvColorKind.None)
            .ToFrozenDictionary(
                static color => color,
                static color => color.ToString().ToLowerInvariant()
            );

    private static readonly FrozenDictionary<AsvAnimationKind, string> AnimationClasses =
        Enum.GetValues<AsvAnimationKind>()
            .Where(static animation => animation != AsvAnimationKind.None)
            .ToFrozenDictionary(
                static animation => animation,
                static animation => animation.ToString().ToLowerInvariant()
            );

    private static readonly FrozenDictionary<AsvSizeKind, string> SizeClasses =
        Enum.GetValues<AsvSizeKind>()
            .Where(static size => size != AsvSizeKind.None)
            .ToFrozenDictionary(
                static size => size,
                static size => size.ToString().ToLowerInvariant()
            );

    public static readonly FuncValueConverter<AsvSizeKind, AsvSizeKind, AsvSizeKind> SizeOrDefault =
        new(static (size, fallback) => size == AsvSizeKind.None ? fallback : size);

    public static readonly AttachedProperty<AsvColorKind> ColorProperty =
        AvaloniaProperty.RegisterAttached<AsvPalette, StyledElement, AsvColorKind>(
            "Color",
            defaultValue: AsvColorKind.None,
            inherits: false,
            defaultBindingMode: BindingMode.OneWay
        );

    public static readonly AttachedProperty<AsvAnimationKind> AnimationProperty =
        AvaloniaProperty.RegisterAttached<AsvPalette, StyledElement, AsvAnimationKind>(
            "Animation",
            defaultValue: AsvAnimationKind.None,
            inherits: false,
            defaultBindingMode: BindingMode.OneWay
        );

    public static readonly AttachedProperty<AsvSizeKind> SizeProperty =
        AvaloniaProperty.RegisterAttached<AsvPalette, StyledElement, AsvSizeKind>(
            "Size",
            defaultValue: AsvSizeKind.None,
            inherits: false,
            defaultBindingMode: BindingMode.OneWay
        );

    private AsvPalette() { }

    static AsvPalette()
    {
        ColorProperty.Changed.AddClassHandler<StyledElement, AsvColorKind>(OnColorChanged);
        AnimationProperty.Changed.AddClassHandler<StyledElement, AsvAnimationKind>(
            OnAnimationChanged
        );
        SizeProperty.Changed.AddClassHandler<StyledElement, AsvSizeKind>(OnSizeChanged);
    }

    public static void SetColor(AvaloniaObject target, AsvColorKind value) =>
        target.SetValue(ColorProperty, value);

    public static AsvColorKind GetColor(AvaloniaObject target) => target.GetValue(ColorProperty);

    public static void SetAnimation(AvaloniaObject target, AsvAnimationKind value) =>
        target.SetValue(AnimationProperty, value);

    public static AsvAnimationKind GetAnimation(AvaloniaObject target) =>
        target.GetValue(AnimationProperty);

    public static void SetSize(AvaloniaObject target, AsvSizeKind value) =>
        target.SetValue(SizeProperty, value);

    public static AsvSizeKind GetSize(AvaloniaObject target) => target.GetValue(SizeProperty);

    private static void OnColorChanged(
        StyledElement element,
        AvaloniaPropertyChangedEventArgs<AsvColorKind> e
    )
    {
        UpdateClass(
            element,
            ColorClasses,
            e.OldValue.GetValueOrDefault(),
            e.NewValue.GetValueOrDefault()
        );
    }

    private static void OnAnimationChanged(
        StyledElement element,
        AvaloniaPropertyChangedEventArgs<AsvAnimationKind> e
    )
    {
        UpdateClass(
            element,
            AnimationClasses,
            e.OldValue.GetValueOrDefault(),
            e.NewValue.GetValueOrDefault()
        );
    }

    private static void OnSizeChanged(
        StyledElement element,
        AvaloniaPropertyChangedEventArgs<AsvSizeKind> e
    )
    {
        UpdateClass(
            element,
            SizeClasses,
            e.OldValue.GetValueOrDefault(),
            e.NewValue.GetValueOrDefault()
        );
    }

    private static void UpdateClass<TEnum>(
        StyledElement element,
        FrozenDictionary<TEnum, string> classMap,
        TEnum oldValue,
        TEnum newValue
    )
        where TEnum : struct, Enum
    {
        if (EqualityComparer<TEnum>.Default.Equals(oldValue, newValue))
        {
            return;
        }

        if (classMap.TryGetValue(oldValue, out var oldClass))
        {
            element.Classes.Remove(oldClass);
        }

        if (classMap.TryGetValue(newValue, out var newClass))
        {
            element.Classes.Add(newClass);
        }
    }
}
