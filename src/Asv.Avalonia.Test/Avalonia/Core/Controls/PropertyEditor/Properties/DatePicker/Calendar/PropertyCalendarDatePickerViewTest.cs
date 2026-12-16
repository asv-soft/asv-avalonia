using Asv.Modeling;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Controls.Templates;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Input;
using Avalonia.Media;
using Avalonia.VisualTree;
using R3;
using Xunit;

namespace Asv.Avalonia.Test;

public sealed class PropertyCalendarDatePickerViewTest
{
    private static readonly DateTime LeapDay = new(2024, 2, 29);

    [AvaloniaFact]
    public void Focus_WithBoundProperty_FocusesDateInput()
    {
        // Arrange
        using var scene = new Scene();
        scene.After.Focus();

        // Act
        scene.Property.Focus();

        // Assert
        Assert.True(scene.Input.IsFocused);
    }

    [AvaloniaFact]
    public void Open_WithConfiguredOptions_AppliesNativePickerSettings()
    {
        // Arrange
        using var scene = new Scene();

        // Act
        scene.Picker.IsDropDownOpen = true;

        // Assert
        Assert.Equal(CalendarDatePickerFormat.Custom, scene.Picker.SelectedDateFormat);
        Assert.Equal("yyyy-MM-dd", scene.Picker.CustomDateFormatString);
        Assert.Equal("Pick a day", scene.Picker.PlaceholderText);
        Assert.Equal(DayOfWeek.Thursday, scene.Picker.FirstDayOfWeek);
        Assert.True(scene.Picker.IsTodayHighlighted);
        Assert.Equal(new DateTime(2024, 1, 1), scene.Picker.DisplayDateStart);
        Assert.Equal(new DateTime(2024, 12, 31), scene.Picker.DisplayDateEnd);
        var blackout = scene.Picker.BlackoutDates;
        ArgumentNullException.ThrowIfNull(blackout);
        Assert.True(blackout.Contains(new DateTime(2024, 3, 7)));
    }

    [AvaloniaFact]
    public void Pencil_DuringEditing_ReplacesStatusUntilCancelled()
    {
        // Arrange
        using var scene = new Scene();
        var statusCenter = scene.Status.Bounds.Center.X;
        var initial = (scene.Picker.Bounds, scene.Clear.Bounds);

        // Act
        scene.TypeDate("2024-03-01");
        scene.Flush();
        var statusVisible = scene.Status.IsVisible;
        var pencilCenter = scene.Pencil.Bounds.Center.X;
        var editing = (scene.Picker.Bounds, scene.Clear.Bounds);
        scene.Escape();
        scene.Flush();

        // Assert
        Assert.False(statusVisible);
        Assert.Equal(statusCenter, pencilCenter);
        Assert.Equal(initial, editing);
        Assert.True(scene.Status.IsVisible);
        Assert.False(scene.Pencil.IsVisible);
        Assert.Equal(statusCenter, scene.Status.Bounds.Center.X);
        Assert.Equal(initial, (scene.Picker.Bounds, scene.Clear.Bounds));
    }

    [AvaloniaFact]
    public void Pencil_WithModelError_ShowsStatusWithoutLosingDraft()
    {
        // Arrange
        using var scene = new Scene();
        scene.TypeDate("2024-03-01");
        scene.Flush();

        // Act
        scene.Model.OnErrorResume(new InvalidOperationException("Date unavailable"));
        scene.Flush();

        // Assert
        Assert.True(scene.Status.IsVisible);
        Assert.False(scene.Pencil.IsVisible);
        Assert.False(scene.Property.IsSync);
        Assert.Equal("2024-03-01", scene.Input.Text);
        Assert.Equal(LeapDay, scene.Model.Value);
    }

    [AvaloniaFact]
    public void Pencil_AfterDeletingAndCancellingText_TracksPendingInput()
    {
        // Arrange
        using var scene = new Scene();
        var initial = scene.Pencil.IsVisible;
        scene.Input.Focus();
        scene.Input.SelectAll();

        // Act
        scene.Window.KeyPress(Key.Back, RawInputModifiers.None, PhysicalKey.Backspace, null);
        scene.Window.KeyRelease(Key.Back, RawInputModifiers.None, PhysicalKey.Backspace, null);
        scene.Flush();
        var pending = scene.Pencil.IsVisible;
        scene.Escape();

        // Assert
        Assert.False(initial);
        Assert.True(pending);
        Assert.False(scene.Pencil.IsVisible);
        Assert.Equal(LeapDay, scene.Model.Value);
        Assert.Equal(0, scene.Publications);
    }

    [AvaloniaFact]
    public void Open_WithPendingSelection_KeepsDraftWhileCalendarHasFocus()
    {
        // Arrange
        using var scene = new Scene();
        scene.Input.Focus();
        scene.Picker.SelectedDate = LeapDay.AddDays(1);
        scene.Flush();

        // Act
        scene.PreviewTwoDaysAhead();

        // Assert
        Assert.True(scene.Pencil.IsVisible);
        Assert.Equal(LeapDay, scene.Model.Value);
        Assert.Equal(0, scene.Publications);
    }

    [AvaloniaFact]
    public void Close_AfterCalendarNavigation_StagesSelectionUntilConfirmed()
    {
        // Arrange
        using var scene = new Scene();
        scene.Input.Focus();
        scene.PreviewTwoDaysAhead();

        // Act
        scene.Picker.IsDropDownOpen = false;
        scene.Flush();

        // Assert
        Assert.Equal(LeapDay.AddDays(2), scene.Picker.SelectedDate);
        Assert.True(scene.Pencil.IsVisible);
        Assert.Equal(LeapDay, scene.Model.Value);
        Assert.Equal(0, scene.Publications);
    }

    [AvaloniaFact]
    public void Pencil_WithTypedDate_CommitsOnceOnClick()
    {
        // Arrange
        using var scene = new Scene();
        scene.TypeDate("2024-03-01");
        scene.Flush();
        var pencil = scene.Pencil;
        var point = Assert.IsType<Point>(pencil.TranslatePoint(new Point(8, 8), scene.Window));
        var wasVisible = pencil.IsVisible;

        // Act
        scene.Window.MouseDown(point, MouseButton.Left);
        scene.Flush();
        var beforeClick = scene.Model.Value;
        scene.Window.MouseUp(point, MouseButton.Left);
        scene.Flush();

        // Assert
        Assert.True(wasVisible);
        Assert.Equal(LeapDay, beforeClick);
        Assert.Equal(LeapDay.AddDays(1), scene.Model.Value);
        Assert.Equal(1, scene.Publications);
        Assert.False(pencil.IsVisible);
    }

    [AvaloniaFact]
    public void Escape_AfterCalendarSelection_RestoresOriginalDate()
    {
        // Arrange
        using var scene = new Scene();
        scene.Input.Focus();
        scene.Picker.SelectedDate = LeapDay.AddDays(1);
        scene.Flush();
        var before = scene.Model.Value;

        // Act
        scene.Escape();

        // Assert
        Assert.Equal(LeapDay, before);
        Assert.Equal(LeapDay, scene.Picker.SelectedDate);
        Assert.Equal(0, scene.Publications);
    }

    [AvaloniaTheory]
    [InlineData(false)]
    [InlineData(true)]
    public void ClickOutside_WithTypedDate_CommitsOnce(bool clickHeader)
    {
        // Arrange
        using var scene = new Scene();
        scene.TypeDate("2024-03-01");
        scene.Flush();
        scene.Click(scene.Input);
        var before = scene.Model.Value;

        // Act
        scene.Click(clickHeader ? scene.View : scene.Background);

        // Assert
        Assert.Equal(LeapDay, before);
        Assert.Equal(LeapDay.AddDays(1), scene.Model.Value);
        Assert.False(scene.Pencil.IsVisible);
        Assert.Equal(1, scene.Publications);
    }

    [AvaloniaFact]
    public void ClickOutside_AfterCalendarSelection_CommitsOnlyTheSelectedDay()
    {
        // Arrange
        using var scene = new Scene();
        scene.TypeDate("2024-02-20");
        scene.Flush();
        scene.Click(scene.Picker.GetTemplateDescendants().OfType<Button>().Single());
        var popup = scene.Picker.GetTemplateDescendants().OfType<Popup>().Single();
        var calendar = Assert.IsType<Calendar>(popup.Child);
        var day = calendar
            .GetVisualDescendants()
            .OfType<CalendarDayButton>()
            .Single(button => button.DataContext is DateTime date && date.Day == 17);
        scene.Click(day);
        var before = scene.Model.Value;

        // Act
        scene.Click(scene.Background);

        // Assert
        Assert.Equal(LeapDay, before);
        Assert.Equal(new DateTime(2024, 2, 17), scene.Model.Value);
        Assert.False(scene.Pencil.IsVisible);
        Assert.Equal(1, scene.Publications);
    }

    [AvaloniaFact]
    public void ClickInput_WithCalendarOpen_LeavesDraftCancellable()
    {
        // Arrange
        using var scene = new Scene();
        scene.TypeDate("2024-02-20");
        scene.Flush();
        scene.Click(scene.Picker.GetTemplateDescendants().OfType<Button>().Single());
        var wasOpen = scene.Picker.IsDropDownOpen;

        // Act
        scene.Click(scene.Input);
        var pending = scene.Pencil.IsVisible;
        scene.Escape();

        // Assert
        Assert.True(wasOpen);
        Assert.True(pending);
        Assert.Equal(LeapDay, scene.Picker.SelectedDate);
        Assert.Equal(LeapDay, scene.Model.Value);
        Assert.Equal(0, scene.Publications);
    }

    [AvaloniaFact]
    public void ClickOutside_WithTextEditedWhileCalendarOpen_CommitsOnlyFinalDate()
    {
        // Arrange
        using var scene = new Scene();
        scene.TypeDate("2024-02-20");
        scene.Flush();
        scene.Window.KeyPress(Key.Down, RawInputModifiers.Alt, PhysicalKey.ArrowDown, null);
        scene.Window.KeyRelease(Key.Down, RawInputModifiers.Alt, PhysicalKey.ArrowDown, null);
        scene.Flush();
        scene.TypeDate("2024-02-24");
        scene.Flush();
        var wasOpen = scene.Picker.IsDropDownOpen;

        // Act
        scene.Click(scene.Background);

        // Assert
        Assert.True(wasOpen);
        Assert.False(scene.Picker.IsDropDownOpen);
        Assert.Equal(new DateTime(2024, 2, 24), scene.Model.Value);
        Assert.False(scene.Pencil.IsVisible);
        Assert.Equal(1, scene.Publications);
    }

    [AvaloniaFact]
    public void ClearDate_InsideTextBox_StagesClearUntilCancelled()
    {
        // Arrange
        using var scene = new Scene();
        var initial = scene.Picker.Bounds;

        // Act
        scene.Click(scene.Clear);
        var cleared = scene.Picker.SelectedDate;
        var pending = scene.Pencil.IsVisible;
        var clearVisible = scene.Clear.IsVisible;
        scene.Escape();
        scene.Flush();

        // Assert
        Assert.Same(scene.Clear, scene.Input.InnerRightContent);
        Assert.Null(cleared);
        Assert.True(pending);
        Assert.False(clearVisible);
        Assert.True(scene.Clear.IsVisible);
        Assert.Equal(initial, scene.Picker.Bounds);
        Assert.Equal(LeapDay, scene.Picker.SelectedDate);
        Assert.Equal(LeapDay, scene.Model.Value);
        Assert.Equal(0, scene.Publications);
    }

    [AvaloniaFact]
    public void ClickOutside_AfterClearing_CommitsEmptyDateOnce()
    {
        // Arrange
        using var scene = new Scene();
        scene.Click(scene.Clear);
        var before = scene.Model.Value;

        // Act
        scene.Click(scene.Background);

        // Assert
        Assert.Equal(LeapDay, before);
        Assert.Null(scene.Model.Value);
        Assert.False(scene.Pencil.IsVisible);
        Assert.Equal(1, scene.Publications);
    }

    [AvaloniaFact]
    public void ClickOutside_WithInvalidDate_RestoresOriginalWithoutPublishing()
    {
        // Arrange
        using var scene = new Scene();
        scene.TypeDate("2024-02-31");
        scene.Flush();

        // Act
        scene.Click(scene.Background);

        // Assert
        Assert.Equal("2024-02-29", scene.Input.Text);
        Assert.Equal(LeapDay, scene.Model.Value);
        Assert.False(scene.Pencil.IsVisible);
        Assert.Equal(0, scene.Publications);
    }

    [AvaloniaFact]
    public void LostFocus_AfterTyping_CommitsOnceOnLeavingRow()
    {
        // Arrange
        using var scene = new Scene();
        scene.TypeDate("2024-03-01");

        // Act
        scene.After.Focus();
        scene.Flush();

        // Assert
        Assert.Equal(LeapDay.AddDays(1), scene.Model.Value);
        Assert.Equal(1, scene.Publications);
    }

    [AvaloniaFact]
    public void Enter_WithCustomDateFormat_CommitsTypedDateOnce()
    {
        // Arrange
        using var scene = new Scene();
        scene.TypeDate("2024-03-01");
        var beforeEnter = scene.Model.Value;

        // Act
        scene.Enter();

        // Assert
        Assert.Equal(LeapDay, beforeEnter);
        Assert.Equal(new DateTime(2024, 3, 1), scene.Model.Value);
        Assert.Equal(1, scene.Publications);
    }

    [AvaloniaTheory]
    [InlineData("2024-02-30")]
    [InlineData("2024-03-07")]
    [InlineData("2023-12-31")]
    [InlineData("2025-01-01")]
    public void Enter_WithInvalidOrBlackedOutDate_RestoresSelectionWithoutPublishing(string text)
    {
        // Arrange
        using var scene = new Scene();
        scene.TypeDate(text);

        // Act
        scene.Enter();

        // Assert
        Assert.Equal("2024-02-29", scene.Input.Text);
        Assert.Equal(LeapDay, scene.Model.Value);
        Assert.Equal(0, scene.Publications);
    }

    [AvaloniaFact]
    public void Enter_WithInvalidTextAfterClearing_DiscardsDraftWithoutPublishing()
    {
        // Arrange
        using var scene = new Scene();
        scene.Clear.Focus();
        scene.Enter();
        scene.TypeDate("2024-02-31");

        // Act
        scene.Enter();

        // Assert
        Assert.Equal(LeapDay, scene.Model.Value);
        Assert.Equal("2024-02-29", scene.Input.Text);
        Assert.False(scene.Pencil.IsVisible);
        Assert.Equal(0, scene.Publications);
    }

    [AvaloniaTheory]
    [InlineData(false)]
    [InlineData(true)]
    public void Model_WithEmptyVisibleSelection_DiscardsPendingText(bool useBlackoutDate)
    {
        // Arrange
        using var scene = new Scene();
        DateTime? external = useBlackoutDate ? new DateTime(2024, 3, 7) : null;
        scene.Clear.Focus();
        scene.Enter();
        scene.TypeDate("2024-03-02");
        scene.Flush();

        // Act
        scene.Model.Value = external;
        scene.Flush();
        var text = scene.Input.Text;
        scene.After.Focus();
        scene.Flush();

        // Assert
        Assert.True(string.IsNullOrEmpty(text));
        Assert.Null(scene.Picker.SelectedDate);
        Assert.Equal(external, scene.Model.Value);
        Assert.False(scene.Pencil.IsVisible);
        Assert.Equal(0, scene.Publications);
    }

    [AvaloniaFact]
    public void Enter_AfterClearing_ConfirmsEmptyDateOnce()
    {
        // Arrange
        using var scene = new Scene();
        scene.Clear.Focus();
        scene.Enter();
        var before = scene.Model.Value;
        var parentReceivedEnter = false;
        scene.Window.KeyDown += (_, e) => parentReceivedEnter |= e.Key == Key.Enter;

        // Act
        scene.Enter();

        // Assert
        Assert.Equal(LeapDay, before);
        Assert.False(parentReceivedEnter);
        Assert.Null(scene.Model.Value);
        Assert.Null(scene.Picker.SelectedDate);
        Assert.Equal(string.Empty, scene.Input.Text);
        Assert.Equal(1, scene.Publications);
    }

    [AvaloniaFact]
    public void Enter_AfterArrowNavigation_CommitsOnlyFinalDate()
    {
        // Arrange
        using var scene = new Scene();
        scene.PreviewTwoDaysAhead();
        var beforeEnter = scene.Model.Value;

        // Act
        scene.Enter();

        // Assert
        Assert.Equal(LeapDay, beforeEnter);
        Assert.False(scene.Picker.IsDropDownOpen);
        Assert.Equal(new DateTime(2024, 3, 2), scene.Model.Value);
        Assert.Equal(1, scene.Publications);
    }

    [AvaloniaFact]
    public void Escape_AfterArrowNavigation_DiscardsPreviewWithoutPublishing()
    {
        // Arrange
        using var scene = new Scene();
        scene.PreviewTwoDaysAhead();
        var preview = scene.Picker.SelectedDate;

        // Act
        scene.Escape();

        // Assert
        Assert.Equal(new DateTime(2024, 3, 2), preview);
        Assert.False(scene.Picker.IsDropDownOpen);
        Assert.Equal(LeapDay, scene.Picker.SelectedDate);
        Assert.Equal(LeapDay, scene.Model.Value);
        Assert.Equal(0, scene.Publications);
    }

    [AvaloniaFact]
    public void LostFocus_AfterRapidModelClear_KeepsSelectionEmpty()
    {
        // Arrange
        using var scene = new Scene();
        scene.Input.Focus();
        scene.Model.Value = new DateTime(2024, 3, 1);
        scene.Model.Value = null;
        scene.Flush();

        // Act
        scene.After.Focus();

        // Assert
        Assert.True(scene.After.IsFocused);
        Assert.False(scene.Pencil.IsVisible);
        Assert.Equal(string.Empty, scene.Input.Text);
        Assert.Null(scene.Picker.SelectedDate);
        Assert.Null(scene.Model.Value);
        Assert.Equal(0, scene.Publications);
    }

    [AvaloniaFact]
    public void Escape_AfterExternalUpdate_KeepsLatestModelDate()
    {
        // Arrange
        using var scene = new Scene();
        scene.PreviewTwoDaysAhead();
        var latest = new DateTime(2024, 4, 5);
        scene.Model.Value = latest;
        scene.Flush();

        // Act
        scene.Escape();

        // Assert
        Assert.Equal(latest, scene.Model.Value);
        Assert.Equal(latest, scene.Picker.SelectedDate);
        Assert.Equal(0, scene.Publications);
    }

    [AvaloniaFact]
    public async Task Undo_AfterTypedChange_RestoresOriginalTextAndTime()
    {
        // Arrange
        using var scene = new Scene();
        using var history = new UndoHistory<IViewModel>(
            scene.Property,
            new InMemoryUndoHistoryStore()
        );
        var original = LeapDay.AddHours(8);
        scene.Model.Value = original;
        scene.Flush();
        scene.TypeDate("2024-03-01");
        scene.Enter();
        var edited = scene.Model.Value;

        // Act
        await history.UndoAsync(TestContext.Current.CancellationToken);
        scene.Flush();

        // Assert
        Assert.Equal(original.AddDays(1), edited);
        Assert.Equal(original, scene.Model.Value);
        Assert.Equal("2024-02-29", scene.Input.Text);
        Assert.Equal(1, scene.Publications);
    }

    [AvaloniaFact]
    public void DataContext_AfterRebinding_ReplacesSelectionAndBlackoutDates()
    {
        // Arrange
        using var scene = new Scene();
        using var model = new ReactiveProperty<DateTime?>(new DateTime(2024, 3, 7));
        using var other = new PropertyCalendarDatePickerReactive("other", model)
        {
            BlackoutDates = [new CalendarDateRange(LeapDay)],
        };

        // Act
        scene.View.DataContext = other;
        scene.Flush();

        // Assert
        var dates = scene.Picker.BlackoutDates;
        ArgumentNullException.ThrowIfNull(dates);
        Assert.True(dates.Contains(LeapDay));
        Assert.False(dates.Contains(new DateTime(2024, 3, 7)));
        Assert.Equal(model.Value, scene.Picker.SelectedDate);
        Assert.Equal(LeapDay, scene.Model.Value);
        Assert.Equal(0, scene.Publications);
    }

    [AvaloniaFact]
    public void Escape_WithPendingText_CancelsEditBeforeFocusLeaves()
    {
        // Arrange
        using var scene = new Scene();
        scene.TypeDate("2024-03-01");

        // Act
        scene.Escape();
        scene.After.Focus();
        scene.Flush();

        // Assert
        Assert.Equal("2024-02-29", scene.Input.Text);
        Assert.Equal(LeapDay, scene.Model.Value);
        Assert.Equal(0, scene.Publications);
    }

    [AvaloniaFact]
    public void Escape_WithEmptyInitialDate_DiscardsTypedText()
    {
        // Arrange
        using var scene = new Scene();
        scene.Model.Value = null;
        scene.Flush();
        scene.TypeDate("2024-03-01");

        // Act
        scene.Escape();
        scene.After.Focus();
        scene.Flush();

        // Assert
        Assert.Null(scene.Model.Value);
        Assert.True(string.IsNullOrEmpty(scene.Input.Text));
        Assert.Equal(0, scene.Publications);
    }

    [AvaloniaFact]
    public void Close_WithBlockedExternalDate_PreservesSharedModelWithoutPublishing()
    {
        // Arrange
        using var scene = new Scene();
        scene.Picker.IsDropDownOpen = true;
        scene.Flush();
        var blocked = new DateTime(2024, 3, 7);
        scene.Model.Value = blocked;
        scene.Flush();

        // Act
        scene.Picker.IsDropDownOpen = false;
        scene.Flush();

        // Assert
        Assert.Equal(blocked, scene.Model.Value);
        Assert.Null(scene.Picker.SelectedDate);
        Assert.Equal(0, scene.Publications);
    }

    [AvaloniaFact]
    public void DataContext_WithBlockedInitialDate_KeepsModelWithoutSelectingBlockedDay()
    {
        // Arrange
        using var scene = new Scene();
        using var model = new ReactiveProperty<DateTime?>(LeapDay);
        using var other = new PropertyCalendarDatePickerReactive("other", model)
        {
            BlackoutDates = [new CalendarDateRange(LeapDay)],
        };

        // Act
        scene.View.DataContext = other;
        scene.Flush();

        // Assert
        Assert.Null(scene.Picker.SelectedDate);
        Assert.Equal(LeapDay, model.Value);
    }

    private sealed class Scene : UiTestScene
    {
        public Scene()
            : base(width: 500, themes: [AvaloniaTheme], show: false)
        {
            Model = Track(new ReactiveProperty<DateTime?>(LeapDay));
            Property = Track(
                new PropertyCalendarDatePickerReactive("date", Model)
                {
                    ShortHeader = "Calendar",
                    SelectedDateFormat = CalendarDatePickerFormat.Custom,
                    CustomDateFormatString = "yyyy-MM-dd",
                    PlaceholderText = "Pick a day",
                    FirstDayOfWeek = DayOfWeek.Thursday,
                    IsTodayHighlighted = true,
                    DisplayDateStart = new DateTime(2024, 1, 1),
                    DisplayDateEnd = new DateTime(2024, 12, 31),
                    BlackoutDates = [new CalendarDateRange(new DateTime(2024, 3, 7))],
                }
            );
            Track(Property.Events.Catch<UndoEvent<IViewModel>>(_ => Publications++));
            View = new PropertyCalendarDatePickerView { DataContext = Property };
            Window.Content = new StackPanel { Children = { View, After, Background } };
            Show();
            Picker = View.GetVisualDescendants().OfType<CalendarDatePicker>().Single();
            Input = Picker.GetTemplateDescendants().OfType<TextBox>().Single();
            Clear = View.GetVisualDescendants()
                .OfType<Button>()
                .Single(x => x.Name == "PART_ClearDate");
            Pencil = View.GetControl<Button>("PART_ApplyDate");
            Status = View.GetVisualDescendants().OfType<PropertyStatusView>().Single();
        }

        public ReactiveProperty<DateTime?> Model { get; }
        public PropertyCalendarDatePickerView View { get; }
        public PropertyCalendarDatePickerReactive Property { get; }
        public CalendarDatePicker Picker { get; }
        public TextBox Input { get; }
        public Button Clear { get; }
        public Button Pencil { get; }
        public PropertyStatusView Status { get; }
        public Button After { get; } = new() { Content = "After" };
        public Border Background { get; } = new() { Height = 40, Background = Brushes.Transparent };
        public int Publications { get; private set; }

        public void Click(Control control)
        {
            var point = Assert.IsType<Point>(
                control.TranslatePoint(new Point(10, control.Bounds.Height / 2), Window)
            );
            Window.MouseDown(point, MouseButton.Left);
            Window.MouseUp(point, MouseButton.Left);
            Flush();
        }

        public void TypeDate(string text)
        {
            Input.Focus();
            Input.SelectAll();
            Window.KeyTextInput(text);
        }

        public void PreviewTwoDaysAhead()
        {
            Picker.IsDropDownOpen = true;
            Flush();
            var popup = Picker.GetTemplateDescendants().OfType<Popup>().Single();
            var calendar = Assert.IsType<Calendar>(popup.Child);
            calendar.Focusable = true;
            calendar.Focus();
            PressKey(Key.Right, PhysicalKey.ArrowRight);
            PressKey(Key.Right, PhysicalKey.ArrowRight);
        }

        public void Enter() => PressKey(Key.Enter, PhysicalKey.Enter);

        public void Escape() => PressKey(Key.Escape, PhysicalKey.Escape);
    }
}
