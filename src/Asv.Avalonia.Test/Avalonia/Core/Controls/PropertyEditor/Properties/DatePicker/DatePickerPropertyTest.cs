using Asv.Modeling;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Input;
using Avalonia.Threading;
using Avalonia.VisualTree;
using R3;
using Xunit;

namespace Asv.Avalonia.Test;

public sealed class DatePickerPropertyTest
{
    private static readonly DateTimeOffset LeapDay = new(
        new DateTime(2024, 2, 29),
        TimeSpan.FromHours(14)
    );

    [AvaloniaFact]
    public async Task Historical_EditAndClear_RoundTripsHistory()
    {
        using var model = new ReactiveProperty<DateTimeOffset?>();
        using var property = new HistoricalDatePickerProperty("date", model);
        using var history = new UndoHistory<IViewModel>(property, new InMemoryUndoHistoryStore());
        var publications = 0;
        using var subscription = property.Events.Catch<UndoEvent<IViewModel>>(_ => publications++);
        var cancel = TestContext.Current.CancellationToken;

        model.Value = LeapDay.AddDays(-1);
        Assert.Equal(model.Value, property.ViewValue.Value);
        Assert.Equal(0, publications);
        property.ViewValue.Value = LeapDay;
        Assert.Equal(LeapDay, model.Value);
        property.ViewValue.Value = null;
        Assert.Null(model.Value);
        Assert.Equal(2, publications);

        await history.UndoAsync(cancel);
        Assert.True(LeapDay.EqualsExact(model.Value!.Value));
        Assert.Equal(LeapDay, property.ViewValue.Value);
        await history.RedoAsync(cancel);
        Assert.Null(property.ViewValue.Value);
        Assert.Null(model.Value);
        Assert.Equal(2, publications);
    }

    [AvaloniaFact]
    public async Task Editor_SharedModel_PublishesOnlyUserEdits()
    {
        using var model = new ReactiveProperty<DateTimeOffset?>(LeapDay);
        using var editor = new PropertyEditorViewModel("editor");
        var first = new PropertyDatePickerReactive("first", model);
        var second = new PropertyDatePickerReactive("second", model);
        editor.ItemsSource.Add(first);
        editor.ItemsSource.Add(second);
        using var history = new UndoHistory<IViewModel>(editor, new InMemoryUndoHistoryStore());
        var publications = 0;
        using var subscription = editor.Events.Catch<UndoEvent<IViewModel>>(_ => publications++);

        Assert.Equal(LeapDay, first.Value.Value);
        model.Value = null;
        Assert.Null(first.Value.Value);
        Assert.Null(second.Value.Value);
        Assert.Equal(0, publications);
        second.Value.Value = LeapDay;
        Assert.Equal(LeapDay, model.Value);
        Assert.Equal(LeapDay, first.Value.Value);
        Assert.Equal(1, publications);

        await history.UndoAsync(TestContext.Current.CancellationToken);
        Assert.Null(model.Value);
        Assert.Null(second.Value.Value);
        await history.RedoAsync(TestContext.Current.CancellationToken);
        Assert.True(LeapDay.EqualsExact(first.Value.Value!.Value));
        Assert.Equal(1, publications);
    }

    [AvaloniaFact]
    public void Editor_DisabledUndo_StillEditsAndReleasesModel()
    {
        using var model = new ReactiveProperty<DateTimeOffset?>();
        using var property = new PropertyDatePickerReactive("date", model, enableUndo: false);
        var publications = 0;
        using var subscription = property.Events.Catch<UndoEvent<IViewModel>>(_ => publications++);

        property.Value.Value = LeapDay;
        Assert.Equal(LeapDay, model.Value);
        Assert.Equal(0, publications);
        property.Dispose();
        Assert.False(model.HasObservers);
        model.Value = null;
        Assert.Null(model.Value);
        Assert.True(property.Value.IsDisposed);
    }

    [AvaloniaFact]
    public async Task Model_BackgroundChange_UpdatesBothViewsOnDispatcher()
    {
        using var model = new ReactiveProperty<DateTimeOffset?>();
        using var historical = new HistoricalDatePickerProperty("historical", model);
        using var property = new PropertyDatePickerReactive("date", model);
        var changes = new List<bool>();
        using var subscription = historical
            .ViewValue.Skip(1)
            .Merge(property.Value.Skip(1))
            .Subscribe(_ => changes.Add(Dispatcher.UIThread.CheckAccess()));

        await Task.Run(() => model.Value = LeapDay, TestContext.Current.CancellationToken);
        Dispatcher.UIThread.RunJobs();
        Assert.Equal([true, true], changes);
        Assert.Equal(LeapDay, historical.ViewValue.Value);
        Assert.Equal(LeapDay, property.Value.Value);
    }

    [AvaloniaFact]
    public void Editor_RecoverableModelError_ClearsOnNextValue()
    {
        using var model = new ReactiveProperty<DateTimeOffset?>();
        using var property = new PropertyDatePickerReactive("date", model);

        model.OnErrorResume(new InvalidOperationException("Date unavailable"));
        Assert.Equal("Date unavailable", property.ErrorMessage);
        model.Value = LeapDay;
        Assert.Null(property.ErrorMessage);
        Assert.Equal(LeapDay, property.Value.Value);
    }

    [AvaloniaFact]
    public void Editor_MixedThreadNotifications_KeepTheLatestValueAndError()
    {
        using var model = new ReactiveProperty<DateTimeOffset?>();
        using var property = new PropertyDatePickerReactive("date", model);
        var error = new InvalidOperationException("Date unavailable");

        var worker = new Thread(() => model.OnErrorResume(error));
        worker.Start();
        worker.Join();
        model.Value = LeapDay;
        Dispatcher.UIThread.RunJobs();
        Assert.Null(property.ErrorMessage);
        Assert.Equal(LeapDay, property.Value.Value);

        worker = new Thread(() => model.Value = null);
        worker.Start();
        worker.Join();
        model.OnErrorResume(error);
        Dispatcher.UIThread.RunJobs();
        Assert.Null(property.Value.Value);
        Assert.Equal(error.Message, property.ErrorMessage);
    }

    [AvaloniaFact]
    public void View_SelectionAndClear_FollowCurrentDataContext()
    {
        using var model = new ReactiveProperty<DateTimeOffset?>(LeapDay);
        using var property = new PropertyDatePickerReactive("date", model);
        using var otherModel = new ReactiveProperty<DateTimeOffset?>();
        using var otherProperty = new PropertyDatePickerReactive("other-date", otherModel);
        using var scene = new UiTestScene(
            width: 320,
            themes: [UiTestScene.AvaloniaTheme],
            show: false
        );
        var view = new PropertyDatePickerView { DataContext = property };
        var before = new Button();
        scene.Window.Content = new StackPanel { Children = { before, view } };
        scene.Show();
        var picker = Assert.Single(view.GetVisualDescendants().OfType<DatePicker>());

        before.Focus();
        property.Focus();
        Assert.True(picker.IsKeyboardFocusWithin);
        Assert.Equal(LeapDay, picker.SelectedDate);
        var clear = Assert.IsType<Button>(view.FindControl<Button>("PART_ClearDate"));
        Assert.True(clear.Focus());
        scene.Window.KeyPress(Key.Enter, RawInputModifiers.None, PhysicalKey.Enter, null);
        scene.Window.KeyRelease(Key.Enter, RawInputModifiers.None, PhysicalKey.Enter, null);
        Assert.Null(model.Value);
        view.DataContext = otherProperty;
        model.Value = LeapDay;
        Assert.Null(picker.SelectedDate);
        picker.SelectedDate = LeapDay.AddDays(1);
        Assert.Equal(LeapDay.AddDays(1), otherModel.Value);
        Assert.Equal(LeapDay, model.Value);
    }
}
