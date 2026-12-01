using Asv.Avalonia.Example;
using Asv.Cfg;
using Asv.Common;
using Asv.Modeling;
using Avalonia.Controls;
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
    public async Task Editor_UndoRedo_RoutesNestedChangesWithoutRecordingReplay()
    {
        using var editor = new CustomDialogTextEditorViewModel(0);
        var child = editor.Child!;
        var changes = new List<UndoEvent<IViewModel>>();
        using var subscription = editor.Events.Catch<UndoEvent<IViewModel>>(changes.Add);
        child.IsEnabled.Value = true;
        child.Value.Value = "nested";
        child.IsRequired.Value = true;
        Assert.Equal(3, changes.Count);

        await child
            .Undo[changes[2].ChangeId]
            .Undo(changes[2].UndoChange, TestContext.Current.CancellationToken);
        await child
            .Undo[changes[1].ChangeId]
            .Undo(changes[1].UndoChange, TestContext.Current.CancellationToken);
        await child
            .Undo[changes[0].ChangeId]
            .Undo(changes[0].UndoChange, TestContext.Current.CancellationToken);
        Assert.False(child.IsEnabled.Value);
        Assert.Equal("", child.Value.Value);
        Assert.False(child.IsRequired.Value);
        Assert.Equal(3, changes.Count);

        foreach (var change in changes.ToArray())
        {
            await child
                .Undo[change.ChangeId]
                .Redo(change.UndoChange, TestContext.Current.CancellationToken);
        }
        Assert.True(child.IsEnabled.Value);
        Assert.Equal("nested", child.Value.Value);
        Assert.True(child.IsRequired.Value);
        Assert.Equal(3, changes.Count);
        editor.Restore(
            new()
            {
                IsEnabled = true,
                Child = new() { Value = "restored" },
            }
        );
        Assert.Equal(3, changes.Count);
    }

    [Fact]
    public void DeepErrors_RouteToDialogIndependently()
    {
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
        Assert.False(model.IsValid.Value);
        model.Text.Nested!.Value.Value = "first";
        Assert.False(model.IsValid.Value);
        model.Text.Nested.Child!.Child!.Value.Value = "third";
        Assert.True(model.IsValid.Value);
        Assert.Equal("", config.Value);
        Assert.Equal(" ", config.Child.Child.Value);
    }

    [Fact]
    public void DisabledAncestor_ExcludesRequiredDescendantsAndRetainsSettings()
    {
        using var editor = new CustomDialogTextEditorViewModel(0);
        editor.IsEnabled.Value = true;
        editor.Child!.IsEnabled.Value = true;
        editor.Child.IsRequired.Value = true;
        editor.Child.Value.Value = "saved";
        editor.IsEnabled.Value = false;
        var config = editor.Capture();
        using var dialog = new CustomDialogTextContentViewModel("", config);
        Assert.Null(dialog.Text.Nested);
        Assert.True(dialog.IsValid.Value);
        using var restored = new CustomDialogTextEditorViewModel(0);
        var json = System.Text.Json.JsonSerializer.Serialize(config);
        restored.Restore(System.Text.Json.JsonSerializer.Deserialize<CustomDialogTextConfig>(json));
        restored.IsEnabled.Value = true;
        Assert.True(restored.Child!.IsEnabled.Value);
        Assert.True(restored.Child.IsRequired.Value);
        Assert.Equal("saved", restored.Child.Value.Value);
    }

    [Fact]
    public void DepthIsBoundedAndMissingConfigDefaultsToDisabled()
    {
        using var editor = new CustomDialogTextEditorViewModel(0);
        Assert.False(editor.IsEnabled.Value);
        Assert.Null(editor.Child!.Child!.Child);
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
        editor.Restore(config);
        Assert.Null(editor.Capture().Child!.Child!.Child);
        using var dialog = new CustomDialogTextContentViewModel("", config);
        Assert.Null(dialog.Text.Nested!.Child!.Child!.Child);
        Assert.True(dialog.IsValid.Value);
        editor.Restore(null);
        Assert.False(editor.IsEnabled.Value);
    }

    [Fact]
    public void Dispose_OwnsWholeChain()
    {
        var model = new CustomDialogTextContentViewModel(
            "",
            new()
            {
                IsEnabled = true,
                Child = new() { IsEnabled = true },
            }
        );
        var child = model.Text.Nested!.Child!;
        model.Dispose();
        Assert.True(child.IsDisposed);
        using var fresh = new CustomDialogTextContentViewModel("");
        Assert.Null(fresh.Text.Nested);
        Assert.True(fresh.IsValid.Value);
    }
}

[Collection(WorkspaceUiTestCollection.Name)]
public sealed class CustomDialogTextUiTest(WorkspaceUiTestFixture fixture)
{
    private sealed class GalleryContext : ITreeSubPageContext<IControlsGalleryPage>
    {
        public NavArgs Args => default;
        public IControlsGalleryPage Context => throw new NotSupportedException();
    }

    [Fact]
    public Task Gallery_LayoutPreservesDisabledChainAndNotifiesFirstChange() =>
        fixture.Session.Dispatch(
            async () =>
            {
                var cfg = new InMemoryConfiguration();
                using var gallery = new DialogControlsPageViewModel(
                    new GalleryContext(),
                    NullLoggerFactory.Instance,
                    NullDialogService.Instance,
                    new UnitService([
                        new LatitudeUnit(cfg, [new LatitudeDegreeUnitItem()]),
                        new LongitudeUnit(cfg, [new LongitudeDegreeUnitItem()]),
                        new AltitudeUnit(cfg, [new AltitudeMeterUnitItem()]),
                    ])
                );
                const System.Reflection.BindingFlags flags =
                    System.Reflection.BindingFlags.Instance
                    | System.Reflection.BindingFlags.NonPublic;
                var changed =
                    (Subject<Unit>)
                        typeof(DialogControlsPageViewModel)
                            .GetField("_layoutChanged", flags)!
                            .GetValue(gallery)!;
                var changes = 0;
                using var subscription = changed.Subscribe(_ => changes++);
                gallery.CustomDialogEditor.TextEditor.IsEnabled.Value = true;
                Assert.Equal(1, changes);
                gallery.CustomDialogEditor.TextEditor.Child!.Value.Value = "saved child";
                gallery.CustomDialogEditor.TextEditor.Child.IsRequired.Value = true;
                gallery.CustomDialogEditor.TextEditor.IsEnabled.Value = false;
                var saved = (DialogControlsPageViewModelConfig)
                    typeof(DialogControlsPageViewModel)
                        .GetMethod("SaveLayout", flags)!
                        .Invoke(gallery, null)!;
                gallery.CustomDialogEditor.TextEditor.Restore(null);
                typeof(DialogControlsPageViewModel)
                    .GetMethod("LoadLayout", flags)!
                    .Invoke(gallery, [saved]);
                Assert.False(gallery.CustomDialogEditor.TextEditor.IsEnabled.Value);
                Assert.Equal(
                    "saved child",
                    gallery.CustomDialogEditor.TextEditor.Child.Value.Value
                );
                Assert.True(gallery.CustomDialogEditor.TextEditor.Child.IsRequired.Value);
                typeof(DialogControlsPageViewModel)
                    .GetMethod("LoadLayout", flags)!
                    .Invoke(gallery, [new DialogControlsPageViewModelConfig()]);
                Assert.False(gallery.CustomDialogEditor.TextEditor.IsEnabled.Value);
                Assert.Equal("", gallery.CustomDialogEditor.TextEditor.Child.Value.Value);
                var nested = gallery.CustomDialogEditor.TextEditor.Child;
                using var history = new UndoHistory<IViewModel>(
                    gallery,
                    NullUndoHistoryStore.Instance
                );
                nested.Value.Value = "history";
                await history.UndoAsync(TestContext.Current.CancellationToken);
                Assert.Equal("", nested.Value.Value);
                await history.RedoAsync(TestContext.Current.CancellationToken);
                Assert.Equal("history", nested.Value.Value);
                nested.IsEnabled.Value = true;
                await history.UndoAsync(TestContext.Current.CancellationToken);
                Assert.False(nested.IsEnabled.Value);
                Assert.Equal("history", nested.Value.Value);
                await history.RedoAsync(TestContext.Current.CancellationToken);
                Assert.True(nested.IsEnabled.Value);
                var legacy =
                    System.Text.Json.JsonSerializer.Deserialize<DialogControlsPageViewModelConfig>(
                        """{"CustomDialogTitle":"legacy","CustomDialogIsImageContent":true,"CustomDialogText":{"IsEnabled":true,"Value":"legacy nested"}}"""
                    )!;
                typeof(DialogControlsPageViewModel)
                    .GetMethod("LoadLayout", flags)!
                    .Invoke(gallery, [legacy]);
                Assert.Equal(
                    new CustomDialogEditorConfig().Title,
                    gallery.CustomDialogEditor.Title.ViewValue.Value
                );
                Assert.False(gallery.CustomDialogEditor.IsImageContent.ViewValue.Value);
                Assert.False(gallery.CustomDialogEditor.TextEditor.IsEnabled.Value);
                Assert.Equal(string.Empty, gallery.CustomDialogEditor.TextEditor.Value.Value);
                var galleryTheme = new FluentTheme();
                global::Avalonia.Application.Current!.Styles.Add(galleryTheme);
                var galleryView = new DialogControlsPageView { DataContext = gallery };
                var galleryWindow = new Window
                {
                    Content = galleryView,
                    Width = 1200,
                    Height = 900,
                };
                try
                {
                    galleryWindow.Show();
                    Dispatcher.UIThread.RunJobs();
                    Assert.Single(
                        galleryView.GetVisualDescendants().OfType<CustomDialogEditorView>()
                    );
                }
                finally
                {
                    galleryWindow.Close();
                    global::Avalonia.Application.Current!.Styles.Remove(galleryTheme);
                }
            },
            TestContext.Current.CancellationToken
        );

    [Fact]
    public Task Editor_TogglesRevealOnlyThreeLevelsAndKeepValues() =>
        fixture.Session.Dispatch(
            () =>
            {
                using var model = new CustomDialogTextEditorViewModel(0);
                var view = new CustomDialogTextEditorView { DataContext = model };
                var window = new Window
                {
                    Content = view,
                    Width = 600,
                    Height = 600,
                };
                window.Styles.Add(new FluentTheme());
                window.Show();
                try
                {
                    Dispatcher.UIThread.RunJobs();
                    var first = Assert.Single(view.GetVisualDescendants().OfType<ToggleSwitch>());
                    Assert.Equal(
                        Example.RS.ResourceManager.GetString("CustomDialog_NestedOn"),
                        first.OnContent
                    );
                    Assert.Equal(
                        Example.RS.ResourceManager.GetString("CustomDialog_NestedOff"),
                        first.OffContent
                    );
                    for (var depth = 1; depth <= 3; depth++)
                    {
                        var visible = view.GetVisualDescendants()
                            .OfType<ToggleSwitch>()
                            .Where(x => x.IsEffectivelyVisible)
                            .ToArray();
                        Assert.Equal(depth, visible.Length);
                        visible[^1].IsChecked = true;
                        Dispatcher.UIThread.RunJobs();
                    }
                    Assert.Equal(3, view.GetVisualDescendants().OfType<ToggleSwitch>().Count());
                    var inputs = view.GetVisualDescendants().OfType<TextBox>().ToArray();
                    Assert.All(inputs, input => Assert.False(input.IsUndoEnabled));
                    Assert.Equal(3, inputs.Count(x => x.IsEffectivelyVisible));
                    inputs[2].Text = "retained";
                    var required = view.GetVisualDescendants().OfType<CheckBox>().Last();
                    required.IsChecked = true;
                    first.IsChecked = false;
                    Dispatcher.UIThread.RunJobs();
                    Assert.DoesNotContain(inputs, x => x.IsEffectivelyVisible);
                    first.IsChecked = true;
                    Dispatcher.UIThread.RunJobs();
                    Assert.Equal("retained", model.Child!.Child!.Value.Value);
                    Assert.True(model.Child.Child.IsRequired.Value);
                    Assert.Equal(3, inputs.Count(x => x.IsEffectivelyVisible));
                }
                finally
                {
                    window.Close();
                }
            },
            TestContext.Current.CancellationToken
        );

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public Task ApplyDialog_PreservesConfiguredState(bool enabled) =>
        fixture.Session.Dispatch(
            () =>
            {
                using var model = new CustomDialogTextContentViewModel(
                    "",
                    new() { IsEnabled = true, IsRequired = true }
                );
                var dialog = new ContentDialog(model) { IsPrimaryButtonEnabled = enabled };
                model.ApplyDialog(dialog);
                Assert.False(dialog.IsPrimaryButtonEnabled);
                model.Text.Nested!.Value.Value = "valid";
                Assert.Equal(enabled, dialog.IsPrimaryButtonEnabled);
            },
            TestContext.Current.CancellationToken
        );

    [Fact]
    public Task Modal_MainTextIsReadOnlyAndNestedTextIsEditable() =>
        fixture.Session.Dispatch(
            () =>
            {
                using var model = new CustomDialogTextContentViewModel(
                    "main",
                    new() { IsEnabled = true, IsRequired = true }
                );
                var view = new CustomDialogTextContentView { DataContext = model };
                var window = new Window { Content = view };
                window.Styles.Add(new FluentTheme());
                window.Show();
                try
                {
                    Dispatcher.UIThread.RunJobs();
                    Assert.Contains(
                        view.GetVisualDescendants().OfType<TextBlock>(),
                        x => x.Text == "main"
                    );
                    Assert.Empty(view.GetVisualDescendants().OfType<CheckBox>());
                    var input = Assert.Single(view.GetVisualDescendants().OfType<TextBox>());
                    input.Text = "filled";
                    Dispatcher.UIThread.RunJobs();
                    Assert.Equal("filled", model.Text.Nested!.Value.Value);
                    Assert.True(model.IsValid.Value);
                }
                finally
                {
                    window.Close();
                }
            },
            TestContext.Current.CancellationToken
        );
}
