using System.Globalization;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Controls.Templates;
using Avalonia.Data;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.VisualTree;
using R3;
using Xunit;

namespace Asv.Avalonia.Test;

public sealed class CalendarPickerTest
{
    private static readonly DateOnly Original = new(2026, 4, 14);

    [AvaloniaTheory]
    [InlineData(false)]
    [InlineData(true)]
    public void Enter_AfterDefaultValueChangesOffset_FocusesAndCommitsLatestDay(bool openFirst)
    {
        // Arrange
        var original = new DateTimeOffset(2026, 4, 14, 0, 15, 0, TimeSpan.FromHours(14));
        var picker = new DatePickerForDateTimeOffset { DefaultValue = original };
        using var scene = new Scene(picker);
        if (openFirst)
        {
            scene.Open();
        }

        // Act
        picker.DefaultValue = original.ToUniversalTime();
        if (!openFirst)
        {
            scene.Open();
        }
        scene.Flush();
        var focused = scene.Day(new DateOnly(2026, 4, 13)).IsFocused;
        var selected = scene.Calendar.SelectedDate;
        var before = picker.Value;
        scene.Enter();

        // Assert
        Assert.Null(before);
        Assert.Null(selected);
        Assert.True(focused);
        Assert.Equal(original.ToUniversalTime(), picker.Value, DatePickerComparers.DateTimeOffset);
    }

    [AvaloniaFact]
    public void Clear_AfterDefaultValueChangesOffset_FocusesLatestDefaultWithoutSelection()
    {
        // Arrange
        var original = new DateTimeOffset(2026, 4, 14, 0, 15, 0, TimeSpan.FromHours(14));
        var picker = new DatePickerForDateTimeOffset { Value = original, DefaultValue = original };
        using var scene = new Scene(picker);
        picker.DefaultValue = original.ToUniversalTime();

        // Act
        picker.Clear();
        scene.Open();

        // Assert
        Assert.Null(scene.Calendar.SelectedDate);
        Assert.True(scene.Day(new DateOnly(2026, 4, 13)).IsFocused);
        Assert.True(string.IsNullOrEmpty(scene.Input.Text));
    }

    [AvaloniaTheory]
    [InlineData(false)]
    [InlineData(true)]
    public void SelectYear_WithPendingHistoricalUpdate_ChecksLatestDateAgainstBlackouts(
        bool blocked
    )
    {
        // Arrange
        var latest = new DateTime(2026, 5, 25, 16, 45, 0, DateTimeKind.Utc);
        var target = new DateOnly(2030, 5, 25);
        using var model = new ReactiveProperty<DateTime?>(Original.ToDateTime(TimeOnly.MinValue));
        using var property = HistoricalDatePickerProperty.Create("date", model);
        var picker = new DatePickerForDateTime
        {
            Parts = DateParts.Year,
            Culture = CultureInfo.InvariantCulture,
            BlackoutDates = blocked ? [(target, target)] : [],
        };
        HistoricalDatePicker.SetProperty(picker, property);
        using var scene = new Scene(picker);
        scene.Open();
        var year = scene.Period("2030");
        var worker = new Thread(() => model.Value = latest);

        // Act
        worker.Start();
        worker.Join();
        year.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        scene.Flush();

        // Assert
        Assert.Equal(
            blocked ? latest : latest.AddYears(4),
            model.Value,
            DatePickerComparers.DateTime
        );
        Assert.Equal(model.Value, picker.Value, DatePickerComparers.DateTime);
        Assert.Equal(blocked, DataValidationErrors.GetHasErrors(scene.Input));
    }

    [AvaloniaTheory]
    [InlineData(RawInputModifiers.Alt)]
    [InlineData(RawInputModifiers.Control)]
    public void Navigate_WithPendingText_CommitsTextThenWaitsForConfirmation(
        RawInputModifiers modifier
    )
    {
        // Arrange
        using var model = new BindableReactiveProperty<DateOnly?>(Original);
        var picker = new DatePickerForDateOnly { EditFormat = "yyyy-MM-dd", DataContext = model };
        picker.Bind(DatePickerForDateOnly.ValueProperty, new Binding(nameof(model.Value)));
        using var scene = new Scene(picker);
        var changes = new List<DateOnly?>();
        using var subscription = model.Skip(1).Subscribe(changes.Add);
        scene.Type("2026-04-16");

        // Act
        scene.Open(modifier);
        var atOpen = scene.Calendar.SelectedDate;
        var initialFocus = scene.Day(Original.AddDays(2)).IsFocused;
        scene.Right();
        var preview = scene.Day(Original.AddDays(3)).IsFocused;
        var beforeConfirm = model.Value;
        scene.Enter();

        // Assert
        Assert.Equal(Original.AddDays(2), atOpen);
        Assert.True(initialFocus);
        Assert.True(preview);
        Assert.Equal(atOpen, beforeConfirm);
        Assert.Equal([Original.AddDays(2), Original.AddDays(3)], changes);
        Assert.False(scene.Popup.IsOpen);
        Assert.True(scene.Input.IsFocused);
    }

    [AvaloniaFact]
    public void Escape_AfterInvalidInputAndNavigation_RestoresLastValidDate()
    {
        // Arrange
        var picker = new DatePickerForDateOnly { Value = Original, EditFormat = "yyyy-MM-dd" };
        using var scene = new Scene(picker);
        scene.Type("2026-02-31");

        // Act
        scene.Click(scene.Button("PART_OpenButton"));
        var opened = scene.Popup.IsOpen;
        scene.Right();
        scene.Escape();

        // Assert
        Assert.True(opened);
        Assert.Equal(Original, picker.Value);
        Assert.Equal("2026-04-14", scene.Input.Text);
        Assert.False(DataValidationErrors.GetHasErrors(scene.Input));
        Assert.False(scene.Popup.IsOpen);
        Assert.True(scene.Input.IsFocused);
    }

    [AvaloniaTheory]
    [InlineData(true)]
    [InlineData(false)]
    public void SelectYear_WithOffsetValueOrDefault_PreservesTimeAndOffset(bool hasValue)
    {
        // Arrange
        var original = new DateTimeOffset(2026, 4, 14, 15, 30, 0, TimeSpan.FromHours(3)).AddTicks(
            3
        );
        var excluded = new DateOnly(2028, 4, 14);
        var picker = new DatePickerForDateTimeOffset
        {
            Value = hasValue ? original : null,
            DefaultValue = hasValue ? DateTimeOffset.UnixEpoch : original,
            Parts = DateParts.Year,
            BlackoutDates = [(excluded, excluded)],
            Culture = CultureInfo.InvariantCulture,
        };
        using var scene = new Scene(picker);

        // Act
        scene.Open();
        var selected = scene.Calendar.SelectedDate;
        var blocked = scene.Period("2028").IsEnabled;
        scene.Click(scene.Period("2030"));

        // Assert
        Assert.Equal(hasValue ? Original : null, selected);
        Assert.False(blocked);
        Assert.True(original.AddYears(4).EqualsExact(picker.Value.GetValueOrDefault()));
        Assert.False(scene.Popup.IsOpen);
    }

    [AvaloniaTheory]
    [InlineData(Key.Enter, PhysicalKey.Enter)]
    [InlineData(Key.Space, PhysicalKey.Space)]
    public void Open_WithPickerOnly_RejectsTextAndPreservesKindOnSelection(
        Key key,
        PhysicalKey physical
    )
    {
        // Arrange
        var original = new DateTime(2026, 4, 14, 1, 30, 0, DateTimeKind.Utc);
        var picker = new DatePickerForDateTime
        {
            Value = original,
            InputMode = DateInputMode.PickerOnly,
        };
        using var scene = new Scene(picker);
        var display = scene.Input.Text;

        // Act
        scene.Type("garbage");
        var afterTyping = scene.Input.Text;
        scene.KeyPress(key, physical);
        var opened = scene.Popup.IsOpen;
        scene.Right();
        scene.KeyPress(Key.Space, PhysicalKey.Space);

        // Assert
        Assert.Equal(display, afterTyping);
        Assert.True(opened);
        Assert.Equal(original.AddDays(1), picker.Value);
        Assert.Equal(DateTimeKind.Utc, picker.Value?.Kind);
        Assert.False(scene.Popup.IsOpen);
    }

    [AvaloniaTheory]
    [InlineData(DateInputMode.TextOnly)]
    [InlineData(DateInputMode.TextAndPicker)]
    public void Enter_WithRestrictedDates_ValidatesResolvedDayBeforeWriting(DateInputMode mode)
    {
        // Arrange
        var original = new DateTimeOffset(2026, 4, 14, 15, 30, 0, TimeSpan.FromHours(3));
        var excluded = new DateOnly(2030, 4, 14);
        var picker = new DatePickerForDateTimeOffset
        {
            InputMode = mode,
            Culture = CultureInfo.InvariantCulture,
            DefaultValue = original,
            Parts = DateParts.Year,
            MinDate = new DateOnly(2026, 4, 15),
            MaxDate = new DateOnly(2031, 4, 13),
            BlackoutDates = [(excluded, excluded)],
        };
        using var scene = new DatePickerTestScene(picker);

        // Act
        scene.Enter("2026");
        var beforeMinimum = DataValidationErrors.GetHasErrors(scene.Input);
        scene.Enter("2031");
        var afterMaximum = DataValidationErrors.GetHasErrors(scene.Input);
        scene.Enter("2030");
        var excludedDay = DataValidationErrors.GetHasErrors(scene.Input);
        var unchanged = picker.Value;
        scene.Enter("2029");

        // Assert
        Assert.True(beforeMinimum);
        Assert.True(afterMaximum);
        Assert.True(excludedDay);
        Assert.Null(unchanged);
        Assert.True(original.AddYears(3).EqualsExact(picker.Value.GetValueOrDefault()));
        Assert.False(DataValidationErrors.GetHasErrors(scene.Input));
    }

    [AvaloniaFact]
    public void ApplyTemplate_WithTextOnly_OmitsCalendarAndOpener()
    {
        // Arrange
        var picker = new DatePickerForDateOnly { InputMode = DateInputMode.TextOnly };

        // Act
        using var scene = new DatePickerTestScene(picker);
        var controls = picker.GetTemplateDescendants().ToArray();

        // Assert
        Assert.DoesNotContain(
            controls,
            x => x is Popup or CalendarEditor || x.Name == "PART_OpenButton"
        );
        Assert.False(scene.Input.IsReadOnly);
    }

    [AvaloniaFact]
    public void Click_WithPickerOnly_OpensFieldAndClearsWithoutReopening()
    {
        // Arrange
        var picker = new DatePickerForDateOnly
        {
            Value = Original,
            InputMode = DateInputMode.PickerOnly,
        };
        using var scene = new Scene(picker);

        // Act
        scene.Click(scene.Input);
        var opened = scene.Popup.IsOpen;
        scene.Escape();
        scene.Click(scene.Button("PART_ClearButton"));

        // Assert
        Assert.True(opened);
        Assert.Null(picker.Value);
        Assert.False(scene.Popup.IsOpen);
    }

    [AvaloniaFact]
    public void ChangeMode_WithPopupOpen_ReplacesTemplateAndRestoresSelection()
    {
        // Arrange
        var picker = new DatePickerForDateOnly { Value = Original };
        using var scene = new Scene(picker);
        scene.Open();
        var previous = scene.Popup;
        scene.Right();

        // Act
        picker.InputMode = DateInputMode.TextOnly;
        scene.Flush();
        var textOnly = picker.GetTemplateDescendants().OfType<Popup>().Any();
        picker.InputMode = DateInputMode.TextAndPicker;
        scene.Flush();
        scene.Open();
        scene.Enter();

        // Assert
        Assert.False(previous.IsOpen);
        Assert.False(textOnly);
        Assert.NotSame(previous, scene.Popup);
        Assert.False(scene.Popup.IsOpen);
        Assert.Equal(Original, picker.Value);
    }

    [AvaloniaFact]
    public void Reopen_AfterBrowsingAcrossMonth_DiscardsUnconfirmedFocus()
    {
        // Arrange
        var last = new DateOnly(2026, 4, 30);
        var picker = new DatePickerForDateOnly { Value = last, FirstDayOfWeek = DayOfWeek.Monday };
        using var scene = new Scene(picker);
        scene.Open();

        // Act
        scene.Right();
        var preview = scene.Day(last.AddDays(1)).IsFocused;
        scene.Escape();
        scene.Open();
        var restored = scene.Day(last).IsFocused;
        scene.Enter();

        // Assert
        Assert.True(preview);
        Assert.True(restored);
        Assert.Equal(last, picker.Value);
        Assert.False(scene.Popup.IsOpen);
    }

    [AvaloniaFact]
    public void SelectDay_WithUnrepresentableUtcInstant_ShowsErrorAndRetainsTimestamp()
    {
        // Arrange
        var original = new DateTimeOffset(1, 1, 2, 1, 0, 0, TimeSpan.FromHours(3));
        var picker = new DatePickerForDateTimeOffset
        {
            Value = original,
            Culture = CultureInfo.InvariantCulture,
        };
        using var scene = new Scene(picker);

        // Act
        scene.Open();
        scene.Click(scene.Day(DateOnly.MinValue));

        // Assert
        Assert.True(DataValidationErrors.GetHasErrors(scene.Input));
        Assert.True(original.EqualsExact(picker.Value.GetValueOrDefault()));
        Assert.False(scene.Popup.IsOpen);
    }

    [AvaloniaFact]
    public void Dismiss_AfterChangingFocus_KeepsTheDateCommittedOnOpen()
    {
        // Arrange
        var picker = new DatePickerForDateOnly { Value = Original, EditFormat = "yyyy-MM-dd" };
        using var scene = new Scene(picker);
        scene.Type("2026-04-16");
        scene.Open();
        scene.Right();

        // Act
        scene.Click(scene.Window, new Point(780, 20));

        // Assert
        Assert.Equal(Original.AddDays(2), picker.Value);
        Assert.False(scene.Popup.IsOpen);
    }

    [AvaloniaFact]
    public void Open_WithChangedContext_ClosesPopupAndUsesNewDate()
    {
        // Arrange
        var picker = new DatePickerForDateOnly { Value = Original };
        using var scene = new Scene(picker);
        scene.Open();
        scene.Right();

        // Act
        picker.DataContext = new object();
        picker.Value = Original.AddMonths(1);
        scene.Flush();
        var closed = !scene.Popup.IsOpen;
        scene.Open();
        scene.Enter();

        // Assert
        Assert.True(closed);
        Assert.Equal(Original.AddMonths(1), picker.Value);
        Assert.False(scene.Popup.IsOpen);
    }

    [AvaloniaFact]
    public void Navigate_WithYearGrid_SkipsExcludedYearsAndCommitsOnlyOnSpace()
    {
        // Arrange
        var excluded = Original.AddYears(1);
        var picker = new DatePickerForDateOnly
        {
            Value = Original,
            Culture = CultureInfo.InvariantCulture,
            Parts = DateParts.Year,
            BlackoutDates = [(excluded, excluded)],
        };
        using var scene = new Scene(picker);
        scene.Open();

        // Act
        scene.Right();
        var preview = scene.Period("2028").IsFocused;
        var before = picker.Value;
        scene.KeyPress(Key.Space, PhysicalKey.Space);

        // Assert
        Assert.True(preview);
        Assert.Equal(Original, before);
        Assert.Equal(Original.AddYears(2), picker.Value);
        Assert.False(scene.Popup.IsOpen);
    }

    [AvaloniaFact]
    public void Navigate_FromFirstWeek_PreviewsPreviousMonthWithoutWriting()
    {
        // Arrange
        var first = new DateOnly(2026, 6, 1);
        var picker = new DatePickerForDateOnly { Value = first, FirstDayOfWeek = DayOfWeek.Monday };
        using var scene = new Scene(picker);
        scene.Open();

        // Act
        scene.KeyPress(Key.Up, PhysicalKey.ArrowUp);
        var before = picker.Value;
        scene.Enter();

        // Assert
        Assert.Equal(first, before);
        Assert.Equal(first.AddDays(-7), picker.Value);
    }

    [AvaloniaFact]
    public void Open_WithChangedCalendarAndLimits_AppliesFieldSettingsToPopup()
    {
        // Arrange
        var culture = new CultureInfo("fa-IR")
        {
            DateTimeFormat = { Calendar = new GregorianCalendar() },
        };
        var picker = new DatePickerForDateOnly
        {
            Culture = culture,
            Value = Original,
            IsClearable = false,
            IsTodayHighlighted = false,
            MinDate = Original,
            MaxDate = Original,
            FirstDayOfWeek = DayOfWeek.Wednesday,
        };
        using var scene = new Scene(picker);
        scene.Open();

        // Act
        var replacement = new CultureInfo("fa-IR")
        {
            DateTimeFormat = { Calendar = new PersianCalendar() },
        };
        picker.Culture = replacement;
        scene.Flush();

        // Assert
        Assert.Same(replacement, scene.Calendar.Culture);
        Assert.Equal(DayOfWeek.Wednesday, scene.Calendar.FirstDayOfWeek);
        Assert.False(scene.Calendar.IsTodayHighlighted);
        Assert.False(scene.Calendar.IsClearable);
        Assert.False(scene.Day(Original.AddDays(-1)).IsEnabled);
        Assert.False(scene.Day(Original.AddDays(1)).IsEnabled);
    }

    [AvaloniaTheory]
    [InlineData("PART_ClearButton")]
    [InlineData("PART_TodayButton")]
    public void Click_WithCalendarShortcut_CommitsAndReturnsFocus(string name)
    {
        // Arrange
        var picker = new DatePickerForDateOnly { Value = Original };
        using var scene = new Scene(picker);
        scene.Open();
        var button = scene
            .Calendar.GetVisualDescendants()
            .OfType<Button>()
            .Single(x => x.Name == name);

        // Act
        scene.Click(button);

        // Assert
        Assert.Equal(
            name == "PART_ClearButton" ? null : DateOnly.FromDateTime(DateTime.Today),
            picker.Value
        );
        Assert.False(scene.Popup.IsOpen);
        Assert.True(scene.Input.IsFocused);
    }

    [AvaloniaTheory]
    [InlineData(true)]
    [InlineData(false)]
    public void Open_WithNoSelectableDays_FocusesAvailableActionOrCalendar(bool clearable)
    {
        // Arrange
        var picker = new DatePickerForDateOnly
        {
            Value = Original,
            Parts = DateParts.Day,
            MinDate = Original.AddMonths(1),
            IsClearable = clearable,
            Culture = CultureInfo.InvariantCulture,
        };
        using var scene = new Scene(picker);

        // Act
        scene.Open();
        var clear = scene
            .Calendar.GetVisualDescendants()
            .OfType<Button>()
            .Single(x => x.Name == "PART_ClearButton");
        var focused = clearable ? clear.IsFocused : scene.Calendar.IsFocused;
        scene.Escape();

        // Assert
        Assert.True(focused);
        Assert.True(scene.Input.IsFocused);
        Assert.False(scene.Popup.IsOpen);
        Assert.Equal(Original, picker.Value);
    }

    [AvaloniaFact]
    public void Enter_AfterBoundDateChanges_ConfirmsTheNewDate()
    {
        // Arrange
        using var model = new BindableReactiveProperty<DateOnly?>(Original);
        var picker = new DatePickerForDateOnly
        {
            DataContext = model,
            Culture = CultureInfo.InvariantCulture,
        };
        picker.Bind(DatePickerForDateOnly.ValueProperty, new Binding(nameof(model.Value)));
        using var scene = new Scene(picker);
        var updated = Original.AddMonths(1);
        scene.Open();

        // Act
        model.Value = updated;
        scene.Flush();
        var focused = scene.Day(updated).IsFocused;
        scene.Enter();

        // Assert
        Assert.Equal(updated, model.Value);
        Assert.True(focused);
        Assert.False(scene.Popup.IsOpen);
    }

    [AvaloniaTheory]
    [InlineData(2028, 2, 29, 2032)]
    [InlineData(2029, 4, 14, 2031)]
    public void Navigate_AcrossDecade_SkipsUnavailableYears(
        int year,
        int month,
        int day,
        int expectedYear
    )
    {
        // Arrange
        var original = new DateOnly(year, month, day);
        var picker = new DatePickerForDateOnly
        {
            Value = original,
            Culture = CultureInfo.InvariantCulture,
            Parts = DateParts.Year,
            BlackoutDates = [(new DateOnly(2030, 4, 14), new DateOnly(2030, 4, 14))],
        };
        using var scene = new Scene(picker);
        scene.Open();

        // Act
        scene.Right();
        var focused = scene
            .Calendar.GetVisualDescendants()
            .OfType<CalendarPeriodCell>()
            .Single(cell => cell.IsFocused)
            .Content;
        var before = picker.Value;
        scene.Enter();

        // Assert
        Assert.Equal(expectedYear.ToString(CultureInfo.InvariantCulture), focused);
        Assert.Equal(original, before);
        Assert.Equal(new DateOnly(expectedYear, month, day), picker.Value);
    }

    [AvaloniaFact]
    public void Navigate_AcrossYearWithVerticalArrows_PreservesMonthColumn()
    {
        // Arrange
        var original = new DateOnly(2026, 11, 14);
        var picker = new DatePickerForDateOnly
        {
            Value = original,
            Parts = DateParts.MonthYear,
            Culture = CultureInfo.InvariantCulture,
        };
        using var scene = new Scene(picker);
        scene.Open();

        // Act
        scene.KeyPress(Key.Down, PhysicalKey.ArrowDown);
        var february = scene.Period("Feb").IsFocused;
        scene.KeyPress(Key.Up, PhysicalKey.ArrowUp);
        var november = scene.Period("Nov").IsFocused;
        scene.Enter();

        // Assert
        Assert.True(february);
        Assert.True(november);
        Assert.Equal(original, picker.Value);
    }

    [AvaloniaFact]
    public void Navigate_BackFromJanuaryWithDecemberBlocked_FocusesNovember()
    {
        // Arrange
        var original = new DateOnly(2026, 1, 14);
        var december = original.AddMonths(-1);
        var picker = new DatePickerForDateOnly
        {
            Value = original,
            Parts = DateParts.MonthYear,
            Culture = CultureInfo.InvariantCulture,
            BlackoutDates = [(december, december)],
        };
        using var scene = new Scene(picker);
        scene.Open();

        // Act
        scene.KeyPress(Key.Left, PhysicalKey.ArrowLeft);
        var before = picker.Value;
        scene.Enter();

        // Assert
        Assert.Equal(original, before);
        Assert.Equal(original.AddMonths(-2), picker.Value);
    }

    [AvaloniaFact]
    public void Enter_AfterBoundDateBecomesUnavailable_DoesNotPickAnotherDay()
    {
        // Arrange
        var updated = Original.AddMonths(1);
        var picker = new DatePickerForDateOnly
        {
            Value = Original,
            BlackoutDates = [(updated, updated)],
        };
        using var scene = new Scene(picker);
        scene.Open();

        // Act
        picker.Value = updated;
        scene.Flush();
        scene.Enter();

        // Assert
        Assert.Equal(updated, picker.Value);
        Assert.True(scene.Popup.IsOpen);
    }

    [AvaloniaTheory]
    [InlineData(DateParts.Month)]
    [InlineData(DateParts.MonthYear)]
    public void Navigate_AtLastAllowedMonth_KeepsFocusOnCurrentMonth(DateParts parts)
    {
        // Arrange
        var original = new DateOnly(2026, 12, 14);
        var picker = new DatePickerForDateOnly
        {
            Value = original,
            Parts = parts,
            Culture = CultureInfo.InvariantCulture,
            MaxDate = parts == DateParts.MonthYear ? original : null,
        };
        using var scene = new Scene(picker);
        scene.Open();

        // Act
        scene.Right();
        var focused = scene.Period("Dec").IsFocused;
        scene.Enter();

        // Assert
        Assert.True(focused);
        Assert.Equal(original, picker.Value);
    }

    private sealed class Scene(CalendarPickerBase picker)
        : UiTestScene(content: picker, themes: [AvaloniaTheme])
    {
        public TextBox Input => picker.GetTemplateDescendants().OfType<TextBox>().Single();
        public Popup Popup => picker.GetTemplateDescendants().OfType<Popup>().Single();
        public CalendarEditor Calendar => Assert.IsType<CalendarEditor>(Popup.Child);

        public Button Button(string name) =>
            picker.GetVisualDescendants().OfType<Button>().Single(b => b.Name == name);

        public Button Period(string title) =>
            Calendar
                .GetVisualDescendants()
                .OfType<CalendarPeriodCell>()
                .Single(b => Equals(b.Content, title));

        public Button Day(DateOnly day) =>
            Calendar.GetVisualDescendants().OfType<CalendarDayCell>().Single(b => b.Date == day);

        public void Type(string text)
        {
            Input.Focus();
            Input.SelectAll();
            Window.KeyTextInput(text);
            Flush();
        }

        public void Open(RawInputModifiers modifiers = RawInputModifiers.Alt)
        {
            Input.Focus();
            Window.KeyPress(Key.Down, modifiers, PhysicalKey.ArrowDown, null);
            Window.KeyRelease(Key.Down, modifiers, PhysicalKey.ArrowDown, null);
            Flush();
        }

        public void Right() => PressKey(Key.Right, PhysicalKey.ArrowRight);

        public void Enter() => PressKey(Key.Enter, PhysicalKey.Enter);

        public void Escape() => PressKey(Key.Escape, PhysicalKey.Escape);

        public void KeyPress(Key key, PhysicalKey physical) => PressKey(key, physical);

        public void Click(Control control, Point? position = null)
        {
            var point =
                position
                ?? control.TranslatePoint(new Point(10, control.Bounds.Height / 2), Window);
            ArgumentNullException.ThrowIfNull(point);
            Window.MouseDown(point.Value, MouseButton.Left);
            Window.MouseUp(point.Value, MouseButton.Left);
            Flush();
        }
    }
}
