using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Controls.Templates;
using Avalonia.Data;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Input;
using Avalonia.VisualTree;
using R3;
using Xunit;

namespace Asv.Avalonia.Test;

public sealed class DatePickerForDateOnlyTest
{
    private static readonly DateOnly Original = new(2026, 4, 14);
    private static readonly DateOnly LeapDay = new(2024, 2, 29);

    [AvaloniaFact]
    public void Enter_WithFullDate_UpdatesBoundValueOnlyOnConfirmation()
    {
        // Arrange
        using var scene = new Scene();

        // Act
        scene.Type(LeapDay.ToString("d"));
        var pending = scene.Model.Value;
        scene.Enter();

        // Assert
        Assert.Equal(Original, pending);
        Assert.Equal(LeapDay, scene.Model.Value);
        Assert.Empty(scene.Picker.GetTemplateDescendants().OfType<Popup>());
    }

    [AvaloniaFact]
    public void Leave_WithFullDate_CommitsInput()
    {
        // Arrange
        using var scene = new Scene();
        scene.Type(LeapDay.ToString("d"));

        // Act
        scene.After.Focus();

        // Assert
        Assert.Equal(LeapDay, scene.Model.Value);
    }

    [AvaloniaFact]
    public void Escape_WithPendingDate_RestoresOriginalText()
    {
        // Arrange
        using var scene = new Scene();
        scene.Type(LeapDay.ToString("d"));

        // Act
        scene.Escape();
        scene.After.Focus();

        // Assert
        Assert.Equal(Original.ToString("d"), scene.Input.Text);
        Assert.Equal(Original, scene.Model.Value);
    }

    [AvaloniaTheory]
    [InlineData("31/02/2026")]
    [InlineData("2026")]
    public void Enter_WithInvalidInput_ReportsErrorUntilCorrected(string text)
    {
        // Arrange
        using var scene = new Scene();
        scene.Type(text);

        // Act
        scene.Enter();
        var invalid = DataValidationErrors.GetHasErrors(scene.Input);
        var unchanged = scene.Model.Value;
        scene.Type(LeapDay.ToString("d"));
        scene.Enter();

        // Assert
        Assert.True(invalid);
        Assert.Equal(Original, unchanged);
        Assert.False(DataValidationErrors.GetHasErrors(scene.Input));
        Assert.Equal(LeapDay, scene.Model.Value);
    }

    [AvaloniaFact]
    public void Clear_WithPendingText_ClearsModelAndHidesButton()
    {
        // Arrange
        using var scene = new Scene();
        var updates = new List<DateOnly?>();
        using var subscription = scene.Model.Skip(1).Subscribe(updates.Add);
        scene.Type(LeapDay.ToString("d"));
        var point = scene.Clear.TranslatePoint(new Point(10, 10), scene.Window);
        ArgumentNullException.ThrowIfNull(point);

        // Act
        scene.Window.MouseDown(point.Value, MouseButton.Left);
        scene.Window.MouseUp(point.Value, MouseButton.Left);
        scene.Flush();

        // Assert
        Assert.Null(Assert.Single(updates));
        Assert.Null(scene.Model.Value);
        Assert.True(string.IsNullOrEmpty(scene.Input.Text));
        Assert.False(scene.Clear.IsEffectivelyVisible);
    }

    [AvaloniaTheory]
    [InlineData(true)]
    [InlineData(false)]
    public void Enter_WithDeletedText_RespectsIsClearable(bool clearable)
    {
        // Arrange
        using var scene = new Scene();
        scene.Picker.IsClearable = clearable;
        scene.Input.Focus();
        scene.Input.SelectAll();

        // Act
        scene.Delete();
        scene.Enter();

        // Assert
        Assert.Equal(clearable ? null : Original, scene.Model.Value);
        Assert.False(scene.Clear.IsEffectivelyVisible);
    }

    [AvaloniaFact]
    public void Model_AfterUserEdit_ReplacesPendingTextAndRetainsBinding()
    {
        // Arrange
        using var scene = new Scene();
        scene.Type(LeapDay.ToString("d"));
        scene.Enter();
        scene.Type("2026");

        // Act
        scene.Model.Value = Original;
        scene.After.Focus();

        // Assert
        Assert.Equal(Original.ToString("d"), scene.Input.Text);
        Assert.Equal(Original, scene.Picker.Value);
    }

    private sealed class Scene : UiTestScene
    {
        public Scene()
            : base(width: 320, themes: [AvaloniaTheme], show: false)
        {
            Model = Track(new BindableReactiveProperty<DateOnly?>(Original));
            Picker.Bind(
                DatePickerForDateOnly.ValueProperty,
                new Binding(nameof(Model.Value)) { Source = Model }
            );
            Window.Content = new StackPanel { Children = { Picker, After } };
            Show();
            Input = Picker.GetTemplateDescendants().OfType<TextBox>().Single();
            Clear = Picker
                .GetVisualDescendants()
                .OfType<Button>()
                .Single(x => x.Name == "PART_ClearButton");
        }

        public BindableReactiveProperty<DateOnly?> Model { get; }
        public DatePickerForDateOnly Picker { get; } = new();
        public TextBox Input { get; }
        public Button Clear { get; }
        public Button After { get; } = new() { Content = "After" };

        public void Type(string text)
        {
            Input.Focus();
            Input.SelectAll();
            Window.KeyTextInput(text);
        }

        public void Enter() => PressKey(Key.Enter, PhysicalKey.Enter);

        public void Escape() => PressKey(Key.Escape, PhysicalKey.Escape);

        public void Delete() => PressKey(Key.Back, PhysicalKey.Backspace);
    }
}
