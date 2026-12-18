namespace Asv.Avalonia;

/// <summary>Identifies the single numeric component edited by a <see cref="DatePartPicker"/>.</summary>
public enum DatePart
{
    /// <summary>A day number from 1 to 31, independent of any month.</summary>
    Day,

    /// <summary>A localized month represented by a number from 1 to 12.</summary>
    Month,

    /// <summary>A standalone year number.</summary>
    Year,
}
