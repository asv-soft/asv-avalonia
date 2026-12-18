using System.Globalization;
using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Data;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Input;
using Avalonia.VisualTree;
using R3;
using Xunit;

namespace Asv.Avalonia.Test;

public sealed class CalendarEditorTest
{
    private static readonly DateOnly LeapDay = new(2024, 2, 29);

    [AvaloniaFact]
    public void Enter_OnAdjacentDay_RepeatedEnterKeepsTheChosenDate()
    {
        // Arrange
        var editor = new CalendarEditor
        {
            Culture = CultureInfo.InvariantCulture,
            SelectedDate = LeapDay,
        };
        using var scene = new Scene(editor);
        var march = LeapDay.AddDays(1);
        scene.Day(march).Focus(NavigationMethod.Tab);

        // Act
        scene.Enter();
        var focused = scene.Day(march).Classes.Contains(":focus-visible");
        scene.Enter();

        // Assert
        Assert.Equal(march, editor.SelectedDate);
        Assert.True(focused);
    }

    [AvaloniaFact]
    public void Click_OnAdjacentDay_SpaceKeepsTheChosenDate()
    {
        // Arrange
        var editor = new CalendarEditor
        {
            Culture = CultureInfo.InvariantCulture,
            SelectedDate = LeapDay,
        };
        using var scene = new Scene(editor);
        var march = LeapDay.AddDays(1);

        // Act
        scene.Click(scene.Day(march));
        var focused = scene.Day(march).IsFocused;
        scene.Space();

        // Assert
        Assert.Equal(march, editor.SelectedDate);
        Assert.True(focused);
    }

    [AvaloniaFact]
    public void ChangeCulture_WithSameNameAndDifferentCalendar_RefreshesHeaderAndDays()
    {
        // Arrange
        var date = new DateOnly(2024, 3, 20);
        var gregorian = new CultureInfo("fa-IR");
        gregorian.DateTimeFormat.Calendar = new GregorianCalendar();
        var persian = new CultureInfo("fa-IR");
        persian.DateTimeFormat.Calendar = new PersianCalendar();
        var editor = new CalendarEditor { Culture = gregorian, SelectedDate = date };
        using var scene = new Scene(editor);

        // Act
        editor.Culture = persian;
        scene.Flush();

        // Assert
        Assert.Equal(date.ToString("Y", persian), scene.Header);
        Assert.Equal("1", scene.Day(date).Content);
        Assert.Equal(date, editor.SelectedDate);
    }

    [AvaloniaFact]
    public void BindCulture_WithSameNameAndDifferentWeekStart_RealignsWeekdays()
    {
        // Arrange
        var sunday = new CultureInfo("en-US");
        sunday.DateTimeFormat.FirstDayOfWeek = DayOfWeek.Sunday;
        var monday = new CultureInfo("en-US");
        monday.DateTimeFormat.FirstDayOfWeek = DayOfWeek.Monday;
        using var model = new BindableReactiveProperty<CultureInfo>(sunday);
        var editor = new CalendarEditor { DataContext = model, SelectedDate = LeapDay };
        editor.Bind(CalendarEditor.CultureProperty, new Binding(nameof(model.Value)));
        using var scene = new Scene(editor);

        // Act
        var initial = scene.FirstDay.DayOfWeek;
        model.OnNext(monday);
        scene.Flush();

        // Assert
        Assert.Equal(DayOfWeek.Sunday, initial);
        Assert.Same(monday, editor.Culture);
        Assert.Equal(DayOfWeek.Monday, scene.FirstDay.DayOfWeek);
        Assert.Equal(monday.DateTimeFormat.GetShortestDayName(DayOfWeek.Monday), scene.FirstLabel);
        Assert.Equal(LeapDay, editor.SelectedDate);
    }

    [AvaloniaFact]
    public void SelectDay_WithCustomButtonTag_UsesTheCalendarDate()
    {
        // Arrange
        var editor = new CalendarEditor { DefaultDate = LeapDay };
        using var scene = new Scene(editor);
        var button = scene.Day(LeapDay);
        button.Tag = "custom";

        // Act
        scene.Click(button);

        // Assert
        Assert.Equal(LeapDay, editor.SelectedDate);
        Assert.Equal("custom", button.Tag);
        Assert.Contains(":selected", button.Classes);
    }

    [AvaloniaFact]
    public void ChangeCulture_WithSelectedDate_UpdatesTheMonthAndRetainsSelection()
    {
        // Arrange
        var date = new DateOnly(2024, 3, 20);
        var editor = new CalendarEditor
        {
            Culture = CultureInfo.InvariantCulture,
            SelectedDate = date,
        };
        using var scene = new Scene(editor);
        var gregorianDay = scene.Day(date).Content;

        // Act
        editor.Culture = CultureInfo.GetCultureInfo("fa-IR");
        scene.Flush();

        // Assert
        Assert.Equal("20", gregorianDay);
        Assert.Equal("1", scene.Day(date).Content);
        Assert.Equal(date, editor.SelectedDate);
        Assert.Contains(":selected", scene.Day(date).Classes);
    }

    [AvaloniaFact]
    public void SelectDay_WithDefaultDate_UpdatesModelAndRetainsBinding()
    {
        // Arrange
        using var model = new BindableReactiveProperty<DateOnly?>(null);
        var editor = new CalendarEditor { DefaultDate = LeapDay, DataContext = model };
        editor.Bind(CalendarEditor.SelectedDateProperty, new Binding(nameof(model.Value)));
        using var scene = new Scene(editor);

        // Act
        var initial = model.Value;
        scene.Click(scene.Day(LeapDay));
        var selected = model.Value;
        model.Value = LeapDay.AddDays(1);
        scene.Flush();

        // Assert
        Assert.Null(initial);
        Assert.Equal(LeapDay, selected);
        Assert.Contains(":selected", scene.Day(LeapDay.AddDays(1)).Classes);
    }

    [AvaloniaTheory]
    [InlineData("ru-RU", DayOfWeek.Monday)]
    [InlineData("en-US", DayOfWeek.Sunday)]
    public void WeekStart_WithCultureAndOverride_AlignsLabelsAndDays(string name, DayOfWeek first)
    {
        // Arrange
        var culture = CultureInfo.GetCultureInfo(name);
        var editor = new CalendarEditor { Culture = culture, SelectedDate = LeapDay };
        using var scene = new Scene(editor);

        // Act
        var firstLabel = scene.FirstLabel;
        var firstDay = scene.FirstDay;
        editor.FirstDayOfWeek = DayOfWeek.Saturday;
        scene.Flush();

        // Assert
        Assert.Equal(culture.DateTimeFormat.GetShortestDayName(first), firstLabel);
        Assert.Equal(first, firstDay.DayOfWeek);
        Assert.Equal(
            culture.DateTimeFormat.GetShortestDayName(DayOfWeek.Saturday),
            scene.FirstLabel
        );
        Assert.Equal(DayOfWeek.Saturday, scene.FirstDay.DayOfWeek);
        Assert.Equal(LeapDay, editor.SelectedDate);
    }

    [AvaloniaFact]
    public void Navigate_WithPersianCalendar_ShowsNextMonthWithoutSelecting()
    {
        // Arrange
        var culture = CultureInfo.GetCultureInfo("fa-IR");
        var newYear = new DateOnly(2024, 3, 20);
        var editor = new CalendarEditor { Culture = culture, SelectedDate = newYear.AddDays(-1) };
        using var scene = new Scene(editor);

        // Act
        scene.Click(scene.Button("PART_NextButton"));

        // Assert
        Assert.Equal(newYear.AddDays(-1), editor.SelectedDate);
        Assert.Equal(newYear.ToString("Y", culture), scene.Header);
        Assert.Equal("1", scene.Day(newYear).Content);
        Assert.Equal(
            newYear.ToString("D", culture),
            AutomationProperties.GetName(scene.Day(newYear))
        );
    }

    [AvaloniaFact]
    public void SelectDay_WithRangeAndExclusions_DisablesOnlyBlockedDays()
    {
        // Arrange
        var editor = new CalendarEditor { SelectedDate = LeapDay };
        using var scene = new Scene(editor);

        // Act
        editor.MinDate = LeapDay.AddDays(-4);
        editor.MaxDate = LeapDay;
        editor.BlackoutDates = [(LeapDay.AddDays(-3), LeapDay.AddDays(-2))];
        scene.Flush();
        scene.Click(scene.Day(LeapDay.AddDays(-2)));

        // Assert
        Assert.False(scene.Day(LeapDay.AddDays(-5)).IsEnabled);
        Assert.True(scene.Day(LeapDay.AddDays(-4)).IsEnabled);
        Assert.False(scene.Day(LeapDay.AddDays(-3)).IsEnabled);
        Assert.False(scene.Day(LeapDay.AddDays(-2)).IsEnabled);
        Assert.True(scene.Day(LeapDay).IsEnabled);
        Assert.Equal(LeapDay, editor.SelectedDate);
    }

    [AvaloniaFact]
    public void Today_WithHighlightDisabled_StillSelectsToday()
    {
        // Arrange
        var today = DateOnly.FromDateTime(DateTime.Today);
        var editor = new CalendarEditor();
        using var scene = new Scene(editor);

        // Act
        var highlighted = scene.Day(today).Classes.Contains(":today");
        editor.IsTodayHighlighted = false;
        scene.Click(scene.Button("PART_TodayButton"));

        // Assert
        Assert.True(highlighted);
        Assert.DoesNotContain(":today", scene.Day(today).Classes);
        Assert.Equal(today, editor.SelectedDate);
    }

    [AvaloniaFact]
    public void Today_WithExcludedDate_PreservesSelection()
    {
        // Arrange
        var today = DateOnly.FromDateTime(DateTime.Today);
        var editor = new CalendarEditor { BlackoutDates = [(today, today)] };
        using var scene = new Scene(editor);

        // Act
        scene.Click(scene.Button("PART_TodayButton"));

        // Assert
        Assert.False(scene.Button("PART_TodayButton").IsEnabled);
        Assert.False(scene.Day(today).IsEnabled);
        Assert.Null(editor.SelectedDate);
    }

    [AvaloniaFact]
    public void SelectDay_InAdjacentMonth_ChangesVisibleMonthAndSelection()
    {
        // Arrange
        var editor = new CalendarEditor
        {
            Culture = CultureInfo.InvariantCulture,
            SelectedDate = LeapDay,
        };
        using var scene = new Scene(editor);
        var march = LeapDay.AddDays(1);

        // Act
        var adjacent = scene.Day(march).Classes.Contains(":inactive");
        scene.Click(scene.Day(march));

        // Assert
        Assert.True(adjacent);
        Assert.Equal(march, editor.SelectedDate);
        Assert.Equal(march.ToString("Y", CultureInfo.InvariantCulture), scene.Header);
        Assert.DoesNotContain(":inactive", scene.Day(march).Classes);
    }

    [AvaloniaFact]
    public void Navigate_OutsideSelectionLimits_ShowsDisabledDaysAndAllowsReturn()
    {
        // Arrange
        var editor = new CalendarEditor
        {
            SelectedDate = LeapDay,
            MinDate = LeapDay,
            MaxDate = LeapDay,
        };
        using var scene = new Scene(editor);

        // Act
        scene.Click(scene.Button("PART_NextButton"));
        var marchEnabled = scene.Day(LeapDay.AddDays(1)).IsEnabled;
        scene.Click(scene.Button("PART_PreviousButton"));
        scene.Click(scene.Button("PART_PreviousButton"));

        // Assert
        Assert.False(marchEnabled);
        Assert.False(scene.Day(new DateOnly(2024, 1, 1)).IsEnabled);
        Assert.Equal(LeapDay, editor.SelectedDate);
    }

    [AvaloniaTheory]
    [InlineData("en-US")]
    [InlineData("ar-SA")]
    [InlineData("fa-IR")]
    public void Navigate_AtCalendarLimits_StopsAtSupportedDates(string name)
    {
        // Arrange
        var culture = CultureInfo.GetCultureInfo(name);
        var calendar = culture.DateTimeFormat.Calendar;
        var first = DateOnly.FromDateTime(calendar.MinSupportedDateTime);
        var last = DateOnly.FromDateTime(calendar.MaxSupportedDateTime);
        var editor = new CalendarEditor { Culture = culture, SelectedDate = first };
        using var scene = new Scene(editor);

        // Act
        var canGoBack = scene.Button("PART_PreviousButton").IsEnabled;
        var firstEnabled = scene.Day(first).IsEnabled;
        editor.SelectedDate = last;
        scene.Flush();

        // Assert
        Assert.False(canGoBack);
        Assert.True(firstEnabled);
        Assert.False(scene.Button("PART_NextButton").IsEnabled);
        Assert.True(scene.Day(last).IsEnabled);
    }

    [AvaloniaFact]
    public void Clear_WithDefaultDate_ReturnsToDefaultMonthWithoutSelecting()
    {
        // Arrange
        var editor = new CalendarEditor
        {
            SelectedDate = LeapDay.AddYears(1),
            DefaultDate = LeapDay,
        };
        using var scene = new Scene(editor);

        // Act
        scene.Click(scene.Button("PART_ClearButton"));

        // Assert
        Assert.Null(editor.SelectedDate);
        Assert.DoesNotContain(":selected", scene.Day(LeapDay).Classes);
    }

    [AvaloniaFact]
    public void SelectDay_WithUnsupportedSelection_ShowsUnavailableUntilReplacement()
    {
        // Arrange
        var culture = CultureInfo.GetCultureInfo("ar-SA");
        var first = DateOnly.FromDateTime(culture.DateTimeFormat.Calendar.MinSupportedDateTime);
        var editor = new CalendarEditor { Culture = culture, SelectedDate = DateOnly.MinValue };
        using var scene = new Scene(editor);

        // Act
        var original = editor.SelectedDate;
        var message = scene.Message;
        scene.Click(scene.Day(first));

        // Assert
        Assert.Equal(DateOnly.MinValue, original);
        Assert.Equal(RS.DatePicker_DateUnavailable, message);
        Assert.Equal(first, editor.SelectedDate);
        Assert.Null(scene.Message);
    }

    [AvaloniaFact]
    public void ShowMonth_AtJapaneseCalendarMinimum_DisplaysOnlyDatesWithAnEra()
    {
        // Arrange
        var culture = new CultureInfo("ja-JP");
        var calendar = new JapaneseCalendar();
        culture.DateTimeFormat.Calendar = calendar;
        var minimum = DateOnly.FromDateTime(calendar.MinSupportedDateTime);
        var editor = new CalendarEditor { Culture = culture, SelectedDate = minimum };

        // Act
        using var scene = new Scene(editor);

        // Assert
        Assert.Equal(minimum, editor.SelectedDate);
        Assert.False(scene.Button("PART_PreviousButton").IsEnabled);
        Assert.True(calendar.GetEra(scene.FirstDay.ToDateTime(TimeOnly.MinValue)) > 0);
        Assert.Equal(
            scene.FirstDay == minimum ? null : RS.DatePicker_DateUnavailable,
            scene.Message
        );
    }

    private sealed class Scene(CalendarEditor editor)
        : UiTestScene(content: editor, themes: [AvaloniaTheme])
    {
        private IEnumerable<Control> Controls => editor.GetVisualDescendants().OfType<Control>();
        private IEnumerable<CalendarDayCell> Days => Controls.OfType<CalendarDayCell>();
        public string? Message =>
            Controls
                .OfType<TextBlock>()
                .SingleOrDefault(x => x.Name == "PART_Unavailable" && x.IsVisible)
                ?.Text;
        public string? Header =>
            Controls.OfType<TextBlock>().Single(x => x.Name == "PART_Header").Text;
        public string? FirstLabel =>
            Controls.OfType<TextBlock>().First(x => x.Classes.Contains("weekday")).Text;
        public DateOnly FirstDay => Days.Select(x => x.Date).OfType<DateOnly>().First();

        public Button Button(string name) => Controls.OfType<Button>().Single(x => x.Name == name);

        public Button Day(DateOnly date) => Days.Single(x => x.Date == date);

        public void Enter() => PressKey(Key.Enter, PhysicalKey.Enter);

        public void Space() => PressKey(Key.Space, PhysicalKey.Space);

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
