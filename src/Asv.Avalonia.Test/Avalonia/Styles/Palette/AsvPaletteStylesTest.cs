using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Headless.XUnit;
using Avalonia.Media;
using Avalonia.Styling;
using Xunit;

namespace Asv.Avalonia.Test;

public class AsvPaletteStylesTest
{
    [AvaloniaFact]
    public void AllPaletteColors_HaveForegroundAndBackgroundBrushesInTheme()
    {
        // Arrange
        var anchor = new Border();
        using var scene = new UiTestScene(content: anchor, themes: [UiTestScene.AvaloniaTheme]);
        var colors = Enum.GetValues<AsvColorKind>()
            .Where(static c => c != AsvColorKind.None)
            .ToArray();

        // Act
        var resolved = colors
            .Select(c =>
                (
                    Color: c,
                    HasFg: AsvPalette.GetForegroundBrushKey(c) is { } fgKey
                        && anchor.TryFindResource(fgKey, anchor.ActualThemeVariant, out var fg)
                        && fg is IBrush,
                    HasBg: AsvPalette.GetBackgroundBrushKey(c) is { } bgKey
                        && anchor.TryFindResource(bgKey, anchor.ActualThemeVariant, out var bg)
                        && bg is IBrush
                )
            )
            .ToArray();

        // Assert
        Assert.All(
            resolved,
            static item =>
            {
                Assert.True(item.HasFg, $"Missing foreground brush for {item.Color}.");
                Assert.True(item.HasBg, $"Missing background brush for {item.Color}.");
            }
        );
    }

    [AvaloniaFact]
    public void SetColor_WhenChanged_UpdatesForegroundBrushAndKeepsAnimation()
    {
        // Arrange
        var textBlock = new TextBlock { Text = "Status" };
        using var scene = new UiTestScene(content: textBlock, themes: [UiTestScene.AvaloniaTheme]);
        AsvPalette.SetColor(textBlock, AsvColorKind.Error);
        AsvPalette.SetAnimation(textBlock, AsvAnimationKind.Blink);
        scene.Flush();

        // Act
        AsvPalette.SetColor(textBlock, AsvColorKind.Info12);
        scene.Flush();

        // Assert
        Assert.Same(ResolveBrush(textBlock, "AsvForegroundInfo12Brush"), textBlock.Foreground);
        Assert.Contains(AsvPalette.HasColorClass, textBlock.Classes);
        Assert.Equal(AsvAnimationKind.Blink, AsvPalette.GetAnimation(textBlock));
    }

    [AvaloniaFact]
    public void SetColor_WhenResetToNone_ClearsLocalResourcesAndKeepsAnimation()
    {
        // Arrange
        var textBlock = new TextBlock { Text = "Status" };
        using var scene = new UiTestScene(content: textBlock, themes: [UiTestScene.AvaloniaTheme]);
        var defaultForeground = textBlock.Foreground;
        AsvPalette.SetColor(textBlock, AsvColorKind.Info12);
        AsvPalette.SetAnimation(textBlock, AsvAnimationKind.Blink);
        scene.Flush();

        // Act
        AsvPalette.SetColor(textBlock, AsvColorKind.None);
        scene.Flush();

        // Assert
        Assert.Same(defaultForeground, textBlock.Foreground);
        Assert.DoesNotContain(AsvPalette.HasColorClass, textBlock.Classes);
        Assert.False(textBlock.Resources.ContainsKey(AsvPalette.ForegroundBrushResourceKey));
        Assert.False(textBlock.Resources.ContainsKey(AsvPalette.BackgroundBrushResourceKey));
        Assert.Equal(AsvAnimationKind.Blink, AsvPalette.GetAnimation(textBlock));
    }

    [AvaloniaFact]
    public void SetColor_BeforeAttach_AppliesBorderBrushesWhenAttachedToTheme()
    {
        // Arrange
        var border = new Border();
        AsvPalette.SetColor(border, AsvColorKind.Success);

        // Act
        using var scene = new UiTestScene(content: border, themes: [UiTestScene.AvaloniaTheme]);

        // Assert
        Assert.Same(ResolveBrush(border, "AsvBackgroundSuccessBrush"), border.Background);
        Assert.Same(ResolveBrush(border, "AsvForegroundSuccessBrush"), border.BorderBrush);
    }

    [AvaloniaFact]
    public void NestedControls_DoNotLeakParentColorToUncoloredChildAndAllowChildOverride()
    {
        // Arrange
        var uncoloredChild = new TextBlock { Text = "Default" };
        var coloredChild = new TextBlock { Text = "Child" };
        var parent = new Border
        {
            Child = new StackPanel { Children = { uncoloredChild, coloredChild } },
        };
        using var scene = new UiTestScene(content: parent, themes: [UiTestScene.AvaloniaTheme]);
        var defaultForeground = uncoloredChild.Foreground;

        // Act
        AsvPalette.SetColor(parent, AsvColorKind.Error);
        AsvPalette.SetColor(coloredChild, AsvColorKind.Success);
        scene.Flush();

        // Assert
        Assert.Same(ResolveBrush(parent, "AsvBackgroundErrorBrush"), parent.Background);
        Assert.Same(defaultForeground, uncoloredChild.Foreground);
        Assert.Same(
            ResolveBrush(coloredChild, "AsvForegroundSuccessBrush"),
            coloredChild.Foreground
        );
    }

    [AvaloniaFact]
    public void PaletteColor_WithLocalControlStyle_AllowsLocalOverride()
    {
        // Arrange
        var customBackground = Brushes.Magenta;
        var tag = new Tag { Key = "k", Value = "v" };
        var container = new Panel { Children = { tag } };
        container.Styles.Add(
            new Style(x =>
                x.OfType<Tag>().PropertyEquals(AsvPalette.ColorProperty, AsvColorKind.Error)
            )
            {
                Setters = { new Setter(TemplatedControl.BackgroundProperty, customBackground) },
            }
        );
        using var scene = new UiTestScene(content: container, themes: [UiTestScene.AvaloniaTheme]);

        // Act
        AsvPalette.SetColor(tag, AsvColorKind.Error);
        scene.Flush();

        // Assert
        Assert.Same(customBackground, tag.Background);
        Assert.Same(ResolveBrush(tag, "AsvForegroundErrorBrush"), tag.Foreground);
    }

    [AvaloniaFact]
    public void PaletteColor_WhenThemeVariantChangesToDark_UpdatesBrushColor()
    {
        // Arrange
        var app =
            Application.Current
            ?? throw new InvalidOperationException("Avalonia application is not initialized.");
        var previousTheme = app.RequestedThemeVariant;

        try
        {
            var border = new Border();
            AsvPalette.SetColor(border, AsvColorKind.Error);
            using var scene = new UiTestScene(content: border, themes: [UiTestScene.AvaloniaTheme]);

            app.RequestedThemeVariant = ThemeVariant.Light;
            scene.Flush();
            var lightColor = (border.BorderBrush as SolidColorBrush)?.Color;

            // Act
            app.RequestedThemeVariant = ThemeVariant.Dark;
            scene.Flush();

            // Assert
            var darkBrush = Assert.IsType<SolidColorBrush>(border.BorderBrush);
            Assert.Equal(Color.Parse("#A21E24"), lightColor);
            Assert.Equal(Color.Parse("#cc5058"), darkBrush.Color);
        }
        finally
        {
            app.RequestedThemeVariant = previousTheme;
        }
    }

    private static IBrush ResolveBrush(StyledElement element, string resourceKey)
    {
        Assert.True(
            element.TryFindResource(resourceKey, element.ActualThemeVariant, out var value),
            $"Resource '{resourceKey}' was not found."
        );
        return Assert.IsAssignableFrom<IBrush>(value);
    }
}
