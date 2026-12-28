using Asv.Common;
using R3;
using Xunit;

namespace Asv.Avalonia.Test;

public sealed class EnableValidationRoutableTest
{
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void EnableValidationRoutable_InitialValue_RespectsForceFlag(bool force)
    {
        // Arrange
        using var owner = new TestOwner();
        using var value = new BindableReactiveProperty<string>(string.Empty);
        var validated = new List<string>();

        // Act
        using var registration = value.EnableValidationRoutable(
            text =>
            {
                validated.Add(text);
                return string.IsNullOrEmpty(text)
                    ? ValidationResult.FailAsNullOrWhiteSpace
                    : ValidationResult.Success;
            },
            owner,
            isForceValidation: force
        );
        var initialErrors = value.HasErrors;
        var initiallyValid = owner.Validation.IsValid.CurrentValue;
        value.Value = "fixed";
        var validAfterCorrection = owner.Validation.IsValid.CurrentValue;
        value.Value = string.Empty;
        var validAfterError = owner.Validation.IsValid.CurrentValue;

        // Assert
        Assert.Equal(force, initialErrors);
        Assert.Equal(!force, initiallyValid);
        Assert.True(validAfterCorrection);
        Assert.False(validAfterError);
        string[] expected = force ? [string.Empty, "fixed", string.Empty] : ["fixed", string.Empty];
        Assert.Equal(expected, validated);
    }

    [Fact]
    public void EnableValidationRoutable_BooleanProperty_TracksErrorsIndependentlyOfValue()
    {
        // Arrange
        using var owner = new TestOwner();
        using var value = new BindableReactiveProperty<bool>(false);
        var states = new List<bool>();
        using var subscription = owner.Validation.IsValid.Subscribe(states.Add);

        // Act
        using var registration = value.EnableValidationRoutable(
            enabled => enabled ? ValidationResult.FailAsUnknown : ValidationResult.Success,
            owner,
            isForceValidation: true
        );
        var initiallyValid = owner.Validation.IsValid.CurrentValue;
        value.Value = true;
        var validAfterChange = owner.Validation.IsValid.CurrentValue;
        value.Dispose();

        // Assert
        Assert.True(initiallyValid);
        Assert.False(validAfterChange);
        Assert.Equal([true, false, true], states);
    }

    [Fact]
    public void EnableValidationRoutable_DefaultOptions_WaitsForFirstChange()
    {
        // Arrange
        using var owner = new TestOwner();
        using var value = new BindableReactiveProperty<string>(string.Empty);

        // Act
        using var registration = value.EnableValidationRoutable(
            _ => ValidationResult.FailAsUnknown,
            owner
        );

        var initialErrors = value.HasErrors;
        var initiallyValid = owner.Validation.IsValid.CurrentValue;
        value.Value = "changed";

        // Assert
        Assert.False(initialErrors);
        Assert.True(initiallyValid);
        Assert.True(value.HasErrors);
        Assert.False(owner.Validation.IsValid.CurrentValue);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void EnableValidationRoutable_NewOwner_RechecksPreviousErrorOnlyWhenForced(bool force)
    {
        // Arrange
        using var first = new TestOwner();
        using var second = new TestOwner();
        using var value = new BindableReactiveProperty<string>("initial");
        var validated = new List<string>();
        var original = value.EnableValidationRoutable(
            _ => ValidationResult.FailAsUnknown,
            first,
            isForceValidation: true
        );
        var firstStates = new List<bool>();
        var secondStates = new List<bool>();
        using var firstSubscription = first.Validation.IsValid.Subscribe(firstStates.Add);
        using var secondSubscription = second.Validation.IsValid.Subscribe(secondStates.Add);

        // Act
        original.Dispose();
        using var replacement = value.EnableValidationRoutable(
            text =>
            {
                validated.Add(text);
                return text.Length == 0
                    ? ValidationResult.FailAsNullOrWhiteSpace
                    : ValidationResult.Success;
            },
            second,
            isForceValidation: force
        );
        var hasErrorsAfterRegistration = value.HasErrors;
        var statesAfterRegistration = secondStates.ToArray();
        value.Value = "valid";
        value.Value = string.Empty;

        // Assert
        Assert.Equal(!force, hasErrorsAfterRegistration);
        string[] expected = force ? ["initial", "valid", string.Empty] : ["valid", string.Empty];
        Assert.Equal(expected, validated);
        Assert.Equal([false, true], firstStates);
        bool[] expectedStates = force ? [true, false, true] : [true, false];
        Assert.Equal(expectedStates, statesAfterRegistration);
        Assert.Equal([true, false, true, false], secondStates);
        Assert.True(value.HasErrors);
    }

    [Fact]
    public void EnableValidationRoutable_SameOwner_ReplacesPreviousRegistration()
    {
        // Arrange
        using var owner = new TestOwner();
        using var value = new BindableReactiveProperty<string>(string.Empty);
        using var original = value.EnableValidationRoutable(_ => ValidationResult.Success, owner);
        var states = new List<bool>();
        using var subscription = owner.Validation.IsValid.Subscribe(states.Add);

        // Act
        var replacement = value.EnableValidationRoutable(
            _ => ValidationResult.FailAsUnknown,
            owner,
            isForceValidation: true
        );
        replacement.Dispose();

        // Assert
        Assert.True(value.HasErrors);
        Assert.Equal([true, false, true], states);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Dispose_SupersededRegistration_LeavesNewValidatorUntouched(bool force)
    {
        // Arrange
        using var first = new TestOwner();
        using var second = new TestOwner();
        using var value = new BindableReactiveProperty<string>("initial");
        var original = value.EnableValidationRoutable(
            _ => ValidationResult.FailAsUnknown,
            first,
            isForceValidation: true
        );
        var validated = new List<string>();
        using var replacement = value.EnableValidationRoutable(
            text =>
            {
                validated.Add(text);
                return text == "initial"
                    ? ValidationResult.FailAsUnknown
                    : ValidationResult.Success;
            },
            second,
            isForceValidation: force
        );

        // Act
        original.Dispose();
        var hasErrors = value.HasErrors;
        var secondValid = second.Validation.IsValid.CurrentValue;
        value.Value = "fixed";

        // Assert
        Assert.True(hasErrors);
        Assert.False(secondValid);
        Assert.True(first.Validation.IsValid.CurrentValue);
        Assert.True(second.Validation.IsValid.CurrentValue);
        Assert.Equal(force ? new[] { "initial", "fixed" } : ["fixed"], validated);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Dispose_NativeValidatorInstalled_DoesNotRunNativeValidator(bool force)
    {
        // Arrange
        using var owner = new TestOwner();
        using var value = new BindableReactiveProperty<string>("initial");
        var original = value.EnableValidationRoutable(
            _ => ValidationResult.FailAsUnknown,
            owner,
            isForceValidation: true
        );
        var calls = 0;
        value.EnableValidation(_ =>
        {
            calls++;
            return new Exception("Invalid");
        });
        if (force)
        {
            value.ForceValidate();
        }

        // Act
        original.Dispose();

        // Assert
        Assert.Equal(force ? 1 : 0, calls);
        Assert.True(value.HasErrors);
        Assert.True(owner.Validation.IsValid.CurrentValue);
    }

    private sealed class TestOwner() : ViewModel("test-owner");
}
