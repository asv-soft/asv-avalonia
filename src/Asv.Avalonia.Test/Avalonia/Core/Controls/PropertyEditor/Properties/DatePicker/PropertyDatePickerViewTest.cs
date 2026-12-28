using Asv.Modeling;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Input;
using Avalonia.Styling;
using Avalonia.VisualTree;
using Material.Icons.Avalonia;
using R3;
using Xunit;
using AvaloniaCalendar = Avalonia.Controls.Calendar;

namespace Asv.Avalonia.Test;

public class PropertyDatePickerViewTest
{
    private static readonly DateTime Date = new(2024, 2, 29);
    private const string InvalidDate = "31.02.2024";

    [AvaloniaFact]
    public void Typing_WithValidDraft_EnablesClearWithoutCommittingDate()
    {
        // Arrange
        using var scene = new Scene();
        var width = scene.Picker.Bounds.Width;

        // Act
        scene.Type(Date.ToShortDateString());

        // Assert
        Assert.Null(scene.Model.Value);
        Assert.Empty(scene.Changes);
        Assert.True(scene.Button("PART_ClearButton").IsEnabled);
        Assert.True(scene.ApplyButton.IsVisible);
        Assert.False(scene.Status.IsVisible);
        Assert.Equal(width, scene.Picker.Bounds.Width);
    }

    [AvaloniaFact]
    public void HistoricalGallery_WithEmptyDate_ShowsLocalizedPlaceholder()
    {
        // Arrange
        using var scene = new UiTestScene(themes: [UiTestScene.AvaloniaTheme]);
        var page = new Example.HistoricalControlsPageView();

        // Act
        scene.Window.Content = page;
        scene.Flush();

        // Assert
        var picker = Assert.Single(page.GetVisualDescendants().OfType<CalendarDatePicker>());
        var editor = Assert.Single(picker.GetVisualDescendants().OfType<TextBox>());
        Assert.Equal(RS.DatePicker_Placeholder, editor.PlaceholderText);
    }

    [AvaloniaFact]
    public void EmptyPicker_WithNoSelection_ShowsLocalizedPlaceholderAndStatus()
    {
        // Arrange
        using var scene = new Scene();

        // Act
        scene.Flush();

        // Assert
        Assert.Equal(RS.DatePicker_Placeholder, scene.Editor.PlaceholderText);
        Assert.False(scene.ApplyButton.IsVisible);
        Assert.True(scene.Status.IsVisible);
    }

    [AvaloniaTheory]
    [InlineData(CalendarDatePickerFormat.Short, "d")]
    [InlineData(CalendarDatePickerFormat.Long, "D")]
    [InlineData(CalendarDatePickerFormat.Custom, "yyyy-MM-dd")]
    public void ApplyButton_WithFormattedDraft_CommitsDateOnceAndRestoresStatus(
        CalendarDatePickerFormat format,
        string pattern
    )
    {
        // Arrange
        using var scene = new Scene(format);
        var text = Date.ToString(pattern);
        scene.Type(text);

        // Act
        scene.Click(scene.ApplyButton);

        // Assert
        Assert.Equal(Date, scene.Model.Value);
        Assert.Single(scene.Changes);
        Assert.Equal(text, scene.Editor.Text);
        Assert.False(scene.ApplyButton.IsVisible);
        Assert.True(scene.Status.IsVisible);
    }

    [AvaloniaFact]
    public void Escape_WithPendingText_RestoresDateWithoutHistory()
    {
        // Arrange
        using var scene = new Scene();
        scene.Model.Value = Date;
        scene.Type(Date.AddDays(1).ToShortDateString());

        // Act
        scene.Escape();

        // Assert
        Assert.Equal(Date, scene.Model.Value);
        Assert.Equal(Date.ToShortDateString(), scene.Editor.Text);
        Assert.Empty(scene.Changes);
        Assert.False(scene.ApplyButton.IsVisible);
    }

    [AvaloniaFact]
    public void ApplyButton_WithEmptyDraft_ClearsDateOnce()
    {
        // Arrange
        using var scene = new Scene();
        scene.Model.Value = Date;
        scene.Flush();
        scene.Editor.Focus();
        scene.Editor.Text = string.Empty;
        scene.Flush();

        // Act
        scene.Click(scene.ApplyButton);

        // Assert
        Assert.Null(scene.Model.Value);
        Assert.Single(scene.Changes);
        Assert.False(scene.ApplyButton.IsVisible);
        Assert.Equal(RS.DatePicker_Placeholder, scene.Editor.PlaceholderText);
    }

    [AvaloniaFact]
    public void Enter_WithValidDraft_CommitsDateOnce()
    {
        // Arrange
        using var scene = new Scene();
        scene.Type(Date.ToShortDateString());

        // Act
        scene.Enter();

        // Assert
        Assert.Equal(Date, scene.Model.Value);
        Assert.Single(scene.Changes);
        Assert.False(scene.ApplyButton.IsVisible);
    }

    [AvaloniaFact]
    public void LostFocus_WithValidDraft_CommitsDateOnce()
    {
        // Arrange
        using var scene = new Scene();
        scene.Type(Date.ToShortDateString());

        // Act
        scene.After.Focus();
        scene.Flush();

        // Assert
        Assert.Equal(Date, scene.Model.Value);
        Assert.Single(scene.Changes);
        Assert.False(scene.ApplyButton.IsVisible);
    }

    [AvaloniaFact]
    public void ModelUpdate_WithSelectedDate_DoesNotShowApplyButton()
    {
        // Arrange
        using var scene = new Scene(CalendarDatePickerFormat.Long);

        // Act
        scene.Model.Value = Date;
        scene.Flush();

        // Assert
        Assert.False(scene.ApplyButton.IsVisible);
        Assert.True(scene.Status.IsVisible);
        Assert.Equal(Date.ToLongDateString(), scene.Editor.Text);
    }

    [AvaloniaFact]
    public void ApplyButton_WithEditedDate_ReplacesSelectionOnce()
    {
        // Arrange
        using var scene = new Scene();
        scene.Model.Value = Date;
        var nextDate = Date.AddDays(1);
        scene.Type(nextDate.ToShortDateString());

        // Act
        scene.Click(scene.ApplyButton);

        // Assert
        Assert.Equal(nextDate, scene.Model.Value);
        Assert.Single(scene.Changes);
        Assert.False(scene.ApplyButton.IsVisible);
    }

    [AvaloniaFact]
    public void Enter_WithInvalidFirstDate_RestoresEmptyField()
    {
        // Arrange
        using var scene = new Scene();
        scene.Type(InvalidDate);

        // Act
        scene.Enter();

        // Assert
        AssertEmptyFieldWithoutHistory(scene);
    }

    [AvaloniaFact]
    public void ApplyButton_WithInvalidFirstDate_RestoresEmptyField()
    {
        // Arrange
        using var scene = new Scene();
        scene.Type(InvalidDate);

        // Act
        scene.Click(scene.ApplyButton);

        // Assert
        AssertEmptyFieldWithoutHistory(scene);
    }

    [AvaloniaFact]
    public void LostFocus_WithInvalidFirstDate_RestoresEmptyField()
    {
        // Arrange
        using var scene = new Scene();
        scene.Type(InvalidDate);

        // Act
        scene.After.Focus();
        scene.Flush();

        // Assert
        AssertEmptyFieldWithoutHistory(scene);
    }

    [AvaloniaFact]
    public void OpenCalendar_WithInvalidFirstDate_RestoresEmptyField()
    {
        // Arrange
        using var scene = new Scene();
        scene.Type(InvalidDate);

        // Act
        scene.Click(scene.Button("PART_Button"));

        // Assert
        Assert.True(scene.Picker.IsDropDownOpen);
        AssertEmptyFieldWithoutHistory(scene);
    }

    [AvaloniaFact]
    public void Enter_WithInvalidInput_RestoresPreviousDateWithoutHistory()
    {
        // Arrange
        using var scene = new Scene();
        scene.Model.Value = Date;
        scene.Type("invalid");

        // Act
        scene.Enter();

        // Assert
        Assert.Equal(Date, scene.Model.Value);
        Assert.Equal(Date.ToShortDateString(), scene.Editor.Text);
        Assert.Empty(scene.Changes);
        Assert.False(scene.ApplyButton.IsVisible);
    }

    [AvaloniaTheory]
    [InlineData(true)]
    [InlineData(false)]
    public void ClearButton_WithPendingText_DiscardsDraftWithoutCommittingIt(bool hasDate)
    {
        // Arrange
        using var scene = new Scene();
        scene.Model.Value = hasDate ? Date : null;
        scene.Type(Date.AddDays(1).ToShortDateString());
        var clear = scene.Button("PART_ClearButton");

        // Act
        scene.Click(clear);

        // Assert
        Assert.Null(scene.Model.Value);
        Assert.True(string.IsNullOrEmpty(scene.Editor.Text));
        Assert.True(scene.Editor.IsFocused);
        Assert.False(clear.IsEnabled);
        Assert.False(scene.ApplyButton.IsVisible);
        Assert.Equal(hasDate ? 1 : 0, scene.Changes.Count);
    }

    [AvaloniaFact]
    public void Enter_AfterClearingDate_CommitsNewInput()
    {
        // Arrange
        using var scene = new Scene();
        scene.Model.Value = Date;
        scene.Flush();
        scene.Click(scene.Button("PART_ClearButton"));
        var nextDate = Date.AddDays(1);
        scene.Type(nextDate.ToShortDateString());

        // Act
        scene.Enter();

        // Assert
        Assert.Equal(nextDate, scene.Model.Value);
    }

    [AvaloniaTheory]
    [InlineData(false)]
    [InlineData(true)]
    public void ClearButton_WhenDisabled_UsesThemedForeground(bool darkTheme)
    {
        // Arrange
        using var scene = new Scene();
        var clear = scene.Button("PART_ClearButton");
        var theme = darkTheme ? ThemeVariant.Dark : ThemeVariant.Light;

        // Act
        scene.Window.RequestedThemeVariant = theme;
        scene.Flush();

        // Assert
        Assert.False(clear.IsEnabled);
        Assert.True(clear.TryFindResource("ButtonForegroundDisabled", theme, out var brush));
        var icon = Assert.IsType<MaterialIcon>(clear.Content);
        Assert.Same(brush, icon.Foreground);
    }

    [AvaloniaFact]
    public void ModelUpdate_WithNewDate_RefreshesTextWithoutHistory()
    {
        // Arrange
        using var scene = new Scene();

        // Act
        scene.Model.Value = Date;
        scene.Flush();

        // Assert
        Assert.Equal(Date.ToShortDateString(), scene.Editor.Text);
        Assert.Empty(scene.Changes);
    }

    [AvaloniaFact]
    public void ModelUpdate_WithNullDate_ClearsSelectionAndTextWithoutHistory()
    {
        // Arrange
        using var scene = new Scene();
        scene.Model.Value = Date;
        scene.Flush();

        // Act
        scene.Model.Value = null;
        scene.Flush();

        // Assert
        Assert.Null(scene.Picker.SelectedDate);
        Assert.True(string.IsNullOrEmpty(scene.Editor.Text));
        Assert.Empty(scene.Changes);
    }

    [AvaloniaFact]
    public void OpenCalendar_WithValidDraft_CommitsPendingDate()
    {
        // Arrange
        using var scene = new Scene();
        scene.Type(Date.ToShortDateString());

        // Act
        scene.Click(scene.Button("PART_Button"));

        // Assert
        Assert.True(scene.Picker.IsDropDownOpen);
        Assert.False(scene.ApplyButton.IsVisible);
        Assert.Equal(Date, scene.Model.Value);
        Assert.Single(scene.Changes);
    }

    [AvaloniaFact]
    public void CalendarSelection_AfterCommittingDraft_AppliesSelectedDateImmediately()
    {
        // Arrange
        using var scene = new Scene();
        scene.Type(Date.ToShortDateString());
        scene.Click(scene.Button("PART_Button"));
        var selected = Date.AddDays(1);

        // Act
        scene.Calendar.SelectedDate = selected;

        // Assert
        Assert.Equal(selected, scene.Model.Value);
        Assert.Equal(2, scene.Changes.Count);
        Assert.False(scene.ApplyButton.IsVisible);
    }

    private static void AssertEmptyFieldWithoutHistory(Scene scene)
    {
        Assert.True(string.IsNullOrEmpty(scene.Editor.Text));
        Assert.Equal(RS.DatePicker_Placeholder, scene.Editor.PlaceholderText);
        Assert.False(scene.ApplyButton.IsVisible);
        Assert.True(scene.Status.IsVisible);
        Assert.Null(scene.Picker.SelectedDate);
        Assert.Null(scene.Model.Value);
        Assert.Empty(scene.Changes);
    }

    private sealed class Scene : UiTestScene
    {
        public ReactiveProperty<DateTime?> Model { get; } = new();
        public List<UndoEvent<IViewModel>> Changes { get; } = [];
        public CalendarDatePicker Picker { get; }
        public AvaloniaCalendar Calendar { get; }
        public TextBox Editor { get; }
        public Button ApplyButton { get; }
        public PropertyStatusView Status { get; }
        public Button After { get; } = new() { Content = "After" };

        public Scene(CalendarDatePickerFormat format = CalendarDatePickerFormat.Short)
            : base(themes: [AvaloniaTheme], show: false)
        {
            var property = Track(
                new PropertyDatePickerReactive("date", Track(Model))
                {
                    SelectedDateFormat = format,
                    CustomDateFormatString = "yyyy-MM-dd",
                }
            );
            Track(property.Events.Catch<UndoEvent<IViewModel>>(Changes.Add));
            var view = new PropertyDatePickerView { DataContext = property };
            ApplyButton = Assert.IsType<Button>(view.FindControl<Button>("PART_ApplyButton"));
            Status = Assert.IsType<PropertyStatusView>(
                view.FindControl<PropertyStatusView>("PART_Status")
            );
            Picker = Assert.IsType<CalendarDatePicker>(
                view.FindControl<CalendarDatePicker>("PART_Picker")
            );
            AvaloniaCalendar? calendar = null;
            Picker.TemplateApplied += (_, e) =>
                calendar = e.NameScope.Find<AvaloniaCalendar>("PART_Calendar");
            Window.Content = new StackPanel { Children = { view, After } };
            Show();
            Calendar = Assert.IsType<AvaloniaCalendar>(calendar);
            Editor = Picker.GetVisualDescendants().OfType<TextBox>().Single();
        }

        public void Type(string text)
        {
            Flush();
            Editor.Focus();
            Editor.SelectAll();
            Window.KeyTextInput(text);
            Flush();
        }

        public void Enter() => PressKey(Key.Enter, PhysicalKey.Enter);

        public void Escape() => PressKey(Key.Escape, PhysicalKey.Escape);

        public Button Button(string name) =>
            Picker.GetVisualDescendants().OfType<Button>().Single(button => button.Name == name);

        public void Click(Button button)
        {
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
