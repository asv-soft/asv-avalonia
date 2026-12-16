using System.Globalization;
using Asv.Modeling;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Controls.Templates;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.VisualTree;
using R3;
using Xunit;

namespace Asv.Avalonia.Test;

public sealed class PropertyDatePickerViewTest
{
    private static readonly DateTimeOffset LeapDay = new(
        new DateTime(2024, 2, 29),
        TimeSpan.FromHours(14)
    );

    [AvaloniaFact]
    public void Focus_WithBoundProperty_FocusesDatePicker()
    {
        // Arrange
        using var model = new ReactiveProperty<DateTimeOffset?>(LeapDay);
        using var property = new PropertyDatePickerReactive("date", model);
        var before = new Button();
        using var scene = ShowPicker(property, out _, out var picker, before);
        before.Focus();

        // Act
        property.Focus();

        // Assert
        Assert.True(picker.IsKeyboardFocusWithin);
        Assert.Equal(LeapDay, picker.SelectedDate);
    }

    [AvaloniaFact]
    public void Accept_WithNewDay_UpdatesModelOnceWithoutPencil()
    {
        // Arrange
        using var model = new ReactiveProperty<DateTimeOffset?>(LeapDay);
        using var property = new PropertyDatePickerReactive("date", model);
        using var scene = ShowPicker(property, out _, out var picker);
        var publications = 0;
        using var events = property.Events.Catch<UndoEvent<IViewModel>>(_ => publications++);
        var flyout = picker
            .GetTemplateDescendants()
            .OfType<Button>()
            .Single(b => b.Name == "PART_FlyoutButton");
        var popup = picker.GetTemplateDescendants().OfType<Popup>().Single();
        flyout.Focus();
        flyout.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        scene.Flush();
        var presenter = Assert.IsType<DatePickerPresenter>(popup.Child);
        presenter.Date = LeapDay.AddDays(1);
        var accept = presenter
            .GetVisualDescendants()
            .OfType<Button>()
            .Single(b => b.Name == "PART_AcceptButton");

        // Act
        accept.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        scene.Flush();

        // Assert
        Assert.False(popup.IsOpen);
        Assert.Equal(LeapDay.AddDays(1), model.Value);
        Assert.Equal(1, publications);
        Assert.DoesNotContain(
            scene.Window.GetVisualDescendants(),
            x => x is Button { Name: "PART_ApplyDate" }
        );
    }

    [AvaloniaFact]
    public void ClearDate_WithEnterKey_ClearsModel()
    {
        // Arrange
        using var model = new ReactiveProperty<DateTimeOffset?>(LeapDay);
        using var property = new PropertyDatePickerReactive("date", model);
        using var scene = ShowPicker(property, out var view, out var picker);
        var clear = view.GetControl<Button>("PART_ClearDate");
        var focused = clear.Focus();

        // Act
        scene.Window.KeyPress(Key.Enter, RawInputModifiers.None, PhysicalKey.Enter, null);
        scene.Window.KeyRelease(Key.Enter, RawInputModifiers.None, PhysicalKey.Enter, null);

        // Assert
        Assert.True(focused);
        Assert.Null(picker.SelectedDate);
        Assert.Null(model.Value);
    }

    [AvaloniaFact]
    public void DataContext_AfterRebinding_IgnoresPreviousModelChanges()
    {
        // Arrange
        using var model = new ReactiveProperty<DateTimeOffset?>(LeapDay);
        using var property = new PropertyDatePickerReactive("date", model);
        using var otherModel = new ReactiveProperty<DateTimeOffset?>();
        using var otherProperty = new PropertyDatePickerReactive("other-date", otherModel);
        using var scene = ShowPicker(property, out var view, out var picker);
        view.DataContext = otherProperty;

        // Act
        model.Value = LeapDay.AddDays(-1);

        // Assert
        Assert.Null(picker.SelectedDate);
    }

    [AvaloniaFact]
    public void SelectedDate_AfterRebinding_UpdatesOnlyCurrentModel()
    {
        // Arrange
        using var model = new ReactiveProperty<DateTimeOffset?>(LeapDay);
        using var property = new PropertyDatePickerReactive("date", model);
        using var otherModel = new ReactiveProperty<DateTimeOffset?>();
        using var otherProperty = new PropertyDatePickerReactive("other-date", otherModel);
        using var scene = ShowPicker(property, out var view, out var picker);
        view.DataContext = otherProperty;

        // Act
        picker.SelectedDate = LeapDay.AddDays(1);

        // Assert
        Assert.Equal(LeapDay.AddDays(1), otherModel.Value);
        Assert.Equal(LeapDay, model.Value);
    }

    [AvaloniaFact]
    public void Show_WithCustomFormatsAndBounds_ConfiguresNativePicker()
    {
        // Arrange
        using var model = new ReactiveProperty<DateTimeOffset?>(LeapDay);
        using var property = new PropertyDatePickerReactive("date", model)
        {
            DayFormat = "dd",
            MonthFormat = "MM",
            YearFormat = "yy",
            DayVisible = false,
            MinYear = LeapDay.AddYears(-4),
            MaxYear = LeapDay.AddYears(4),
        };

        // Act
        using var scene = ShowPicker(property, out _, out var picker);

        // Assert
        Assert.Equal("dd", picker.DayFormat);
        Assert.Equal("MM", picker.MonthFormat);
        Assert.Equal("yy", picker.YearFormat);
        Assert.False(picker.DayVisible);
        Assert.Equal(property.MinYear, picker.MinYear);
        Assert.Equal(property.MaxYear, picker.MaxYear);
    }

    [AvaloniaTheory]
    [InlineData("ru", "день", "месяц", "год")]
    [InlineData("en", "day", "month", "year")]
    public void ClearDate_WithUiLanguage_RestoresLocalizedPlaceholders(
        string language,
        string day,
        string month,
        string year
    )
    {
        // Arrange
        var original = CultureInfo.CurrentUICulture;
        try
        {
            CultureInfo.CurrentUICulture = CultureInfo.GetCultureInfo(language);
            using var model = new ReactiveProperty<DateTimeOffset?>(LeapDay);
            using var property = new PropertyDatePickerReactive("date", model);
            using var scene = ShowPicker(property, out _, out var picker);
            var parts = picker.GetVisualDescendants().OfType<TextBlock>().ToArray();

            // Act
            picker.Clear();

            // Assert
            Assert.Equal(day, parts.Single(x => x.Name == "PART_DayTextBlock").Text);
            Assert.Equal(month, parts.Single(x => x.Name == "PART_MonthTextBlock").Text);
            Assert.Equal(year, parts.Single(x => x.Name == "PART_YearTextBlock").Text);
        }
        finally
        {
            CultureInfo.CurrentUICulture = original;
        }
    }

    private static UiTestScene ShowPicker(
        PropertyDatePickerReactive property,
        out PropertyDatePickerView view,
        out DatePicker picker,
        Button? before = null
    )
    {
        var scene = new UiTestScene(width: 320, themes: [UiTestScene.AvaloniaTheme], show: false);
        view = new PropertyDatePickerView { DataContext = property };
        scene.Window.Content = before is null
            ? view
            : new StackPanel { Children = { before, view } };
        scene.Show();
        picker = view.GetVisualDescendants().OfType<DatePicker>().Single();
        return scene;
    }
}
