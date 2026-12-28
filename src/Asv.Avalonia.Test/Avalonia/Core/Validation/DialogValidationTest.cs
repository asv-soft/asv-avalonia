using Asv.Common;
using R3;
using Xunit;

namespace Asv.Avalonia.Test;

public sealed class DialogValidationTest
{
    [Fact]
    public void EnableValidationRoutable_EightNestedErrors_RequiresEveryCorrection()
    {
        // Arrange
        using var dialog = new TestDialogViewModel();
        using var lifetime = new CompositeDisposable();
        var elements = new List<LeafViewModel>();
        IViewModel parent = dialog;
        for (var depth = 1; depth <= 8; depth++)
        {
            var element = new LeafViewModel().DisposeItWith(lifetime);
            element.SetParent(parent);
            elements.Add(element);
            parent = element;
        }

        var states = new List<bool> { dialog.IsValid.CurrentValue };

        // Act
        foreach (var element in elements)
        {
            element.Value.Value = string.Empty;
            states.Add(dialog.IsValid.CurrentValue);
        }

        for (var index = elements.Count - 1; index >= 0; index--)
        {
            elements[index].Value.Value = "corrected";
            states.Add(dialog.IsValid.CurrentValue);
        }

        // Assert
        Assert.True(states[0]);
        Assert.All(states.Skip(1).SkipLast(1), state => Assert.False(state));
        Assert.True(states[^1]);
    }

    [Fact]
    public void EnableValidationRoutable_DialogPropertyError_InvalidatesDialog()
    {
        // Arrange
        using var dialog = new SelfValidatingDialogViewModel();

        // Act
        dialog.Name.Value = string.Empty;

        // Assert
        Assert.True(dialog.Name.HasErrors);
        Assert.False(dialog.IsValid.CurrentValue);
    }

    [Fact]
    public void EnableValidationRoutable_TwoErrors_RequiresBothCorrections()
    {
        // Arrange
        using var dialog = new TwoFieldDialogViewModel();
        bool[] expected = [false, false, true];
        List<bool> result = [];

        // Act
        result.Add(dialog.IsValid.CurrentValue);
        dialog.Name.Value = "ok";
        result.Add(dialog.IsValid.CurrentValue);
        dialog.Code.Value = "ok";
        result.Add(dialog.IsValid.CurrentValue);

        // Assert
        Assert.Equal(expected, result);
    }

    [Fact]
    public void AddRule_UnitChange_RevalidatesCurrentDistance()
    {
        // Arrange
        using var dialog = new TestDialogViewModel();
        using var unit = DistanceUnitTestSetup.CreateUnit();
        using var text = new BindableReactiveProperty<string>("1");
        const double minimumMeters = 100;
        var distanceValid = text.CombineLatest(
            unit.CurrentUnitItem,
            (value, item) => item.ParseToSi(value) >= minimumMeters
        );
        using var registration = dialog.Validation.AddRule(distanceValid);
        var states = new List<bool>();
        using var subscription = dialog.IsValid.Subscribe(states.Add);

        // Act
        unit.CurrentUnitItem.Value = unit.AvailableUnits[DistanceNauticalMileUnitItem.Id];
        unit.CurrentUnitItem.Value = unit.AvailableUnits[DistanceMeterUnitItem.Id];

        // Assert
        Assert.Equal([false, true, false], states);
    }

    [Fact]
    public void SetParent_TabWithInvalidField_UpdatesDialogAndTabValidity()
    {
        // Arrange
        using var dialog = new TestDialogViewModel();
        using var tab = new TestChildViewModel();
        using var field = new LeafViewModel();
        field.SetParent(tab);
        field.Value.Value = string.Empty;
        var dialogStates = new List<bool>();
        var tabStates = new List<bool>();
        using var formSubscription = dialog.IsValid.Subscribe(dialogStates.Add);
        using var tabSubscription = tab.Validation.IsValid.Subscribe(tabStates.Add);

        // Act
        tab.SetParent(dialog);
        field.Value.Value = "valid";
        field.Value.Value = string.Empty;
        tab.SetParent(null);

        // Assert
        Assert.Equal([true, false, true, false, true], dialogStates);
        Assert.Equal([false, true, false], tabStates);
    }

    [Fact]
    public void SetParent_PendingRuleAndInvalidField_TransfersBothToNewDialog()
    {
        // Arrange
        using var first = new TestDialogViewModel();
        using var second = new TestDialogViewModel();
        using var branch = new TestChildViewModel();
        using var leaf = new LeafViewModel();
        using var rule = new Subject<bool>();
        branch.SetParent(first);
        leaf.SetParent(branch);
        using var registration = leaf.Validation.AddRule(rule);
        var firstBeforeMove = first.IsValid.CurrentValue;

        // Act
        branch.SetParent(second);
        var firstAfterMove = first.IsValid.CurrentValue;
        var secondWhilePending = second.IsValid.CurrentValue;
        leaf.Value.Value = string.Empty;
        rule.OnNext(true);
        var secondWithFieldError = second.IsValid.CurrentValue;
        leaf.Value.Value = "fixed";
        var secondAfterCorrection = second.IsValid.CurrentValue;
        rule.OnNext(false);
        var secondWithRuleError = second.IsValid.CurrentValue;
        registration.Dispose();

        // Assert
        Assert.False(firstBeforeMove);
        Assert.True(firstAfterMove);
        Assert.False(secondWhilePending);
        Assert.False(secondWithFieldError);
        Assert.True(secondAfterCorrection);
        Assert.False(secondWithRuleError);
        Assert.True(second.IsValid.CurrentValue);
    }

    [Fact]
    public void SetParent_InvalidDialog_KeepsErrorsLocalAcrossReattachments()
    {
        // Arrange
        using var first = new TestChildViewModel();
        using var second = new TestChildViewModel();
        using var dialog = new TestDialogViewModel();
        using var leaf = new LeafViewModel();
        leaf.SetParent(dialog);
        leaf.Value.Value = string.Empty;
        var firstStates = new List<bool>();
        var secondStates = new List<bool>();
        var dialogStates = new List<bool>();
        using var firstSubscription = first.Validation.IsValid.Subscribe(firstStates.Add);
        using var secondSubscription = second.Validation.IsValid.Subscribe(secondStates.Add);
        using var dialogSubscription = dialog.IsValid.Subscribe(dialogStates.Add);

        // Act
        dialog.SetParent(first);
        dialog.SetParent(second);
        leaf.Value.Value = "valid";
        leaf.Value.Value = string.Empty;
        dialog.SetParent(null);
        dialog.SetParent(first);
        leaf.Value.Value = "valid";

        // Assert
        Assert.Equal([true], firstStates);
        Assert.Equal([true], secondStates);
        Assert.Equal([false, true, false, true], dialogStates);
    }

    [Fact]
    public void SetParent_InvalidDescendant_TransfersErrorOutOfDialogAndBack()
    {
        // Arrange
        using var parent = new TestChildViewModel();
        using var dialog = new TestDialogViewModel();
        using var branch = new TestChildViewModel();
        using var leaf = new LeafViewModel();
        dialog.SetParent(parent);
        branch.SetParent(dialog);
        leaf.SetParent(branch);
        leaf.Value.Value = string.Empty;

        // Act
        branch.SetParent(parent);
        var dialogAfterMove = dialog.IsValid.CurrentValue;
        var parentAfterMove = parent.Validation.IsValid.CurrentValue;
        branch.SetParent(dialog);

        // Assert
        Assert.True(dialogAfterMove);
        Assert.False(parentAfterMove);
        Assert.False(dialog.IsValid.CurrentValue);
        Assert.True(parent.Validation.IsValid.CurrentValue);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void SetParent_InvalidBranch_TransfersCurrentErrorsAcrossReattachments(bool nested)
    {
        // Arrange
        using var first = new TestDialogViewModel();
        using var second = new TestDialogViewModel();
        using var group = new TestChildViewModel();
        using var leaf = new LeafViewModel();
        ViewModel branch = nested ? group : leaf;
        if (nested)
        {
            leaf.SetParent(group);
        }
        leaf.Value.Value = string.Empty;

        // Act
        branch.SetParent(first);
        var firstAfterAttach = first.IsValid.CurrentValue;
        branch.SetParent(second);
        var firstAfterMove = first.IsValid.CurrentValue;
        var secondAfterMove = second.IsValid.CurrentValue;
        branch.SetParent(null);
        var secondAfterDetach = second.IsValid.CurrentValue;
        branch.SetParent(first);
        var firstAfterReattach = first.IsValid.CurrentValue;
        branch.SetParent(null);
        leaf.Value.Value = "fixed";
        branch.SetParent(first);
        var firstAfterDetachedCorrection = first.IsValid.CurrentValue;
        leaf.Value.Value = string.Empty;

        // Assert
        Assert.False(firstAfterAttach);
        Assert.True(firstAfterMove);
        Assert.False(secondAfterMove);
        Assert.True(secondAfterDetach);
        Assert.False(firstAfterReattach);
        Assert.True(firstAfterDetachedCorrection);
        Assert.False(first.IsValid.CurrentValue);
        Assert.True(second.IsValid.CurrentValue);
    }

    [Fact]
    public void SetParent_SameDialog_DoesNotTemporarilyEnableConfirmation()
    {
        // Arrange
        using var dialog = new TestDialogViewModel();
        using var group = new TestChildViewModel();
        using var leaf = new LeafViewModel();
        group.SetParent(dialog);
        leaf.SetParent(dialog);
        leaf.Value.Value = string.Empty;
        var states = new List<bool>();
        using var subscription = dialog.IsValid.Subscribe(states.Add);

        // Act
        leaf.SetParent(group);
        leaf.SetParent(group);
        leaf.SetParent(dialog);
        leaf.Value.Value = "fixed";

        // Assert
        Assert.Equal([false, true], states);
    }

    [Fact]
    public void SetParent_DisposedNestedDialog_TransfersChildErrorToOuterDialog()
    {
        // Arrange
        using var outer = new TestDialogViewModel();
        using var inner = new TestDialogViewModel();
        using var leaf = new LeafViewModel();
        inner.SetParent(outer);
        leaf.SetParent(inner);
        leaf.Value.Value = string.Empty;
        var innerBeforeDisposal = inner.IsValid.CurrentValue;
        var outerBeforeDisposal = outer.IsValid.CurrentValue;

        // Act
        inner.Dispose();
        leaf.SetParent(outer);
        var outerAfterMove = outer.IsValid.CurrentValue;
        leaf.Dispose();

        // Assert
        Assert.False(innerBeforeDisposal);
        Assert.True(outerBeforeDisposal);
        Assert.False(outerAfterMove);
        Assert.True(outer.IsValid.CurrentValue);
    }

    [Fact]
    public void SetParent_GroupWithTwoErrors_KeepsNewDialogInvalidUntilBothClear()
    {
        // Arrange
        using var first = new TestDialogViewModel();
        using var second = new TestDialogViewModel();
        using var group = new TestChildViewModel();
        using var left = new LeafViewModel();
        using var right = new LeafViewModel();
        group.SetParent(first);
        left.SetParent(group);
        right.SetParent(group);
        left.Value.Value = string.Empty;
        right.Value.Value = string.Empty;

        // Act
        group.SetParent(second);
        var firstAfterMove = first.IsValid.CurrentValue;
        var secondAfterMove = second.IsValid.CurrentValue;
        left.SetParent(null);
        var secondAfterLeftRemoval = second.IsValid.CurrentValue;
        right.Value.Value = "fixed";
        var secondAfterRightCorrection = second.IsValid.CurrentValue;
        left.Value.Value = "fixed";
        left.Value.Value = string.Empty;
        var secondWhileLeftDetached = second.IsValid.CurrentValue;
        left.SetParent(group);

        // Assert
        Assert.True(firstAfterMove);
        Assert.False(secondAfterMove);
        Assert.False(secondAfterLeftRemoval);
        Assert.True(secondAfterRightCorrection);
        Assert.True(secondWhileLeftDetached);
        Assert.False(second.IsValid.CurrentValue);
    }

    [Theory]
    [InlineData(false, false)]
    [InlineData(false, true)]
    [InlineData(true, false)]
    [InlineData(true, true)]
    public void IsValid_BranchRemovedWithInvalidSibling_RemainsFalseUntilSiblingIsCorrected(
        bool nested,
        bool dispose
    )
    {
        // Arrange
        using var dialog = new TestDialogViewModel();
        using var group = new TestChildViewModel();
        using var leaf = new LeafViewModel();
        using var sibling = new LeafViewModel();
        group.SetParent(dialog);
        leaf.SetParent(nested ? group : dialog);
        sibling.SetParent(dialog);
        leaf.Value.Value = string.Empty;
        sibling.Value.Value = string.Empty;
        ViewModel branch = nested ? group : leaf;

        // Act
        if (dispose)
        {
            branch.Dispose();
        }
        else
        {
            branch.SetParent(null);
        }

        var validWithSiblingError = dialog.IsValid.CurrentValue;
        sibling.Value.Value = "fixed";

        // Assert
        Assert.False(validWithSiblingError);
        Assert.True(dialog.IsValid.CurrentValue);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Dispose_InvalidPropertyOrRegistration_RemovesErrorImmediately(bool disposeProperty)
    {
        // Arrange
        using var dialog = new TestDialogViewModel();
        using var child = new TestChildViewModel();
        child.SetParent(dialog);
        using var value = new BindableReactiveProperty<string>(string.Empty);
        using var validation = value.EnableValidationRoutable(
            _ => ValidationResult.FailAsNullOrWhiteSpace,
            child,
            isForceValidation: true
        );
        var validBeforeDisposal = dialog.IsValid.CurrentValue;

        // Act
        if (disposeProperty)
        {
            value.Dispose();
        }
        else
        {
            validation.Dispose();
        }

        // Assert
        Assert.False(validBeforeDisposal);
        Assert.True(dialog.IsValid.CurrentValue);
    }

    [Fact]
    public void Dispose_IntermediateNode_ReleasesDialogAndAllowsReusingDescendant()
    {
        // Arrange
        using var first = new TestDialogViewModel();
        using var second = new TestDialogViewModel();
        using var group = new TestChildViewModel();
        using var leaf = new LeafViewModel();
        group.SetParent(first);
        leaf.SetParent(group);
        leaf.Value.Value = string.Empty;

        // Act
        group.Dispose();
        var firstAfterDisposal = first.IsValid.CurrentValue;
        leaf.SetParent(second);
        var secondAfterMove = second.IsValid.CurrentValue;
        leaf.SetParent(null);

        // Assert
        Assert.True(firstAfterDisposal);
        Assert.False(secondAfterMove);
        Assert.True(second.IsValid.CurrentValue);
    }

    private static ValidationResult Validate(string value) =>
        string.IsNullOrWhiteSpace(value)
            ? ValidationResult.FailAsNullOrWhiteSpace
            : ValidationResult.Success;

    private sealed class TestDialogViewModel : DialogViewModelBase
    {
        public TestDialogViewModel()
            : base("test-dialog") { }
    }

    private sealed class TestChildViewModel : ViewModel
    {
        public TestChildViewModel()
            : base("test-child") { }
    }

    private sealed class LeafViewModel : ViewModel
    {
        private readonly IDisposable _validation;

        public LeafViewModel()
            : base("test-leaf")
        {
            Value = new BindableReactiveProperty<string>("initial");
            _validation = Value.EnableValidationRoutable(Validate, this);
        }

        public BindableReactiveProperty<string> Value { get; }

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                _validation.Dispose();
                Value.Dispose();
            }

            base.Dispose(disposing);
        }
    }

    private sealed class SelfValidatingDialogViewModel : DialogViewModelBase
    {
        private readonly IDisposable _validation;

        public SelfValidatingDialogViewModel()
            : base("test-self-dialog")
        {
            Name = new BindableReactiveProperty<string>("initial");
            _validation = Name.EnableValidationRoutable(Validate, this);
        }

        public BindableReactiveProperty<string> Name { get; }

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                _validation.Dispose();
                Name.Dispose();
            }

            base.Dispose(disposing);
        }
    }

    private sealed class TwoFieldDialogViewModel : DialogViewModelBase
    {
        private readonly IDisposable _nameValidation;
        private readonly IDisposable _codeValidation;

        public TwoFieldDialogViewModel()
            : base("test-two-field-dialog")
        {
            Name = new BindableReactiveProperty<string>(string.Empty);
            Code = new BindableReactiveProperty<string>(string.Empty);
            _nameValidation = Name.EnableValidationRoutable(
                Validate,
                this,
                isForceValidation: true
            );
            _codeValidation = Code.EnableValidationRoutable(
                Validate,
                this,
                isForceValidation: true
            );
        }

        public BindableReactiveProperty<string> Name { get; }

        public BindableReactiveProperty<string> Code { get; }

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                _nameValidation.Dispose();
                _codeValidation.Dispose();
                Name.Dispose();
                Code.Dispose();
            }

            base.Dispose(disposing);
        }
    }
}
