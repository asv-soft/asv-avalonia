using Asv.Common;
using Asv.Modeling;
using Avalonia.Media;
using Material.Icons;
using Microsoft.Extensions.Logging;

namespace Asv.Avalonia;

public abstract class ExtendableHeadlinedViewModel<TSelfInterface>(
    string typeId,
    NavArgs args,
    ILoggerFactory loggerFactory,
    IExtensionService ext
) : ViewModel<TSelfInterface>(typeId, args, ext), IHeadlinedViewModel
    where TSelfInterface : class, ISupportId<NavId>
{
    public MaterialIconKind? Icon
    {
        get;
        set => SetField(ref field, value);
    }

    public AsvColorKind IconColor
    {
        get;
        set => SetField(ref field, value);
    }

    public AsvAnimationKind IconAnimation
    {
        get;
        set => SetField(ref field, value);
    }

    public AsvSizeKind IconSizeKind
    {
        get;
        set => SetField(ref field, value);
    }

    public string? Header
    {
        get;
        set => SetField(ref field, value);
    }

    public string? Description
    {
        get;
        set => SetField(ref field, value);
    }

    public bool IsVisible
    {
        get;
        set => SetField(ref field, value);
    } = true;

    public int Order
    {
        get;
        set => SetField(ref field, value);
    }
}
