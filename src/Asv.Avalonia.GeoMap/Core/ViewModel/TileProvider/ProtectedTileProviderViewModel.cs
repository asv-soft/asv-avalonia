using Material.Icons;

namespace Asv.Avalonia.GeoMap;

public class ProtectedTileProviderViewModel : TileProviderViewModel
{
    private readonly IProtectedTileProvider _protectedProvider;

    public ProtectedTileProviderViewModel(IProtectedTileProvider provider)
        : base(provider)
    {
        _protectedProvider = provider;
        RefreshApiKeyState();
    }

    public void RefreshApiKeyState()
    {
        var hasKey = !string.IsNullOrWhiteSpace(_protectedProvider.ApiKey);
        Icon = hasKey ? MaterialIconKind.LockOpenVariantOutline : MaterialIconKind.LockOutline;
    }
}
