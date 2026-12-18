namespace Asv.Avalonia;

/// <summary>Specifies how a user can enter a date.</summary>
public enum DateInputMode
{
    /// <summary>Accept text and offer a popup picker.</summary>
    TextAndPicker,

    /// <summary>Accept text without creating a popup.</summary>
    TextOnly,

    /// <summary>Open the picker from a read-only field.</summary>
    PickerOnly,
}
