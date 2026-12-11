using Asv.Avalonia.GeoMap;
using Asv.Common;
using ObservableCollections;
using R3;

namespace Asv.Avalonia.Example;

public sealed class MapTestCaseItem : ViewModel
{
    private readonly ObservableList<IMapAnchor> _targetAnchors;
    private readonly Action<Action<IMapAnchor>, CompositeDisposable> _activate;
    private readonly List<IMapAnchor> _activeAnchors = [];
    private CompositeDisposable? _activeScope;

    public MapTestCaseItem(
        string id,
        string title,
        bool isEnabledByDefault,
        ObservableList<IMapAnchor> targetAnchors,
        Action<Action<IMapAnchor>, CompositeDisposable> activate
    )
        : base(id)
    {
        Title = title;
        _targetAnchors = targetAnchors;
        _activate = activate;
        IsEnabled = new BindableReactiveProperty<bool>(isEnabledByDefault).DisposeItWith(
            Disposable
        );

        IsEnabled
            .Subscribe(enabled =>
            {
                if (enabled)
                {
                    Enable();
                }
                else
                {
                    Disable();
                }
            })
            .DisposeItWith(Disposable);

        R3.Disposable.Create(Disable).DisposeItWith(Disposable);
    }

    public string Title { get; }

    public BindableReactiveProperty<bool> IsEnabled { get; }

    private void Enable()
    {
        if (IsDisposed || _activeScope is not null)
        {
            return;
        }

        _activeScope = new CompositeDisposable();
        try
        {
            _activate(AddAnchor, _activeScope);
        }
        catch
        {
            Disable();
            throw;
        }
    }

    private void AddAnchor(IMapAnchor anchor)
    {
        _activeAnchors.Add(anchor);
        _targetAnchors.Add(anchor);
    }

    private void Disable()
    {
        _activeScope?.Dispose();
        _activeScope = null;

        for (var i = _activeAnchors.Count - 1; i >= 0; i--)
        {
            var anchor = _activeAnchors[i];
            _targetAnchors.Remove(anchor);
            anchor.Dispose();
        }

        _activeAnchors.Clear();
    }
}
