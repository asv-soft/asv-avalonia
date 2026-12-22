using Asv.Modeling;
using Material.Icons;

namespace Asv.Avalonia;

public class TagViewModel(string id) : ViewModel(id)
{
    public AsvColorKind Color
    {
        get;
        set => SetField(ref field, value);
    }

    public AsvAnimationKind Animation
    {
        get;
        set => SetField(ref field, value);
    }

    public AsvSizeKind Size
    {
        get;
        set => SetField(ref field, value);
    }

    public string? Key
    {
        get;
        set => SetField(ref field, value);
    }

    public string? Value
    {
        get;
        set => SetField(ref field, value);
    }

    public MaterialIconKind? Icon
    {
        get;
        set => SetField(ref field, value);
    }
}
