using System.Reflection;
using System.Text.Json;
using Asv.Avalonia.Example;
using Asv.Cfg;
using Asv.Common;
using Asv.Modeling;
using Avalonia.Controls;
using Avalonia.Headless.XUnit;
using Avalonia.Themes.Fluent;
using Avalonia.Threading;
using Avalonia.VisualTree;
using Microsoft.Extensions.Logging.Abstractions;
using R3;
using Xunit;

namespace Asv.Avalonia.Test;

public sealed class CustomDialogTextTest
{
    [Fact]
    public async Task UndoRedo_NestedChanges_RestoresValuesWithoutRecordingReplay()
    {
        // Arrange
        using var editor = new CustomDialogTextEditorViewModel(0);
        var child = editor.Child ?? throw new InvalidOperationException();
        var changes = new List<UndoEvent<IViewModel>>();
        using var subscription = editor.Events.Catch<UndoEvent<IViewModel>>(changes.Add);
        child.IsEnabled.Value = true;
        child.Value.Value = "nested";
        child.IsRequired.Value = true;
        var original = changes.ToArray();

        // Act
        foreach (var change in original.Reverse())
        {
            await child
                .Undo[change.ChangeId]
                .Undo(change.UndoChange, TestContext.Current.CancellationToken);
        }

        var undone = child.Capture();
        var countAfterUndo = changes.Count;
        foreach (var change in original)
        {
            await child
                .Undo[change.ChangeId]
                .Redo(change.UndoChange, TestContext.Current.CancellationToken);
        }

        // Assert
        Assert.Equal(3, original.Length);
        Assert.False(undone.IsEnabled);
        Assert.Equal(string.Empty, undone.Value);
        Assert.False(undone.IsRequired);
        Assert.Equal(3, countAfterUndo);
        Assert.True(child.IsEnabled.Value);
        Assert.Equal("nested", child.Value.Value);
        Assert.True(child.IsRequired.Value);
        Assert.Equal(3, changes.Count);
    }

    [Fact]
    public void Restore_NestedValues_DoesNotPublishUndoChanges()
    {
        // Arrange
        using var editor = new CustomDialogTextEditorViewModel(0);
        var changes = new List<UndoEvent<IViewModel>>();
        using var subscription = editor.Events.Catch<UndoEvent<IViewModel>>(changes.Add);
        var config = new CustomDialogTextConfig
        {
            IsEnabled = true,
            Child = new() { Value = "restored" },
        };

        // Act
        editor.Restore(config);

        // Assert
        Assert.Empty(changes);
    }

    [Fact]
    public void Restore_DisabledAncestor_PreservesChildSettingsAcrossSerialization()
    {
        // Arrange
        using var editor = new CustomDialogTextEditorViewModel(0);
        var child = editor.Child ?? throw new InvalidOperationException();
        editor.IsEnabled.Value = true;
        child.IsEnabled.Value = true;
        child.IsRequired.Value = true;
        child.Value.Value = "saved";
        editor.IsEnabled.Value = false;
        var json = JsonSerializer.Serialize(editor.Capture());
        using var restored = new CustomDialogTextEditorViewModel(0);

        // Act
        restored.Restore(JsonSerializer.Deserialize<CustomDialogTextConfig>(json));
        restored.IsEnabled.Value = true;

        // Assert
        Assert.NotNull(restored.Child);
        Assert.True(restored.Child.IsEnabled.Value);
        Assert.True(restored.Child.IsRequired.Value);
        Assert.Equal("saved", restored.Child.Value.Value);
    }

    [Fact]
    public void Restore_MissingConfiguration_DisablesPreviouslyEnabledEditor()
    {
        // Arrange
        using var editor = new CustomDialogTextEditorViewModel(0);
        var initiallyEnabled = editor.IsEnabled.Value;
        editor.IsEnabled.Value = true;

        // Act
        editor.Restore(null);

        // Assert
        Assert.False(initiallyEnabled);
        Assert.False(editor.IsEnabled.Value);
    }

    [Fact]
    public void Restore_ExcessiveDepth_LimitsEditorAndDialogToThreeLevels()
    {
        // Arrange
        using var editor = new CustomDialogTextEditorViewModel(0);
        var config = new CustomDialogTextConfig
        {
            IsEnabled = true,
            Child = new()
            {
                IsEnabled = true,
                Child = new()
                {
                    IsEnabled = true,
                    Child = new() { IsEnabled = true, IsRequired = true },
                },
            },
        };

        // Act
        editor.Restore(config);
        var captured = editor.Capture();
        using var dialog = new CustomDialogTextContentViewModel("", config);

        // Assert
        Assert.NotNull(editor.Child?.Child);
        Assert.Null(editor.Child.Child.Child);
        Assert.NotNull(captured.Child?.Child);
        Assert.Null(captured.Child.Child.Child);
        Assert.NotNull(dialog.Text.Nested?.Child?.Child);
        Assert.Null(dialog.Text.Nested.Child.Child.Child);
        Assert.True(dialog.IsValid.CurrentValue);
    }

    [Fact]
    public void IsValid_DeepErrors_RequiresEachFieldToBeCorrected()
    {
        // Arrange
        var config = new CustomDialogTextConfig
        {
            IsEnabled = true,
            IsRequired = true,
            Child = new()
            {
                IsEnabled = true,
                Child = new()
                {
                    IsEnabled = true,
                    IsRequired = true,
                    Value = " ",
                },
            },
        };
        using var model = new CustomDialogTextContentViewModel("message", config);
        var first = model.Text.Nested ?? throw new InvalidOperationException();
        var third = first.Child?.Child ?? throw new InvalidOperationException();
        var initiallyValid = model.IsValid.CurrentValue;

        // Act
        first.Value.Value = "first";
        var validAfterFirstCorrection = model.IsValid.CurrentValue;
        third.Value.Value = "third";

        // Assert
        Assert.False(initiallyValid);
        Assert.False(validAfterFirstCorrection);
        Assert.True(model.IsValid.CurrentValue);
        Assert.Equal(string.Empty, config.Value);
        Assert.Equal(" ", config.Child.Child.Value);
    }

    [Fact]
    public void IsValid_DisabledAncestor_ExcludesRequiredDescendants()
    {
        // Arrange
        var config = new CustomDialogTextConfig
        {
            IsEnabled = false,
            Child = new() { IsEnabled = true, IsRequired = true },
        };

        // Act
        using var dialog = new CustomDialogTextContentViewModel("", config);

        // Assert
        Assert.Null(dialog.Text.Nested);
        Assert.True(dialog.IsValid.CurrentValue);
    }

    [Fact]
    public void IsValid_MissingConfiguration_StartsValidWithoutNestedFields()
    {
        // Arrange
        const string message = "main";

        // Act
        using var dialog = new CustomDialogTextContentViewModel(message);

        // Assert
        Assert.Null(dialog.Text.Nested);
        Assert.True(dialog.IsValid.CurrentValue);
    }

    [Fact]
    public void Dispose_DialogWithNestedFields_DisposesDescendants()
    {
        // Arrange
        var model = new CustomDialogTextContentViewModel(
            "",
            new()
            {
                IsEnabled = true,
                Child = new() { IsEnabled = true },
            }
        );
        var child = model.Text.Nested?.Child ?? throw new InvalidOperationException();

        // Act
        model.Dispose();

        // Assert
        Assert.True(child.IsDisposed);
    }
}

public sealed class CustomDialogTextUiTest
{
    private const BindingFlags LayoutFlags = BindingFlags.Instance | BindingFlags.NonPublic;

    [AvaloniaFact]
    public void LayoutChanged_FirstEditorChange_NotifiesOnce()
    {
        // Arrange
        using var gallery = CreateGallery();
        var changed =
            typeof(DialogControlsPageViewModel)
                .GetField("_layoutChanged", LayoutFlags)
                ?.GetValue(gallery) as Subject<Unit>
            ?? throw new MissingFieldException(
                nameof(DialogControlsPageViewModel),
                "_layoutChanged"
            );
        var changes = 0;
        using var subscription = changed.Subscribe(_ => changes++);

        // Act
        gallery.CustomDialogEditor.TextEditor.IsEnabled.Value = true;

        // Assert
        Assert.Equal(1, changes);
    }

    [AvaloniaFact]
    public void LoadLayout_DisabledEditor_RestoresChildSettings()
    {
        // Arrange
        using var gallery = CreateGallery();
        var editor = gallery.CustomDialogEditor.TextEditor;
        var child = editor.Child ?? throw new InvalidOperationException();
        editor.IsEnabled.Value = true;
        child.Value.Value = "saved child";
        child.IsRequired.Value = true;
        editor.IsEnabled.Value = false;
        var saved =
            typeof(DialogControlsPageViewModel)
                .GetMethod("SaveLayout", LayoutFlags)
                ?.Invoke(gallery, null) as DialogControlsPageViewModelConfig
            ?? throw new MissingMethodException(nameof(DialogControlsPageViewModel), "SaveLayout");
        editor.Restore(null);

        // Act
        LoadLayout(gallery, saved);

        // Assert
        Assert.False(editor.IsEnabled.Value);
        Assert.Equal("saved child", child.Value.Value);
        Assert.True(child.IsRequired.Value);
    }

    [AvaloniaFact]
    public void LoadLayout_EmptyConfiguration_ResetsChildSettings()
    {
        // Arrange
        using var gallery = CreateGallery();
        var editor = gallery.CustomDialogEditor.TextEditor;
        var child = editor.Child ?? throw new InvalidOperationException();
        editor.IsEnabled.Value = true;
        child.Value.Value = "saved child";
        child.IsRequired.Value = true;

        // Act
        LoadLayout(gallery, new DialogControlsPageViewModelConfig());

        // Assert
        Assert.False(editor.IsEnabled.Value);
        Assert.Equal(string.Empty, child.Value.Value);
        Assert.False(child.IsRequired.Value);
    }

    [AvaloniaFact]
    public void LoadLayout_LegacyConfiguration_UsesEditorDefaults()
    {
        // Arrange
        using var gallery = CreateGallery();
        var legacy =
            JsonSerializer.Deserialize<DialogControlsPageViewModelConfig>(
                """{"CustomDialogTitle":"legacy","CustomDialogIsImageContent":true,"CustomDialogText":{"IsEnabled":true,"Value":"legacy nested"}}"""
            ) ?? throw new JsonException();

        // Act
        LoadLayout(gallery, legacy);

        // Assert
        Assert.Equal(
            new CustomDialogEditorConfig().Title,
            gallery.CustomDialogEditor.Title.ViewValue.Value
        );
        Assert.False(gallery.CustomDialogEditor.IsImageContent.ViewValue.Value);
        Assert.False(gallery.CustomDialogEditor.TextEditor.IsEnabled.Value);
        Assert.Equal(string.Empty, gallery.CustomDialogEditor.TextEditor.Value.Value);
    }

    [AvaloniaFact]
    public async Task UndoRedo_NestedTextChange_RestoresPreviousAndNewValues()
    {
        // Arrange
        using var gallery = CreateGallery();
        var nested =
            gallery.CustomDialogEditor.TextEditor.Child ?? throw new InvalidOperationException();
        using var history = new UndoHistory<IViewModel>(gallery, new InMemoryUndoHistoryStore());
        var cancellationToken = TestContext.Current.CancellationToken;
        nested.Value.Value = "history";

        // Act
        await history.UndoAsync(cancellationToken);
        var afterUndo = nested.Value.Value;
        await history.RedoAsync(cancellationToken);

        // Assert
        Assert.Equal(string.Empty, afterUndo);
        Assert.Equal("history", nested.Value.Value);
    }

    [AvaloniaFact]
    public async Task UndoRedo_NestedEnabledChange_PreservesText()
    {
        // Arrange
        using var gallery = CreateGallery();
        var nested =
            gallery.CustomDialogEditor.TextEditor.Child ?? throw new InvalidOperationException();
        using var history = new UndoHistory<IViewModel>(gallery, new InMemoryUndoHistoryStore());
        var cancellationToken = TestContext.Current.CancellationToken;
        nested.Value.Value = "history";
        nested.IsEnabled.Value = true;

        // Act
        await history.UndoAsync(cancellationToken);
        var afterUndo = nested.Capture();
        await history.RedoAsync(cancellationToken);

        // Assert
        Assert.False(afterUndo.IsEnabled);
        Assert.Equal("history", afterUndo.Value);
        Assert.Equal("history", nested.Value.Value);
        Assert.True(nested.IsEnabled.Value);
    }

    [AvaloniaFact]
    public void Show_Gallery_UsesListBoxForEditorSizeMode()
    {
        // Arrange
        using var gallery = CreateGallery();
        var galleryView = new DialogControlsPageView { DataContext = gallery };
        var galleryWindow = new Window
        {
            Content = galleryView,
            Width = 1200,
            Height = 900,
        };
        galleryWindow.Styles.Add(new FluentTheme());
        try
        {
            // Act
            galleryWindow.Show();
            Dispatcher.UIThread.RunJobs();

            // Assert
            var editorView = Assert.Single(
                galleryView.GetVisualDescendants().OfType<CustomDialogEditorView>()
            );
            Assert.Empty(galleryView.GetVisualDescendants().OfType<ComboBox>());
            var sizeModeSelector = Assert.Single(
                galleryView.GetVisualDescendants().OfType<ListBox>()
            );
            Assert.Contains(sizeModeSelector, editorView.GetVisualDescendants().OfType<ListBox>());
        }
        finally
        {
            galleryWindow.Close();
        }
    }

    [AvaloniaFact]
    public void Show_TextEditor_DisplaysLocalizedToggleLabels()
    {
        // Arrange
        using var model = new CustomDialogTextEditorViewModel(0);
        var view = new CustomDialogTextEditorView { DataContext = model };

        // Act
        using var window = ShowEditor(view);
        Dispatcher.UIThread.RunJobs();

        // Assert
        var first = Assert.Single(view.GetVisualDescendants().OfType<ToggleSwitch>());
        Assert.Equal(
            Example.RS.ResourceManager.GetString("CustomDialog_NestedOn"),
            first.OnContent
        );
        Assert.Equal(
            Example.RS.ResourceManager.GetString("CustomDialog_NestedOff"),
            first.OffContent
        );
    }

    [AvaloniaFact]
    public void Toggle_EnablingEachLevel_RevealsOnlyThreeInputsWithoutLocalUndo()
    {
        // Arrange
        using var model = new CustomDialogTextEditorViewModel(0);
        var view = new CustomDialogTextEditorView { DataContext = model };
        using var window = ShowEditor(view);
        Dispatcher.UIThread.RunJobs();

        // Act
        var visibleCounts = EnableLevels(view);

        // Assert
        Assert.Equal([1, 2, 3], visibleCounts);
        Assert.Equal(3, view.GetVisualDescendants().OfType<ToggleSwitch>().Count());
        var inputs = view.GetVisualDescendants().OfType<TextBox>().ToArray();
        Assert.All(inputs, input => Assert.False(input.IsUndoEnabled));
        Assert.Equal(3, inputs.Count(x => x.IsEffectivelyVisible));
    }

    [AvaloniaFact]
    public void Toggle_ReopeningAncestor_PreservesNestedValues()
    {
        // Arrange
        using var model = new CustomDialogTextEditorViewModel(0);
        var view = new CustomDialogTextEditorView { DataContext = model };
        using var window = ShowEditor(view);
        Dispatcher.UIThread.RunJobs();
        var first = view.GetVisualDescendants().OfType<ToggleSwitch>().Single();
        EnableLevels(view);

        var inputs = view.GetVisualDescendants().OfType<TextBox>().ToArray();
        inputs[2].Text = "retained";
        view.GetVisualDescendants().OfType<CheckBox>().Last().IsChecked = true;

        // Act
        first.IsChecked = false;
        Dispatcher.UIThread.RunJobs();
        var hidden = inputs.All(x => !x.IsEffectivelyVisible);
        first.IsChecked = true;
        Dispatcher.UIThread.RunJobs();

        // Assert
        Assert.True(hidden);
        Assert.NotNull(model.Child?.Child);
        Assert.Equal("retained", model.Child.Child.Value.Value);
        Assert.True(model.Child.Child.IsRequired.Value);
        Assert.Equal(3, inputs.Count(x => x.IsEffectivelyVisible));
    }

    [AvaloniaTheory]
    [InlineData(true)]
    [InlineData(false)]
    public void ApplyDialog_RequiredFieldCorrected_RestoresConfiguredButtonState(bool enabled)
    {
        // Arrange
        using var model = new CustomDialogTextContentViewModel(
            "",
            new() { IsEnabled = true, IsRequired = true }
        );
        var dialog = new ContentDialog(model) { IsPrimaryButtonEnabled = enabled };
        var nested = model.Text.Nested ?? throw new InvalidOperationException();

        // Act
        model.ApplyDialog(dialog);
        var enabledWhileInvalid = dialog.IsPrimaryButtonEnabled;
        nested.Value.Value = "valid";

        // Assert
        Assert.False(enabledWhileInvalid);
        Assert.Equal(enabled, dialog.IsPrimaryButtonEnabled);
    }

    [AvaloniaFact]
    public void Text_NestedFieldEdited_UpdatesDialogAndKeepsMainTextReadOnly()
    {
        // Arrange
        using var model = new CustomDialogTextContentViewModel(
            "main",
            new() { IsEnabled = true, IsRequired = true }
        );
        var view = new CustomDialogTextContentView { DataContext = model };
        using var window = ShowEditor(view);
        Dispatcher.UIThread.RunJobs();
        var input = view.GetVisualDescendants().OfType<TextBox>().Single();

        // Act
        input.Text = "filled";
        Dispatcher.UIThread.RunJobs();

        // Assert
        Assert.Contains(view.GetVisualDescendants().OfType<TextBlock>(), x => x.Text == "main");
        Assert.Empty(view.GetVisualDescendants().OfType<CheckBox>());
        Assert.Equal("filled", model.Text.Nested?.Value.Value);
        Assert.True(model.IsValid.CurrentValue);
    }

    private static DialogControlsPageViewModel CreateGallery()
    {
        var cfg = new InMemoryConfiguration();
        return new DialogControlsPageViewModel(
            new GalleryContext(),
            NullLoggerFactory.Instance,
            NullDialogService.Instance,
            new UnitService([
                new LatitudeUnit(cfg, [new LatitudeDegreeUnitItem()]),
                new LongitudeUnit(cfg, [new LongitudeDegreeUnitItem()]),
                new AltitudeUnit(cfg, [new AltitudeMeterUnitItem()]),
            ])
        );
    }

    private static void LoadLayout(
        DialogControlsPageViewModel gallery,
        DialogControlsPageViewModelConfig config
    )
    {
        var load =
            typeof(DialogControlsPageViewModel).GetMethod("LoadLayout", LayoutFlags)
            ?? throw new MissingMethodException(nameof(DialogControlsPageViewModel), "LoadLayout");
        load.Invoke(gallery, [config]);
    }

    private static List<int> EnableLevels(CustomDialogTextEditorView view)
    {
        var visibleCounts = new List<int>();

        for (var depth = 1; depth <= 3; depth++)
        {
            var visible = view.GetVisualDescendants()
                .OfType<ToggleSwitch>()
                .Where(x => x.IsEffectivelyVisible)
                .ToArray();
            visibleCounts.Add(visible.Length);
            visible[^1].IsChecked = true;
            Dispatcher.UIThread.RunJobs();
        }

        return visibleCounts;
    }

    private static IDisposable ShowEditor(Control view)
    {
        var window = new Window
        {
            Content = view,
            Width = 600,
            Height = 600,
        };
        window.Styles.Add(new FluentTheme());
        window.Show();
        return Disposable.Create(() => window.Close());
    }

    private sealed class GalleryContext : ITreeSubPageContext<IControlsGalleryPage>
    {
        public NavArgs Args => default;
        public IControlsGalleryPage Context => throw new NotSupportedException();
    }
}
