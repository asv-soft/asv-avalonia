using Asv.Common;
using Asv.Modeling;
using Material.Icons;
using R3;

namespace Asv.Avalonia.GeoMap;

public class MapProviderProperty : PropertyComboBoxViewModel
{
    public const string ViewModelId = "map-provider";

    private readonly IMapService _mapService;
    private readonly IDialogService _dialogService;

    public MapProviderProperty()
        : this(NullMapService.Instance, DesignTime.DialogService)
    {
        DesignTime.ThrowIfNotDesignMode();
    }

    public MapProviderProperty(IMapService mapService, IDialogService dialogService)
        : base(ViewModelId)
    {
        _mapService = mapService;
        _dialogService = dialogService;

        Header = RS.SettingsGeoMapView_TileProviderProperty_Title;
        Description = RS.SettingsGeoMapView_TileProviderProperty_Description;
        Icon = MaterialIconKind.MapOutline;
        IconColor = AsvColorKind.Info7;

        ItemsSource.DisposeRemovedItems().DisposeItWith(Disposable);

        foreach (
            var provider in mapService.AvailableProviders.OrderBy(
                p => p.Info.Group.Id,
                StringComparer.InvariantCultureIgnoreCase
            )
        )
        {
            ItemsSource.Add(
                provider is IProtectedTileProvider protectedProvider
                    ? new ProtectedTileProviderViewModel(protectedProvider)
                    : new TileProviderViewModel(provider)
            );
        }

        CurrentProvider = new BindableReactiveProperty<TileProviderViewModel?>().DisposeItWith(
            Disposable
        );
        EditApiKeyCommand = new ReactiveCommand(EditApiKeyAsync, AwaitOperation.Drop).DisposeItWith(
            Disposable
        );
        IsEditApiKeyEnabled = new BindableReactiveProperty<bool>(false).DisposeItWith(Disposable);
        IsApiKeyMissing = new BindableReactiveProperty<bool>(false).DisposeItWith(Disposable);

        _mapService
            .CurrentProvider.Skip(1)
            .ObserveOnUIThreadDispatcher()
            .Subscribe(provider =>
            {
                SetCurrentProvider(FindProvider(provider));
            })
            .DisposeItWith(Disposable);

        SetCurrentProvider(FindProvider(mapService.CurrentProvider.Value));
        Disposable.AddAction(() => ItemsSource.ClearWithItemsDispose());
    }

    public BindableReactiveProperty<TileProviderViewModel?> CurrentProvider { get; }
    public BindableReactiveProperty<bool> IsEditApiKeyEnabled { get; }
    public BindableReactiveProperty<bool> IsApiKeyMissing { get; }
    public ReactiveCommand EditApiKeyCommand { get; }

    protected override ValueTask ApplyFromUser(IHeadlinedViewModel item, CancellationToken cancel)
    {
        if (item is TileProviderViewModel provider)
        {
            _mapService.CurrentProvider.Value = provider.Provider;
        }

        return ValueTask.CompletedTask;
    }

    private TileProviderViewModel? FindProvider(ITileProvider provider)
    {
        return ItemsSource
            .OfType<TileProviderViewModel>()
            .FirstOrDefault(vm => vm.Provider == provider);
    }

    private void SetCurrentProvider(TileProviderViewModel? provider)
    {
        if (CurrentProvider.Value is not null)
        {
            CurrentProvider.Value.IsCurrent.Value = false;
        }

        CurrentProvider.Value = provider;

        if (CurrentProvider.Value is not null)
        {
            CurrentProvider.Value.IsCurrent.Value = true;
        }

        ApplyValueFromModel(provider);
        UpdateApiKeyActionState();
    }

    private void UpdateApiKeyActionState()
    {
        var isProtected = false;
        var hasKey = false;

        if (CurrentProvider.Value is ProtectedTileProviderViewModel current)
        {
            current.RefreshApiKeyState();
            isProtected = true;
            hasKey = !string.IsNullOrWhiteSpace(
                _mapService.GetProviderApiKey(current.Provider.Info.Id)
            );
        }

        var isMissing = isProtected && !hasKey;

        IsEditApiKeyEnabled.Value = isProtected;
        IsApiKeyMissing.Value = isMissing;
    }

    private async ValueTask EditApiKeyAsync(Unit unit, CancellationToken cancel)
    {
        if (CurrentProvider.Value is not ProtectedTileProviderViewModel current)
        {
            return;
        }

        var currentKey = _mapService.GetProviderApiKey(current.Provider.Info.Id);
        var isMissing = string.IsNullOrWhiteSpace(currentKey);
        var providerName =
            current.Provider.Info.Group == TileProviderGroup.Other
                ? current.Provider.Info.Name
                : current.Provider.Info.Group.ToString();
        var result = await _dialogService.ShowEditApiKeyDialogAsync(
            currentApiKey: currentKey,
            icon: MaterialIconKind.KeyVariant,
            status: isMissing ? ShellErrorState.Warning : ShellErrorState.Normal,
            iconColor: isMissing ? AsvColorKind.Warning : AsvColorKind.None,
            providerName: providerName
        );

        if (IsDisposed || cancel.IsCancellationRequested)
        {
            return;
        }

        if (result != currentKey)
        {
            _mapService.SetProviderApiKey(current.Provider.Info.Id, result);
            current.RefreshApiKeyState();
            UpdateApiKeyActionState();
        }
    }
}
