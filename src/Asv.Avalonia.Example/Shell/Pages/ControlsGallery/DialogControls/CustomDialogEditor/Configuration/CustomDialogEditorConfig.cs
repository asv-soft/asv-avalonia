namespace Asv.Avalonia.Example;

public sealed class CustomDialogEditorConfig
{
    public string Title { get; set; } = RS.DialogControlsPageView_ContentDialog_Title;
    public DialogSizeMode SizeMode { get; set; } = DialogSizeMode.Compact;
    public bool IsImageContent { get; set; }
    public string Message { get; set; } = RS.DialogControlsPageView_ContentDialog_Content;
    public string? ImagePath { get; set; }
    public string PrimaryButtonText { get; set; } = RS.DialogControlsPageView_ContentDialog_Content;
    public bool IsPrimaryButtonEnabled { get; set; } = true;
    public string SecondaryButtonText { get; set; } =
        RS.DialogControlsPageView_ContentDialog_Content;
    public bool IsSecondaryButtonEnabled { get; set; } = true;
    public CustomDialogTextConfig? Text { get; set; }
    public ContentDialogMiniResult Result { get; set; }
}
