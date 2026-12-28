using Asv.Common;
using Asv.Modeling;
using R3;

namespace Asv.Avalonia;

/// <summary>
/// Connects R3 property validation to the owning view model.
/// </summary>
public static class BindableReactivePropertyMixin
{
    /// <summary>
    /// Registers a validation rule for the property in the owner's validation group.
    /// </summary>
    /// <remarks>
    /// Registering the same property again replaces its rules in this group.
    /// The owner observes existing errors before any forced validation runs.
    /// A new owner can therefore become invalid and then valid during this call.
    /// Without forced validation, existing errors remain until the next check.
    /// If the rule throws, the property reports a validation error.
    /// </remarks>
    /// <typeparam name="T">The property's value type.</typeparam>
    /// <param name="prop">The property to validate.</param>
    /// <param name="validationFunc">The function that validates each value.</param>
    /// <param name="source">The view model that tracks the property's errors.</param>
    /// <param name="isForceValidation">Whether to validate the current value immediately.</param>
    /// <returns>
    /// A registration that releases its rules on disposal. Existing property errors
    /// remain until the next validation.
    /// </returns>
    public static IDisposable EnableValidationRoutable<T>(
        this BindableReactiveProperty<T> prop,
        Func<T, ValidationResult> validationFunc,
        IViewModel source,
        bool isForceValidation = false
    )
    {
        var registration = source.Validation.RegisterFor(prop).AddRule(validationFunc);
        return isForceValidation ? registration.ForceValidate() : registration;
    }
}
