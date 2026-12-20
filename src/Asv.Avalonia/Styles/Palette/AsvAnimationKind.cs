namespace Asv.Avalonia;

/// <summary>
/// Visual animation kinds for UI elements applied via <see cref="AsvPalette.AnimationProperty"/>.
/// CSS class name = enum member name in lowercase (e.g. BlinkOnce -> "blinkonce").
/// </summary>
public enum AsvAnimationKind
{
    None = 0,
    Blink,
    BlinkOnce,
    Fadein,
    FadeinBlink,
    Fadeout,
}
