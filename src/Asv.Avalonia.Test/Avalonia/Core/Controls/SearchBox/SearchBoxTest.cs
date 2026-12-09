using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Input;
using Avalonia.Styling;
using Avalonia.VisualTree;
using Material.Icons.Avalonia;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Time.Testing;
using R3;
using Xunit;

namespace Asv.Avalonia.Test;

public class SearchBoxTest
{
    [AvaloniaFact]
    public void Constructor_WithoutClearButtonOption_ShowsClearButton()
    {
        // Arrange
        using var scene = new UiTestScene(themes: [UiTestScene.AvaloniaTheme]);
        using var model = new SearchBoxViewModel(
            "search",
            NullLoggerFactory.Instance,
            (_, _, _) => Task.CompletedTask
        );

        // Act
        var view = new SearchBoxView { DataContext = model };
        scene.Window.Content = view;
        scene.Flush();

        // Assert
        var button = view.FindControl<Button>("PART_ClearButton");
        Assert.NotNull(button);
        Assert.True(button.IsVisible);
    }

    [AvaloniaFact]
    public void ExistingConstructor_WithDefaultLiteral_KeepsClearButtonVisible()
    {
        // Arrange
        var loggerFactory = NullLoggerFactory.Instance;
        SearchDelegate callback = (_, _, _) => Task.CompletedTask;

        // Act
        using var model = new SearchBoxViewModel("search", loggerFactory, callback, default);

        // Assert
        Assert.True(model.ShowClearButton);
    }

    [AvaloniaTheory]
    [InlineData(null, false)]
    [InlineData("", false)]
    [InlineData("   ", true)]
    [InlineData("MAVLink", true)]
    public void ClearButton_OptedIn_AvailabilityFollowsText(string? text, bool enabled)
    {
        // Arrange
        using var scene = new Scene();

        // Act
        scene.Model.Text.ViewValue.Value = text;
        scene.Flush();

        // Assert
        Assert.True(scene.ClearButton.IsVisible);
        Assert.Equal(enabled, scene.ClearButton.IsEnabled);
        Assert.False(string.IsNullOrEmpty(AutomationProperties.GetName(scene.ClearButton)));
    }

    [AvaloniaFact]
    public void ClearButton_Click_ClearsOnceAndRestoresFocus()
    {
        // Arrange
        using var scene = new Scene();
        scene.Input.Text = "MAVLink";
        scene.Flush();
        scene.Queries.Clear();

        // Act
        scene.Click(scene.ClearButton);

        // Assert
        Assert.Equal(string.Empty, scene.Input.Text);
        Assert.Equal(string.Empty, scene.Model.Text.ViewValue.Value);
        Assert.Equal([string.Empty], scene.Queries);
        Assert.True(scene.Input.IsFocused);
        Assert.False(scene.ClearButton.IsEnabled);
    }

    [AvaloniaFact]
    public void Escape_WithoutClearButton_ClearsQuery()
    {
        // Arrange
        using var scene = new Scene(showClearButton: false);
        scene.Input.Text = "MAVLink";
        scene.Input.Focus();
        scene.Queries.Clear();

        // Act
        scene.Window.KeyPress(Key.Escape, RawInputModifiers.None, PhysicalKey.Escape, null);
        scene.Window.KeyRelease(Key.Escape, RawInputModifiers.None, PhysicalKey.Escape, null);
        scene.Flush();

        // Assert
        Assert.Equal(string.Empty, scene.Input.Text);
        Assert.Equal([string.Empty], scene.Queries);
        Assert.False(scene.ClearButton.IsVisible);
    }

    [AvaloniaFact]
    public void RefreshButton_WithClearButton_RepeatsQuery()
    {
        // Arrange
        using var scene = new Scene();
        scene.Input.Text = "MAVLink";
        scene.Queries.Clear();

        // Act
        scene.Click(scene.RefreshButton);

        // Assert
        Assert.Equal(["MAVLink"], scene.Queries);
        Assert.Equal("MAVLink", scene.Input.Text);
        Assert.True(scene.ClearButton.IsEnabled);
    }

    [AvaloniaFact]
    public async Task ClearButton_DuringSearch_RemainsClickableAndCancelsOldQuery()
    {
        // Arrange
        var completion = new TaskCompletionSource();
        CancellationToken runningToken = default;
        using var scene = new Scene(
            callback: (text, _, token) =>
            {
                if (!string.IsNullOrEmpty(text))
                {
                    runningToken = token;
                    return completion.Task;
                }

                return Task.CompletedTask;
            }
        );
        try
        {
            scene.Input.Text = "MAVLink";
            scene.Flush();
            var cancelWasVisible = scene.CancelButton.IsVisible;
            var refreshWasVisible = scene.RefreshButton.IsVisible;
            var progress = scene.View.GetVisualDescendants().OfType<ProgressBar>().Single();
            var progressRight = progress.TranslatePoint(
                new Point(progress.Bounds.Width, 0),
                scene.Window
            );
            var clearLeft = scene.ClearButton.TranslatePoint(default, scene.Window);
            // Act
            scene.Click(scene.ClearButton);

            // Assert
            Assert.True(cancelWasVisible);
            Assert.False(refreshWasVisible);
            Assert.NotNull(progressRight);
            Assert.NotNull(clearLeft);
            Assert.True(
                progressRight.Value.X <= clearLeft.Value.X,
                $"Progress right {progressRight.Value.X} exceeds clear left {clearLeft.Value.X}"
            );
            Assert.True(runningToken.IsCancellationRequested);
            Assert.Equal(string.Empty, scene.Input.Text);
            Assert.Equal(["MAVLink", string.Empty], scene.Queries);
        }
        finally
        {
            completion.TrySetResult();
            await completion.Task;
        }
    }

    [AvaloniaFact]
    public async Task CancelButton_WithClearButton_CancelsWithoutClearing()
    {
        // Arrange
        var completion = new TaskCompletionSource();
        CancellationToken runningToken = default;
        using var scene = new Scene(
            callback: (_, _, token) =>
            {
                runningToken = token;
                return completion.Task;
            }
        );
        try
        {
            scene.Input.Text = "MAVLink";
            scene.Flush();

            // Act
            scene.Click(scene.CancelButton);

            // Assert
            Assert.True(runningToken.IsCancellationRequested);
            Assert.Equal("MAVLink", scene.Input.Text);
            Assert.True(scene.RefreshButton.IsVisible);
            Assert.True(scene.ClearButton.IsEnabled);
        }
        finally
        {
            completion.TrySetResult();
            await completion.Task;
        }
    }

    [AvaloniaFact]
    public void DataContext_ReplaceAndRestore_UsesCurrentVisibilityAndText()
    {
        // Arrange
        using var scene = new Scene();
        scene.Input.Text = "old";
        using var replacement = new SearchBoxViewModel(
            "replacement",
            NullLoggerFactory.Instance,
            (_, _, _) => Task.CompletedTask,
            showClearButton: false
        );

        // Act
        scene.View.DataContext = replacement;
        scene.Model.Text.ViewValue.Value = "stale";
        scene.Flush();

        var replacementButtonVisible = scene.ClearButton.IsVisible;
        var replacementText = scene.Input.Text;

        scene.View.DataContext = scene.Model;
        scene.Flush();

        // Assert
        Assert.False(replacementButtonVisible);
        Assert.Equal(string.Empty, replacementText);
        Assert.True(scene.ClearButton.IsVisible);
        Assert.Equal("stale", scene.Input.Text);
    }

    [AvaloniaFact]
    public void IconSizes_WithSharedStyleOverrides_UseStyledDimensions()
    {
        // Arrange
        using var scene = new UiTestScene(themes: [UiTestScene.AvaloniaTheme]);
        using var model = new SearchBoxViewModel(
            "search",
            NullLoggerFactory.Instance,
            (_, _, _) => Task.CompletedTask,
            showClearButton: true
        );
        var view = new SearchBoxView
        {
            DataContext = model,
            VerticalAlignment = global::Avalonia.Layout.VerticalAlignment.Top,
        };
        view.Styles.Add(
            new Style(selector => selector.OfType<MaterialIcon>().Class("medium"))
            {
                Setters =
                {
                    new Setter(Control.WidthProperty, 28.0),
                    new Setter(Control.HeightProperty, 28.0),
                },
            }
        );
        view.Styles.Add(
            new Style(selector => selector.OfType<MaterialIcon>().Class("smallest"))
            {
                Setters =
                {
                    new Setter(Control.WidthProperty, 20.0),
                    new Setter(Control.HeightProperty, 20.0),
                },
            }
        );

        // Act
        scene.Window.Content = view;
        scene.Flush();

        // Assert
        var clearIcon = (MaterialIcon)view.FindControl<Button>("PART_ClearButton")!.Content!;
        Assert.Equal(20, clearIcon.Width);
        Assert.Equal(20, clearIcon.Height);
        var icons = view.GetVisualDescendants().OfType<MaterialIcon>().ToArray();
        Assert.NotEmpty(icons);
        Assert.All(
            icons.Where(icon => !ReferenceEquals(icon, clearIcon)),
            icon =>
            {
                Assert.Equal(28, icon.Width);
                Assert.Equal(28, icon.Height);
            }
        );
        Assert.True(view.FindControl<TextBox>("PART_SearchTextBox")!.Bounds.Height >= 28);
    }

    [AvaloniaTheory]
    [InlineData(false)]
    [InlineData(true)]
    public void ClearButton_WhenDisabled_UsesMutedThemeBrush(bool darkTheme)
    {
        // Arrange
        using var scene = new Scene();
        scene.Window.RequestedThemeVariant = darkTheme ? ThemeVariant.Dark : ThemeVariant.Light;
        scene.Input.Text = "MAVLink";
        scene.Flush();
        var icon = (MaterialIcon)scene.ClearButton.Content!;
        var enabledBrush = icon.Foreground;
        var refreshIcon = (MaterialIcon)scene.RefreshButton.Content!;

        // Act
        scene.Input.Text = string.Empty;
        scene.Flush();
        var disabledBrush = icon.Foreground;
        scene.Input.Text = "MAVLink";
        scene.Flush();

        // Assert
        Assert.NotNull(enabledBrush);
        Assert.NotSame(enabledBrush, disabledBrush);
        Assert.True(
            scene.ClearButton.TryFindResource(
                "ButtonForegroundDisabled",
                scene.Window.ActualThemeVariant,
                out var expectedDisabledBrush
            )
        );
        Assert.Same(expectedDisabledBrush, disabledBrush);
        Assert.Same(enabledBrush, icon.Foreground);
        Assert.True(icon.Width < refreshIcon.Width);
        Assert.True(icon.Height < refreshIcon.Height);
    }

    [AvaloniaFact]
    public void ClearButton_WithDebounce_DefersAndCoalescesEmptyQuery()
    {
        // Arrange
        var previousProvider = ObservableSystem.DefaultTimeProvider;
        var time = new FakeTimeProvider();
        var queries = new List<string?>();
        ObservableSystem.DefaultTimeProvider = time;
        try
        {
            using var scene = new UiTestScene(themes: [UiTestScene.AvaloniaTheme]);
            using var model = new SearchBoxViewModel(
                "search",
                NullLoggerFactory.Instance,
                (text, _, _) =>
                {
                    queries.Add(text);
                    return Task.CompletedTask;
                },
                showClearButton: true,
                throttleTime: TimeSpan.FromMilliseconds(250)
            );
            var view = new SearchBoxView { DataContext = model };
            scene.Window.Content = view;
            scene.Flush();
            var input = view.FindControl<TextBox>("PART_SearchTextBox")!;
            var clear = view.FindControl<Button>("PART_ClearButton")!;

            // Act
            input.Text = "MAVLink";
            clear.Command!.Execute(null);
            scene.Flush();
            var immediateText = input.Text;
            var immediateQueries = queries.ToArray();
            time.Advance(TimeSpan.FromMilliseconds(249));
            scene.Flush();
            var queriesBeforeDeadline = queries.ToArray();
            time.Advance(TimeSpan.FromMilliseconds(1));
            scene.Flush();
            var queriesAtDeadline = queries.ToArray();
            time.Advance(TimeSpan.FromMilliseconds(250));
            scene.Flush();

            // Assert
            Assert.Equal(string.Empty, immediateText);
            Assert.Empty(immediateQueries);
            Assert.Empty(queriesBeforeDeadline);
            Assert.Equal([string.Empty], queriesAtDeadline);
            Assert.Equal([string.Empty], queries);
        }
        finally
        {
            ObservableSystem.DefaultTimeProvider = previousProvider;
        }
    }

    [AvaloniaTheory]
    [InlineData(false)]
    [InlineData(true)]
    public void DeferredSelection_WhenFocusLifetimeEnds_SkipsSelectionAndWorksAfterRefocus(
        bool detach
    )
    {
        // Arrange
        var previousProvider = ObservableSystem.DefaultFrameProvider;
        var frames = new FakeFrameProvider();
        ObservableSystem.DefaultFrameProvider = frames;
        try
        {
            using var scene = new Scene();
            scene.Input.Text = "MAVLink";
            scene.RefreshButton.Focus();
            frames.Advance();
            scene.Input.SelectionStart = 0;
            scene.Input.SelectionEnd = 0;

            // Act
            scene.Input.Focus();
            if (detach)
            {
                scene.Window.Content = null;
            }
            else
            {
                scene.RefreshButton.Focus();
            }
            frames.Advance();
            var selectionAfterLeaving = scene.Input.SelectedText;
            scene.Window.Content = scene.View;
            scene.Flush();
            scene.Input.Focus();
            frames.Advance();

            // Assert
            Assert.True(string.IsNullOrEmpty(selectionAfterLeaving));
            Assert.Equal("MAVLink", scene.Input.SelectedText);
            Assert.Equal("MAVLink", scene.Input.Text);
        }
        finally
        {
            ObservableSystem.DefaultFrameProvider = previousProvider;
        }
    }

    [AvaloniaFact]
    public void DeferredSelection_WithStableFocus_SelectsOnlyOnce()
    {
        // Arrange
        var previousProvider = ObservableSystem.DefaultFrameProvider;
        var frames = new FakeFrameProvider();
        ObservableSystem.DefaultFrameProvider = frames;
        try
        {
            using var scene = new Scene();
            scene.Input.Text = "MAVLink";
            scene.RefreshButton.Focus();
            frames.Advance();
            scene.Input.SelectionStart = 0;
            scene.Input.SelectionEnd = 0;

            // Act
            scene.Input.Focus();
            var selectionBeforeFrame = scene.Input.SelectedText;
            frames.Advance();
            var selectionAfterFrame = scene.Input.SelectedText;
            scene.Input.SelectionStart = 0;
            scene.Input.SelectionEnd = 0;
            frames.Advance();

            // Assert
            Assert.True(string.IsNullOrEmpty(selectionBeforeFrame));
            Assert.Equal("MAVLink", selectionAfterFrame);
            Assert.True(string.IsNullOrEmpty(scene.Input.SelectedText));
        }
        finally
        {
            ObservableSystem.DefaultFrameProvider = previousProvider;
        }
    }

    private sealed class Scene : UiTestScene
    {
        public Scene(bool showClearButton = true, SearchDelegate? callback = null)
            : base(themes: [AvaloniaTheme])
        {
            Model = Track(
                new SearchBoxViewModel(
                    "search",
                    NullLoggerFactory.Instance,
                    (text, progress, cancel) =>
                    {
                        Queries.Add(text);
                        return callback?.Invoke(text, progress, cancel) ?? Task.CompletedTask;
                    },
                    showClearButton: showClearButton
                )
            );
            View = new SearchBoxView { DataContext = Model };
            Window.Content = View;
            Flush();
            Input = View.FindControl<TextBox>("PART_SearchTextBox")!;
            ClearButton = View.FindControl<Button>("PART_ClearButton")!;
            RefreshButton = View.FindControl<Button>("PART_RefreshButton")!;
            CancelButton = View.FindControl<Button>("PART_CancelButton")!;
        }

        public List<string?> Queries { get; } = [];
        public SearchBoxViewModel Model { get; }
        public SearchBoxView View { get; }
        public TextBox Input { get; }
        public Button ClearButton { get; }
        public Button RefreshButton { get; }
        public Button CancelButton { get; }

        public void Click(Button button)
        {
            Flush();
            var point = Assert.IsType<Point>(
                button.TranslatePoint(
                    new Point(button.Bounds.Width / 2, button.Bounds.Height / 2),
                    Window
                )
            );
            Window.MouseDown(point, MouseButton.Left);
            Window.MouseUp(point, MouseButton.Left);
            Flush();
        }
    }
}
