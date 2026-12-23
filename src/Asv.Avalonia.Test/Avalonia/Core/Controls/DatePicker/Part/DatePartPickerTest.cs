using System.Globalization;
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

public sealed class DatePartPickerTest
{
    [AvaloniaTheory]
    [InlineData(Key.Enter, PhysicalKey.Enter)]
    [InlineData(Key.Escape, PhysicalKey.Escape)]
    public void Model_AfterTyping_ReplacesTextWithoutReplayingInput(Key key, PhysicalKey physical)
    {
        // Arrange
        using var model = new BindableReactiveProperty<int?>(15);
        var picker = new DatePartPicker { DataContext = model };
        picker.Bind(DatePartPicker.ValueProperty, new Binding(nameof(model.Value)));
        using var scene = new Scene(picker);
        scene.Input.Focus();
        scene.Input.SelectAll();
        scene.Window.KeyTextInput("16");
        Assert.Equal(16, model.Value);

        // Act
        model.Value = 17;
        var editing = (scene.Input.Text, picker.Value);
        scene.Press(key, physical);
        var completed = (scene.Input.Text, model.Value);
        model.Value = 18;

        // Assert
        Assert.Equal(("17", 17), editing);
        Assert.Equal(("17", 17), completed);
        Assert.Equal("18", scene.Input.Text);
    }

    [AvaloniaFact]
    public void TypeYear_UpdatesValuePerDigitWithoutMovingTheCaret()
    {
        // Arrange
        var picker = new DatePartPicker { Part = DatePart.Year };
        using var scene = new Scene(picker);
        scene.Input.Focus();

        // Act
        var values = new List<int?>();
        foreach (var digit in "2030")
        {
            scene.Window.KeyTextInput(digit.ToString());
            values.Add(picker.Value);
        }

        // Assert
        Assert.Equal([2, 20, 203, 2030], values);
        Assert.Equal("2030", scene.Input.Text);
        Assert.Equal(4, scene.Input.CaretIndex);
    }

    [AvaloniaFact]
    public void Enter_WithTextOnly_WritesDayNumberAndPreservesNullableBinding()
    {
        // Arrange
        using var model = new BindableReactiveProperty<int?>(null);
        var picker = new DatePartPicker
        {
            Part = DatePart.Day,
            InputMode = DateInputMode.TextOnly,
            DataContext = model,
        };
        picker.Bind(DatePartPicker.ValueProperty, new Binding(nameof(model.Value)));
        using var scene = new DatePickerTestScene(picker);
        var changes = new List<int?>();
        using var subscription = model.Skip(1).Subscribe(changes.Add);

        // Act
        scene.Enter("31");
        scene.Enter("32");
        var error = DataValidationErrors.GetHasErrors(scene.Input);
        picker.Clear();
        scene.Enter("1");

        // Assert
        Assert.True(error);
        Assert.Equal([31, null, 1], changes);
        Assert.False(DataValidationErrors.GetHasErrors(scene.Input));
        Assert.DoesNotContain(
            picker.GetTemplateDescendants(),
            c => c is Popup || c.Name == "PART_OpenButton"
        );
    }

    [AvaloniaTheory]
    [InlineData(DatePart.Day, 5, 22)]
    [InlineData(DatePart.Month, 2, 11)]
    [InlineData(DatePart.Year, 2024, 2030)]
    public void Enter_WithLimits_AcceptsBothEndpointsOnlyWithinRange(
        DatePart part,
        int minimum,
        int maximum
    )
    {
        // Arrange
        var picker = new DatePartPicker
        {
            Part = part,
            Minimum = minimum,
            Maximum = maximum,
            Culture = CultureInfo.InvariantCulture,
        };
        using var scene = new DatePickerTestScene(picker);

        // Act
        scene.Enter(minimum.ToString(CultureInfo.InvariantCulture));
        scene.Enter((minimum - 1).ToString(CultureInfo.InvariantCulture));
        var afterLow = picker.Value;
        var lowError = DataValidationErrors.GetHasErrors(scene.Input);
        scene.Enter(maximum.ToString(CultureInfo.InvariantCulture));
        scene.Enter((maximum + 1).ToString(CultureInfo.InvariantCulture));

        // Assert
        Assert.True(lowError);
        Assert.Equal(minimum, afterLow);
        Assert.True(DataValidationErrors.GetHasErrors(scene.Input));
        Assert.Equal(maximum, picker.Value);
    }

    [AvaloniaFact]
    public void Open_WithDayPart_OffersAllThirtyOneDaysWithoutACalendar()
    {
        // Arrange
        var picker = new DatePartPicker { Part = DatePart.Day, Value = 28 };
        using var scene = new Scene(picker);

        // Act
        scene.Open();
        var count = scene.Cells.Count();
        scene.Click(scene.Cell("31"));

        // Assert
        Assert.Equal(31, count);
        Assert.Equal(31, picker.Value);
        Assert.False(scene.Popup.IsOpen);
        Assert.True(scene.Input.IsFocused);
        Assert.DoesNotContain(
            picker.GetTemplateDescendants(),
            control => control is CalendarEditor
        );
    }

    [AvaloniaTheory]
    [InlineData("ru-RU")]
    [InlineData("en-US")]
    public void Select_WithLocalizedMonths_WritesAprilAsFour(string name)
    {
        // Arrange
        var culture = new CultureInfo(name);
        var picker = new DatePartPicker
        {
            Part = DatePart.Month,
            Culture = culture,
            InputMode = DateInputMode.PickerOnly,
        };
        using var scene = new Scene(picker);

        // Act
        scene.Input.Focus();
        scene.Press(Key.Enter, PhysicalKey.Enter);
        var count = scene.Cells.Count();
        scene.Click(scene.Cell(culture.DateTimeFormat.GetAbbreviatedMonthName(4)));

        // Assert
        Assert.Equal(12, count);
        Assert.True(scene.Input.IsReadOnly);
        Assert.Equal(4, picker.Value);
        Assert.False(scene.Popup.IsOpen);
    }

    [AvaloniaFact]
    public void Navigate_WithYearLimits_OnlyCommitsOnConfirmation()
    {
        // Arrange
        var picker = new DatePartPicker
        {
            Part = DatePart.Year,
            Value = 2029,
            Minimum = 2029,
            Maximum = 2030,
        };
        using var scene = new Scene(picker);
        scene.Open();

        // Act
        scene.Press(Key.Right, PhysicalKey.ArrowRight);
        var preview = scene.Cell("2030").IsFocused;
        scene.Press(Key.Escape, PhysicalKey.Escape);
        var afterEscape = picker.Value;
        scene.Open();
        scene.Press(Key.Right, PhysicalKey.ArrowRight);
        scene.Press(Key.Right, PhysicalKey.ArrowRight);
        scene.Press(Key.Enter, PhysicalKey.Enter);

        // Assert
        Assert.True(preview);
        Assert.Equal(2029, afterEscape);
        Assert.Equal(2030, picker.Value);
        Assert.False(scene.Popup.IsOpen);
    }

    [AvaloniaTheory]
    [InlineData("4")]
    [InlineData("апрель")]
    [InlineData("АПРЕЛЬ")]
    [InlineData("апр.")]
    public void Enter_WithLocalizedMonth_ShowsFullNameAndStoresNumber(string text)
    {
        // Arrange
        var picker = new DatePartPicker
        {
            Culture = new CultureInfo("ru-RU"),
            Part = DatePart.Month,
        };
        using var scene = new DatePickerTestScene(picker);

        // Act
        scene.Enter(text);

        // Assert
        Assert.Equal(4, picker.Value);
        Assert.Equal("апрель", scene.Input.Text);
    }

    [AvaloniaTheory]
    [InlineData(DatePart.Year, 9999, 10000)]
    [InlineData(DatePart.Year, 1, 0)]
    [InlineData(DatePart.Month, 12, 13)]
    [InlineData(DatePart.Day, 31, 32)]
    public void Enter_WithWiderLimits_EnforcesNaturalRange(DatePart part, int valid, int invalid)
    {
        // Arrange
        var picker = new DatePartPicker
        {
            Part = part,
            Minimum = int.MinValue,
            Maximum = int.MaxValue,
        };
        using var scene = new DatePickerTestScene(picker);

        // Act
        scene.Enter(valid.ToString(CultureInfo.InvariantCulture));
        scene.Enter(invalid.ToString(CultureInfo.InvariantCulture));

        // Assert
        Assert.Equal(valid, picker.Value);
        Assert.True(DataValidationErrors.GetHasErrors(scene.Input));
    }

    [AvaloniaFact]
    public void Open_AfterChangingPartAndMode_UsesNewBoundsAndPreservesValue()
    {
        // Arrange
        var picker = new DatePartPicker { Value = 31, InputMode = DateInputMode.TextOnly };
        using var scene = new Scene(picker);

        // Act
        picker.Part = DatePart.Month;
        picker.InputMode = DateInputMode.TextAndPicker;
        picker.Minimum = 3;
        picker.Maximum = 8;
        scene.Flush();
        scene.Click(
            picker.GetVisualDescendants().OfType<Button>().Single(b => b.Name == "PART_OpenButton")
        );
        var enabled = scene.Cells.Select(cell => cell.IsEnabled).ToArray();
        scene.Press(Key.Escape, PhysicalKey.Escape);

        // Assert
        Assert.Equal(Enumerable.Range(1, 12).Select(month => month is >= 3 and <= 8), enabled);
        Assert.Equal(31, picker.Value);
        Assert.False(scene.Popup.IsOpen);
    }

    [AvaloniaFact]
    public void Open_WithEmptyRange_AllowsCancellationAndPreservesExistingValue()
    {
        // Arrange
        var picker = new DatePartPicker { Minimum = 32, Value = 7 };
        using var scene = new Scene(picker);

        // Act
        scene.Open();
        var empty = !scene.Cells.Any();
        scene.Press(Key.Escape, PhysicalKey.Escape);

        // Assert
        Assert.True(empty);
        Assert.Equal(7, picker.Value);
        Assert.False(scene.Popup.IsOpen);
        Assert.True(scene.Input.IsFocused);
    }

    [AvaloniaFact]
    public void Navigate_AfterBoundValueChanges_DiscardsUnconfirmedSelection()
    {
        // Arrange
        using var model = new BindableReactiveProperty<int?>(4);
        var picker = new DatePartPicker { Part = DatePart.Month, DataContext = model };
        picker.Bind(DatePartPicker.ValueProperty, new Binding(nameof(model.Value)));
        using var scene = new Scene(picker);
        scene.Open();
        scene.Press(Key.Right, PhysicalKey.ArrowRight);

        // Act
        model.Value = 8;
        scene.Flush();
        var closed = !scene.Popup.IsOpen;
        scene.Open();
        scene.Press(Key.Right, PhysicalKey.ArrowRight);
        scene.Press(Key.Space, PhysicalKey.Space);

        // Assert
        Assert.True(closed);
        Assert.Equal(9, model.Value);
        Assert.False(scene.Popup.IsOpen);
    }

    [AvaloniaFact]
    public void Focus_WithExplicitMonthFormats_SwitchesBetweenNameAndNumber()
    {
        // Arrange
        var picker = new DatePartPicker
        {
            Part = DatePart.Month,
            Value = 4,
            Culture = CultureInfo.InvariantCulture,
            DisplayFormat = "MMM",
            EditFormat = "MM",
        };
        using var scene = new Scene(picker);
        var display = scene.Input.Text;

        // Act
        scene.Input.Focus();
        var editing = scene.Input.Text;
        picker.Culture = new CultureInfo("ru-RU");
        picker.EditFormat = null;
        scene.Flush();

        // Assert
        Assert.Equal("Apr", display);
        Assert.Equal("04", editing);
        Assert.Equal(picker.Culture.DateTimeFormat.GetAbbreviatedMonthName(4), scene.Input.Text);
        Assert.Equal(4, picker.Value);
    }

    [AvaloniaTheory]
    [InlineData(1, Key.Left, PhysicalKey.ArrowLeft)]
    [InlineData(9999, Key.Right, PhysicalKey.ArrowRight)]
    public void Navigate_AtYearBoundary_StaysWithinNaturalRange(
        int value,
        Key key,
        PhysicalKey physical
    )
    {
        // Arrange
        var picker = new DatePartPicker { Part = DatePart.Year, Value = value };
        using var scene = new Scene(picker);
        scene.Open();

        // Act
        scene.Press(key, physical);
        var focused = scene.Cell(value.ToString(CultureInfo.InvariantCulture)).IsFocused;
        scene.Press(Key.Enter, PhysicalKey.Enter);

        // Assert
        Assert.True(focused);
        Assert.Equal(value, picker.Value);
        Assert.False(scene.Popup.IsOpen);
    }

    [AvaloniaFact]
    public void Browse_WithYearButtons_ChangesOnlyTheDisplayedDecade()
    {
        // Arrange
        var picker = new DatePartPicker
        {
            Part = DatePart.Year,
            Value = 2026,
            Minimum = 2020,
            Maximum = 2034,
        };
        using var scene = new Scene(picker);
        scene.Open();
        var panel = scene.Popup.Child;
        ArgumentNullException.ThrowIfNull(panel);
        var next = panel
            .GetVisualDescendants()
            .OfType<Button>()
            .Single(b => b.Name == "PART_NextButton");

        // Act
        scene.Click(next);
        var before = picker.Value;
        var blocked = !scene.Cell("2035").IsEnabled;
        scene.Click(scene.Cell("2034"));

        // Assert
        Assert.Equal(2026, before);
        Assert.True(blocked);
        Assert.Equal(2034, picker.Value);
        Assert.False(scene.Popup.IsOpen);
    }

    private sealed class Scene(DatePartPicker picker)
        : UiTestScene(content: picker, themes: [AvaloniaTheme])
    {
        public TextBox Input => picker.GetTemplateDescendants().OfType<TextBox>().Single();
        public Popup Popup => picker.GetTemplateDescendants().OfType<Popup>().Single();
        public IEnumerable<Button> Cells =>
            Popup
                .Child?.GetVisualDescendants()
                .OfType<UniformGrid>()
                .Single()
                .Children.OfType<Button>()
                .Where(b => b.IsVisible) ?? [];

        public Button Cell(string label) => Cells.Single(b => Equals(b.Content, label));

        public void Open()
        {
            Input.Focus();
            Window.KeyPress(Key.Down, RawInputModifiers.Alt, PhysicalKey.ArrowDown, null);
            Window.KeyRelease(Key.Down, RawInputModifiers.Alt, PhysicalKey.ArrowDown, null);
            Flush();
        }

        public void Press(Key key, PhysicalKey physical) => PressKey(key, physical);

        public void Click(Button button)
        {
            var point = button.TranslatePoint(
                new Point(button.Bounds.Width / 2, button.Bounds.Height / 2),
                Window
            );
            ArgumentNullException.ThrowIfNull(point);
            Window.MouseDown(point.Value, MouseButton.Left);
            Window.MouseUp(point.Value, MouseButton.Left);
            Flush();
        }
    }
}
