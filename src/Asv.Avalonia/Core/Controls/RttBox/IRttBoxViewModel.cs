namespace Asv.Avalonia;

public interface IRttBoxViewModel : IHeadlinedViewModel
{
    bool? IsUpdated { get; }

    string? ShortHeader { get; }

    AsvColorKind Status { get; }
    AsvAnimationKind StatusAnimation { get; }
    AsvSizeKind StatusSize { get; }

    double Progress { get; }

    AsvColorKind? ProgressStatus { get; }
    AsvAnimationKind ProgressAnimation { get; }
    AsvSizeKind ProgressSize { get; }

    bool? IsNetworkError { get; }

    void Updated();
}
