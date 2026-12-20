namespace Asv.Avalonia;

/// <summary>
/// Semantic and categorical palette colors for UI elements applied via <see cref="AsvPalette.ColorProperty"/>.
/// CSS class name = enum member name in lowercase (e.g. Info7 -> "info7").
/// </summary>
public enum AsvColorKind
{
    None = 0,

    // === Status ===
    Unknown,
    Error,
    Warning,
    Success,

    // === Info palette (Info1–Info20) ===
    Info1,
    Info2,
    Info3,
    Info4,
    Info5,
    Info6,
    Info7,
    Info8,
    Info9,
    Info10,
    Info11,
    Info12,
    Info13,
    Info14,
    Info15,
    Info16,
    Info17,
    Info18,
    Info19,
    Info20,
}
