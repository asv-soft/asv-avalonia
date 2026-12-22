using System.Windows.Input;
using Asv.Modeling;
using Material.Icons;
using Microsoft.Extensions.Logging;
using R3;
using ZLogger;

namespace Asv.Avalonia;

public abstract class PageViewModel<TContext> : ViewModel<TContext>, IPage
    where TContext : class, IPage
{
    private readonly IDialogService _dialogService;
    private readonly ILogger<PageViewModel<TContext>> _logger;

    protected PageViewModel(
        string typeId,
        IPageContext context,
        ILoggerFactory loggerFactory,
        IDialogService dialogService,
        IExtensionService ext
    )
        : base(typeId, context.NavArgs, ext)
    {
        _logger = loggerFactory.CreateLogger<PageViewModel<TContext>>();
        LayoutManager = new LayoutManager<IViewModel>(this, context.LayoutStore).AddTo(
            ref DisposableBag
        );
        UndoHistory = new UndoHistory<IViewModel>(this, context.UndoStore).AddTo(ref DisposableBag);
        Icon = MaterialIconKind.Window;
        Header = typeId;
        TryClose = new ReactiveCommand(
            (_, cancel) => TryCloseAsync(false, cancel),
            AwaitOperation.Drop
        ).AddTo(ref DisposableBag);
        _dialogService = dialogService;
    }

    public async ValueTask TryCloseAsync(bool isForce, CancellationToken cancel = default)
    {
        _logger.ZLogTrace($"Try close page {Header}[{Id}]");
        try
        {
            if (!isForce)
            {
                var reasons = await this.RequestChildCloseApproval(cancel);
                if (reasons.Count != 0)
                {
                    var result = await _dialogService.ShowUnsavedChangesDialogAsync(
                        restrictions: reasons,
                        title: RS.PageViewModel_CloseConfirmDialog_Title
                    );
                    _logger.ZLogTrace($"Try close page {Header}[{Id}] result: {result}");
                    if (!result)
                    {
                        return;
                    }
                }
            }

            await this.RequestClose(cancel);
        }
        catch (OperationCanceledException e) when (cancel.IsCancellationRequested)
        {
            _logger.ZLogWarning(e, $"Cancelled try close for page {Header}[{Id}]: {e.Message}");
        }
        catch (Exception e)
        {
            _logger.ZLogError(e, $"Error on close page {Header}[{Id}]: {e.Message}");
        }
    }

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

    public MaterialIconKind? Status
    {
        get;
        set => SetField(ref field, value);
    }

    public AsvColorKind StatusColor
    {
        get;
        set => SetField(ref field, value);
    }

    public AsvAnimationKind StatusAnimation
    {
        get;
        set => SetField(ref field, value);
    }

    public AsvSizeKind StatusSize
    {
        get;
        set => SetField(ref field, value);
    }

    public string Header
    {
        get;
        set => SetField(ref field, value);
    }

    public IUndoHistory<IViewModel> UndoHistory { get; }
    public ILayoutManager<IViewModel> LayoutManager { get; }
    public ICommand TryClose { get; }
}
