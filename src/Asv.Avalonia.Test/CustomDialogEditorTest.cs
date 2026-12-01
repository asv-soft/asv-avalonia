using Asv.Avalonia.Example;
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

[Collection(WorkspaceUiTestCollection.Name)]
public sealed class CustomDialogEditorTest(WorkspaceUiTestFixture fixture)
{
    [Fact]
    public Task Modal_UsesExplicitTemplateAndCurrentSizeAndValidation() =>
        fixture.Session.Dispatch(
            () =>
            {
                using var size = new ReactiveProperty<DialogSizeMode>(DialogSizeMode.Compact);
                using var editor = new CustomDialogEditorViewModel(
                    NullDialogService.Instance,
                    NullLoggerFactory.Instance,
                    size
                );
                size.Value = Enum.GetValues<DialogSizeMode>()
                    .First(x => x != DialogSizeMode.Compact);
                using var model = new CustomDialogTextContentViewModel(
                    "message",
                    new() { IsEnabled = true, IsRequired = true }
                );
                var factory = typeof(CustomDialogEditorViewModel).GetMethod(
                    "CreateDialog",
                    System.Reflection.BindingFlags.Instance
                        | System.Reflection.BindingFlags.NonPublic
                )!;
                var dialog = (ContentDialog)factory.Invoke(editor, [model])!;
                Assert.Same(model, dialog.Content);
                var view = Assert.IsType<CustomDialogTextContentView>(
                    dialog.ContentTemplate!.Build(model)
                );
                Assert.Same(model, view.DataContext);
                Assert.Equal(size.Value, dialog.SizeMode);
                Assert.False(dialog.IsPrimaryButtonEnabled);
                model.Text.Nested!.Value.Value = "valid";
                Assert.True(dialog.IsPrimaryButtonEnabled);
                using var bitmap = new global::Avalonia.Media.Imaging.RenderTargetBitmap(
                    new global::Avalonia.PixelSize(1, 1)
                );
                using var imageModel = new DialogItemImageViewModel(NullLoggerFactory.Instance)
                {
                    Image = bitmap,
                };
                var imageDialog = (ContentDialog)factory.Invoke(editor, [imageModel])!;
                Assert.IsType<DialogItemImageView>(imageDialog.ContentTemplate!.Build(imageModel));
            },
            TestContext.Current.CancellationToken
        );

    [Fact]
    public Task EditorView_UsesLocalBindingsWithoutRegistration() =>
        fixture.Session.Dispatch(
            () =>
            {
                using var size = new ReactiveProperty<DialogSizeMode>(DialogSizeMode.Compact);
                using var editor = new CustomDialogEditorViewModel(
                    NullDialogService.Instance,
                    NullLoggerFactory.Instance,
                    size
                );
                var theme = new FluentTheme();
                global::Avalonia.Application.Current!.Styles.Add(theme);
                var view = new CustomDialogEditorView { DataContext = editor };
                var window = new Window
                {
                    Content = view,
                    Width = 1000,
                    Height = 700,
                };
                window.Show();
                try
                {
                    Dispatcher.UIThread.RunJobs();
                    var button = Assert.Single(
                        view.GetVisualDescendants().OfType<Button>(),
                        b => ReferenceEquals(b.Command, editor.ShowCommand)
                    );
                    Assert.True(button.IsEffectivelyVisible);
                    Assert.IsAssignableFrom<BaseExampleBlock>(view);
                    var tabs = Assert.Single(view.GetVisualDescendants().OfType<TabControl>());
                    Assert.False(editor.IsImageContent.ViewValue.Value);
                    Assert.Equal(0, tabs.SelectedIndex);
                    Assert.IsType<StackPanel>(tabs.SelectedContent);
                    Assert.True(tabs.IsEffectivelyVisible);
                    Assert.True(tabs.Bounds.Height > 0);
                    Assert.Single(view.GetVisualDescendants().OfType<CustomDialogTextEditorView>());
                    var preview = Assert.Single(
                        view.GetVisualDescendants().OfType<ContentDialogMini>()
                    );
                    editor.Result.ViewValue.Value = ContentDialogMiniResult.Primary;
                    Dispatcher.UIThread.RunJobs();
                    Assert.Equal(ContentDialogMiniResult.Primary, preview.DialogResult);
                    editor.ResetResultCommand.Execute(Unit.Default);
                    Dispatcher.UIThread.RunJobs();
                    Assert.Equal(ContentDialogMiniResult.Unset, preview.DialogResult);
                }
                finally
                {
                    window.Close();
                    global::Avalonia.Application.Current!.Styles.Remove(theme);
                }
            },
            TestContext.Current.CancellationToken
        );

    [Fact]
    public Task Editor_RestoreAndUndoRetainNestedOwnership() =>
        fixture.Session.Dispatch(
            async () =>
            {
                using var size = new ReactiveProperty<DialogSizeMode>(DialogSizeMode.Compact);
                using var editor = new CustomDialogEditorViewModel(
                    NullDialogService.Instance,
                    NullLoggerFactory.Instance,
                    size
                );
                var publications = 0;
                using var subscription = editor.Events.Catch<UndoEvent<IViewModel>>(_ =>
                    publications++
                );
                editor.Restore(
                    new CustomDialogEditorConfig
                    {
                        Title = "saved",
                        Message = "message",
                        IsImageContent = true,
                        ImagePath = "image.png",
                        Text = new()
                        {
                            IsEnabled = true,
                            Child = new() { Value = "child" },
                        },
                    }
                );
                Assert.Equal(0, publications);
                using var history = new UndoHistory<IViewModel>(
                    editor,
                    NullUndoHistoryStore.Instance
                );
                var snapshot = editor.Capture();
                Assert.Equal("saved", snapshot.Title);
                Assert.Equal("image.png", snapshot.ImagePath);
                Assert.Equal("child", snapshot.Text!.Child!.Value);
                editor.TextEditor.Child!.Value.Value = "changed";
                await history.UndoAsync(TestContext.Current.CancellationToken);
                Assert.Equal("child", editor.TextEditor.Child.Value.Value);
                await history.RedoAsync(TestContext.Current.CancellationToken);
                Assert.Equal("changed", editor.TextEditor.Child.Value.Value);
                editor.Result.ViewValue.Value = ContentDialogMiniResult.Primary;
                editor.ResetResultCommand.Execute(Unit.Default);
                Assert.Equal(ContentDialogMiniResult.Unset, editor.Result.ViewValue.Value);
                editor.Result.ViewValue.Value = ContentDialogMiniResult.Primary;
                Assert.Equal(ContentDialogMiniResult.Primary, editor.Result.ViewValue.Value);
                editor.Dispose();
                Assert.True(editor.TextEditor.Child.IsDisposed);
            },
            TestContext.Current.CancellationToken
        );
}
