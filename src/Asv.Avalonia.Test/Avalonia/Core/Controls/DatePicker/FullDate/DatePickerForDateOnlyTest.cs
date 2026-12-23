using System.Globalization;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Controls.Templates;
using Avalonia.Data;
using Avalonia.Data.Converters;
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
    public void BindCulture_WithSameNameAndDifferentCalendar_RefreshesTextWithoutChangingDate()
    {
        // Arrange
        var gregorian = new CultureInfo("fa-IR");
        gregorian.DateTimeFormat.Calendar = new GregorianCalendar();
        var persian = new CultureInfo("fa-IR");
        persian.DateTimeFormat.Calendar = new PersianCalendar();
        using var culture = new BindableReactiveProperty<CultureInfo>(gregorian);
        var date = new DateOnly(2024, 3, 20);
        var picker = new DatePickerForDateOnly
        {
            DataContext = culture,
            Value = date,
            DisplayFormat = "yyyy-MM-dd",
        };
        picker.Bind(DatePickerBase.CultureProperty, new Binding(nameof(culture.Value)));
        using var scene = new DatePickerTestScene(picker);

        // Act
        var initial = scene.Input.Text;
        culture.OnNext(persian);
        scene.Flush();

        // Assert
        Assert.Equal("2024-03-20", initial);
        Assert.Equal("1403-01-01", scene.Input.Text);
        Assert.Equal(date, picker.Value);
    }

    [AvaloniaFact]
    public void Type_WithFullDate_UpdatesBoundValueBeforeEnter()
    {
        // Arrange
        using var scene = new Scene(DateInputMode.TextOnly);
        var changes = new List<DateOnly?>();
        using var subscription = scene.Model.Skip(1).Subscribe(changes.Add);

        // Act
        scene.Type(LeapDay.ToString("d"));
        var typed = scene.Model.Value;
        scene.Enter();
        scene.After.Focus();

        // Assert
        Assert.Equal(LeapDay, typed);
        Assert.Equal(LeapDay, Assert.Single(changes));
        Assert.Empty(scene.Picker.GetTemplateDescendants().OfType<Popup>());
    }

    [AvaloniaFact]
    public void Leave_WithFullDate_KeepsTypedValue()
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
    public void Escape_WithIncompleteDate_RestoresLastAcceptedValue()
    {
        // Arrange
        using var scene = new Scene();
        scene.Type(LeapDay.ToString("d"));
        scene.Type("invalid");

        // Act
        scene.Escape();
        scene.After.Focus();

        // Assert
        Assert.Equal(LeapDay.ToString("d"), scene.Input.Text);
        Assert.Equal(LeapDay, scene.Model.Value);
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
    public void Clear_AfterValidInput_ClearsModelAndHidesButton()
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
        Assert.Equal([LeapDay, null], updates);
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
        Assert.Equal(clearable ? null : Original, scene.Model.Value);
        scene.Enter();

        // Assert
        Assert.Equal(clearable ? null : Original, scene.Model.Value);
        Assert.False(scene.Clear.IsEffectivelyVisible);
    }

    [AvaloniaFact]
    public void Leave_AfterContextChangeWithSameDate_DiscardsIncompleteText()
    {
        // Arrange
        using var scene = new Scene();
        using var next = new BindableReactiveProperty<DateOnly?>(Original);
        scene.Type("2024-02-");

        // Act
        scene.Window.DataContext = next;
        scene.After.Focus();
        var afterSwitch = next.Value;
        scene.Type(LeapDay.ToString("d"));
        scene.Enter();

        // Assert
        Assert.Equal(Original, afterSwitch);
        Assert.Equal(Original, scene.Model.Value);
        Assert.Equal(LeapDay, next.Value);
    }

    [AvaloniaFact]
    public void DataContextChange_WithInvalidDraft_ClearsTextAndErrorForEmptyValue()
    {
        // Arrange
        using var scene = new Scene();
        scene.Model.Value = null;
        using var next = new BindableReactiveProperty<DateOnly?>(null);
        scene.Type("invalid");
        scene.Enter();
        var invalid = DataValidationErrors.GetHasErrors(scene.Input);

        // Act
        scene.Window.DataContext = next;

        // Assert
        Assert.True(invalid);
        Assert.True(string.IsNullOrEmpty(scene.Input.Text));
        Assert.False(DataValidationErrors.GetHasErrors(scene.Input));
        Assert.Null(next.Value);
    }

    [AvaloniaFact]
    public void Model_AfterUserEdit_ReplacesTextAndRetainsBinding()
    {
        // Arrange
        using var scene = new Scene();
        scene.Type(LeapDay.ToString("d"));
        scene.Enter();
        scene.Picker.Parts = DateParts.Year;
        scene.Picker.Culture = CultureInfo.InvariantCulture;
        scene.Type("2028");
        Assert.Equal(LeapDay.AddYears(4), scene.Model.Value);

        // Act
        scene.Model.Value = Original;
        var editing = (scene.Input.Text, scene.Picker.Value);
        scene.After.Focus();

        // Assert
        Assert.Equal(("2026", Original), editing);
        Assert.Equal(Original, scene.Model.Value);
        Assert.Equal("2026", scene.Input.Text);
    }

    [AvaloniaTheory]
    [InlineData(DateParts.Day, "20", 2026, 4, 20)]
    [InlineData(DateParts.Month, "08", 2026, 8, 14)]
    [InlineData(DateParts.Year, "2030", 2030, 4, 14)]
    [InlineData(DateParts.DayMonth, "20.08", 2026, 8, 20)]
    [InlineData(DateParts.MonthYear, "08.2030", 2030, 8, 14)]
    [InlineData(DateParts.DayYear, "20.2030", 2030, 4, 20)]
    [InlineData(DateParts.All, "20.08.2030", 2030, 8, 20)]
    public void Enter_WithLocalizedInput_PreservesHiddenParts(
        DateParts parts,
        string text,
        int year,
        int month,
        int day
    )
    {
        // Arrange
        using var scene = new Scene();
        scene.Picker.Culture = CultureInfo.GetCultureInfo("ru-RU");
        scene.Picker.Parts = parts;
        scene.Picker.DefaultValue = LeapDay;

        // Act
        scene.Type(text);
        scene.Enter();

        // Assert
        Assert.Equal(new DateOnly(year, month, day), scene.Model.Value);
        Assert.Equal(text, scene.Input.Text);
    }

    [AvaloniaTheory]
    [InlineData("fa-IR", "2026-03-14", "01", "2026-02-20")]
    [InlineData("ar-SA", "2026-04-14", "27", "2026-04-15")]
    public void Enter_WithLocalCalendar_PreservesCalendarMonthAndYear(
        string name,
        string original,
        string day,
        string expected
    )
    {
        // Arrange
        using var scene = new Scene();
        scene.Picker.Culture = CultureInfo.GetCultureInfo(name);
        scene.Picker.Parts = DateParts.Day;
        scene.Model.Value = DateOnly.ParseExact(original, "O", CultureInfo.InvariantCulture);

        // Act
        scene.Type(day);
        scene.Enter();

        // Assert
        Assert.Equal(
            DateOnly.ParseExact(expected, "O", CultureInfo.InvariantCulture),
            scene.Model.Value
        );
        Assert.Equal(day, scene.Input.Text);
    }

    [AvaloniaFact]
    public void Focus_WithUnsupportedValue_ShowsLocalizedMessageWithoutChangingModel()
    {
        // Arrange
        using var scene = new Scene();
        var date = new DateOnly(1900, 1, 1);
        scene.Model.Value = date;

        // Act
        scene.Picker.Culture = CultureInfo.GetCultureInfo("ar-SA");
        scene.Input.Focus();
        scene.After.Focus();

        // Assert
        Assert.Equal(RS.DatePicker_DateUnavailable, scene.Input.Text);
        Assert.Equal(date, scene.Model.Value);
    }

    [AvaloniaFact]
    public void Enter_BeforeFirstJapaneseEra_KeepsModelUntilFirstSupportedDay()
    {
        // Arrange
        using var scene = new Scene();
        var culture = new CultureInfo("ja-JP");
        var calendar = new JapaneseCalendar();
        culture.DateTimeFormat.Calendar = calendar;
        var minimum = calendar.GetMinimumDate();
        const string format = "gg yyyy-MM-dd";
        scene.Picker.Culture = culture;
        scene.Picker.EditFormat = format;
        var previousDay = minimum.AddDays(-1).ToString("MM-dd", CultureInfo.InvariantCulture);
        scene.Type(minimum.ToString("gg yyyy-", culture) + previousDay);

        // Act
        scene.Enter();
        var invalid = DataValidationErrors.GetHasErrors(scene.Input);
        var unchanged = scene.Model.Value;
        scene.Type(minimum.ToString(format, culture));
        scene.Enter();

        // Assert
        Assert.True(invalid);
        Assert.Equal(Original, unchanged);
        Assert.False(DataValidationErrors.GetHasErrors(scene.Input));
        Assert.Equal(minimum, scene.Model.Value);
    }

    [AvaloniaFact]
    public void Enter_WithInvalidEra_KeepsModelUntilCorrected()
    {
        // Arrange
        using var scene = new Scene();
        var culture = new CultureInfo("ja-JP");
        culture.DateTimeFormat.Calendar = new JapaneseCalendar();
        scene.Picker.Culture = culture;
        scene.Picker.EditFormat = "gg yyyy-MM-dd";
        scene.Type("平成 31-05-01");

        // Act
        scene.Enter();
        var invalid = DataValidationErrors.GetHasErrors(scene.Input);
        var unchanged = scene.Model.Value;
        scene.Type("平成 31-04-30");
        scene.Enter();

        // Assert
        Assert.True(invalid);
        Assert.Equal(Original, unchanged);
        Assert.False(DataValidationErrors.GetHasErrors(scene.Input));
        Assert.Equal(new DateOnly(2019, 4, 30), scene.Model.Value);
    }

    [AvaloniaFact]
    public void Enter_WithUnsupportedDefault_RejectsPartialDateAndAllowsCompleteDate()
    {
        // Arrange
        using var scene = new Scene();
        scene.Model.Value = null;
        scene.Picker.Culture = CultureInfo.GetCultureInfo("ar-SA");
        scene.Picker.DefaultValue = new DateOnly(1900, 1, 1);
        scene.Picker.Parts = DateParts.Day;
        scene.Type("27");

        // Act
        scene.Enter();
        var invalid = DataValidationErrors.GetHasErrors(scene.Input);
        var unchanged = scene.Model.Value;
        scene.Picker.Parts = DateParts.All;
        scene.Type(Original.ToString("d", scene.Picker.Culture));
        scene.Enter();

        // Assert
        Assert.True(invalid);
        Assert.Null(unchanged);
        Assert.Equal(Original, scene.Model.Value);
    }

    [AvaloniaFact]
    public void Enter_WithEmptySelection_UsesDefaultOnlyForHiddenYear()
    {
        // Arrange
        using var scene = new Scene();
        scene.Model.Value = null;
        scene.Picker.Parts = DateParts.DayMonth;
        scene.Picker.DefaultValue = LeapDay;
        scene.Picker.Culture = CultureInfo.GetCultureInfo("en-US");
        var empty = scene.Input.Text;

        // Act
        scene.Type("02/29");
        scene.Enter();

        // Assert
        Assert.True(string.IsNullOrEmpty(empty));
        Assert.Equal(LeapDay, scene.Model.Value);
    }

    [AvaloniaFact]
    public void Leave_WithImpossibleYear_RetainsInvalidInputUntilEscape()
    {
        // Arrange
        using var scene = new Scene();
        scene.Model.Value = LeapDay;
        scene.Picker.Parts = DateParts.Year;
        scene.Type("2025");

        // Act
        scene.After.Focus();
        scene.Input.Focus();
        var invalid = DataValidationErrors.GetHasErrors(scene.Input);
        var text = scene.Input.Text;
        scene.Escape();

        // Assert
        Assert.True(invalid);
        Assert.Equal("2025", text);
        Assert.Equal("2024", scene.Input.Text);
        Assert.Equal(LeapDay, scene.Model.Value);
    }

    [AvaloniaFact]
    public void Focus_WithoutEditFormat_UsesDisplayFormatForInput()
    {
        // Arrange
        using var scene = new Scene();
        scene.Picker.Culture = CultureInfo.GetCultureInfo("ru-RU");
        scene.Picker.Parts = DateParts.MonthYear;
        scene.Picker.DisplayFormat = "MMMM yyyy";

        // Act
        scene.Input.Focus();
        var editing = scene.Input.Text;
        scene.Type("март 2028");
        scene.After.Focus();

        // Assert
        Assert.Equal("апрель 2026", editing);
        Assert.Equal("март 2028", scene.Input.Text);
        Assert.Equal(new DateOnly(2028, 3, 14), scene.Model.Value);
    }

    [AvaloniaFact]
    public void Focus_WithEditFormat_SwitchesFormatsWithoutUpdatingModel()
    {
        // Arrange
        using var scene = new Scene();
        var updates = new List<DateOnly?>();
        using var subscription = scene.Model.Skip(1).Subscribe(updates.Add);
        scene.Picker.Culture = CultureInfo.GetCultureInfo("en-US");
        scene.Picker.DisplayFormat = "D";
        scene.Picker.EditFormat = "yyyy-MM-dd";

        // Act
        scene.Input.Focus();
        var editing = scene.Input.Text;
        scene.After.Focus();
        var display = scene.Input.Text;
        scene.Type("2024-02-29");
        scene.After.Focus();

        // Assert
        Assert.Equal("2026-04-14", editing);
        Assert.Equal("Tuesday, April 14, 2026", display);
        Assert.Equal(LeapDay, Assert.Single(updates));
        Assert.Equal("Thursday, February 29, 2024", scene.Input.Text);
    }

    [AvaloniaFact]
    public void Enter_WithTextConverter_ChangesOnlySelectedParts()
    {
        // Arrange
        using var scene = new Scene();
        scene.Picker.Parts = DateParts.Year;
        scene.Picker.TextConverter = new YearConverter();
        var display = scene.Input.Text;

        // Act
        scene.Type("invalid");
        scene.Enter();
        var invalid = DataValidationErrors.GetHasErrors(scene.Input);
        scene.Type("Y2024");
        scene.Enter();

        // Assert
        Assert.Equal("Y2026", display);
        Assert.True(invalid);
        Assert.Equal(new DateOnly(2024, 4, 14), scene.Model.Value);
    }

    private sealed class YearConverter : IValueConverter
    {
        public object? Convert(
            object? value,
            Type targetType,
            object? parameter,
            CultureInfo culture
        ) => value is DateOnly date ? $"Y{date.Year}" : null;

        public object ConvertBack(
            object? value,
            Type targetType,
            object? parameter,
            CultureInfo culture
        ) => value is "Y2024" ? LeapDay : AvaloniaProperty.UnsetValue;
    }

    private sealed class Scene : UiTestScene
    {
        public Scene(DateInputMode mode = DateInputMode.TextAndPicker)
            : base(width: 320, themes: [AvaloniaTheme], show: false)
        {
            Model = Track(new BindableReactiveProperty<DateOnly?>(Original));
            Picker.InputMode = mode;
            Window.DataContext = Model;
            Picker.Bind(DatePickerForDateOnly.ValueProperty, new Binding(nameof(Model.Value)));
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
