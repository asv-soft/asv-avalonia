using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless.XUnit;
using Material.Icons;
using Material.Icons.Avalonia;
using Xunit;

namespace Asv.Avalonia.Test;

public class AsvPaletteTest
{
    [AvaloniaTheory]
    [InlineData(AsvColorKind.Error, "error")]
    [InlineData(AsvColorKind.Info12, "info12")]
    public void SetColor_ValidColor_AddsLowercaseClass(AsvColorKind color, string expectedClass)
    {
        // Arrange
        var icon = new MaterialIcon { Kind = MaterialIconKind.CheckCircle };

        // Act
        AsvPalette.SetColor(icon, color);

        // Assert
        Assert.Contains(expectedClass, icon.Classes);
    }

    [AvaloniaFact]
    public void SetColor_ChangedColor_ReplacesPreviousClass()
    {
        // Arrange
        var icon = new MaterialIcon { Kind = MaterialIconKind.CheckCircle };
        AsvPalette.SetColor(icon, AsvColorKind.Error);

        // Act
        AsvPalette.SetColor(icon, AsvColorKind.Info12);

        // Assert
        Assert.DoesNotContain("error", icon.Classes);
        Assert.Contains("info12", icon.Classes);
    }

    [AvaloniaTheory]
    [InlineData(AsvColorKind.None)]
    [InlineData((AsvColorKind)999)]
    public void SetColor_NoneOrUndefined_RemovesPreviousClass(AsvColorKind nextColor)
    {
        // Arrange
        var icon = new MaterialIcon { Kind = MaterialIconKind.CheckCircle };
        AsvPalette.SetColor(icon, AsvColorKind.Warning);

        // Act
        AsvPalette.SetColor(icon, nextColor);

        // Assert
        Assert.DoesNotContain("warning", icon.Classes);
    }

    [AvaloniaTheory]
    [InlineData(AsvColorKind.Error, "AsvForegroundErrorBrush")]
    [InlineData(AsvColorKind.Info12, "AsvForegroundInfo12Brush")]
    public void SetColor_OnMaterialIconWithTheme_AppliesThemeForegroundBrush(
        AsvColorKind color,
        string expectedResourceKey
    )
    {
        // Arrange
        var icon = new MaterialIcon { Kind = MaterialIconKind.CheckCircle };
        using var scene = new UiTestScene(content: icon, themes: [UiTestScene.AvaloniaTheme]);

        // Act
        AsvPalette.SetColor(icon, color);
        scene.Flush();

        // Assert
        Assert.True(
            icon.TryFindResource(expectedResourceKey, icon.ActualThemeVariant, out var expected)
        );
        Assert.Same(expected, icon.Foreground);
    }

    [AvaloniaFact]
    public void SetColor_ClearedToNoneOnMaterialIconWithTheme_RestoresDefaultForeground()
    {
        // Arrange
        var icon = new MaterialIcon { Kind = MaterialIconKind.CheckCircle };
        using var scene = new UiTestScene(content: icon, themes: [UiTestScene.AvaloniaTheme]);
        var defaultForeground = icon.Foreground;
        AsvPalette.SetColor(icon, AsvColorKind.Error);
        scene.Flush();

        // Act
        AsvPalette.SetColor(icon, AsvColorKind.None);
        scene.Flush();

        // Assert
        Assert.Same(defaultForeground, icon.Foreground);
    }

    [AvaloniaTheory]
    [InlineData(AsvAnimationKind.Blink, "blink")]
    [InlineData(AsvAnimationKind.BlinkOnce, "blinkonce")]
    public void SetAnimation_ValidAnimation_AddsLowercaseClass(
        AsvAnimationKind animation,
        string expectedClass
    )
    {
        // Arrange
        var icon = new MaterialIcon { Kind = MaterialIconKind.CheckCircle };

        // Act
        AsvPalette.SetAnimation(icon, animation);

        // Assert
        Assert.Contains(expectedClass, icon.Classes);
    }

    [AvaloniaFact]
    public void SetAnimation_ChangedAnimation_ReplacesPreviousClassWithoutAffectingColor()
    {
        // Arrange
        var icon = new MaterialIcon { Kind = MaterialIconKind.CheckCircle };
        AsvPalette.SetColor(icon, AsvColorKind.Error);
        AsvPalette.SetAnimation(icon, AsvAnimationKind.Blink);

        // Act
        AsvPalette.SetAnimation(icon, AsvAnimationKind.BlinkOnce);

        // Assert
        Assert.Contains("error", icon.Classes);
        Assert.DoesNotContain("blink", icon.Classes);
        Assert.Contains("blinkonce", icon.Classes);
    }

    [AvaloniaTheory]
    [InlineData(AsvAnimationKind.None)]
    [InlineData((AsvAnimationKind)999)]
    public void SetAnimation_NoneOrUndefined_RemovesPreviousClassWithoutAffectingColor(
        AsvAnimationKind nextAnimation
    )
    {
        // Arrange
        var icon = new MaterialIcon { Kind = MaterialIconKind.CheckCircle };
        AsvPalette.SetColor(icon, AsvColorKind.Error);
        AsvPalette.SetAnimation(icon, AsvAnimationKind.Blink);

        // Act
        AsvPalette.SetAnimation(icon, nextAnimation);

        // Assert
        Assert.Contains("error", icon.Classes);
        Assert.DoesNotContain("blink", icon.Classes);
    }

    [AvaloniaFact]
    public void SetAnimation_OnMaterialIconWithTheme_StartsOpacityAnimation()
    {
        // Arrange
        var icon = new MaterialIcon { Kind = MaterialIconKind.CheckCircle };
        using var scene = new UiTestScene(content: icon, themes: [UiTestScene.AvaloniaTheme]);

        // Act
        AsvPalette.SetAnimation(icon, AsvAnimationKind.Blink);
        scene.Flush();

        // Assert
        Assert.True(icon.IsAnimating(Visual.OpacityProperty));
    }

    [AvaloniaFact]
    public void SetAnimation_ClearedToNoneOnMaterialIconWithTheme_StopsOpacityAnimation()
    {
        // Arrange
        var icon = new MaterialIcon { Kind = MaterialIconKind.CheckCircle };
        using var scene = new UiTestScene(content: icon, themes: [UiTestScene.AvaloniaTheme]);
        AsvPalette.SetAnimation(icon, AsvAnimationKind.Blink);
        scene.Flush();

        // Act
        AsvPalette.SetAnimation(icon, AsvAnimationKind.None);
        scene.Flush();

        // Assert
        Assert.False(icon.IsAnimating(Visual.OpacityProperty));
    }

    [AvaloniaTheory]
    [InlineData(AsvSizeKind.Smallest, "smallest")]
    [InlineData(AsvSizeKind.Big, "big")]
    public void SetSize_ValidSize_AddsLowercaseClass(AsvSizeKind size, string expectedClass)
    {
        // Arrange
        var icon = new MaterialIcon { Kind = MaterialIconKind.CheckCircle };

        // Act
        AsvPalette.SetSize(icon, size);

        // Assert
        Assert.Contains(expectedClass, icon.Classes);
    }

    [AvaloniaFact]
    public void SetSize_ChangedSize_ReplacesPreviousClassWithoutAffectingColorOrAnimation()
    {
        // Arrange
        var icon = new MaterialIcon { Kind = MaterialIconKind.CheckCircle };
        AsvPalette.SetColor(icon, AsvColorKind.Error);
        AsvPalette.SetAnimation(icon, AsvAnimationKind.Blink);
        AsvPalette.SetSize(icon, AsvSizeKind.Small);

        // Act
        AsvPalette.SetSize(icon, AsvSizeKind.Big);

        // Assert
        Assert.Contains("error", icon.Classes);
        Assert.Contains("blink", icon.Classes);
        Assert.DoesNotContain("small", icon.Classes);
        Assert.Contains("big", icon.Classes);
    }

    [AvaloniaTheory]
    [InlineData(AsvSizeKind.None)]
    [InlineData((AsvSizeKind)999)]
    public void SetSize_NoneOrUndefined_RemovesPreviousClassWithoutAffectingColorOrAnimation(
        AsvSizeKind nextSize
    )
    {
        // Arrange
        var icon = new MaterialIcon { Kind = MaterialIconKind.CheckCircle };
        AsvPalette.SetColor(icon, AsvColorKind.Error);
        AsvPalette.SetAnimation(icon, AsvAnimationKind.Blink);
        AsvPalette.SetSize(icon, AsvSizeKind.Medium);

        // Act
        AsvPalette.SetSize(icon, nextSize);

        // Assert
        Assert.Contains("error", icon.Classes);
        Assert.Contains("blink", icon.Classes);
        Assert.DoesNotContain("medium", icon.Classes);
    }

    [AvaloniaTheory]
    [InlineData(AsvSizeKind.Smallest, 16)]
    [InlineData(AsvSizeKind.Small, 18)]
    [InlineData(AsvSizeKind.Medium, 20)]
    [InlineData(AsvSizeKind.Big, 30)]
    public void SetSize_OnMaterialIconWithTheme_AppliesExpectedDimensions(
        AsvSizeKind size,
        double expectedSize
    )
    {
        // Arrange
        var icon = new MaterialIcon { Kind = MaterialIconKind.CheckCircle };
        using var scene = new UiTestScene(content: icon, themes: [UiTestScene.AvaloniaTheme]);

        // Act
        AsvPalette.SetSize(icon, size);
        scene.Flush();

        // Assert
        Assert.Equal(expectedSize, icon.Width);
        Assert.Equal(expectedSize, icon.Height);
    }

    [AvaloniaFact]
    public void SetSize_ClearedToNoneOnMaterialIconWithTheme_RestoresDefaultDimensions()
    {
        // Arrange
        var icon = new MaterialIcon { Kind = MaterialIconKind.CheckCircle };
        using var scene = new UiTestScene(content: icon, themes: [UiTestScene.AvaloniaTheme]);
        var defaultWidth = icon.Width;
        var defaultHeight = icon.Height;
        AsvPalette.SetSize(icon, AsvSizeKind.Big);
        scene.Flush();

        // Act
        AsvPalette.SetSize(icon, AsvSizeKind.None);
        scene.Flush();

        // Assert
        Assert.Equal(defaultWidth, icon.Width);
        Assert.Equal(defaultHeight, icon.Height);
    }
}
