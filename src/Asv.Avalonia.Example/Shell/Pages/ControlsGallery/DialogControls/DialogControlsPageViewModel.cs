using Asv.Avalonia.GeoMap;
using Asv.Common;
using Asv.Modeling;
using Avalonia.Platform;
using Material.Icons;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using R3;

namespace Asv.Avalonia.Example;

public class DialogControlsPageViewModelConfig
{
    public CustomDialogEditorConfig? CustomDialogEditor { get; set; }

    public ConfirmationStatus YesOrNoDialogResult { get; set; } = ConfirmationStatus.Undefined;
    public ConfirmationStatus SaveCancelDialogResult { get; set; } = ConfirmationStatus.Undefined;
    public string? ShowInputDialogResult { get; set; }
    public string? ShowHotKeyCaptureDialogResult { get; set; }
    public GeoPoint GeoPointDialogResult { get; set; } = GeoPoint.Zero;
    public ConfirmationStatus MarkdownDetailsDialogResult { get; set; } =
        ConfirmationStatus.Undefined;
    public ConfirmationStatus UnsavedChangesDialogResult { get; set; } =
        ConfirmationStatus.Undefined;
    public string? OpenFileDialogResult { get; set; }
    public string? SaveFileDialogResult { get; set; }
    public string? SelectFolderDialogResult { get; set; }
    public string? ObserveFolderDialogResult { get; set; }
}

public class DialogControlsPageViewModel : ControlsGallerySubPage
{
    public const string PageId = "dialog-controls";
    public const MaterialIconKind PageIcon = MaterialIconKind.Dialogue;
    private const string ApiKeyMask = "••••••••••••";

    private readonly IDialogService _dialogService;
    private readonly ReactiveProperty<ConfirmationStatus> _yesOrNoDialogResult;
    private readonly ReactiveProperty<ConfirmationStatus> _saveCancelDialogResult;
    private readonly ReactiveProperty<string?> _showInputDialogResult;
    private readonly ReactiveProperty<string?> _showHotKeyCaptureDialogResult;
    private readonly ReactiveProperty<GeoPoint> _geoPointDialogResult;
    private readonly ReactiveProperty<ConfirmationStatus> _markdownDetailsDialogResult;
    private readonly ReactiveProperty<ConfirmationStatus> _unsavedChangesDialogResult;
    private readonly ReactiveProperty<string?> _editApiKey;
    private readonly ReactiveProperty<string?> _openFileDialogResult;
    private readonly ReactiveProperty<string?> _saveFileDialogResult;
    private readonly ReactiveProperty<string?> _selectFolderDialogResult;
    private readonly ReactiveProperty<string?> _observeFolderDialogResult;
    private readonly IUndoChangeSink<
        ValueUndoChange<(double Latitude, double Longitude, double Altitude)>
    > _geoPointDialogResultUndoSink;
    private readonly Subject<Unit> _layoutChanged = new();

    #region Prefabs

    private readonly ILogger<DialogControlsPageViewModel> _logger;

    #endregion

    public DialogControlsPageViewModel()
        : this(
            NullTreeSubPageContext<ControlsGalleryPageViewModel>.Instance,
            NullLoggerFactory.Instance,
            NullDialogService.Instance,
            NullUnitService.Instance
        )
    {
        DesignTime.ThrowIfNotDesignMode();
    }

    public DialogControlsPageViewModel(
        ITreeSubPageContext<IControlsGalleryPage> context,
        ILoggerFactory loggerFactory,
        IDialogService dialogService,
        IUnitService unitService
    )
        : base(PageId, context)
    {
        _layoutChanged.DisposeItWith(Disposable);
        _dialogService = dialogService;
        _logger = loggerFactory.CreateLogger<DialogControlsPageViewModel>();

        #region Units

        var latUnit = unitService.GetRequiredUnitOfType<LatitudeUnit>(LatitudeUnit.Id);
        var lonUnit = unitService.GetRequiredUnitOfType<LongitudeUnit>(LongitudeUnit.Id);
        var altUnit = unitService.GetRequiredUnitOfType<AltitudeUnit>(AltitudeUnit.Id);

        LonUnitName = lonUnit
            .CurrentUnitItem.Select(item => item.Symbol)
            .ToBindableReactiveProperty<string>()
            .DisposeItWith(Disposable);
        LatUnitName = latUnit
            .CurrentUnitItem.Select(item => item.Symbol)
            .ToBindableReactiveProperty<string>()
            .DisposeItWith(Disposable);
        AltUnitName = altUnit
            .CurrentUnitItem.Select(item => item.Symbol)
            .ToBindableReactiveProperty<string>()
            .DisposeItWith(Disposable);

        #endregion

        #region Custom dialog properties

        CustomDialogEditor = new CustomDialogEditorViewModel(dialogService, loggerFactory)
            .SetRoutableParent(this)
            .DisposeItWith(Disposable);

        #endregion

        #region Dialog results

        _yesOrNoDialogResult = new ReactiveProperty<ConfirmationStatus>(
            ConfirmationStatus.Undefined
        ).DisposeItWith(Disposable);
        _saveCancelDialogResult = new ReactiveProperty<ConfirmationStatus>(
            ConfirmationStatus.Undefined
        ).DisposeItWith(Disposable);
        _showInputDialogResult = new ReactiveProperty<string?>().DisposeItWith(Disposable);
        _showHotKeyCaptureDialogResult = new ReactiveProperty<string?>().DisposeItWith(Disposable);
        _geoPointDialogResult = new ReactiveProperty<GeoPoint>(GeoPoint.Zero).DisposeItWith(
            Disposable
        );
        _markdownDetailsDialogResult = new ReactiveProperty<ConfirmationStatus>(
            ConfirmationStatus.Undefined
        ).DisposeItWith(Disposable);
        _unsavedChangesDialogResult = new ReactiveProperty<ConfirmationStatus>(
            ConfirmationStatus.Undefined
        ).DisposeItWith(Disposable);
        _editApiKey = new ReactiveProperty<string?>().DisposeItWith(Disposable);
        _openFileDialogResult = new ReactiveProperty<string?>().DisposeItWith(Disposable);
        _saveFileDialogResult = new ReactiveProperty<string?>().DisposeItWith(Disposable);
        _selectFolderDialogResult = new ReactiveProperty<string?>().DisposeItWith(Disposable);
        _observeFolderDialogResult = new ReactiveProperty<string?>().DisposeItWith(Disposable);

        YesOrNoDialogResult = new HistoricalEnumProperty<ConfirmationStatus>(
            "yes-or-no-dialog-result",
            _yesOrNoDialogResult
        )
            .SetRoutableParent(this)
            .DisposeItWith(Disposable);
        SaveCancelDialogResult = new HistoricalEnumProperty<ConfirmationStatus>(
            "save-cancel-dialog-result",
            _saveCancelDialogResult
        )
            .SetRoutableParent(this)
            .DisposeItWith(Disposable);
        ShowInputDialogResult = new HistoricalStringProperty(
            "input-dialog-result",
            _showInputDialogResult,
            loggerFactory
        )
            .SetRoutableParent(this)
            .DisposeItWith(Disposable);
        ShowHotKeyCaptureDialogResult = new HistoricalStringProperty(
            "hotkey-capture-dialog-result",
            _showHotKeyCaptureDialogResult,
            loggerFactory
        )
            .SetRoutableParent(this)
            .DisposeItWith(Disposable);
        GeoPointDialogResult = new HistoricalGeoPointProperty(
            "geo-point-dialog-result",
            _geoPointDialogResult,
            unitService,
            loggerFactory
        )
            .SetRoutableParent(this)
            .DisposeItWith(Disposable);
        MarkdownDetailsDialogResult = new HistoricalEnumProperty<ConfirmationStatus>(
            "markdown-details-dialog-result",
            _markdownDetailsDialogResult
        )
            .SetRoutableParent(this)
            .DisposeItWith(Disposable);
        UnsavedChangesDialogResult = new HistoricalEnumProperty<ConfirmationStatus>(
            "unsaved-changes-dialog-result",
            _unsavedChangesDialogResult
        )
            .SetRoutableParent(this)
            .DisposeItWith(Disposable);
        IsEditApiKeyVisible = new BindableReactiveProperty<bool>(false).DisposeItWith(Disposable);
        HasEditApiKey = _editApiKey
            .Select(value => !string.IsNullOrEmpty(value))
            .ToBindableReactiveProperty()
            .DisposeItWith(Disposable);
        EditApiKeyDisplayValue = _editApiKey
            .CombineLatest(
                IsEditApiKeyVisible,
                (apiKey, isVisible) =>
                    string.IsNullOrEmpty(apiKey) ? null
                    : isVisible ? apiKey
                    : ApiKeyMask
            )
            .ToBindableReactiveProperty()
            .DisposeItWith(Disposable);
        OpenFileDialogResult = new HistoricalStringProperty(
            "open-file-dialog-result",
            _openFileDialogResult,
            loggerFactory
        )
            .SetRoutableParent(this)
            .DisposeItWith(Disposable);
        SaveFileDialogResult = new HistoricalStringProperty(
            "save-file-dialog-result",
            _saveFileDialogResult,
            loggerFactory
        )
            .SetRoutableParent(this)
            .DisposeItWith(Disposable);
        SelectFolderDialogResult = new HistoricalStringProperty(
            "select-folder-dialog-result",
            _selectFolderDialogResult,
            loggerFactory
        )
            .SetRoutableParent(this)
            .DisposeItWith(Disposable);
        ObserveFolderDialogResult = new HistoricalStringProperty(
            "observe-folder-dialog-result",
            _observeFolderDialogResult,
            loggerFactory
        )
            .SetRoutableParent(this)
            .DisposeItWith(Disposable);

        #endregion

        #region Show commands

        OpenFileCommand = new ReactiveCommand(OpenFileAsync).DisposeItWith(Disposable);
        SaveFileCommand = new ReactiveCommand(SaveFileAsync).DisposeItWith(Disposable);
        SelectFolderCommand = new ReactiveCommand(SelectFolderAsync).DisposeItWith(Disposable);
        ObserveFolderCommand = new ReactiveCommand(ObserveFolderAsync).DisposeItWith(Disposable);
        YesOrNoCommand = new ReactiveCommand(YesOrNoMessageAsync).DisposeItWith(Disposable);
        SaveCancelCommand = new ReactiveCommand(SaveCancelAsync).DisposeItWith(Disposable);
        ShowInputCommand = new ReactiveCommand(ShowInputAsync).DisposeItWith(Disposable);
        ShowHotKeyCaptureCommand = new ReactiveCommand(ShowHotKeyCaptureAsync).DisposeItWith(
            Disposable
        );
        OpenGeoPointDialogCommand = new ReactiveCommand(ShowGeoPointDialog).DisposeItWith(
            Disposable
        );
        ShowMarkdownDetailsCommand = new ReactiveCommand(
            ShowMarkdownDetailsAsync,
            AwaitOperation.Drop
        ).DisposeItWith(Disposable);
        ShowUnsavedChangesCommand = new ReactiveCommand(
            ShowUnsavedChangesAsync,
            AwaitOperation.Drop
        ).DisposeItWith(Disposable);
        ShowEditApiKeyCommand = new ReactiveCommand(
            ShowEditApiKeyAsync,
            AwaitOperation.Drop
        ).DisposeItWith(Disposable);

        #endregion

        CustomDialogEditor
            .Changed.Subscribe(_ => _layoutChanged.OnNext(Unit.Default))
            .DisposeItWith(Disposable);

        #region Reset commands

        ResetOpenFileCommand = new ReactiveCommand(_ =>
        {
            OpenFileDialogResult.ViewValue.Value = null;
        }).DisposeItWith(Disposable);
        ResetSaveFileCommand = new ReactiveCommand(_ =>
        {
            SaveFileDialogResult.ViewValue.Value = null;
        }).DisposeItWith(Disposable);
        ResetSelectFolderCommand = new ReactiveCommand(_ =>
        {
            SelectFolderDialogResult.ViewValue.Value = null;
        }).DisposeItWith(Disposable);
        ResetObserveFolderCommand = new ReactiveCommand(_ =>
        {
            ObserveFolderDialogResult.ViewValue.Value = null;
        }).DisposeItWith(Disposable);
        ResetYesOrNoCommand = new ReactiveCommand(_ =>
        {
            YesOrNoDialogResult.ViewValue.Value = ConfirmationStatus.Undefined;
        }).DisposeItWith(Disposable);
        ResetSaveCancelResultCommand = new ReactiveCommand(_ =>
        {
            SaveCancelDialogResult.ViewValue.Value = ConfirmationStatus.Undefined;
        }).DisposeItWith(Disposable);
        ResetShowInputResultCommand = new ReactiveCommand(_ =>
        {
            ShowInputDialogResult.ViewValue.Value = null;
        }).DisposeItWith(Disposable);
        ResetShowHotKeyResultCommand = new ReactiveCommand(_ =>
        {
            ShowHotKeyCaptureDialogResult.ViewValue.Value = null;
        }).DisposeItWith(Disposable);
        ResetOpenGeoPointResultCommand = new ReactiveCommand(_ =>
        {
            ApplyGeoPointDialogResult(GeoPoint.Zero);
        }).DisposeItWith(Disposable);
        ResetMarkdownDetailsResultCommand = new ReactiveCommand(_ =>
        {
            MarkdownDetailsDialogResult.ViewValue.Value = ConfirmationStatus.Undefined;
        }).DisposeItWith(Disposable);
        ResetUnsavedChangesResultCommand = new ReactiveCommand(_ =>
        {
            UnsavedChangesDialogResult.ViewValue.Value = ConfirmationStatus.Undefined;
        }).DisposeItWith(Disposable);
        ResetEditApiKeyResultCommand = new ReactiveCommand(_ =>
        {
            _editApiKey.Value = null;
            IsEditApiKeyVisible.Value = false;
        }).DisposeItWith(Disposable);

        #endregion

        _geoPointDialogResultUndoSink = Undo.RegisterValue<(
            double Latitude,
            double Longitude,
            double Altitude
        )>(
                nameof(GeoPointDialogResult),
                ApplyGeoPointDialogResultFromHistory,
                ApplyGeoPointDialogResultFromHistory
            )
            .DisposeItWith(Disposable);

        GeoPointDialogResult.ForceValidate();

        TrackLayout(_yesOrNoDialogResult);
        TrackLayout(_saveCancelDialogResult);
        TrackLayout(_showInputDialogResult);
        TrackLayout(_showHotKeyCaptureDialogResult);
        TrackLayout(_geoPointDialogResult);
        TrackLayout(_markdownDetailsDialogResult);
        TrackLayout(_unsavedChangesDialogResult);
        TrackLayout(_openFileDialogResult);
        TrackLayout(_saveFileDialogResult);
        TrackLayout(_selectFolderDialogResult);
        TrackLayout(_observeFolderDialogResult);
        Layout
            .Register(nameof(DialogControlsPageViewModel), LoadLayout, SaveLayout, _layoutChanged)
            .DisposeItWith(Disposable);
    }

    public CustomDialogEditorViewModel CustomDialogEditor { get; }
    public ReactiveCommand YesOrNoCommand { get; }
    public ReactiveCommand SaveCancelCommand { get; }
    public ReactiveCommand ShowInputCommand { get; }
    public ReactiveCommand ShowHotKeyCaptureCommand { get; }
    public ReactiveCommand OpenGeoPointDialogCommand { get; }
    public ReactiveCommand OpenFileCommand { get; }
    public ReactiveCommand SaveFileCommand { get; }
    public ReactiveCommand SelectFolderCommand { get; }
    public ReactiveCommand ObserveFolderCommand { get; }

    public ReactiveCommand ShowMarkdownDetailsCommand { get; }
    public ReactiveCommand ShowUnsavedChangesCommand { get; }
    public ReactiveCommand ShowEditApiKeyCommand { get; }

    public ReactiveCommand ResetYesOrNoCommand { get; }
    public ReactiveCommand ResetSaveCancelResultCommand { get; }
    public ReactiveCommand ResetShowInputResultCommand { get; }
    public ReactiveCommand ResetShowHotKeyResultCommand { get; }
    public ReactiveCommand ResetOpenGeoPointResultCommand { get; }
    public ReactiveCommand ResetMarkdownDetailsResultCommand { get; }
    public ReactiveCommand ResetUnsavedChangesResultCommand { get; }
    public ReactiveCommand ResetEditApiKeyResultCommand { get; }
    public ReactiveCommand ResetOpenFileCommand { get; }
    public ReactiveCommand ResetSaveFileCommand { get; }
    public ReactiveCommand ResetSelectFolderCommand { get; }
    public ReactiveCommand ResetObserveFolderCommand { get; }

    public HistoricalEnumProperty<ConfirmationStatus> YesOrNoDialogResult { get; }
    public HistoricalEnumProperty<ConfirmationStatus> SaveCancelDialogResult { get; }
    public HistoricalStringProperty ShowInputDialogResult { get; }
    public HistoricalStringProperty ShowHotKeyCaptureDialogResult { get; }
    public HistoricalGeoPointProperty GeoPointDialogResult { get; }
    public HistoricalEnumProperty<ConfirmationStatus> MarkdownDetailsDialogResult { get; }
    public HistoricalEnumProperty<ConfirmationStatus> UnsavedChangesDialogResult { get; }
    public BindableReactiveProperty<bool> IsEditApiKeyVisible { get; }
    public IReadOnlyBindableReactiveProperty<bool> HasEditApiKey { get; }
    public IReadOnlyBindableReactiveProperty<string?> EditApiKeyDisplayValue { get; }
    public HistoricalStringProperty OpenFileDialogResult { get; }
    public HistoricalStringProperty SaveFileDialogResult { get; }
    public HistoricalStringProperty SelectFolderDialogResult { get; }
    public HistoricalStringProperty ObserveFolderDialogResult { get; }

    public IReadOnlyBindableReactiveProperty<string> LonUnitName { get; }
    public IReadOnlyBindableReactiveProperty<string> LatUnitName { get; }
    public IReadOnlyBindableReactiveProperty<string> AltUnitName { get; }

    private async ValueTask OpenFileAsync(Unit unit, CancellationToken cancellationToken)
    {
        if (OperatingSystem.IsWindows() || OperatingSystem.IsLinux() || OperatingSystem.IsMacOS())
        {
            var rawResult = await _dialogService.ShowOpenFileDialogAsync(
                title: RS.DialogControlsPageViewModel_OpenFilePrefab_Title
            );
            var result = rawResult ?? $"({RS.DialogControlsPageViewModel_CancelResult})";

            OpenFileDialogResult.ViewValue.Value = result;

            var msg = string.Format(RS.DialogControlsPageViewModel_OpenFilePrefab_Result, result);
            const string dialogName = nameof(OpenFileDialogDesktopPrefab);
            _logger.LogInformation("({dialogName}) {msg}", dialogName, msg);
        }
    }

    private async ValueTask SaveFileAsync(Unit unit, CancellationToken cancellationToken)
    {
        if (OperatingSystem.IsWindows() || OperatingSystem.IsLinux() || OperatingSystem.IsMacOS())
        {
            var rawResult = await _dialogService.ShowSaveFileDialogAsync(
                title: RS.DialogControlsPageViewModel_SaveFilePrefab_Title
            );
            var result = rawResult ?? $"({RS.DialogControlsPageViewModel_CancelResult})";

            SaveFileDialogResult.ViewValue.Value = result;

            var msg = string.Format(RS.DialogControlsPageViewModel_SaveFilePrefab_Result, result);
            const string dialogName = nameof(SaveFileDialogDesktopPrefab);
            _logger.LogInformation("({dialogName}) {msg}", dialogName, msg);
        }
    }

    private async ValueTask SelectFolderAsync(Unit unit, CancellationToken cancellationToken)
    {
        if (OperatingSystem.IsWindows() || OperatingSystem.IsLinux() || OperatingSystem.IsMacOS())
        {
            var rawResult = await _dialogService.ShowSelectFolderDialogAsync(
                title: RS.DialogControlsPageViewModel_SelectFolderPrefab_Title
            );
            var result = rawResult ?? $"({RS.DialogControlsPageViewModel_CancelResult})";

            SelectFolderDialogResult.ViewValue.Value = result;

            var msg = string.Format(
                RS.DialogControlsPageViewModel_SelectFolderPrefab_Result,
                result
            );
            const string dialogName = nameof(SelectFolderDialogDesktopPrefab);
            _logger.LogInformation("({dialogName}) {msg}", dialogName, msg);
        }
    }

    private async ValueTask ObserveFolderAsync(Unit unit, CancellationToken cancellationToken)
    {
        if (OperatingSystem.IsWindows() || OperatingSystem.IsLinux() || OperatingSystem.IsMacOS())
        {
            await _dialogService.ShowObserveFolderDialogAsync(
                title: RS.DialogControlsPageViewModel_ObserveFolderPrefab_Title,
                defaultPath: Environment.CurrentDirectory
            );

            ObserveFolderDialogResult.ViewValue.Value =
                RS.DialogControlsPageViewModel_ObserveFolderPrefab_ResultShort;

            var msg = string.Format(
                RS.DialogControlsPageViewModel_ObserveFolderPrefab_Result,
                Environment.CurrentDirectory
            );
            const string dialogName = nameof(ObserveFolderDialogPrefab);
            _logger.LogInformation("({dialogName}) {msg}", dialogName, msg);
        }
    }

    private async ValueTask YesOrNoMessageAsync(Unit unit, CancellationToken cancellationToken)
    {
        var result = await _dialogService.ShowYesOrNoDialogAsync(
            title: RS.DialogControlsPageViewModel_YesOrNoPrefab_Title,
            message: RS.DialogControlsPageViewModel_YesOrNoPrefab_Message
        );

        YesOrNoDialogResult.ViewValue.Value = MapConfirmationStatus(result);

        var msg = string.Format(
            RS.DialogControlsPageViewModel_YesOrNoPrefab_Result,
            FormatConfirmationLogResult(result)
        );
        const string dialogName = nameof(YesOrNoDialogPrefab);
        _logger.LogInformation("({dialogName}) {msg}", dialogName, msg);
    }

    private async ValueTask SaveCancelAsync(Unit unit, CancellationToken cancellationToken)
    {
        var result = await _dialogService
            .GetDialogPrefab<SaveCancelDialogPrefab>()
            .ShowDialogResultAsync(
                new SaveCancelDialogPayload
                {
                    Title = RS.DialogControlsPageViewModel_SavePrefab_Title,
                    Message = RS.DialogControlsPageViewModel_SavePrefab_Message,
                }
            );

        SaveCancelDialogResult.ViewValue.Value = MapConfirmationStatus(result);

        var msg = string.Format(
            RS.DialogControlsPageViewModel_SavePrefab_Result,
            FormatConfirmationLogResult(result)
        );
        const string dialogName = nameof(SaveCancelDialogPrefab);
        _logger.LogInformation("({dialogName}) {msg}", dialogName, msg);
    }

    private async ValueTask ShowInputAsync(Unit unit, CancellationToken cancellationToken)
    {
        var rawResult = await _dialogService.ShowInputDialogAsync(
            title: RS.DialogControlsPageViewModel_InputPrefab_Title,
            message: RS.DialogControlsPageViewModel_InputPrefab_Message
        );
        var result = rawResult ?? $"({RS.DialogControlsPageViewModel_CancelResult})";

        ShowInputDialogResult.ViewValue.Value = result;

        var msg = string.Format(RS.DialogControlsPageViewModel_InputPrefab_Result, result);
        const string dialogName = nameof(InputDialogPrefab);
        _logger.LogInformation("({dialogName}) {msg}", dialogName, msg);
    }

    private async ValueTask ShowHotKeyCaptureAsync(Unit unit, CancellationToken cancellationToken)
    {
        var result = await _dialogService.ShowHotKeyCaptureDialogAsync(
            title: RS.DialogControlsPageViewModel_HotKeyCapturePrefab_Title,
            message: RS.DialogControlsPageViewModel_HotKeyCapturePrefab_Message
        );

        ShowHotKeyCaptureDialogResult.ViewValue.Value = result?.ToString();

        var msg = string.Format(
            RS.DialogControlsPageViewModel_HotKeyCapturePrefab_Result,
            result?.ToString() ?? RS.DialogControlsPageViewModel_CancelResult
        );
        const string dialogName = nameof(HotKeyCaptureDialogPrefab);
        _logger.LogInformation("({dialogName}) {msg}", dialogName, msg);
    }

    private async ValueTask ShowGeoPointDialog(Unit unit, CancellationToken cancellationToken)
    {
        var rawResult = await _dialogService.ShowGeoPointDialogAsync(
            initialLocation: GeoPointDialogResult.ModelValue.CurrentValue
        );

        if (rawResult is not null)
        {
            ApplyGeoPointDialogResult(rawResult.Value);
        }

        var result = rawResult?.ToString() ?? $"({RS.DialogControlsPageViewModel_CancelResult})";
        var msg = string.Format(RS.DialogControlsPageViewModel_GeoPointPrefab_Result, result);
        const string dialogName = nameof(GeoPointDialogPrefab);
        _logger.LogInformation("({dialogName}) {msg}", dialogName, msg);
    }

    private async ValueTask ShowMarkdownDetailsAsync(Unit unit, CancellationToken cancellationToken)
    {
        var text = LoadMarkdownExample();
        var result = await _dialogService.ShowMarkdownDetailsDialogAsync(
            title: RS.DialogControlsPageViewModel_MarkdownDetailsPrefab_Title,
            markdownText: text,
            originalText: text
        );
        cancellationToken.ThrowIfCancellationRequested();

        MarkdownDetailsDialogResult.ViewValue.Value = result
            ? ConfirmationStatus.Yes
            : ConfirmationStatus.Dismissed;

        var msg = string.Format(
            RS.DialogControlsPageViewModel_MarkdownDetailsPrefab_Result,
            result
        );
        const string dialogName = nameof(MarkdownDetailsDialogPrefab);
        _logger.LogInformation("({dialogName}) {msg}", dialogName, msg);
    }

    private async ValueTask ShowUnsavedChangesAsync(Unit unit, CancellationToken cancellationToken)
    {
        var result = await _dialogService
            .GetDialogPrefab<UnsavedChangesDialogPrefab>()
            .ShowDialogResultAsync(
                new UnsavedChangesDialogPayload
                {
                    Title = RS.DialogControlsPageViewModel_UnsavedChangesPrefab_Title,
                    Restrictions =
                    [
                        new Restriction(this, RS.DialogControlsPageViewModel_SavePrefab_Message),
                    ],
                }
            );
        cancellationToken.ThrowIfCancellationRequested();

        UnsavedChangesDialogResult.ViewValue.Value = MapConfirmationStatus(result);

        var msg = string.Format(
            RS.DialogControlsPageViewModel_UnsavedChangesPrefab_Result,
            FormatConfirmationLogResult(result)
        );
        const string dialogName = nameof(UnsavedChangesDialogPrefab);
        _logger.LogInformation("({dialogName}) {msg}", dialogName, msg);
    }

    private async ValueTask ShowEditApiKeyAsync(Unit unit, CancellationToken cancellationToken)
    {
        var previousKey = _editApiKey.Value;
        var result = await _dialogService.ShowEditApiKeyDialogAsync(previousKey);
        cancellationToken.ThrowIfCancellationRequested();

        IsEditApiKeyVisible.Value = false;
        _editApiKey.Value = result;

        var msg =
            string.Equals(previousKey, result, StringComparison.Ordinal)
                ? RS.DialogControlsPageViewModel_EditApiKeyPrefab_Unchanged
            : string.IsNullOrEmpty(result) ? RS.DialogControlsPageViewModel_EditApiKeyPrefab_Cleared
            : RS.DialogControlsPageViewModel_EditApiKeyPrefab_Updated;
        const string dialogName = nameof(EditApiKeyDialogPrefab);
        _logger.LogInformation("({dialogName}) {msg}", dialogName, msg);
    }

    private static ConfirmationStatus MapConfirmationStatus(bool? result)
    {
        return result switch
        {
            true => ConfirmationStatus.Yes,
            false => ConfirmationStatus.No,
            null => ConfirmationStatus.Dismissed,
        };
    }

    private static string FormatConfirmationLogResult(bool? result)
    {
        return result?.ToString() ?? $"({RS.DialogControlsPageViewModel_DismissedResult})";
    }

    private void ApplyGeoPointDialogResult(GeoPoint value)
    {
        var oldValue = GeoPointDialogResult.ModelValue.CurrentValue;
        if (oldValue.Equals(value))
        {
            return;
        }

        GeoPointDialogResult.ModelValue.Value = value;
        _geoPointDialogResultUndoSink.PublishUpdate(
            (oldValue.Latitude, oldValue.Longitude, oldValue.Altitude),
            (value.Latitude, value.Longitude, value.Altitude)
        );
    }

    private void ApplyGeoPointDialogResultFromHistory(
        (double Latitude, double Longitude, double Altitude) value
    )
    {
        GeoPointDialogResult.ModelValue.Value = new GeoPoint(
            value.Latitude,
            value.Longitude,
            value.Altitude
        );
    }

    private static string LoadMarkdownExample()
    {
        const string asset = "avares://Asv.Avalonia.Example/Assets/Markdown/Documentation";
        var language = System.Globalization.CultureInfo.CurrentUICulture.TwoLetterISOLanguageName;
        var uri = new Uri($"{asset}.{language}.md");
        if (!AssetLoader.Exists(uri))
        {
            uri = new Uri($"{asset}.md");
        }

        using var stream = AssetLoader.Open(uri);
        using var reader = new StreamReader(stream);
        return reader.ReadToEnd();
    }

    private void TrackLayout<T>(Observable<T> observable)
    {
        observable
            .Skip(1)
            .Subscribe(_ => _layoutChanged.OnNext(Unit.Default))
            .DisposeItWith(Disposable);
    }

    private DialogControlsPageViewModelConfig SaveLayout()
    {
        return new DialogControlsPageViewModelConfig
        {
            CustomDialogEditor = CustomDialogEditor.Capture(),
            YesOrNoDialogResult = YesOrNoDialogResult.ViewValue.Value,
            SaveCancelDialogResult = SaveCancelDialogResult.ViewValue.Value,
            ShowInputDialogResult = ShowInputDialogResult.ViewValue.Value,
            ShowHotKeyCaptureDialogResult = ShowHotKeyCaptureDialogResult.ViewValue.Value,
            GeoPointDialogResult = GeoPointDialogResult.ModelValue.Value,
            MarkdownDetailsDialogResult = MarkdownDetailsDialogResult.ViewValue.Value,
            UnsavedChangesDialogResult = UnsavedChangesDialogResult.ViewValue.Value,
            OpenFileDialogResult = OpenFileDialogResult.ViewValue.Value,
            SaveFileDialogResult = SaveFileDialogResult.ViewValue.Value,
            SelectFolderDialogResult = SelectFolderDialogResult.ViewValue.Value,
            ObserveFolderDialogResult = ObserveFolderDialogResult.ViewValue.Value,
        };
    }

    private void LoadLayout(DialogControlsPageViewModelConfig config)
    {
        CustomDialogEditor.Restore(config.CustomDialogEditor ?? new CustomDialogEditorConfig());
        YesOrNoDialogResult.ModelValue.Value = config.YesOrNoDialogResult;
        SaveCancelDialogResult.ModelValue.Value = config.SaveCancelDialogResult;
        ShowInputDialogResult.ModelValue.Value = config.ShowInputDialogResult;
        ShowHotKeyCaptureDialogResult.ModelValue.Value = config.ShowHotKeyCaptureDialogResult;
        GeoPointDialogResult.ModelValue.Value = config.GeoPointDialogResult;
        MarkdownDetailsDialogResult.ModelValue.Value = config.MarkdownDetailsDialogResult;
        UnsavedChangesDialogResult.ModelValue.Value = config.UnsavedChangesDialogResult;
        OpenFileDialogResult.ModelValue.Value = config.OpenFileDialogResult;
        SaveFileDialogResult.ModelValue.Value = config.SaveFileDialogResult;
        SelectFolderDialogResult.ModelValue.Value = config.SelectFolderDialogResult;
        ObserveFolderDialogResult.ModelValue.Value = config.ObserveFolderDialogResult;
    }

    public override IEnumerable<IViewModel> GetChildren()
    {
        foreach (var child in base.GetChildren())
        {
            yield return child;
        }

        yield return CustomDialogEditor;
        yield return YesOrNoDialogResult;
        yield return SaveCancelDialogResult;
        yield return ShowInputDialogResult;
        yield return ShowHotKeyCaptureDialogResult;
        yield return GeoPointDialogResult;
        yield return MarkdownDetailsDialogResult;
        yield return UnsavedChangesDialogResult;
        yield return OpenFileDialogResult;
        yield return SaveFileDialogResult;
        yield return SelectFolderDialogResult;
        yield return ObserveFolderDialogResult;
    }
}
