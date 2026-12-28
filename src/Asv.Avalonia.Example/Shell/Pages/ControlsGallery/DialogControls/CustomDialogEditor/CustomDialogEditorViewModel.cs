using Asv.Avalonia.InfoMessage;
using Asv.Common;
using Asv.Modeling;
using Avalonia.Controls;
using Avalonia.Controls.Templates;
using Avalonia.Media.Imaging;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using R3;

namespace Asv.Avalonia.Example;

public sealed class CustomDialogEditorViewModel : ViewModel
{
    private readonly IDialogService _dialogService;
    private readonly ILoggerFactory _loggerFactory;
    private readonly ILogger _logger;
    private readonly Subject<Unit> _changed;

    public CustomDialogEditorViewModel()
        : this(NullDialogService.Instance, NullLoggerFactory.Instance)
    {
        DesignTime.ThrowIfNotDesignMode();
        Restore(
            new CustomDialogEditorConfig
            {
                Title = "Custom dialog",
                Message = "Main text is display-only.",
                PrimaryButtonText = "OK",
                SecondaryButtonText = "Cancel",
                Text = CustomDialogDesignData.CreateText(),
            }
        );
    }

    public CustomDialogEditorViewModel(IDialogService dialogService, ILoggerFactory loggerFactory)
        : base("custom-dialog-editor")
    {
        _dialogService = dialogService;
        _loggerFactory = loggerFactory;
        _logger = loggerFactory.CreateLogger<CustomDialogEditorViewModel>();
        _changed = new Subject<Unit>().DisposeItWith(Disposable);
        Title = CreateString("custom-dialog-title", RS.DialogControlsPageView_ContentDialog_Title);
        SizeMode = CreateEnum("custom-dialog-size-mode", DialogSizeMode.Compact);
        IsImageContent = CreateBool("is-custom-dialog-image-content", false);
        Message = CreateString(
            "custom-dialog-message",
            RS.DialogControlsPageView_ContentDialog_Content
        );
        ImagePath = CreateString("custom-dialog-image-path", null);
        PrimaryButtonText = CreateString(
            "custom-dialog-primary-button-text",
            RS.DialogControlsPageView_ContentDialog_Content
        );
        IsPrimaryButtonEnabled = CreateBool("is-custom-dialog-primary-button-enabled", true);
        SecondaryButtonText = CreateString(
            "custom-dialog-secondary-button-text",
            RS.DialogControlsPageView_ContentDialog_Content
        );
        IsSecondaryButtonEnabled = CreateBool("is-custom-dialog-secondary-button-enabled", true);
        Result = CreateEnum("custom-dialog-result", ContentDialogMiniResult.Unset);
        TextEditor = new CustomDialogTextEditorViewModel(0)
            .SetRoutableParent(this)
            .DisposeItWith(Disposable);
        TextEditor.Changed.Subscribe(_ => _changed.OnNext(Unit.Default)).DisposeItWith(Disposable);
        ShowCommand = new ReactiveCommand(OpenAsync, AwaitOperation.Drop).DisposeItWith(Disposable);
        SelectImageCommand = new ReactiveCommand(
            SelectImageAsync,
            AwaitOperation.Drop
        ).DisposeItWith(Disposable);
        ResetResultCommand = new ReactiveCommand(_ =>
        {
            Result.ViewValue.Value = ContentDialogMiniResult.Unset;
        }).DisposeItWith(Disposable);
    }

    public static DialogSizeMode[] SizeModes { get; } = Enum.GetValues<DialogSizeMode>();

    public HistoricalStringProperty Title { get; }
    public HistoricalEnumProperty<DialogSizeMode> SizeMode { get; }
    public HistoricalBoolProperty IsImageContent { get; }
    public HistoricalStringProperty Message { get; }
    public HistoricalStringProperty ImagePath { get; }
    public HistoricalStringProperty PrimaryButtonText { get; }
    public HistoricalBoolProperty IsPrimaryButtonEnabled { get; }
    public HistoricalStringProperty SecondaryButtonText { get; }
    public HistoricalBoolProperty IsSecondaryButtonEnabled { get; }
    public HistoricalEnumProperty<ContentDialogMiniResult> Result { get; }
    public CustomDialogTextEditorViewModel TextEditor { get; }
    public ReactiveCommand ShowCommand { get; }
    public ReactiveCommand SelectImageCommand { get; }
    public ReactiveCommand ResetResultCommand { get; }
    public Observable<Unit> Changed => _changed;

    private HistoricalStringProperty CreateString(string id, string? value)
    {
        var source = new ReactiveProperty<string?>(value).DisposeItWith(Disposable);
        source.Skip(1).Subscribe(_ => _changed.OnNext(Unit.Default)).DisposeItWith(Disposable);
        return new HistoricalStringProperty(id, source, _loggerFactory)
            .SetRoutableParent(this)
            .DisposeItWith(Disposable);
    }

    private HistoricalBoolProperty CreateBool(string id, bool value)
    {
        var source = new ReactiveProperty<bool>(value).DisposeItWith(Disposable);
        source.Skip(1).Subscribe(_ => _changed.OnNext(Unit.Default)).DisposeItWith(Disposable);
        return new HistoricalBoolProperty(id, source)
            .SetRoutableParent(this)
            .DisposeItWith(Disposable);
    }

    private HistoricalEnumProperty<TEnum> CreateEnum<TEnum>(string id, TEnum value)
        where TEnum : struct, Enum
    {
        var source = new ReactiveProperty<TEnum>(value).DisposeItWith(Disposable);
        source.Skip(1).Subscribe(_ => _changed.OnNext(Unit.Default)).DisposeItWith(Disposable);
        return new HistoricalEnumProperty<TEnum>(id, source)
            .SetRoutableParent(this)
            .DisposeItWith(Disposable);
    }

    public CustomDialogEditorConfig Capture() =>
        new()
        {
            Title = Title.ModelValue.Value ?? string.Empty,
            SizeMode = SizeMode.ModelValue.Value,
            IsImageContent = IsImageContent.ModelValue.Value,
            Message = Message.ModelValue.Value ?? string.Empty,
            ImagePath = ImagePath.ModelValue.Value,
            PrimaryButtonText = PrimaryButtonText.ModelValue.Value ?? string.Empty,
            IsPrimaryButtonEnabled = IsPrimaryButtonEnabled.ModelValue.Value,
            SecondaryButtonText = SecondaryButtonText.ModelValue.Value ?? string.Empty,
            IsSecondaryButtonEnabled = IsSecondaryButtonEnabled.ModelValue.Value,
            Text = TextEditor.Capture(),
            Result = Result.ModelValue.Value,
        };

    public void Restore(CustomDialogEditorConfig config)
    {
        Title.ModelValue.Value = config.Title;
        SizeMode.ModelValue.Value = config.SizeMode;
        IsImageContent.ModelValue.Value = config.IsImageContent;
        Message.ModelValue.Value = config.Message;
        ImagePath.ModelValue.Value = config.ImagePath;
        PrimaryButtonText.ModelValue.Value = config.PrimaryButtonText;
        IsPrimaryButtonEnabled.ModelValue.Value = config.IsPrimaryButtonEnabled;
        SecondaryButtonText.ModelValue.Value = config.SecondaryButtonText;
        IsSecondaryButtonEnabled.ModelValue.Value = config.IsSecondaryButtonEnabled;
        TextEditor.Restore(config.Text);
        Result.ModelValue.Value = config.Result;
    }

    private async ValueTask OpenAsync(Unit unit, CancellationToken cancellationToken)
    {
        DialogViewModelBase? model = null;
        Bitmap? bitmap = null;
        try
        {
            if (IsImageContent.ViewValue.Value)
            {
                try
                {
                    bitmap = new Bitmap(ImagePath.ViewValue.Value ?? string.Empty);
                }
                catch (Exception exception) when (exception is not OperationCanceledException)
                {
                    _logger.LogError(exception, "Unable to load custom dialog image");
                    await this.RiseShellErrorMessage(
                        RS.CustomDialog_ImageLoadError_Title,
                        RS.CustomDialog_ImageLoadError_Message,
                        exception,
                        cancellationToken
                    );
                    return;
                }
                model = new DialogItemImageViewModel(_loggerFactory) { Image = bitmap };
            }
            else
            {
                model = new CustomDialogTextContentViewModel(
                    Message.ViewValue.Value ?? string.Empty,
                    TextEditor.Capture()
                );
            }
            var dialog = CreateDialog(model);
            var result = await dialog.ShowAsync();
            cancellationToken.ThrowIfCancellationRequested();
            Result.ViewValue.Value = result switch
            {
                ContentDialogResult.Primary => ContentDialogMiniResult.Primary,
                ContentDialogResult.Secondary => ContentDialogMiniResult.Secondary,
                _ => ContentDialogMiniResult.Closed,
            };
            var label = result switch
            {
                ContentDialogResult.Primary => RS.DialogControlsPageViewModel_ContentDialog_Primary,
                ContentDialogResult.Secondary =>
                    RS.DialogControlsPageViewModel_ContentDialog_Secondary,
                _ => RS.DialogControlsPageViewModel_CancelResult,
            };
            _logger.LogInformation(
                "(CustomDialog) {msg}",
                string.Format(RS.DialogControlsPageViewModel_ContentDialog_Result, label)
            );
        }
        finally
        {
            model?.Dispose();
            bitmap?.Dispose();
        }
    }

    private ContentDialog CreateDialog(DialogViewModelBase model)
    {
        var dialog = new ContentDialog(model)
        {
            ContentTemplate = new FuncDataTemplate<DialogViewModelBase>(
                (content, _) =>
                    content is CustomDialogTextContentViewModel
                        ? new CustomDialogTextContentView { DataContext = content }
                        : new DialogItemImageView { DataContext = content }
            ),
            SizeMode = SizeMode.ViewValue.Value,
            Title = Title.ViewValue.Value ?? string.Empty,
            PrimaryButtonText = PrimaryButtonText.ViewValue.Value ?? string.Empty,
            SecondaryButtonText = SecondaryButtonText.ViewValue.Value ?? string.Empty,
            IsPrimaryButtonEnabled = IsPrimaryButtonEnabled.ViewValue.Value,
            IsSecondaryButtonEnabled = IsSecondaryButtonEnabled.ViewValue.Value,
        };
        if (!dialog.IsPrimaryButtonEnabled && !dialog.IsSecondaryButtonEnabled)
        {
            dialog.CloseButtonText = RS.DialogControlsPageViewModel_ContentDialog_Close;
        }
        if (model is CustomDialogTextContentViewModel text)
        {
            text.ApplyDialog(dialog);
        }
        return dialog;
    }

    private async ValueTask SelectImageAsync(Unit unit, CancellationToken cancellationToken)
    {
        if (OperatingSystem.IsWindows() || OperatingSystem.IsLinux() || OperatingSystem.IsMacOS())
        {
            var path = await _dialogService.ShowOpenFileDialogAsync(
                RS.DialogControlsPageViewModel_OpenFilePrefab_Title,
                "jpeg,jpg,png"
            );
            cancellationToken.ThrowIfCancellationRequested();
            ImagePath.ViewValue.Value = path;
        }
    }

    public override IEnumerable<IViewModel> GetChildren()
    {
        yield return Title;
        yield return SizeMode;
        yield return IsImageContent;
        yield return Message;
        yield return ImagePath;
        yield return PrimaryButtonText;
        yield return IsPrimaryButtonEnabled;
        yield return SecondaryButtonText;
        yield return IsSecondaryButtonEnabled;
        yield return Result;
        yield return TextEditor;
    }
}
