using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Documents;
using Avalonia.Headless.XUnit;
using Avalonia.Media;
using Material.Icons;
using Material.Icons.Avalonia;
using Xunit;

namespace Asv.Avalonia.Test;

public class MarkdownViewerTest
{
    [AvaloniaFact]
    public void Text_WithBoldSpan_RendersBoldRun()
    {
        // Arrange
        const string markdown = "Normal **bold** normal";

        // Act
        var runs = GetParagraphRuns(markdown);

        // Assert
        Assert.Collection(
            runs,
            run =>
            {
                Assert.Equal("Normal ", run.Text);
                Assert.NotEqual(FontWeight.Bold, run.FontWeight);
            },
            run =>
            {
                Assert.Equal("bold", run.Text);
                Assert.Equal(FontWeight.Bold, run.FontWeight);
            },
            run =>
            {
                Assert.Equal(" normal", run.Text);
                Assert.NotEqual(FontWeight.Bold, run.FontWeight);
            }
        );
    }

    [AvaloniaFact]
    public void Text_WithBoldSpanInsideColorToken_RendersBoldRun()
    {
        // Arrange
        const string markdown = "[color=Warning;]normal **bold**[/color]";

        // Act
        var runs = GetParagraphRuns(markdown);

        // Assert
        Assert.Collection(
            runs,
            run =>
            {
                Assert.Equal("normal ", run.Text);
                Assert.NotEqual(FontWeight.Bold, run.FontWeight);
            },
            run =>
            {
                Assert.Equal("bold", run.Text);
                Assert.Equal(FontWeight.Bold, run.FontWeight);
            }
        );
    }

    [AvaloniaFact]
    public void Text_WithEscapedBoldMarkers_RendersLiteralMarkers()
    {
        // Arrange
        const string markdown = @"\**not bold\**";

        // Act
        var runs = GetParagraphRuns(markdown);

        // Assert
        var run = Assert.Single(runs);
        Assert.Equal("**not bold**", run.Text);
        Assert.NotEqual(FontWeight.Bold, run.FontWeight);
    }

    [AvaloniaTheory]
    [InlineData(false)]
    [InlineData(true)]
    public void Text_WithIconColorAndAnimationToken_AppliesPalettePropertiesAndStartsAnimation(
        bool setTextBeforeAttach
    )
    {
        // Arrange
        const string markdown = "[icon=AlertCircle;color=Error;animation=Blink;] Alert";
        var viewer = setTextBeforeAttach
            ? new MarkdownViewer { Text = markdown }
            : new MarkdownViewer();
        using var scene = new UiTestScene(
            content: viewer,
            themes: [UiTestScene.AvaloniaTheme],
            show: false
        );

        // Act
        scene.Show();
        if (!setTextBeforeAttach)
        {
            viewer.Text = markdown;
        }

        scene.Flush();

        // Assert
        var root = Assert.IsType<StackPanel>(viewer.Content);
        var block = Assert.IsType<SelectableTextBlock>(Assert.Single(root.Children));
        Assert.NotNull(block.Inlines);
        var iconContainer = Assert.Single(block.Inlines.OfType<InlineUIContainer>());
        var icon = Assert.IsType<MaterialIcon>(iconContainer.Child);
        Assert.True(
            viewer.TryFindResource(
                "AsvForegroundErrorBrush",
                viewer.ActualThemeVariant,
                out var expectedBrush
            )
        );
        Assert.Equal(MaterialIconKind.AlertCircle, icon.Kind);
        Assert.Equal(AsvColorKind.Error, AsvPalette.GetColor(icon));
        Assert.Same(expectedBrush, icon.Foreground);
        Assert.Equal(AsvAnimationKind.Blink, AsvPalette.GetAnimation(icon));
        Assert.True(icon.IsAnimating(Visual.OpacityProperty));
    }

    [AvaloniaFact]
    public void Text_WithColorToken_AppliesThemeForegroundBrush()
    {
        // Arrange
        var viewer = new MarkdownViewer();
        using var scene = new UiTestScene(content: viewer, themes: [UiTestScene.AvaloniaTheme]);

        // Act
        viewer.Text = "[color=Error;]Failure[/color]";
        scene.Flush();

        // Assert
        var root = Assert.IsType<StackPanel>(viewer.Content);
        var block = Assert.IsType<SelectableTextBlock>(Assert.Single(root.Children));
        Assert.NotNull(block.Inlines);
        var run = Assert.Single(block.Inlines.OfType<Run>());
        Assert.True(
            viewer.TryFindResource(
                "AsvForegroundErrorBrush",
                viewer.ActualThemeVariant,
                out var expectedBrush
            )
        );
        Assert.Equal("Failure", run.Text);
        Assert.Same(expectedBrush, run.Foreground);
    }

    [AvaloniaTheory]
    [InlineData("[color=Error|Warning;]invalid[/color]")]
    [InlineData("[color=1;]numeric[/color]")]
    [InlineData("[color=Unknown, Error;]comma[/color]")]
    [InlineData("[icon=1;]")]
    [InlineData("[icon=AlertCircle, Close;]")]
    public void Text_WithInvalidToken_IsRejectedAsLiteralText(string markdown)
    {
        // Arrange
        var viewer = new MarkdownViewer();

        // Act
        viewer.Text = markdown;

        // Assert
        var root = Assert.IsType<StackPanel>(viewer.Content);
        var block = Assert.IsType<SelectableTextBlock>(Assert.Single(root.Children));
        Assert.NotNull(block.Inlines);
        var combined = string.Concat(block.Inlines.OfType<Run>().Select(static r => r.Text));
        Assert.Equal(markdown, combined);
    }

    private static IReadOnlyList<Run> GetParagraphRuns(string markdown)
    {
        var viewer = new MarkdownViewer { Text = markdown };
        var root = Assert.IsType<StackPanel>(viewer.Content);
        var block = Assert.IsType<SelectableTextBlock>(Assert.Single(root.Children));
        return block.Inlines?.OfType<Run>().ToArray() ?? [];
    }
}
