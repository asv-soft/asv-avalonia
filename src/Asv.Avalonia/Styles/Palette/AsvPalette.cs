using System.Collections.Frozen;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Data;
using Avalonia.LogicalTree;
using Avalonia.Media;

namespace Asv.Avalonia;

/// <summary>
/// Attached properties for palette colors (<see cref="AsvColorKind"/>) and animations (<see cref="AsvAnimationKind"/>).
/// Color resolves theme brushes into local resources (<see cref="ForegroundBrushResourceKey"/>,
/// <see cref="BackgroundBrushResourceKey"/>) and toggles <see cref="HasColorClass"/>; animation is matched
/// directly by <c>AnimationStyles.axaml</c>.
/// </summary>
public sealed class AsvPalette
{
    public const string HasColorClass = "asv-palette";
    public const string CustomAnimationClass = "custom-animation";
    public const string ForegroundBrushResourceKey = "AsvPaletteForegroundBrush";
    public const string BackgroundBrushResourceKey = "AsvPaletteBackgroundBrush";

    private static readonly FrozenDictionary<
        AsvColorKind,
        (string ForegroundKey, string BackgroundKey)
    > BrushKeys = Enum.GetValues<AsvColorKind>()
        .Where(static color => color != AsvColorKind.None)
        .ToFrozenDictionary(
            static color => color,
            static color => ($"AsvForeground{color}Brush", $"AsvBackground{color}Brush")
        );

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

    private AsvPalette() { }

    static AsvPalette()
    {
        ColorProperty.Changed.AddClassHandler<StyledElement, AsvColorKind>(OnColorChanged);
    }

    public static void SetColor(AvaloniaObject target, AsvColorKind value) =>
        target.SetValue(ColorProperty, value);

    public static AsvColorKind GetColor(AvaloniaObject target) => target.GetValue(ColorProperty);

    public static void SetAnimation(AvaloniaObject target, AsvAnimationKind value) =>
        target.SetValue(AnimationProperty, value);

    public static AsvAnimationKind GetAnimation(AvaloniaObject target) =>
        target.GetValue(AnimationProperty);

    public static string? GetForegroundBrushKey(AsvColorKind color) =>
        BrushKeys.TryGetValue(color, out var keys) ? keys.ForegroundKey : null;

    public static string? GetBackgroundBrushKey(AsvColorKind color) =>
        BrushKeys.TryGetValue(color, out var keys) ? keys.BackgroundKey : null;

    private static void OnColorChanged(
        StyledElement element,
        AvaloniaPropertyChangedEventArgs<AsvColorKind> e
    )
    {
        var oldValue = e.OldValue.GetValueOrDefault();
        var newValue = e.NewValue.GetValueOrDefault();
        if (oldValue == newValue)
        {
            return;
        }

        element.AttachedToLogicalTree -= OnElementColorSourceChanged;
        element.ActualThemeVariantChanged -= OnElementThemeVariantChanged;

        if (!BrushKeys.TryGetValue(newValue, out var keys))
        {
            ClearColor(element);
            return;
        }

        element.AttachedToLogicalTree += OnElementColorSourceChanged;
        element.ActualThemeVariantChanged += OnElementThemeVariantChanged;

        if (((ILogical)element).IsAttachedToLogicalTree)
        {
            ApplyColor(element, keys);
        }
        else
        {
            ClearColor(element);
        }
    }

    private static void OnElementColorSourceChanged(
        object? sender,
        LogicalTreeAttachmentEventArgs e
    )
    {
        if (sender is StyledElement element)
        {
            RefreshColor(element);
        }
    }

    private static void OnElementThemeVariantChanged(object? sender, EventArgs e)
    {
        if (sender is StyledElement element && ((ILogical)element).IsAttachedToLogicalTree)
        {
            RefreshColor(element);
        }
    }

    private static void RefreshColor(StyledElement element)
    {
        if (BrushKeys.TryGetValue(GetColor(element), out var keys))
        {
            ApplyColor(element, keys);
        }
        else
        {
            ClearColor(element);
        }
    }

    private static void ApplyColor(
        StyledElement element,
        (string ForegroundKey, string BackgroundKey) keys
    )
    {
        var theme = element.ActualThemeVariant;
        var foreground =
            element.TryFindResource(keys.ForegroundKey, theme, out var fgValue)
            && fgValue is IBrush fg
                ? fg
                : null;
        var background =
            element.TryFindResource(keys.BackgroundKey, theme, out var bgValue)
            && bgValue is IBrush bg
                ? bg
                : null;

        if (foreground is null && background is null)
        {
            ClearColor(element);
            return;
        }

        UpdateResource(element, ForegroundBrushResourceKey, foreground);
        UpdateResource(element, BackgroundBrushResourceKey, background);
        element.Classes.Set(HasColorClass, true);
    }

    private static void UpdateResource(StyledElement element, string key, IBrush? brush)
    {
        if (brush is not null)
        {
            if (
                ((IResourceNode)element).HasResources
                && element.Resources.TryGetValue(key, out var existing)
                && ReferenceEquals(existing, brush)
            )
            {
                return;
            }

            element.Resources[key] = brush;
        }
        else if (((IResourceNode)element).HasResources)
        {
            element.Resources.Remove(key);
        }
    }

    private static void ClearColor(StyledElement element)
    {
        element.Classes.Remove(HasColorClass);
        if (((IResourceNode)element).HasResources)
        {
            element.Resources.Remove(ForegroundBrushResourceKey);
            element.Resources.Remove(BackgroundBrushResourceKey);
        }
    }
}
