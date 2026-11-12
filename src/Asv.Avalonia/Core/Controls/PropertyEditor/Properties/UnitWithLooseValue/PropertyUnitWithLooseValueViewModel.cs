using Asv.Common;
using Asv.Modeling;
using R3;

namespace Asv.Avalonia;

/// <summary>
/// Unit property whose selected unit item is local to the property and whose entered numeric text
/// is independent of unit changes (for example, "10 m" becomes "10 km" rather than "0.01 km").
/// Unlike <see cref="PropertyUnitViewModel"/>, changing the unit does not mutate the shared
/// <see cref="IUnit.CurrentUnitItem"/> or recalculate <see cref="PropertyTextBoxViewModel.Text"/>;
/// instead, it revalidates the current text against the newly selected unit and commits the reinterpreted SI value to the model.
/// </summary>
public abstract class PropertyUnitWithLooseValueViewModel : PropertyTextBoxViewModel
{
    private const string EditFormat = "R";
    private readonly string? _format;
    private readonly BindableReactiveProperty<IUnitItem> _unitItem;
    private readonly IUndoChangeSink<ValueUndoChange<string>> _undoUnitSink;
    private string? _lastCommittedText;
    private bool _isCommittingLiteral;
    private bool _lastCommitSucceeded;

    protected PropertyUnitWithLooseValueViewModel(
        string typeId,
        IUnit unit,
        string? format = null,
        bool enableValueUndo = true
    )
        : base(typeId, enableUndo: enableValueUndo)
    {
        ArgumentNullException.ThrowIfNull(unit);
        _format = format;
        Unit = unit;
        _unitItem = new BindableReactiveProperty<IUnitItem>(unit.CurrentUnitItem.Value).AddTo(
            ref DisposableBag
        );

        ChangeUnitCommand = new ReactiveCommand<IUnitItem>(
            ChangeUnitAsync,
            AwaitOperation.Drop
        ).AddTo(ref DisposableBag);
        Text.EnableValidation(ValidateText).AddTo(ref DisposableBag);
        Text.ForceValidate();
        Text.Subscribe(UpdateDisplayText).AddTo(ref DisposableBag);

        _undoUnitSink = Undo.RegisterValue<string>(
                "Unit",
                RestoreUnitFromHistoryAsync,
                RestoreUnitFromHistoryAsync
            )
            .AddTo(ref DisposableBag);
    }

    public IUnit Unit { get; }

    public IReadOnlyBindableReactiveProperty<IUnitItem> CurrentUnitItem => _unitItem;

    public string? DisplayText
    {
        get;
        private set => SetField(ref field, value);
    }

    public ReactiveCommand<IUnitItem> ChangeUnitCommand { get; }

    public bool TrySetUnit(string? unitItemId)
    {
        if (unitItemId is null || !TrySelectUnit(unitItemId, out _))
        {
            return false;
        }

        IsSync = false;
        RefreshValidationAndDisplay();
        return true;
    }

    protected void ApplyValueFromModel(double siValue)
    {
        if (_isCommittingLiteral)
        {
            return;
        }

        var formatted = CurrentUnitItem.Value.PrintFromSi(siValue, EditFormat);
        _lastCommittedText = formatted;
        ApplyValueFromModel(formatted);
    }

    protected override async ValueTask ApplyFromUserCore(CancellationToken cancel)
    {
        _isCommittingLiteral = true;
        _lastCommitSucceeded = false;
        try
        {
            var newValue = CurrentUnitItem.Value.ParseToSi(Text.Value);
            await ApplyFromUser(newValue, cancel);
            _lastCommittedText = Text.Value;
            ApplyTextFromModel(Text.Value, Text.Value, isSync: true, updateFlag: false);
            RefreshValidationAndDisplay();
            _lastCommitSucceeded = true;
        }
        finally
        {
            _isCommittingLiteral = false;
        }
    }

    protected abstract ValueTask ApplyFromUser(double siValue, CancellationToken cancel);

    protected virtual Exception? ValidateSiValue(double siValue)
    {
        return null;
    }

    private Exception? ValidateText(string? userValue)
    {
        var unitItem = CurrentUnitItem.Value;
        var result = unitItem.ValidateValue(userValue);

        if (result.IsSuccess)
        {
            return ValidateSiValue(unitItem.ParseToSi(userValue));
        }

        return result.ValidationException?.GetExceptionWithLocalizationOrSelf()
            ?? new UnknownValidationException();
    }

    private void UpdateDisplayText(string? text)
    {
        var unit = CurrentUnitItem.Value;
        DisplayText = Text.HasErrors ? text : unit.Print(unit.Parse(text), _format);
    }

    private void RefreshValidationAndDisplay()
    {
        Text.ForceValidate();
        UpdateDisplayText(Text.Value);
    }

    private bool TrySelectUnit(string unitItemId, out IUnitItem previousUnitItem)
    {
        previousUnitItem = _unitItem.Value;
        if (
            previousUnitItem.UnitItemId == unitItemId
            || !Unit.AvailableUnits.TryGetValue(unitItemId, out var unitItem)
        )
        {
            return false;
        }

        _unitItem.Value = unitItem;
        return true;
    }

    private async ValueTask ChangeUnitAsync(IUnitItem item, CancellationToken cancel)
    {
        ArgumentNullException.ThrowIfNull(item);

        if (IsBusy || !TrySelectUnit(item.UnitItemId, out var previousUnitItem))
        {
            return;
        }

        if (!await TryReinterpretCurrentTextAsync(cancel))
        {
            _unitItem.Value = previousUnitItem;
            RefreshValidationAndDisplay();
            return;
        }

        _undoUnitSink.PublishUpdate(previousUnitItem.UnitItemId, item.UnitItemId);
    }

    private async ValueTask RestoreUnitFromHistoryAsync(string unitItemId, CancellationToken cancel)
    {
        if (IsBusy)
        {
            return;
        }

        if (!IsSync || IsInEditMode)
        {
            IsInEditMode = false;
            ApplyTextFromModel(
                _lastCommittedText,
                _lastCommittedText,
                isSync: true,
                updateFlag: false
            );
        }

        if (!TrySelectUnit(unitItemId, out var previousUnitItem))
        {
            return;
        }

        using (Undo.SuppressChangePublication())
        {
            if (!await TryReinterpretCurrentTextAsync(cancel))
            {
                _unitItem.Value = previousUnitItem;
                RefreshValidationAndDisplay();
            }
        }
    }

    private async ValueTask<bool> TryReinterpretCurrentTextAsync(CancellationToken cancel)
    {
        RefreshValidationAndDisplay();

        if (HasValidationErrors || IsBusy)
        {
            return false;
        }

        _lastCommitSucceeded = false;
        IsSync = false;
        await ApplyFromUser(cancel);
        return _lastCommitSucceeded;
    }
}
