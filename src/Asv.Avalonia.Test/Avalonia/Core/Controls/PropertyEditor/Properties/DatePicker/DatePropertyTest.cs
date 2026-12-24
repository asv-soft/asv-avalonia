using Asv.Modeling;
using R3;
using Xunit;

namespace Asv.Avalonia.Test;

public class DatePropertyTest
{
    private static readonly DateTime Date = new(2024, 2, 29, 0, 0, 0, DateTimeKind.Local);

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Constructor_WithInitialDate_SynchronizesView(bool historical)
    {
        // Arrange
        using var model = new ReactiveProperty<DateTime?>(Date);

        // Act
        using var property = CreateProperty(historical, model, out var view);

        // Assert
        Assert.Equal(Date, view.Value);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void ModelUpdate_WithNewDate_UpdatesViewWithoutHistory(bool historical)
    {
        // Arrange
        using var model = new ReactiveProperty<DateTime?>();
        using var property = CreateProperty(historical, model, out var view);
        using var history = new UndoHistory<IViewModel>(property, new InMemoryUndoHistoryStore());

        // Act
        model.Value = Date;

        // Assert
        Assert.Equal(Date, view.Value);
        Assert.Empty(history.UndoStack);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Clear_WithRepeatedNull_RecordsOneChange(bool historical)
    {
        // Arrange
        using var model = new ReactiveProperty<DateTime?>(Date);
        using var property = CreateProperty(historical, model, out var view);
        using var history = new UndoHistory<IViewModel>(property, new InMemoryUndoHistoryStore());
        view.Value = null;

        // Act
        view.Value = null;

        // Assert
        Assert.Null(model.Value);
        Assert.Single(history.UndoStack);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Undo_AfterClearingLocalDate_RestoresDateAndKind(bool historical)
    {
        // Arrange
        using var model = new ReactiveProperty<DateTime?>(Date);
        using var property = CreateProperty(historical, model, out var view);
        using var history = new UndoHistory<IViewModel>(property, new InMemoryUndoHistoryStore());
        view.Value = null;

        // Act
        await history.UndoAsync(TestContext.Current.CancellationToken);

        // Assert
        Assert.Equal(Date, model.Value);
        Assert.Equal(Date.Kind, model.Value?.Kind);
        Assert.Equal(Date, view.Value);
        Assert.Empty(history.UndoStack);
        Assert.Single(history.RedoStack);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Redo_AfterUndoingClear_ClearsModelAndView(bool historical)
    {
        // Arrange
        using var model = new ReactiveProperty<DateTime?>(Date);
        using var property = CreateProperty(historical, model, out var view);
        using var history = new UndoHistory<IViewModel>(property, new InMemoryUndoHistoryStore());
        view.Value = null;
        await history.UndoAsync(TestContext.Current.CancellationToken);

        // Act
        await history.RedoAsync(TestContext.Current.CancellationToken);

        // Assert
        Assert.Null(model.Value);
        Assert.Null(view.Value);
        Assert.Single(history.UndoStack);
        Assert.Empty(history.RedoStack);
    }

    [Fact]
    public void ValueChange_WithUndoDisabled_UpdatesModelWithoutHistory()
    {
        // Arrange
        using var model = new ReactiveProperty<DateTime?>();
        using var property = new PropertyDatePickerReactive("date", model, enableUndo: false);
        var changes = new List<UndoEvent<IViewModel>>();
        using var subscription = property.Events.Catch<UndoEvent<IViewModel>>(changes.Add);

        // Act
        property.Value.Value = Date;

        // Assert
        Assert.Equal(Date, model.Value);
        Assert.Empty(changes);
    }

    [Fact]
    public void ValueChange_WithSharedModel_PublishesHistoryOnlyFromEditingProperty()
    {
        // Arrange
        using var model = new ReactiveProperty<DateTime?>();
        using var first = new PropertyDatePickerReactive("first", model);
        using var second = new PropertyDatePickerReactive("second", model);
        var changes = new List<UndoEvent<IViewModel>>();
        using var firstSubscription = first.Events.Catch<UndoEvent<IViewModel>>(changes.Add);
        using var secondSubscription = second.Events.Catch<UndoEvent<IViewModel>>(changes.Add);

        // Act
        first.Value.Value = Date;

        // Assert
        Assert.Equal(Date, second.Value.Value);
        Assert.Same(first, Assert.Single(changes).Sender);
    }

    private static ViewModel CreateProperty(
        bool historical,
        ReactiveProperty<DateTime?> model,
        out BindableReactiveProperty<DateTime?> view
    )
    {
        if (historical)
        {
            var property = new HistoricalDateProperty("date", model);
            view = property.ViewValue;
            return property;
        }

        var editor = new PropertyDatePickerReactive("date", model);
        view = editor.Value;
        return editor;
    }
}
