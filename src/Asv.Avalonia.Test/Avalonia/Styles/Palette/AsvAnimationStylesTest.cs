using Avalonia;
using Avalonia.Animation;
using Avalonia.Controls;
using Avalonia.Controls.Shapes;
using Avalonia.Headless.XUnit;
using Avalonia.Styling;
using Material.Icons.Avalonia;
using Xunit;
using Path = Avalonia.Controls.Shapes.Path;

namespace Asv.Avalonia.Test;

public class AsvAnimationStylesTest
{
    public static TheoryData<AsvAnimationKind> AllAnimations
    {
        get
        {
            var data = new TheoryData<AsvAnimationKind>();
            foreach (var animation in Enum.GetValues<AsvAnimationKind>())
            {
                if (animation != AsvAnimationKind.None)
                {
                    data.Add(animation);
                }
            }

            return data;
        }
    }

    [AvaloniaTheory]
    [MemberData(nameof(AllAnimations))]
    public void AnimationStyles_HaveSingleRuleForEachAnimationWithoutForwardFill(
        AsvAnimationKind animation
    )
    {
        // Arrange
        var host = new Panel();
        using var scene = new UiTestScene(content: host, themes: [UiTestScene.AvaloniaTheme]);
        var expectedToken =
            $"[(AsvPalette.Animation)={animation}]:not(.{AsvPalette.CustomAnimationClass})";

        // Act
        var matchingStyles = (Application.Current?.Styles ?? Enumerable.Empty<IStyle>())
            .SelectMany(FlattenStyles)
            .OfType<Style>()
            .Where(s =>
                s.Selector?.ToString().Contains(expectedToken, StringComparison.Ordinal) == true
            )
            .ToArray();

        // Assert
        var style = Assert.Single(matchingStyles);
        Assert.NotEmpty(style.Animations);
        Assert.All(
            style.Animations.OfType<Animation>(),
            anim => Assert.Equal(FillMode.None, anim.FillMode)
        );
    }

    [AvaloniaFact]
    public void AnimationStyles_OnSupportedPaletteControls_ActivatesAnimation()
    {
        // Arrange
        Control[] controls =
        [
            new MaterialIcon(),
            new Tag { Key = "k", Value = "v" },
            new RttBox(),
            new Ellipse { Width = 10, Height = 10 },
            new Path(),
            new Border(),
            new TextBlock { Text = "Text" },
            new SelectableTextBlock { Text = "Selectable" },
            new Button { Content = "Click" },
            new ProgressBar(),
        ];
        var panel = new StackPanel();
        foreach (var control in controls)
        {
            panel.Children.Add(control);
        }

        using var scene = new UiTestScene(content: panel, themes: [UiTestScene.AvaloniaTheme]);

        // Act
        foreach (var control in controls)
        {
            AsvPalette.SetAnimation(control, AsvAnimationKind.Blink);
        }

        scene.Flush();

        // Assert
        Assert.All(controls, control => Assert.True(control.IsAnimating(Visual.OpacityProperty)));
    }

    [AvaloniaFact]
    public void AnimationStyles_WithCustomAnimationClass_SkipsAndResumesOnToggle()
    {
        // Arrange
        var control = new TextBlock { Text = "Custom" };
        control.Classes.Add(AsvPalette.CustomAnimationClass);
        using var scene = new UiTestScene(content: control, themes: [UiTestScene.AvaloniaTheme]);

        // Act
        AsvPalette.SetAnimation(control, AsvAnimationKind.Blink);
        scene.Flush();
        var animatingWhileOptedOut = control.IsAnimating(Visual.OpacityProperty);

        control.Classes.Remove(AsvPalette.CustomAnimationClass);
        scene.Flush();
        var animatingAfterOptIn = control.IsAnimating(Visual.OpacityProperty);

        control.Classes.Add(AsvPalette.CustomAnimationClass);
        scene.Flush();
        var animatingAfterOptOutAgain = control.IsAnimating(Visual.OpacityProperty);

        // Assert
        Assert.False(animatingWhileOptedOut);
        Assert.True(animatingAfterOptIn);
        Assert.False(animatingAfterOptOutAgain);
    }

    [AvaloniaFact]
    public void AnimationStyles_WhenFadeoutCancelled_RestoresOpacityWithoutLocalValueLeak()
    {
        // Arrange
        var textBlock = new TextBlock { Text = "Updated" };
        using var scene = new UiTestScene(content: textBlock, themes: [UiTestScene.AvaloniaTheme]);

        // Act
        AsvPalette.SetAnimation(textBlock, AsvAnimationKind.Fadeout);
        scene.Flush();
        AsvPalette.SetAnimation(textBlock, AsvAnimationKind.None);
        scene.Flush();

        // Assert
        Assert.Equal(1.0, textBlock.Opacity);
        Assert.False(textBlock.IsSet(Visual.OpacityProperty));
    }

    private static IEnumerable<IStyle> FlattenStyles(IStyle style)
    {
        yield return style;
        foreach (var child in style.Children)
        {
            foreach (var nested in FlattenStyles(child))
            {
                yield return nested;
            }
        }
    }
}
