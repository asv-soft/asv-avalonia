using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Input;
using Avalonia.Threading;
using R3;
using Xunit;

namespace Asv.Avalonia.Test;

public class PropertyUnitViewTest
{
    [AvaloniaFact]
    public void Focus_OnAnotherControl_ShowsFormattedDisplay()
    {
        // Arrange
        using var scene = new Scene();

        // Act
        scene.After.Focus();

        // Assert
        Assert.False(scene.Property.IsInEditMode);
        Assert.Equal("1234.57", scene.Display.Text);
        Assert.True(scene.Display.IsVisible);
        Assert.Equal(0, scene.Editor.Opacity);
    }

    [AvaloniaFact]
    public void GotFocus_ViaTab_ShowsUnroundedEditableText()
    {
        // Arrange
        using var scene = new Scene();

        // Act
        scene.Press(Key.Tab, PhysicalKey.Tab);

        // Assert
        Assert.True(scene.Editor.IsFocused);
        Assert.True(scene.Property.IsInEditMode);
        Assert.Equal("1234.567", scene.Editor.Text);
        Assert.False(scene.Display.IsVisible);
        Assert.Equal(1, scene.Editor.Opacity);
        Assert.True(scene.Property.IsSync);
    }

    [AvaloniaFact]
    public void GotFocus_ViaPointer_ShowsUnroundedEditableText()
    {
        // Arrange
        using var scene = new Scene();
        var point = Assert.IsType<Point>(
            scene.Editor.TranslatePoint(new Point(20, 10), scene.Window)
        );

        // Act
        scene.Window.MouseDown(point, MouseButton.Left);
        scene.Window.MouseUp(point, MouseButton.Left);

        // Assert
        Assert.True(scene.Property.IsInEditMode);
        Assert.Equal("1234.567", scene.Editor.Text);
        Assert.False(scene.Display.IsVisible);
    }

    [AvaloniaFact]
    public void Enter_WithValidDraft_AppliesFullPrecisionAndFormatsDisplay()
    {
        // Arrange
        using var scene = new Scene();
        scene.Editor.Focus();
        scene.Editor.Text = "9876.54321";

        // Act
        scene.Press(Key.Enter, PhysicalKey.Enter);

        // Assert
        Assert.Equal(9876.54321, scene.Model.Value);
        Assert.False(scene.Property.IsInEditMode);
        Assert.Equal("9876.54", scene.Display.Text);
        Assert.True(scene.Display.IsVisible);
    }

    [AvaloniaFact]
    public void LostFocus_WithValidDraft_AppliesFullPrecisionAndFormatsDisplay()
    {
        // Arrange
        using var scene = new Scene();
        scene.Editor.Focus();
        scene.Editor.Text = "9876.54321";

        // Act
        scene.After.Focus();

        // Assert
        Assert.Equal(9876.54321, scene.Model.Value);
        Assert.False(scene.Property.IsInEditMode);
        Assert.Equal("9876.54", scene.Display.Text);
        Assert.True(scene.Display.IsVisible);
    }

    [AvaloniaFact]
    public void Escape_WithPendingChanges_RestoresOriginalValueAndDisplay()
    {
        // Arrange
        using var scene = new Scene();
        scene.Editor.Focus();
        scene.Editor.Text = "9876.54321";

        // Act
        scene.Press(Key.Escape, PhysicalKey.Escape);

        // Assert
        Assert.Equal(1234.567, scene.Model.Value);
        Assert.Equal("1234.567", scene.Editor.Text);
        Assert.Equal("1234.57", scene.Display.Text);
        Assert.True(scene.Display.IsVisible);
    }

    [AvaloniaFact]
    public void LostFocus_WithInvalidDraft_KeepsDraftVisibleForCorrection()
    {
        // Arrange
        using var scene = new Scene();
        scene.Editor.Focus();
        scene.Editor.Text = "invalid";

        // Act
        scene.After.Focus();

        // Assert
        Assert.Equal(1234.567, scene.Model.Value);
        Assert.True(scene.Property.HasValidationErrors);
        Assert.True(scene.Property.IsInEditMode);
        Assert.Equal("invalid", scene.Editor.Text);
        Assert.Equal(1, scene.Editor.Opacity);
        Assert.False(scene.Display.IsVisible);
    }

    [AvaloniaFact]
    public void TextInput_AfterEnter_ReentersEditingWithoutLosingFocus()
    {
        // Arrange
        using var scene = new Scene();
        scene.Editor.Focus();
        scene.Press(Key.Enter, PhysicalKey.Enter);
        scene.Editor.SelectAll();

        // Act
        scene.Window.KeyTextInput("2.345678");

        // Assert
        Assert.True(scene.Editor.IsFocused);
        Assert.True(scene.Property.IsInEditMode);
        Assert.Equal("2.345678", scene.Editor.Text);
        Assert.False(scene.Display.IsVisible);
    }

    [AvaloniaFact]
    public void Enter_AfterResumingEditing_AppliesNewValueAndFormatsDisplay()
    {
        // Arrange
        using var scene = new Scene();
        scene.Editor.Focus();
        scene.Press(Key.Enter, PhysicalKey.Enter);
        scene.Editor.SelectAll();
        scene.Window.KeyTextInput("2.345678");

        // Act
        scene.Press(Key.Enter, PhysicalKey.Enter);

        // Assert
        Assert.Equal(2.345678, scene.Model.Value);
        Assert.Equal("2.35", scene.Display.Text);
    }

    private sealed class Scene : UiTestScene
    {
        public ReactiveProperty<double> Model { get; }
        public PropertyUnitReactive Property { get; }
        public TextBox Editor { get; }
        public TextBlock Display =>
            Assert.IsType<TextBlock>(View.FindControl<TextBlock>("PART_DisplayText"));
        public Button After { get; } = new() { Content = "After" };
        private PropertyUnitView View { get; }

        public Scene()
            : base(width: 500, height: 200, themes: [AvaloniaTheme], show: false)
        {
            var unit = Track(DistanceUnitTestSetup.CreateUnit());
            Model = Track(new ReactiveProperty<double>(1234.567));
            Property = Track(new PropertyUnitReactive("distance", unit, Model, format: "F2"));
            View = new PropertyUnitView { DataContext = Property };
            var before = new Button { Content = "Before" };
            Window.Content = new StackPanel { Children = { before, View, After } };
            Show();
            before.Focus();
            Dispatcher.UIThread.RunJobs();
            Editor = Assert.IsType<TextBox>(View.FindControl<TextBox>("PART_TextBox"));
        }

        public void Press(Key key, PhysicalKey physicalKey) => PressKey(key, physicalKey);
    }
}
