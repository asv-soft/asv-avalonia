using Avalonia.Controls;
using Avalonia.Headless.XUnit;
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
        var element = new Border();

        // Act
        AsvPalette.SetColor(element, color);

        // Assert
        Assert.Contains(expectedClass, element.Classes);
    }

    [AvaloniaFact]
    public void SetColor_ChangedColor_ReplacesPreviousClass()
    {
        // Arrange
        var element = new Border();
        AsvPalette.SetColor(element, AsvColorKind.Error);

        // Act
        AsvPalette.SetColor(element, AsvColorKind.Info12);

        // Assert
        Assert.DoesNotContain("error", element.Classes);
        Assert.Contains("info12", element.Classes);
    }

    [AvaloniaTheory]
    [InlineData(AsvColorKind.None)]
    [InlineData((AsvColorKind)999)]
    public void SetColor_NoneOrUndefined_RemovesPreviousClass(AsvColorKind nextColor)
    {
        // Arrange
        var element = new Border();
        AsvPalette.SetColor(element, AsvColorKind.Warning);

        // Act
        AsvPalette.SetColor(element, nextColor);

        // Assert
        Assert.DoesNotContain("warning", element.Classes);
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
        var element = new Border();

        // Act
        AsvPalette.SetAnimation(element, animation);

        // Assert
        Assert.Contains(expectedClass, element.Classes);
    }

    [AvaloniaFact]
    public void SetAnimation_ChangedAnimation_ReplacesPreviousClassWithoutAffectingColor()
    {
        // Arrange
        var element = new Border();
        AsvPalette.SetColor(element, AsvColorKind.Error);
        AsvPalette.SetAnimation(element, AsvAnimationKind.Blink);

        // Act
        AsvPalette.SetAnimation(element, AsvAnimationKind.BlinkOnce);

        // Assert
        Assert.Contains("error", element.Classes);
        Assert.DoesNotContain("blink", element.Classes);
        Assert.Contains("blinkonce", element.Classes);
    }

    [AvaloniaTheory]
    [InlineData(AsvAnimationKind.None)]
    [InlineData((AsvAnimationKind)999)]
    public void SetAnimation_NoneOrUndefined_RemovesPreviousClassWithoutAffectingColor(
        AsvAnimationKind nextAnimation
    )
    {
        // Arrange
        var element = new Border();
        AsvPalette.SetColor(element, AsvColorKind.Error);
        AsvPalette.SetAnimation(element, AsvAnimationKind.Blink);

        // Act
        AsvPalette.SetAnimation(element, nextAnimation);

        // Assert
        Assert.Contains("error", element.Classes);
        Assert.DoesNotContain("blink", element.Classes);
    }
}
