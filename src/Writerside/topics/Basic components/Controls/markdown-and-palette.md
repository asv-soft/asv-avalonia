# Markdown and Palette

<img src="guide-markdown.png" dark-src="guide-markdown.png" alt="Native MarkdownViewer in the running gallery" thumbnail="true"/>

Open Home → Controls gallery → Markdown to inspect the supported syntax and rendered examples. This is native Avalonia content, rather than an HTML page.

`MarkdownViewer` renders short application documentation as native Avalonia controls. It is useful
for property descriptions, status explanations, exception details, and tooltips. It implements a small
syntax deliberately; it is not an HTML browser or a general Markdown engine.

## Show a native document

The control can be constructed directly, without a view-model registration:

```c#
using Asv.Avalonia;

var viewer = new MarkdownViewer
{
    MaxWidth = 480,
    BlockSpacing = 8,
    ListItemSpacing = 4,
    ListIndent = 16,
    IconSize = 16,
    Text = """
        # Receiver status

        [icon=CheckCircle;color=Success;] **Ready to connect**

        - Select a receiver.
        - Verify the connection settings.

        [color=Warning;]Changing settings may interrupt the connection.[/color]
        """
};
```

Assign `viewer` to a host's `Content`, or declare the control in AXAML. With
`xmlns:asv="clr-namespace:Asv.Avalonia;assembly=Asv.Avalonia"` and a view model exposing `Description`:

```xml
<asv:MarkdownViewer Text="{Binding Description}"
                    MaxWidth="480"
                    BlockSpacing="8"
                    TextWrapping="Wrap" />
```

Changing `Text`, wrapping, spacing, indentation, or icon size rebuilds the native document. Use it
for bounded text rather than continuously replacing a large document on every telemetry update.
The normal application theme must be loaded for heading classes and palette brushes to match the UI.

## Supported syntax

| Syntax | Result |
|--------|--------|
| `# Title`, `## Section`, `### Subsection` | Headings using the `h1`, `h2`, and `h3` classes. |
| A blank line | Separates blocks. |
| `- item` or `* item` | An unordered list item. |
| `1. item` | An ordered item; the supplied numeric marker is retained. |
| `**important**` | Bold inline text. |
| `[icon=CheckCircle;]` | A Material icon named by `MaterialIconKind`. |
| `[icon=CheckCircle;color=Success;animation=Blink;]` | A Material icon with palette color and optional animation. |
| `[color=Warning;]text[/color]` | Text colored through a palette foreground brush. |

Adjacent ordinary lines form one paragraph with spaces between them. Lists are flat: indentation
does not create nested lists. Headings require whitespace after their hash prefix and support only
levels one through three.

Do not author tables, hyperlinks, images, code fences, raw HTML, single-asterisk emphasis, or nested
lists expecting their usual Markdown behavior. This subset has no hyperlink navigation or image
loading. If an explanation requires those features, use an appropriate document or browser surface.

Token attributes are semicolon-separated `key=value` pairs. Names are case-insensitive. Use the
actual Material icon enum name, `AsvColorKind` names for `color=`, and `AsvAnimationKind` names
for `animation=`. Malformed or unrecognized tokens can remain literal text; validate authored
content in the running control.

## Escaping literal syntax

A backslash escapes brackets, asterisks, and backslashes. These examples are the actual text supplied
to the viewer; in an ordinary C# string, escape the backslash again or use a raw string literal.

```text
\[icon=CheckCircle;color=Success;]
\[color=Success;]literal token\[/color]
\**not bold\**
```

Avoid nested color spans: the parser finds the next closing color token and does not implement a
nested tag stack. Bold text can contain icons and a color span, but complex markup should be split
into simple, readable phrases.

## Markdown tooltips

Use `MarkdownToolTipConverter` when a normal tooltip binding should display the same native subset.
The single-value form uses the bound value as description and an optional converter parameter as
header:

```xml
<TextBlock Text="Connection">
    <ToolTip.Tip>
        <Binding Path="Description"
                 Converter="{x:Static asv:MarkdownToolTipConverter.Instance}"
                 ConverterParameter="Connection" />
    </ToolTip.Tip>
</TextBlock>
```

For independently bound header and description values:

```xml
<TextBlock Text="{Binding Header}">
    <ToolTip.Tip>
        <MultiBinding Converter="{x:Static asv:MarkdownToolTipConverter.Instance}">
            <Binding Path="Header" />
            <Binding Path="Description" />
        </MultiBinding>
    </ToolTip.Tip>
</TextBlock>
```

An empty or whitespace description returns no tooltip, even when a header is present. The converter
creates a `MarkdownViewer` with a default maximum width of 360, 14-pixel icons, and a level-three
heading. Its `HeaderLevel` is clamped to 1–3. For different defaults, declare a separate converter
instance in local resources instead of mutating the shared static `Instance`. Conversion is one-way.

## Palette colors, animations, and sizes

Colors, animations, and sizes are separate enums:

- `AsvColorKind` selects a single semantic status (`Unknown`, `Error`, `Warning`, `Success`) or
  informational color (`Info1` through `Info20`).
- `AsvAnimationKind` selects a single animation (`Blink`, `BlinkOnce`, `Fadein`, `FadeinBlink`,
  `Fadeout`).
- `AsvSizeKind` selects a single size (`Smallest`, `Small`, `Medium`, `Big`).

For a styled Avalonia element, `AsvPalette.Color`, `AsvPalette.Animation`, and `AsvPalette.Size`
synchronize the selected enum value to its lowercase CSS class (for example, `AsvColorKind.Error`
adds `error`, `AsvAnimationKind.Blink` adds `blink`, `AsvSizeKind.Small` adds `small`):

```c#
using Asv.Avalonia;
using Material.Icons;
using Material.Icons.Avalonia;

var indicator = new MaterialIcon { Kind = MaterialIconKind.AlertCircle };
AsvPalette.SetColor(indicator, AsvColorKind.Error);
AsvPalette.SetAnimation(indicator, AsvAnimationKind.Blink);
AsvPalette.SetSize(indicator, AsvSizeKind.Small);
```

Each attached property manages at most one class: changing the value replaces the previous class,
and setting `None` (or an undefined value) removes it. The loaded control styles determine how those
classes look and animate for each control.

Markdown icon tokens apply `AsvPalette.Color` and `AsvPalette.Animation` to the embedded
`MaterialIcon`. Color spans (`[color=Warning;]text[/color]`) resolve the corresponding
`AsvForeground...Brush` for a single `AsvColorKind` and do not animate text. Use an icon or a
separately styled control when animation is required.

## Use descriptions consistently

[Property Editor](property-editor.md) descriptions and [dashboard tiles](dashboard-workspace.md)
can reuse these tokens. Store application text in localization resources when the surrounding
feature is localized, preserving token and enum identifiers. Keep a textual status alongside color
so the explanation remains understandable without relying on hue alone.

The running example's **Controls Gallery → Markdown** shows the supported blocks, token syntax,
and tooltips. `MarkdownViewerTest`, `MarkdownToolTipConverterTest`, and `AsvPaletteTest` contain
executable examples of supported formatting, palette behavior, and fallback handling.
