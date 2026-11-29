using Avalonia.Controls;
using Avalonia.Controls.Templates;
using Avalonia.Headless.XUnit;
using Avalonia.Input;
using Avalonia.Threading;
using Avalonia.VisualTree;
using Xunit;

namespace Asv.Avalonia.Test;

public class ContentDialogTest
{
    [AvaloniaFact]
    public async Task Enter_WithDisabledDefaultButton_KeepsDialogOpen()
    {
        // Arrange
        using var scene = new Scene(isPrimaryButtonEnabled: false);
        var showing = scene.ShowDialog();
        var primaryClicks = 0;
        scene.Dialog.PrimaryButtonClick += (_, _) => primaryClicks++;

        // Act
        scene.PressEnter();

        // Assert
        Assert.Equal(0, primaryClicks);
        Assert.False(showing.IsCompleted);
        scene.Dialog.Hide();
        Assert.Equal(ContentDialogResult.None, await showing.WaitAsync(TimeSpan.FromSeconds(5)));
    }

    [AvaloniaFact]
    public async Task Enter_WithEnabledDefaultButton_ClosesWithPrimaryResult()
    {
        // Arrange
        using var scene = new Scene(isPrimaryButtonEnabled: true);
        var showing = scene.ShowDialog();

        // Act
        scene.PressEnter();

        // Assert
        Assert.Equal(ContentDialogResult.Primary, await showing.WaitAsync(TimeSpan.FromSeconds(5)));
        Assert.Empty(scene.Window.GetVisualDescendants().OfType<ContentDialog>());
    }

    private sealed class Scene : UiTestScene
    {
        private readonly Border _content = new() { Focusable = true };

        public Scene(bool isPrimaryButtonEnabled)
            : base(width: 800, height: 600, themes: [AvaloniaTheme], show: false)
        {
            var viewModel = Track(new TestDialogViewModel());
            AddDataTemplate(new FuncDataTemplate<TestDialogViewModel>((_, _) => _content));
            Show();
            Dialog = new ContentDialog(viewModel)
            {
                PrimaryButtonText = "Save",
                CloseButtonText = "Cancel",
                DefaultButton = ContentDialogButton.Primary,
                IsPrimaryButtonEnabled = isPrimaryButtonEnabled,
            };
        }

        public ContentDialog Dialog { get; }

        public Task<ContentDialogResult> ShowDialog()
        {
            var opened = false;
            Dialog.Opened += (_, _) => opened = true;
            var showing = Dialog.ShowAsync(Window);
            Dispatcher.UIThread.RunJobs();
            Assert.True(opened);
            _content.Focus();
            return showing;
        }

        public void PressEnter() => PressKey(Key.Enter, PhysicalKey.Enter);
    }

    private sealed class TestDialogViewModel() : DialogViewModelBase("dialog-test");
}
