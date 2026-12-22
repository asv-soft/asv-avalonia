using Asv.Modeling;
using Material.Icons;

namespace Asv.Avalonia;

public interface IWorkspaceWidget : IViewModel, ISupportOrder
{
    MaterialIconKind? Icon { get; }
    AsvColorKind IconColor { get; }
    AsvAnimationKind IconAnimation { get; }
    AsvSizeKind IconSizeKind { get; }
    string? Header { get; }
    WorkspaceDock Position { get; }
    bool CanExpand { get; }
    bool IsExpanded { get; set; }
    bool IsVisible { get; set; }
    MenuTree? MenuView { get; }
}
