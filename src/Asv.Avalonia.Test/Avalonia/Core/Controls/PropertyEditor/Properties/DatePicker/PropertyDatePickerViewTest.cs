/*
using System.Globalization;
using Asv.Modeling;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Controls.Templates;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Input;
using Avalonia.VisualTree;
using Microsoft.Extensions.DependencyInjection;
using R3;
using Xunit;

namespace Asv.Avalonia.Test;

public sealed class PropertyDatePickerViewTest
{
    private static readonly DateOnly Initial = new(2026, 4, 15);

    [AvaloniaTheory]
    [InlineData(false)]
    [InlineData(true)]
    public void Editor_WithAllModelTypes_ResolvesTypedPickers(bool extended)
    {
        // Arrange
        using var host = MockAppHost.Build(builder =>
            builder.RegisterCore(core =>
            {
                core.RegisterServices(services => services.RegisterViewLocator());
                core.RegisterControls(controls => controls.RegisterPropertyEditor());
            })
        );
        using var date = new ReactiveProperty<DateOnly?>(Initial);
        using var time = new ReactiveProperty<DateTime?>(Initial.ToDateTime(TimeOnly.MinValue));
        using var offset = new ReactiveProperty<DateTimeOffset?>(DateTimeOffset.UnixEpoch);
        using var part = new ReactiveProperty<int?>(15);
        using var editor = extended
            ? new ExtendedPropertyEditorViewModel("extended")
            : new PropertyEditorViewModel("compact");
        editor.ItemsSource.Add(new PropertyCalendarPickerReactive<DateOnly>("date", date));
        editor.ItemsSource.Add(new PropertyCalendarPickerReactive<DateTime>("time", time));
        editor.ItemsSource.Add(
            new PropertyCalendarPickerReactive<DateTimeOffset>("offset", offset)
        );
        editor.ItemsSource.Add(new PropertyDatePartPickerReactive("part", part));
        using var scene = new UiTestScene(
            content: new ContentControl { Content = editor },
            themes: [UiTestScene.AvaloniaTheme],
            show: false
        );
        scene.AddDataTemplate(host.Services.GetRequiredService<ViewLocator>());

        // Act
        scene.Show();
        var pickers = scene.Window.GetVisualDescendants().OfType<DatePickerBase>().ToArray();

        // Assert
        Assert.Collection(
            pickers,
            picker => Assert.Equal(date.Value, Assert.IsType<DatePickerForDateOnly>(picker).Value),
            picker => Assert.Equal(time.Value, Assert.IsType<DatePickerForDateTime>(picker).Value),
            picker =>
                Assert.Equal(
                    offset.Value,
                    Assert.IsType<DatePickerForDateTimeOffset>(picker).Value
                ),
            picker => Assert.Equal(part.Value, Assert.IsType<DatePartPicker>(picker).Value)
        );
    }

    [AvaloniaFact]
    public void Settings_AfterOpening_ChangeTheExistingCalendar()
    {
        // Arrange
        using var model = new ReactiveProperty<DateTimeOffset?>();
        var basis = new DateTimeOffset(2026, 4, 15, 13, 20, 0, TimeSpan.FromHours(3));
        using var property = new PropertyCalendarPickerReactive<DateTimeOffset>("date", model)
        {
            DefaultValue = basis,
            Parts = DateParts.Year,
            InputMode = DateInputMode.TextOnly,
            MinDate = Initial,
        };
        using var scene = new Scene(property);
        var picker = Assert.IsType<DatePickerForDateTimeOffset>(scene.Picker);

        // Act
        scene.Type("2030");
        scene.Press(Key.Enter, PhysicalKey.Enter);
        property.DisplayFormat = "yy";
        property.IsClearable = false;
        property.MaxDate = Initial.AddYears(5);
        scene.After.Focus();
        scene.Flush();

        // Assert
        Assert.Equal(basis.AddYears(4), model.Value, DatePickerComparers.DateTimeOffset);
        Assert.Same(picker, scene.Picker);
        Assert.Equal("30", scene.Input.Text);
        Assert.False(picker.IsClearable);
        Assert.Equal(Initial, picker.MinDate);
        Assert.Equal(Initial.AddYears(5), picker.MaxDate);
        Assert.Empty(picker.GetTemplateDescendants().OfType<Popup>());
    }

    [AvaloniaFact]
    public void DataContext_AfterReplacement_DiscardsTextAndReleasesOldPicker()
    {
        // Arrange
        using var first = new ReactiveProperty<int?>(15);
        using var second = new ReactiveProperty<int?>(2026);
        using var previous = new PropertyDatePartPickerReactive("day", first);
        using var current = new PropertyDatePartPickerReactive("year", second)
        {
            Part = DatePart.Year,
            Minimum = 1990,
        };
        using var scene = new Scene(previous);
        var old = Assert.IsType<DatePartPicker>(scene.Picker);
        scene.Type("21");

        // Act
        scene.Row.DataContext = current;
        scene.Flush();
        old.Value = 20;
        current.Maximum = 2050;
        scene.Flush();

        // Assert
        var picker = Assert.IsType<DatePartPicker>(scene.Picker);
        Assert.Equal(15, first.Value);
        Assert.Equal(15, previous.Value.Value);
        Assert.True(previous.IsSync);
        Assert.Equal(2026, current.Value.Value);
        Assert.Equal("2026", scene.Input.Text);
        Assert.Equal(1990, picker.Minimum);
        Assert.Equal(2050, picker.Maximum);
    }

    [AvaloniaFact]
    public void Pencil_AfterTyping_CommitsOnceWithoutMovingTheField()
    {
        // Arrange
        using var model = new ReactiveProperty<int?>(15);
        using var property = new PropertyDatePartPickerReactive("day", model);
        using var scene = new Scene(property);
        var bounds = scene.Picker.Bounds;
        var publications = 0;
        using var events = property.Events.Catch<UndoEvent<IViewModel>>(_ => publications++);

        // Act
        scene.Type("21");
        var draft = (
            model.Value,
            scene.Pencil.IsVisible,
            scene.Status.IsVisible,
            scene.Picker.Bounds
        );
        scene.Click(scene.Pencil);
        scene.After.Focus();

        // Assert
        Assert.Equal((15, true, false, bounds), draft);
        Assert.Equal(21, model.Value);
        Assert.True(property.IsSync);
        Assert.False(scene.Pencil.IsVisible);
        Assert.True(scene.Status.IsVisible);
        Assert.Equal(1, publications);
    }

    [AvaloniaFact]
    public void Click_ClearButton_AppliesOnceWithoutLeavingField()
    {
        // Arrange
        using var model = new ReactiveProperty<int?>(15);
        using var property = new PropertyDatePartPickerReactive("day", model);
        using var scene = new Scene(property);
        var publications = 0;
        using var events = property.Events.Catch<UndoEvent<IViewModel>>(_ => publications++);

        // Act
        scene.Type("21");
        scene.Click(scene.Button("PART_ClearButton"));
        var cleared = (model.Value, scene.Pencil.IsVisible);
        scene.Press(Key.Escape, PhysicalKey.Escape);

        // Assert
        Assert.Null(cleared.Value);
        Assert.False(cleared.IsVisible);
        Assert.Null(model.Value);
        Assert.True(string.IsNullOrEmpty(scene.Input.Text));
        Assert.True(property.IsSync);
        Assert.Equal(1, publications);
    }

    [AvaloniaFact]
    public void Enter_WithInvalidText_RejectsInputUntilCorrected()
    {
        // Arrange
        using var model = new ReactiveProperty<int?>(15);
        using var property = new PropertyDatePartPickerReactive("day", model);
        using var scene = new Scene(property);

        // Act
        scene.Type("32");
        scene.Press(Key.Enter, PhysicalKey.Enter);
        var rejected = (
            model.Value,
            scene.Input.Text,
            DataValidationErrors.GetHasErrors(scene.Input)
        );
        scene.Type("31");
        scene.Press(Key.Enter, PhysicalKey.Enter);

        // Assert
        Assert.Equal((15, "32", true), rejected);
        Assert.Equal(31, model.Value);
        Assert.False(DataValidationErrors.GetHasErrors(scene.Input));
        Assert.True(property.IsSync);
    }

    [AvaloniaTheory]
    [InlineData(true)]
    [InlineData(false)]
    public void Leave_WithTypedDraft_CommitsOnFocusChangeOrBackgroundClick(bool moveFocus)
    {
        // Arrange
        using var model = new ReactiveProperty<int?>(15);
        using var property = new PropertyDatePartPickerReactive("day", model);
        using var scene = new Scene(property);
        scene.Type("16");

        // Act
        scene.Leave(moveFocus);

        // Assert
        Assert.Equal(16, model.Value);
        Assert.True(property.IsSync);
    }

    [AvaloniaTheory]
    [InlineData(Key.Enter, PhysicalKey.Enter)]
    [InlineData(Key.Space, PhysicalKey.Space)]
    public void ChooseDay_InsideCalendar_AppliesOnceBeforeLeaving(Key key, PhysicalKey physical)
    {
        // Arrange
        using var model = new ReactiveProperty<DateOnly?>(Initial);
        using var property = new PropertyCalendarPickerReactive<DateOnly>("date", model);
        using var scene = new Scene(property);
        var publications = 0;
        using var events = property.Events.Catch<UndoEvent<IViewModel>>(_ => publications++);
        scene.Input.Focus();

        // Act
        scene.Open();
        scene.Press(Key.Right, PhysicalKey.ArrowRight);
        var preview = model.Value;
        scene.Press(key, physical);
        var chosen = (model.Value, scene.Pencil.IsVisible, scene.Popup.IsOpen);
        scene.After.Focus();
        scene.Flush();

        // Assert
        Assert.Equal(Initial, preview);
        Assert.Equal((Initial.AddDays(1), false, false), chosen);
        Assert.Equal(1, publications);
        Assert.True(property.IsSync);
    }

    [AvaloniaTheory]
    [InlineData(1)]
    [InlineData(2)]
    public void Click_InsideCalendar_CommitsTextOnOpenThenDistinctChoice(int days)
    {
        // Arrange
        using var model = new ReactiveProperty<DateOnly?>(Initial);
        using var property = new PropertyCalendarPickerReactive<DateOnly>("date", model)
        {
            DisplayFormat = "O",
        };
        using var scene = new Scene(property);
        var writes = new List<DateOnly?>();
        using var changes = model.Skip(1).Subscribe(writes.Add);
        scene.Type("2026-04-16");
        scene.Click(scene.Button("PART_OpenButton"));
        var calendar = Assert.IsType<CalendarEditor>(scene.Popup.Child);
        var day = calendar
            .GetVisualDescendants()
            .OfType<CalendarDayCell>()
            .Single(c => c.Date == Initial.AddDays(days));

        // Act
        var before = model.Value;
        scene.Click(day);

        // Assert
        Assert.Equal(Initial.AddDays(1), before);
        Assert.Equal<DateOnly?>(
            days == 1 ? [Initial.AddDays(1)] : [Initial.AddDays(1), Initial.AddDays(2)],
            writes
        );
        Assert.False(scene.Pencil.IsVisible);
        Assert.True(property.IsSync);
    }

    [AvaloniaFact]
    public async Task Undo_WhileEditingDay_ReplacesDraftAndKeepsRedoAfterLeaving()
    {
        // Arrange
        using var model = new ReactiveProperty<int?>(15);
        using var property = new PropertyDatePartPickerReactive("day", model);
        using var history = new UndoHistory<IViewModel>(property, new InMemoryUndoHistoryStore());
        using var scene = new Scene(property);
        var publications = 0;
        using var events = property.Events.Catch<UndoEvent<IViewModel>>(_ => publications++);
        scene.Type("16");
        scene.Press(Key.Enter, PhysicalKey.Enter);
        scene.Type("17");

        // Act
        await history.UndoAsync(TestContext.Current.CancellationToken);
        var undone = (scene.Input.Text, model.Value, scene.Input.IsFocused, property.IsSync);
        scene.After.Focus();
        var afterLeaving = model.Value;
        scene.Type("18");
        await history.RedoAsync(TestContext.Current.CancellationToken);

        // Assert
        Assert.Equal(("15", 15, true, true), undone);
        Assert.Equal(15, afterLeaving);
        Assert.Equal("16", scene.Input.Text);
        Assert.Equal(16, model.Value);
        Assert.True(scene.Input.IsFocused);
        Assert.True(property.IsSync);
        Assert.Equal(1, publications);
    }

    [AvaloniaTheory]
    [InlineData(false, false)]
    [InlineData(true, false)]
    [InlineData(true, true)]
    public async Task Undo_WithFocusedDate_DisplaysSavedValueEvenWhenAlreadyRestored(
        bool restored,
        bool invalidInput
    )
    {
        // Arrange
        using var model = new ReactiveProperty<DateOnly?>(Initial);
        using var property = new PropertyCalendarPickerReactive<DateOnly>("date", model)
        {
            DisplayFormat = "O",
        };
        using var history = new UndoHistory<IViewModel>(property, new InMemoryUndoHistoryStore());
        using var scene = new Scene(property);
        scene.Type("2026-04-16");
        scene.After.Focus();
        scene.Input.Focus();
        if (restored)
        {
            model.Value = Initial;
        }
        Assert.Equal("2026-04-16", scene.Input.Text);
        if (invalidInput)
        {
            scene.Type("2026-04-31");
            scene.Press(Key.Enter, PhysicalKey.Enter);
            Assert.True(DataValidationErrors.GetHasErrors(scene.Input));
        }

        // Act
        await history.UndoAsync(TestContext.Current.CancellationToken);

        // Assert
        Assert.Equal("2026-04-15", scene.Input.Text);
        Assert.False(DataValidationErrors.GetHasErrors(scene.Input));
        Assert.Equal(Initial, model.Value);
        Assert.True(scene.Input.IsFocused);
        Assert.True(property.IsSync);
    }

    [AvaloniaFact]
    public async Task Undo_AfterRejectedCalendarChoice_ClearsErrorWhenModelAlreadyMatches()
    {
        // Arrange
        var initial = new DateTimeOffset(1, 1, 2, 1, 0, 0, TimeSpan.FromHours(3));
        using var model = new ReactiveProperty<DateTimeOffset?>(initial);
        using var property = new PropertyCalendarPickerReactive<DateTimeOffset>("date", model)
        {
            Culture = CultureInfo.InvariantCulture,
            DisplayFormat = "O",
        };
        using var history = new UndoHistory<IViewModel>(property, new InMemoryUndoHistoryStore());
        using var scene = new Scene(property);
        property.TryApplyFromPicker(initial.AddDays(1));
        model.Value = initial;
        scene.Input.Focus();
        scene.Open();
        scene.Press(Key.Left, PhysicalKey.ArrowLeft);
        scene.Press(Key.Enter, PhysicalKey.Enter);
        Assert.True(DataValidationErrors.GetHasErrors(scene.Input));

        // Act
        await history.UndoAsync(TestContext.Current.CancellationToken);

        // Assert
        Assert.False(DataValidationErrors.GetHasErrors(scene.Input));
        Assert.Equal("0001-01-02", scene.Input.Text);
        Assert.Equal(initial, model.Value, DatePickerComparers.DateTimeOffset);
    }

    [AvaloniaFact]
    public async Task Undo_AfterOpeningAndChoosingAnotherDay_RestoresTypedTimestampThenOriginal()
    {
        // Arrange
        var initial = new DateTimeOffset(2026, 4, 15, 0, 15, 0, TimeSpan.FromHours(14));
        using var model = new ReactiveProperty<DateTimeOffset?>(initial);
        using var property = new PropertyCalendarPickerReactive<DateTimeOffset>("date", model)
        {
            DisplayFormat = "O",
        };
        using var history = new UndoHistory<IViewModel>(property, new InMemoryUndoHistoryStore());
        using var scene = new Scene(property);
        scene.Type("2026-04-16");

        // Act
        scene.Open();
        var opened = model.Value;
        scene.Press(Key.Right, PhysicalKey.ArrowRight);
        scene.Press(Key.Enter, PhysicalKey.Enter);
        var chosen = model.Value;
        await history.UndoAsync(TestContext.Current.CancellationToken);
        var restored = model.Value;
        await history.UndoAsync(TestContext.Current.CancellationToken);

        // Assert
        Assert.Equal(initial.AddDays(1), opened, DatePickerComparers.DateTimeOffset);
        Assert.Equal(initial.AddDays(2), chosen, DatePickerComparers.DateTimeOffset);
        Assert.Equal(opened, restored, DatePickerComparers.DateTimeOffset);
        Assert.Equal(initial, model.Value, DatePickerComparers.DateTimeOffset);
        Assert.True(property.IsSync);
    }

    [AvaloniaFact]
    public void Escape_InsideCalendar_KeepsDateCommittedOnOpen()
    {
        // Arrange
        using var model = new ReactiveProperty<DateOnly?>(Initial);
        using var property = new PropertyCalendarPickerReactive<DateOnly>("date", model)
        {
            DisplayFormat = "O",
        };
        using var scene = new Scene(property);
        scene.Type("2026-04-16");
        scene.Open();

        // Act
        scene.Press(Key.Right, PhysicalKey.ArrowRight);
        scene.Press(Key.Escape, PhysicalKey.Escape);
        var dismissed = (model.Value, property.Value.Value, scene.Pencil.IsVisible);
        scene.After.Focus();
        scene.Flush();

        // Assert
        Assert.Equal((Initial.AddDays(1), Initial.AddDays(1), false), dismissed);
        Assert.Equal(Initial.AddDays(1), model.Value);
    }

    [AvaloniaTheory]
    [InlineData("PART_ClearButton")]
    [InlineData("PART_TodayButton")]
    public void Click_CalendarShortcut_AppliesImmediately(string name)
    {
        // Arrange
        var today = DateOnly.FromDateTime(DateTime.Today);
        using var model = new ReactiveProperty<DateOnly?>(today.AddDays(-1));
        using var property = new PropertyCalendarPickerReactive<DateOnly>("date", model)
        {
            InputMode = DateInputMode.PickerOnly,
        };
        using var scene = new Scene(property);
        scene.Input.Focus();
        scene.Open();
        var calendar = Assert.IsType<CalendarEditor>(scene.Popup.Child);
        var button = calendar.GetTemplateDescendants().OfType<Button>().Single(b => b.Name == name);

        // Act
        scene.Click(button);

        // Assert
        if (name == "PART_ClearButton")
        {
            Assert.Null(model.Value);
        }
        else
        {
            Assert.Contains(
                model.Value,
                new DateOnly?[] { today, DateOnly.FromDateTime(DateTime.Today) }
            );
        }
        Assert.True(property.IsSync);
        Assert.False(scene.Popup.IsOpen);
    }

    [AvaloniaTheory]
    [InlineData(DatePart.Day, 15, Key.Enter, PhysicalKey.Enter)]
    [InlineData(DatePart.Month, 3, Key.Space, PhysicalKey.Space)]
    [InlineData(DatePart.Year, 2029, Key.Enter, PhysicalKey.Enter)]
    public void ChoosePart_InPickerOnlyMode_AppliesOnceBeforeLeaving(
        DatePart part,
        int initial,
        Key key,
        PhysicalKey physical
    )
    {
        // Arrange
        using var model = new ReactiveProperty<int?>(initial);
        using var property = new PropertyDatePartPickerReactive("part", model)
        {
            Part = part,
            InputMode = DateInputMode.PickerOnly,
        };
        using var scene = new Scene(property);
        var publications = 0;
        using var events = property.Events.Catch<UndoEvent<IViewModel>>(_ => publications++);
        scene.Input.Focus();

        // Act
        scene.Press(Key.Enter, PhysicalKey.Enter);
        scene.Press(Key.Right, PhysicalKey.ArrowRight);
        var preview = model.Value;
        scene.Press(key, physical);
        var selected = (model.Value, scene.Popup.IsOpen, scene.Pencil.IsVisible);
        scene.After.Focus();
        scene.Flush();

        // Assert
        Assert.Equal(initial, preview);
        Assert.Equal((initial + 1, false, false), selected);
        Assert.Equal(1, publications);
        Assert.True(property.IsSync);
    }

    [AvaloniaTheory]
    [InlineData(16)]
    [InlineData(17)]
    public void Click_WithTypedPart_CommitsTextOnOpenThenDistinctChoice(int chosen)
    {
        // Arrange
        using var model = new ReactiveProperty<int?>(15);
        using var property = new PropertyDatePartPickerReactive("day", model);
        using var scene = new Scene(property);
        var writes = new List<int?>();
        using var changes = model.Skip(1).Subscribe(writes.Add);
        scene.Type("16");

        // Act
        scene.Open();
        var open = (model.Value, property.Value.Value, scene.Popup.IsOpen);
        var grid = Assert.IsType<Border>(scene.Popup.Child);
        scene.Click(
            grid.GetVisualDescendants().OfType<Button>().Single(b => Equals(b.Tag, chosen))
        );

        // Assert
        Assert.Equal((16, 16, true), open);
        Assert.Equal<int?>(chosen == 16 ? [16] : [16, 17], writes);
        Assert.True(property.IsSync);
        Assert.False(scene.Pencil.IsVisible);
    }

    [AvaloniaTheory]
    [InlineData(true)]
    [InlineData(false)]
    public void Focus_WithoutTyping_DefersExternalNumberUntilLeaving(bool moveFocus)
    {
        // Arrange
        using var model = new ReactiveProperty<int?>(15);
        using var property = new PropertyDatePartPickerReactive("day", model);
        using var scene = new Scene(property);
        scene.Input.Focus();

        // Act
        model.Value = 17;
        var focused = (scene.Input.Text, property.Value.Value, property.IsSync);
        scene.Leave(moveFocus);
        var afterLeaving = (scene.Input.Text, model.Value);
        model.Value = 18;

        // Assert
        Assert.Equal(("15", 17, true), focused);
        Assert.Equal(("17", 17), afterLeaving);
        Assert.Equal("18", scene.Input.Text);
    }

    [AvaloniaFact]
    public void Enter_WhileStillFocused_AllowsLaterModelUpdates()
    {
        // Arrange
        using var model = new ReactiveProperty<int?>(15);
        using var property = new PropertyDatePartPickerReactive("day", model);
        using var scene = new Scene(property);
        scene.Type("16");
        scene.Press(Key.Enter, PhysicalKey.Enter);

        // Act
        model.Value = 17;

        // Assert
        Assert.True(scene.Input.IsFocused);
        Assert.Equal("17", scene.Input.Text);
        Assert.True(property.IsSync);
    }

    [AvaloniaTheory]
    [InlineData(Key.Enter, PhysicalKey.Enter)]
    [InlineData(Key.Escape, PhysicalKey.Escape)]
    public void Type_AfterEnterOrEscape_ResumesEditingUntilLeaving(Key key, PhysicalKey physical)
    {
        // Arrange
        using var model = new ReactiveProperty<int?>(15);
        using var property = new PropertyDatePartPickerReactive("day", model);
        using var scene = new Scene(property);
        scene.Type("16");
        scene.Press(key, physical);
        model.Value = 17;
        Assert.True(scene.Input.IsFocused);
        Assert.Equal("17", scene.Input.Text);

        // Act
        scene.Type("18");
        Assert.False(property.IsSync);
        Assert.True(scene.Pencil.IsVisible);
        scene.Type("17");
        model.Value = 19;
        var editing = (scene.Input.Text, property.IsSync);
        scene.Leave(moveFocus: false);

        // Assert
        Assert.Equal(("17", true), editing);
        Assert.Equal("19", scene.Input.Text);
        Assert.Equal(19, model.Value);
    }

    [AvaloniaFact]
    public void CommitInput_AfterModelChangeAndRestore_AppliesTypedNumber()
    {
        // Arrange
        using var model = new ReactiveProperty<int?>(15);
        using var property = new PropertyDatePartPickerReactive("day", model);
        using var scene = new Scene(property);
        scene.Type("16");

        // Act
        model.Value = 17;
        model.Value = 15;
        scene.Picker.CommitInput();

        // Assert
        Assert.Equal(16, model.Value);
        Assert.Equal("16", scene.Input.Text);
        Assert.True(property.IsSync);
    }

    [AvaloniaFact]
    public void Model_WhilePartGridIsOpen_ClosesGridAndShowsLatestNumber()
    {
        // Arrange
        using var model = new ReactiveProperty<int?>(15);
        using var property = new PropertyDatePartPickerReactive("day", model);
        using var scene = new Scene(property);
        scene.Input.Focus();
        scene.Open();

        // Act
        model.Value = 17;

        // Assert
        Assert.False(scene.Popup.IsOpen);
        Assert.Equal(17, model.Value);
        Assert.Equal("17", scene.Input.Text);
        Assert.True(property.IsSync);
    }

    [AvaloniaTheory]
    [InlineData(16)]
    [InlineData(null)]
    public void Leave_AfterModelMatchesThenDiffersFromInput_AppliesInput(int? expected)
    {
        // Arrange
        using var model = new ReactiveProperty<int?>(15);
        using var property = new PropertyDatePartPickerReactive("day", model);
        using var scene = new Scene(property);
        scene.Input.Focus();
        scene.Input.Text = expected?.ToString() ?? string.Empty;
        model.Value = expected;

        // Act
        model.Value = 17;
        scene.After.Focus();
        scene.Flush();

        // Assert
        Assert.Equal(expected, model.Value);
        Assert.Equal(expected?.ToString(), scene.Input.Text);
        Assert.True(property.IsSync);
    }

    [AvaloniaFact]
    public void Enter_AfterModelChangesToLeapDay_RejectsImpossibleYear()
    {
        // Arrange
        using var model = new ReactiveProperty<DateOnly?>(Initial);
        using var property = new PropertyCalendarPickerReactive<DateOnly>("date", model)
        {
            Parts = DateParts.Year,
        };
        using var scene = new Scene(property);
        scene.Type("2030");
        var latest = new DateOnly(2028, 2, 29);

        // Act
        model.Value = latest;
        scene.Press(Key.Enter, PhysicalKey.Enter);

        // Assert
        Assert.Equal(latest, model.Value);
        Assert.Equal("2030", scene.Input.Text);
        Assert.True(DataValidationErrors.GetHasErrors(scene.Input));
        Assert.False(property.IsSync);
    }

    [AvaloniaFact]
    public async Task Leave_AfterTimestampChange_AppliesYearToLatestValueAndUndo()
    {
        // Arrange
        var initial = new DateTimeOffset(2026, 4, 15, 0, 15, 0, TimeSpan.FromHours(14)).AddTicks(1);
        var latest = initial.ToUniversalTime();
        using var model = new ReactiveProperty<DateTimeOffset?>(initial);
        using var property = new PropertyCalendarPickerReactive<DateTimeOffset>("date", model)
        {
            Parts = DateParts.Year,
        };
        using var history = new UndoHistory<IViewModel>(property, new InMemoryUndoHistoryStore());
        using var scene = new Scene(property);
        scene.Type("2030");

        // Act
        model.OnNext(latest);
        scene.After.Focus();
        var applied = model.Value;
        await history.UndoAsync(TestContext.Current.CancellationToken);
        var restored = model.Value;
        await history.RedoAsync(TestContext.Current.CancellationToken);

        // Assert
        Assert.Equal(latest.AddYears(4), applied, DatePickerComparers.DateTimeOffset);
        Assert.Equal(latest, restored, DatePickerComparers.DateTimeOffset);
        Assert.Equal(applied, model.Value, DatePickerComparers.DateTimeOffset);
        Assert.True(property.IsSync);
    }

    [AvaloniaFact]
    public void CommitInput_AfterKindChange_PreservesLatestKind()
    {
        // Arrange
        var initial = Initial.ToDateTime(new TimeOnly(16, 45), DateTimeKind.Local);
        var latest = DateTime.SpecifyKind(initial, DateTimeKind.Utc);
        using var model = new ReactiveProperty<DateTime?>(initial);
        using var property = new PropertyCalendarPickerReactive<DateTime>("date", model)
        {
            Parts = DateParts.Year,
        };
        using var scene = new Scene(property);
        scene.Type("2030");

        // Act
        model.OnNext(latest);
        scene.Picker.CommitInput();
        scene.Flush();

        // Assert
        Assert.Equal(latest.AddYears(4), model.Value, DatePickerComparers.DateTime);
        Assert.Equal(model.Value, property.Value.Value, DatePickerComparers.DateTime);
        Assert.True(property.IsSync);
    }

    [AvaloniaTheory]
    [InlineData(2027)]
    [InlineData(2030)]
    public void ChooseYear_AfterTimestampChange_PreservesLatestHiddenParts(int latestYear)
    {
        // Arrange
        var initial = Initial.ToDateTime(TimeOnly.MinValue);
        var latest = new DateTime(latestYear, 5, 25, 16, 45, 0, DateTimeKind.Utc).AddTicks(1);
        using var model = new ReactiveProperty<DateTime?>(initial);
        using var property = new PropertyCalendarPickerReactive<DateTime>("date", model)
        {
            Parts = DateParts.Year,
            Culture = CultureInfo.InvariantCulture,
        };
        using var scene = new Scene(property);
        scene.Input.Focus();
        scene.Open();
        var calendar = Assert.IsType<CalendarEditor>(scene.Popup.Child);

        // Act
        model.Value = latest;
        var year = calendar
            .GetVisualDescendants()
            .OfType<CalendarPeriodCell>()
            .Single(cell => Equals(cell.Content, "2030"));
        scene.Click(year);

        // Assert
        var expected = new DateTime(2030, 5, 25, 16, 45, 0, DateTimeKind.Utc).AddTicks(1);
        Assert.Equal(expected, model.Value, DatePickerComparers.DateTime);
        Assert.Equal("2030", scene.Input.Text);
        Assert.True(property.IsSync);
    }

    [AvaloniaFact]
    public void Open_AfterModelChange_AppliesYearToLatestMonthAndDay()
    {
        // Arrange
        using var model = new ReactiveProperty<DateOnly?>(Initial);
        using var property = new PropertyCalendarPickerReactive<DateOnly>("date", model)
        {
            Parts = DateParts.Year,
        };
        using var scene = new Scene(property);
        scene.Type("2030");

        // Act
        model.Value = new DateOnly(2027, 5, 19);
        var pending = (scene.Input.Text, property.IsSync);
        scene.Open();

        // Assert
        Assert.Equal(("2030", false), pending);
        Assert.Equal(new DateOnly(2030, 5, 19), model.Value);
        Assert.True(scene.Popup.IsOpen);
        Assert.True(property.IsSync);
    }

    [AvaloniaFact]
    public void Escape_AfterExternalChange_RestoresLatestNumber()
    {
        // Arrange
        using var model = new ReactiveProperty<int?>(15);
        using var property = new PropertyDatePartPickerReactive("day", model);
        using var scene = new Scene(property);
        scene.Type("16");

        // Act
        model.Value = 17;
        var pending = (scene.Input.Text, property.IsSync);
        scene.Press(Key.Escape, PhysicalKey.Escape);

        // Assert
        Assert.Equal(("16", false), pending);
        Assert.Equal("17", scene.Input.Text);
        Assert.Equal(17, model.Value);
        Assert.True(property.IsSync);
    }

    [AvaloniaFact]
    public void Culture_WithSameName_RefreshesMonthNames()
    {
        // Arrange
        using var model = new ReactiveProperty<int?>(4);
        using var property = new PropertyDatePartPickerReactive("month", model)
        {
            Part = DatePart.Month,
            Culture = new CultureInfo("en-US"),
        };
        using var scene = new Scene(property);
        var replacement = new CultureInfo("en-US");
        var names = replacement.DateTimeFormat.MonthNames;
        names[3] = "Custom April";
        replacement.DateTimeFormat.MonthNames = names;

        // Act
        property.Culture = replacement;
        scene.Flush();

        // Assert
        Assert.Equal("Custom April", scene.Input.Text);
        Assert.True(property.IsSync);
    }

    [AvaloniaFact]
    public void DefaultValue_AfterRebinding_UpdatesOnlyTheAttachedPicker()
    {
        // Arrange
        using var model = new ReactiveProperty<DateOnly?>();
        using var property = new PropertyCalendarPickerReactive<DateOnly>("date", model);
        using var replacement = new PropertyCalendarPickerReactive<DateOnly>("next", model)
        {
            DefaultValue = Initial.AddYears(1),
        };
        using var scene = new Scene(property);
        var previous = Assert.IsType<DatePickerForDateOnly>(scene.Picker);

        // Act
        property.DefaultValue = Initial;
        var applied = previous.DefaultValue;
        scene.Row.DataContext = replacement;
        var detached = previous.DefaultValue;
        property.DefaultValue = Initial.AddDays(1);
        scene.Flush();

        // Assert
        Assert.Equal(Initial, applied);
        Assert.Equal(detached, previous.DefaultValue);
        Assert.Equal(
            replacement.DefaultValue,
            Assert.IsType<DatePickerForDateOnly>(scene.Picker).DefaultValue
        );
    }

    [AvaloniaFact]
    public void DefaultValue_WithNewOffset_CalendarCommitsLatestDay()
    {
        // Arrange
        var original = new DateTimeOffset(2026, 4, 14, 0, 15, 0, TimeSpan.FromHours(14));
        using var model = new ReactiveProperty<DateTimeOffset?>();
        using var property = new PropertyCalendarPickerReactive<DateTimeOffset>("date", model)
        {
            DefaultValue = original,
        };
        using var scene = new Scene(property);
        scene.Input.Focus();
        scene.Open();

        // Act
        property.DefaultValue = original.ToUniversalTime();
        scene.Flush();
        scene.Press(Key.Enter, PhysicalKey.Enter);

        // Assert
        Assert.Equal(original.ToUniversalTime(), model.Value, DatePickerComparers.DateTimeOffset);
        Assert.True(property.IsSync);
    }

    [AvaloniaFact]
    public void DefaultValue_WithSameInstant_AppliesLatestOffsetToFirstSelection()
    {
        // Arrange
        var original = new DateTimeOffset(2026, 4, 15, 0, 30, 0, TimeSpan.FromHours(3));
        using var model = new ReactiveProperty<DateTimeOffset?>();
        using var property = new PropertyCalendarPickerReactive<DateTimeOffset>("date", model)
        {
            Parts = DateParts.Year,
            DefaultValue = original,
        };
        using var scene = new Scene(property);

        // Act
        property.DefaultValue = original.ToUniversalTime();
        scene.Type("2030");
        scene.Press(Key.Enter, PhysicalKey.Enter);

        // Assert
        Assert.Equal(
            original.ToUniversalTime().AddYears(4),
            model.Value,
            DatePickerComparers.DateTimeOffset
        );
    }

    [AvaloniaFact]
    public void Escape_InPartGridAndField_KeepsNumberCommittedOnOpen()
    {
        // Arrange
        using var model = new ReactiveProperty<int?>(15);
        using var property = new PropertyDatePartPickerReactive("day", model);
        using var scene = new Scene(property);
        scene.Type("16");
        scene.Open();

        // Act
        scene.Press(Key.Escape, PhysicalKey.Escape);
        var closed = (scene.Popup.IsOpen, property.Value.Value, scene.Pencil.IsVisible);
        scene.Press(Key.Escape, PhysicalKey.Escape);

        // Assert
        Assert.Equal((false, 16, false), closed);
        Assert.Equal(16, model.Value);
        Assert.Equal("16", scene.Input.Text);
        Assert.True(property.IsSync);
    }

    [AvaloniaFact]
    public void Reattach_AfterModelChange_ResumesWithoutDuplicateCommits()
    {
        // Arrange
        using var model = new ReactiveProperty<int?>(15);
        using var property = new PropertyDatePartPickerReactive("day", model);
        using var scene = new Scene(property);
        var panel = scene.Window.Content;
        var publications = 0;
        using var events = property.Events.Catch<UndoEvent<IViewModel>>(_ => publications++);

        // Act
        scene.Window.Content = null;
        model.Value = 19;
        scene.Window.Content = panel;
        scene.Flush();
        var text = scene.Input.Text;
        scene.Type("20");
        scene.Click(scene.Background);

        // Assert
        Assert.Equal("19", text);
        Assert.Equal(20, model.Value);
        Assert.Equal(1, publications);
    }

    [AvaloniaFact]
    public void CancelCommand_WithPendingDate_DiscardsOnlyText()
    {
        // Arrange
        using var model = new ReactiveProperty<DateOnly?>(Initial);
        using var property = new PropertyCalendarPickerReactive<DateOnly>("date", model)
        {
            DisplayFormat = "O",
        };
        using var scene = new Scene(property);
        var changes = new List<DateOnly?>();
        using var subscription = property.Value.AsObservable().Skip(1).Subscribe(changes.Add);

        // Act
        scene.Type("2026-04-16");
        var editing = (scene.Input.Text, property.Value.Value, model.Value, property.IsSync);
        Assert.Equal(scene.Input.Text, property.Text.Value);
        property.CancelCommand.Execute(Unit.Default);
        scene.After.Focus();

        // Assert
        Assert.Equal(("2026-04-16", Initial, Initial, false), editing);
        Assert.Equal("2026-04-15", scene.Input.Text);
        Assert.Equal(Initial, model.Value);
        Assert.Empty(changes);
        Assert.True(property.IsSync);
    }

    [AvaloniaTheory]
    [InlineData(true)]
    [InlineData(false)]
    public void Leave_AfterReturningToEmptyText_KeepsLatestModelValue(bool clearable)
    {
        // Arrange
        using var model = new ReactiveProperty<int?>(null);
        using var property = new PropertyDatePartPickerReactive("day", model)
        {
            IsClearable = clearable,
        };
        using var scene = new Scene(property);
        var publications = 0;
        using var events = property.Events.Catch<UndoEvent<IViewModel>>(_ => publications++);
        scene.Type("16");
        Assert.False(property.IsSync);

        // Act
        scene.Input.SelectAll();
        scene.Press(Key.Back, PhysicalKey.Backspace);
        Assert.True(property.IsSync);
        model.Value = 17;
        scene.After.Focus();

        // Assert
        Assert.Equal(17, model.Value);
        Assert.Equal("17", scene.Input.Text);
        Assert.False(DataValidationErrors.GetHasErrors(scene.Input));
        Assert.Equal(0, publications);
    }

    [AvaloniaFact]
    public void Model_WithRepeatedNumber_PreservesDeletedTextUntilConfirmation()
    {
        // Arrange
        using var model = new ReactiveProperty<int?>(15);
        using var property = new PropertyDatePartPickerReactive("day", model, enableUndo: false);
        using var scene = new Scene(property);
        var publications = 0;
        using var events = property.Events.Catch<UndoEvent<IViewModel>>(_ => publications++);
        scene.Input.Focus();
        scene.Input.SelectAll();
        scene.Press(Key.Back, PhysicalKey.Backspace);

        // Act
        model.OnNext(15);
        var pending = (scene.Input.Text, property.Value.Value, model.Value, property.IsSync);
        scene.Press(Key.Enter, PhysicalKey.Enter);

        // Assert
        Assert.Equal((string.Empty, 15, 15, false), pending);
        Assert.Null(model.Value);
        Assert.Null(property.Value.Value);
        Assert.True(property.IsSync);
        Assert.Equal(0, publications);
    }

    [AvaloniaFact]
    public void Model_AfterRecoverableError_PreservesPendingTextAndClearsError()
    {
        // Arrange
        using var model = new ReactiveProperty<int?>(15);
        using var property = new PropertyDatePartPickerReactive("day", model);
        using var scene = new Scene(property);
        scene.Type("16");

        // Act
        model.OnErrorResume(new InvalidOperationException("Unavailable"));
        var duringInput = (property.ErrorMessage, scene.Input.Text, property.IsSync);
        model.Value = 17;
        var updated = (scene.Input.Text, property.Value.Value, property.IsSync);
        scene.After.Focus();

        // Assert
        Assert.Equal(("Unavailable", "16", false), duringInput);
        Assert.Equal(("16", 17, false), updated);
        Assert.Null(property.ErrorMessage);
        Assert.Equal("16", scene.Input.Text);
        Assert.Equal(16, model.Value);
        Assert.True(property.IsSync);
    }

    [AvaloniaFact]
    public void Enter_AfterModelFailure_RestoresLastAcceptedNumber()
    {
        // Arrange
        using var model = new ReactiveProperty<int?>(15);
        using var property = new PropertyDatePartPickerReactive("day", model);
        using var scene = new Scene(property);
        var publications = 0;
        using var events = property.Events.Catch<UndoEvent<IViewModel>>(_ => publications++);
        scene.Type("16");

        // Act
        model.OnCompleted(Result.Failure(new InvalidOperationException("Disconnected")));
        scene.Press(Key.Enter, PhysicalKey.Enter);

        // Assert
        Assert.Equal("Disconnected", property.ErrorMessage);
        Assert.Equal(15, property.Value.Value);
        Assert.Equal("15", scene.Input.Text);
        Assert.True(property.IsSync);
        Assert.Equal(0, publications);
    }

    [AvaloniaFact]
    public void Enter_WhenModelRejectsDate_DoesNotExposeRejectedValue()
    {
        // Arrange
        using var model = new ReactiveProperty<DateOnly?>(Initial);
        using var reject = model
            .Where(date => date > Initial)
            .Subscribe(_ => model.Value = Initial);
        using var property = new PropertyCalendarPickerReactive<DateOnly>("date", model)
        {
            DisplayFormat = "O",
        };
        using var scene = new Scene(property);
        var changes = new List<DateOnly?>();
        using var subscription = property.Value.AsObservable().Skip(1).Subscribe(changes.Add);
        scene.Type("2026-04-16");

        // Act
        scene.Press(Key.Enter, PhysicalKey.Enter);

        // Assert
        Assert.Empty(changes);
        Assert.Equal(Initial, model.Value);
        Assert.Equal("2026-04-15", scene.Input.Text);
        Assert.True(property.IsSync);
    }

    [AvaloniaFact]
    public void Leave_ImmediatelyAfterReducingMaximum_ValidatesAgainstLatestLimit()
    {
        // Arrange
        using var model = new ReactiveProperty<int?>(15);
        using var property = new PropertyDatePartPickerReactive("day", model);
        using var scene = new Scene(property);
        scene.Type("21");

        // Act
        property.Maximum = 20;
        scene.After.Focus();
        scene.Flush();

        // Assert
        Assert.Equal(15, model.Value);
        Assert.Equal("21", scene.Input.Text);
        Assert.True(DataValidationErrors.GetHasErrors(scene.Input));
        Assert.False(property.IsSync);
    }

    [AvaloniaFact]
    public void Leave_ImmediatelyAfterAddingBlackout_RejectsNewlyBlockedDate()
    {
        // Arrange
        using var model = new ReactiveProperty<DateOnly?>(Initial);
        using var property = new PropertyCalendarPickerReactive<DateOnly>("date", model)
        {
            DisplayFormat = "O",
        };
        using var scene = new Scene(property);
        scene.Type("2026-04-16");
        var blocked = Initial.AddDays(1);

        // Act
        property.BlackoutDates = [(blocked, blocked)];
        scene.After.Focus();
        scene.Flush();

        // Assert
        Assert.Equal(Initial, model.Value);
        Assert.Equal("2026-04-16", scene.Input.Text);
        Assert.True(DataValidationErrors.GetHasErrors(scene.Input));
        Assert.False(property.IsSync);
    }

    [AvaloniaFact]
    public void Leave_ImmediatelyAfterDisablingClear_RejectsDeletedText()
    {
        // Arrange
        using var model = new ReactiveProperty<int?>(15);
        using var property = new PropertyDatePartPickerReactive("day", model);
        using var scene = new Scene(property);
        scene.Input.Focus();
        scene.Input.SelectAll();
        scene.Press(Key.Back, PhysicalKey.Backspace);

        // Act
        property.IsClearable = false;
        scene.After.Focus();
        scene.Flush();

        // Assert
        Assert.Equal(15, model.Value);
        Assert.True(string.IsNullOrEmpty(scene.Input.Text));
        Assert.True(DataValidationErrors.GetHasErrors(scene.Input));
        Assert.False(property.IsSync);
    }

    [AvaloniaFact]
    public void Enter_AfterRemovingLimit_ClearsPreviousError()
    {
        // Arrange
        using var model = new ReactiveProperty<DateOnly?>(Initial);
        using var property = new PropertyCalendarPickerReactive<DateOnly>("date", model);
        using var scene = new Scene(property);
        property.DisplayFormat = "O";
        scene.Type("2026-04-14");
        property.MinDate = Initial;
        scene.Press(Key.Enter, PhysicalKey.Enter);
        var rejected = DataValidationErrors.GetHasErrors(scene.Input);

        // Act
        property.MinDate = null;
        scene.Press(Key.Enter, PhysicalKey.Enter);

        // Assert
        Assert.True(rejected);
        Assert.Equal(Initial.AddDays(-1), model.Value);
        Assert.True(property.IsSync);
        Assert.False(DataValidationErrors.GetHasErrors(scene.Input));
    }

    [AvaloniaFact]
    public void Enter_WhenDraftBecomesBlocked_ShowsErrorWithoutHistory()
    {
        // Arrange
        using var model = new ReactiveProperty<DateOnly?>(Initial);
        using var property = new PropertyCalendarPickerReactive<DateOnly>("date", model);
        using var scene = new Scene(property);
        var publications = 0;
        using var events = property.Events.Catch<UndoEvent<IViewModel>>(_ => publications++);
        var blocked = Initial.AddDays(1);
        property.DisplayFormat = "O";
        scene.Type("2026-04-16");

        // Act
        property.BlackoutDates = [(blocked, blocked)];
        scene.Press(Key.Enter, PhysicalKey.Enter);

        // Assert
        Assert.Equal(Initial, model.Value);
        Assert.Equal(Initial, property.Value.Value);
        Assert.Equal("2026-04-16", scene.Input.Text);
        Assert.True(DataValidationErrors.GetHasErrors(scene.Input));
        Assert.Equal(0, publications);
    }

    [AvaloniaTheory]
    [InlineData(true)]
    [InlineData(false)]
    public void Confirm_AfterReducingMaximum_RejectsTypedNumber(bool usePencil)
    {
        // Arrange
        using var model = new ReactiveProperty<int?>(15);
        using var property = new PropertyDatePartPickerReactive("day", model);
        using var scene = new Scene(property);
        scene.Type("21");
        property.Maximum = 20;
        scene.Flush();

        // Act
        if (usePencil)
        {
            scene.Click(scene.Pencil);
        }
        else
        {
            scene.After.Focus();
        }
        scene.Flush();

        // Assert
        Assert.Equal(15, model.Value);
        Assert.True(DataValidationErrors.GetHasErrors(scene.Input));
        Assert.False(property.IsSync);
    }

    [AvaloniaFact]
    public void Pencil_AfterDisablingClearWithDeletedText_RejectsEmptyDraft()
    {
        // Arrange
        using var model = new ReactiveProperty<int?>(15);
        using var property = new PropertyDatePartPickerReactive("day", model);
        using var scene = new Scene(property);
        var publications = 0;
        using var events = property.Events.Catch<UndoEvent<IViewModel>>(_ => publications++);
        scene.Input.Focus();
        scene.Input.SelectAll();
        scene.Press(Key.Back, PhysicalKey.Backspace);

        // Act
        property.IsClearable = false;
        scene.Flush();
        scene.Click(scene.Pencil);

        // Assert
        Assert.Equal(15, model.Value);
        Assert.True(string.IsNullOrEmpty(scene.Input.Text));
        Assert.True(DataValidationErrors.GetHasErrors(scene.Input));
        Assert.False(property.IsSync);
        Assert.Equal(0, publications);
    }

    [AvaloniaTheory]
    [InlineData("21", 15, true)]
    [InlineData("19", 19, false)]
    public void Enter_AfterReducingMaximum_ValidatesTypedText(
        string text,
        int expected,
        bool hasError
    )
    {
        // Arrange
        using var model = new ReactiveProperty<int?>(15);
        using var property = new PropertyDatePartPickerReactive("day", model);
        using var scene = new Scene(property);
        var publications = 0;
        using var events = property.Events.Catch<UndoEvent<IViewModel>>(_ => publications++);
        scene.Type(text);

        // Act
        property.Maximum = 20;
        scene.Flush();
        scene.Press(Key.Enter, PhysicalKey.Enter);

        // Assert
        Assert.Equal(expected, model.Value);
        Assert.Equal(text, scene.Input.Text);
        Assert.Equal(hasError, DataValidationErrors.GetHasErrors(scene.Input));
        Assert.Equal(!hasError, property.IsSync);
        Assert.Equal(hasError ? 0 : 1, publications);
    }

    [AvaloniaFact]
    public void Enter_AfterDisablingClear_RejectsPendingClear()
    {
        // Arrange
        using var model = new ReactiveProperty<int?>(15);
        using var property = new PropertyDatePartPickerReactive("day", model);
        using var scene = new Scene(property);
        scene.Input.Focus();
        scene.Input.SelectAll();
        scene.Press(Key.Back, PhysicalKey.Backspace);

        // Act
        property.IsClearable = false;
        scene.Press(Key.Enter, PhysicalKey.Enter);

        // Assert
        Assert.Equal(15, model.Value);
        Assert.Equal(15, property.Value.Value);
        Assert.True(string.IsNullOrEmpty(scene.Input.Text));
        Assert.True(DataValidationErrors.GetHasErrors(scene.Input));
        Assert.False(property.IsSync);
    }

    [AvaloniaFact]
    public void Escape_AfterDeletingText_RestoresValueWithoutHistory()
    {
        // Arrange
        using var model = new ReactiveProperty<int?>(15);
        using var property = new PropertyDatePartPickerReactive("day", model);
        using var scene = new Scene(property);
        scene.Input.Focus();
        var publications = 0;
        using var events = property.Events.Catch<UndoEvent<IViewModel>>(_ => publications++);

        // Act
        scene.Input.SelectAll();
        scene.Press(Key.Back, PhysicalKey.Backspace);
        var draft = (model.Value, scene.Pencil.IsVisible);
        scene.Press(Key.Escape, PhysicalKey.Escape);

        // Assert
        Assert.Equal((15, true), draft);
        Assert.Equal(15, model.Value);
        Assert.Equal("15", scene.Input.Text);
        Assert.True(property.IsSync);
        Assert.Equal(0, publications);
    }

    private sealed class Scene : UiTestScene
    {
        public Scene(IPropertyViewModel property)
            : base(width: 460, height: 520, themes: [AvaloniaTheme], show: false)
        {
            Row = new PropertyDatePickerView { DataContext = property };
            Window.Content = new StackPanel { Children = { Row, After, Background } };
            Show();
        }

        public PropertyDatePickerView Row { get; }
        public Button After { get; } = new() { Content = "Next" };
        public Border Background { get; } =
            new() { Height = 42, Background = global::Avalonia.Media.Brushes.Transparent };
        public DatePickerBase Picker =>
            Row.GetVisualDescendants().OfType<DatePickerBase>().Single();
        public TextBox Input => Picker.GetTemplateDescendants().OfType<TextBox>().Single();
        public Popup Popup => Picker.GetTemplateDescendants().OfType<Popup>().Single();
        public Button Pencil => Button("PART_Apply");
        public PropertyStatusView Status =>
            Row.GetVisualDescendants().OfType<PropertyStatusView>().Single();

        public Button Button(string name) =>
            Row.GetVisualDescendants().OfType<Button>().Single(b => b.Name == name);

        public void Type(string text)
        {
            Input.Focus();
            Input.SelectAll();
            Window.KeyTextInput(text);
            Flush();
        }

        public void Open()
        {
            Window.KeyPress(Key.Down, RawInputModifiers.Alt, PhysicalKey.ArrowDown, null);
            Window.KeyRelease(Key.Down, RawInputModifiers.Alt, PhysicalKey.ArrowDown, null);
            Flush();
        }

        public void Press(Key key, PhysicalKey physicalKey) => PressKey(key, physicalKey);

        public void Leave(bool moveFocus)
        {
            if (moveFocus)
            {
                After.Focus();
                Flush();
            }
            else
            {
                Click(Background);
            }
        }

        public void Click(Control target)
        {
            var point = target.TranslatePoint(
                new Point(target.Bounds.Width / 2, target.Bounds.Height / 2),
                Window
            );
            ArgumentNullException.ThrowIfNull(point);
            Window.MouseDown(point.Value, MouseButton.Left);
            Window.MouseUp(point.Value, MouseButton.Left);
            Flush();
        }
    }
}
*/
