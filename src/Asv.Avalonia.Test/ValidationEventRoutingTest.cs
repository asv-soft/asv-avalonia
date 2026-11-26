using Asv.Common;
using R3;
using Xunit;

namespace Asv.Avalonia.Test;

public sealed class ValidationEventRoutingTest
{
    [Fact]
    public void ValidationEvent_EightNestedSources_DialogRemainsInvalidUntilAllAreCorrected()
    {
        // Arrange
        using var dialog = new TestDialogViewModel();
        using var lifetime = new CompositeDisposable();
        var elements = new List<LeafViewModel>();
        var raised = new List<ValidationEvent>();
        var invalidStates = new List<bool>();
        var correctedStates = new List<bool>();
        var expectedInvalidStates = new[]
        {
            false,
            false,
            false,
            false,
            false,
            false,
            false,
            false,
        };
        var expectedCorrectedStates = new[]
        {
            false,
            false,
            false,
            false,
            false,
            false,
            false,
            true,
        };
        IViewModel parent = dialog;
        for (var depth = 1; depth <= 8; depth++)
        {
            var element = new LeafViewModel().DisposeItWith(lifetime);
            element.SetParent(parent);
            element
                .Events.Catch<ValidationEvent>(e =>
                {
                    if (ReferenceEquals(e.ValidatedObject, element.Value))
                    {
                        raised.Add(e);
                    }
                })
                .DisposeItWith(lifetime);
            elements.Add(element);
            parent = element;
        }

        var expectedSources = elements
            .Concat(elements.AsEnumerable().Reverse())
            .Select(element => element.Value)
            .ToArray();

        // Act
        var initiallyValid = dialog.IsValid.Value;
        foreach (var element in elements)
        {
            element.Value.Value = string.Empty;
            invalidStates.Add(dialog.IsValid.Value);
        }

        for (var index = elements.Count - 1; index >= 0; index--)
        {
            elements[index].Value.Value = "corrected";
            correctedStates.Add(dialog.IsValid.Value);
        }

        // Assert
        Assert.True(initiallyValid);
        Assert.Equal(expectedInvalidStates, invalidStates);
        Assert.Equal(expectedCorrectedStates, correctedStates);
        Assert.Equal(expectedSources, raised.Select(e => e.ValidatedObject));
        Assert.All(raised, e => Assert.True(e.IsHandled));
    }

    [Fact]
    public void ValidationEvent_GrandchildError_UpdatesContainingDialog()
    {
        // Arrange
        using var dialog = new TestDialogViewModel();
        using var intermediate = new TestChildViewModel();
        using var leaf = new LeafViewModel();
        intermediate.SetParent(dialog);
        leaf.SetParent(intermediate);

        ValidationEvent? raised = null;
        using var eventSubscription = leaf.Events.Catch<ValidationEvent>(e => raised = e);

        // Act
        leaf.Value.Value = string.Empty;

        // Assert
        Assert.NotNull(raised);
        Assert.True(leaf.Value.HasErrors);
        Assert.False(dialog.IsValid.Value);
        Assert.True(raised.IsHandled);
    }

    [Fact]
    public void ValidationEvent_DialogSourceError_UpdatesIsValid()
    {
        // Arrange
        using var dialog = new SelfValidatingDialogViewModel();

        // Act
        dialog.Name.Value = string.Empty;

        // Assert
        Assert.True(dialog.Name.HasErrors);
        Assert.False(dialog.IsValid.Value);
    }

    [Fact]
    public void ValidationEvent_ChildError_BubblesToDialog()
    {
        // Arrange
        using var dialog = new TestDialogViewModel();
        using var leaf = new LeafViewModel();
        leaf.SetParent(dialog);

        ValidationEvent? raised = null;
        using var eventSubscription = leaf.Events.Catch<ValidationEvent>(e => raised = e);

        // Act
        leaf.Value.Value = string.Empty;

        // Assert
        Assert.NotNull(raised);
        Assert.True(raised.IsHandled);
        Assert.True(leaf.Value.HasErrors);
        Assert.False(dialog.IsValid.Value);
    }

    [Fact]
    public void ValidationEvent_TwoErrors_CorrectingOneDoesNotEnableDialog()
    {
        // Arrange
        using var dialog = new TwoFieldDialogViewModel();
        bool[] expected = [false, false, true];
        List<bool> result = [];

        // Act
        result.Add(dialog.IsValid.Value);
        dialog.Name.Value = "ok";
        result.Add(dialog.IsValid.Value);
        dialog.Code.Value = "ok";
        result.Add(dialog.IsValid.Value);

        // Assert
        Assert.Equal(expected, result);
    }

    [Fact]
    public void ValidationEvent_Handled_DoesNotReachAncestor()
    {
        // Arrange
        using var ancestor = new RecordingViewModel();
        using var dialog = new TestDialogViewModel();
        using var leaf = new LeafViewModel();
        dialog.SetParent(ancestor);
        leaf.SetParent(dialog);

        ValidationEvent? raised = null;
        using var eventSubscription = leaf.Events.Catch<ValidationEvent>(e => raised = e);

        // Act
        leaf.Value.Value = string.Empty;

        // Assert
        Assert.NotNull(raised);
        Assert.True(raised.IsHandled);
        Assert.Empty(ancestor.Received);
    }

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

    private sealed class RecordingViewModel : ViewModel
    {
        private readonly IDisposable _subscription;

        public RecordingViewModel()
            : base("test-ancestor")
        {
            _subscription = Events.Catch<ValidationEvent>(e => Received.Add(e));
        }

        public List<ValidationEvent> Received { get; } = [];

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                _subscription.Dispose();
            }

            base.Dispose(disposing);
        }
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

        private static ValidationResult Validate(string value) =>
            string.IsNullOrWhiteSpace(value)
                ? ValidationResult.FailAsNullOrWhiteSpace
                : ValidationResult.Success;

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

        private static ValidationResult Validate(string value) =>
            string.IsNullOrWhiteSpace(value)
                ? ValidationResult.FailAsNullOrWhiteSpace
                : ValidationResult.Success;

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

        private static ValidationResult Validate(string value) =>
            string.IsNullOrWhiteSpace(value)
                ? ValidationResult.FailAsNullOrWhiteSpace
                : ValidationResult.Success;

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
