using Material.Icons;
using Microsoft.Extensions.Logging;

namespace Asv.Avalonia;

/// <summary>
/// Payload for ShowSaveCancelDialog prefab.
/// </summary>
public sealed class SaveCancelDialogPayload
{
    /// <summary>
    /// Gets or inits the optional icon displayed before the dialog title.
    /// </summary>
    public MaterialIconKind? Icon { get; init; } = MaterialIconKind.ContentSave;

    /// <summary>
    /// Gets or inits the palette color of the dialog icon.
    /// </summary>
    public AsvColorKind IconColor { get; init; } = AsvColorKind.None;
    public AsvAnimationKind IconAnimation { get; init; } = AsvAnimationKind.None;
    public AsvSizeKind IconSizeKind { get; init; } = AsvSizeKind.None;

    /// <summary>
    /// Gets or inits the dialog sizing mode.
    /// </summary>
    public DialogSizeMode SizeMode { get; init; } = DialogSizeMode.Compact;

    /// <summary>
    /// Gets or inits the dialog status that determines the frame color.
    /// </summary>
    public ShellErrorState Status { get; init; } = ShellErrorState.Warning;

    /// <summary>
    /// Gets or inits the title of the dialog.
    /// </summary>
    public required string Title { get; init; }

    /// <summary>
    /// Gets or inits the message displayed in the dialog.
    /// </summary>
    public required string Message { get; init; }
}

/// <summary>
/// Dialog with options to Save, Don't Save, or Cancel.
/// </summary>
public sealed class SaveCancelDialogPrefab(ILoggerFactory loggerFactory)
    : IDialogPrefab<SaveCancelDialogPayload, bool>
{
    public async Task<bool> ShowDialogAsync(SaveCancelDialogPayload dialogPayload)
    {
        return await ShowDialogResultAsync(dialogPayload) == true;
    }

    /// <summary>
    /// Shows the dialog and distinguishes between Save, Don't Save, and dismissal.
    /// </summary>
    /// <param name="dialogPayload">Dialog configuration and content.</param>
    /// <returns><see langword="true"/> for Save, <see langword="false"/> for Don't Save, or <see langword="null"/> when dismissed without a choice.</returns>
    public async Task<bool?> ShowDialogResultAsync(SaveCancelDialogPayload dialogPayload)
    {
        using var vm = new DialogItemTextViewModel(loggerFactory)
        {
            Message = dialogPayload.Message,
        };
        var dialogContent = new ContentDialog(vm)
        {
            SizeMode = dialogPayload.SizeMode,
            Icon = dialogPayload.Icon,
            IconColor = dialogPayload.IconColor,
            IconAnimation = dialogPayload.IconAnimation,
            IconSizeKind = dialogPayload.IconSizeKind,
            Status = dialogPayload.Status,
            Title = dialogPayload.Title,
            PrimaryButtonText = RS.DialogButton_Save,
            SecondaryButtonText = RS.DialogButton_DontSave,
            DefaultButton = ContentDialogButton.Primary,
        };

        var result = await dialogContent.ShowAsync();

        return result switch
        {
            ContentDialogResult.Primary => true,
            ContentDialogResult.Secondary => false,
            _ => null,
        };
    }
}
