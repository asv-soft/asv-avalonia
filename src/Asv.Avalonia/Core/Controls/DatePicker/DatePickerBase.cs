using System.Globalization;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Metadata;
using Avalonia.Controls.Primitives;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.VisualTree;

namespace Asv.Avalonia;

/// <summary>Provides the text field and editing behavior shared by date pickers.</summary>
[TemplatePart("PART_Popup", typeof(Popup))]
[TemplatePart("PART_OpenButton", typeof(Button))]
[TemplatePart("PART_TextBox", typeof(TextBox))]
public abstract class DatePickerBase : TemplatedControl
{
    private Popup? _popup;
    private Button? _opener;
    private TextBox? _input;
    private bool _updatingText;
    private bool _invalidInput;

    private bool HasInputError => _input is not null && DataValidationErrors.GetHasErrors(_input);

    public static readonly StyledProperty<DateInputMode> InputModeProperty =
        AvaloniaProperty.Register<DatePickerBase, DateInputMode>(nameof(InputMode));

    /// <summary>Allows typing, popup selection, or both (the default).</summary>
    public DateInputMode InputMode
    {
        get => GetValue(InputModeProperty);
        set => SetValue(InputModeProperty, value);
    }

    public static readonly DirectProperty<DatePickerBase, CultureInfo?> CultureProperty =
        AvaloniaProperty.RegisterDirect<DatePickerBase, CultureInfo?>(
            nameof(Culture),
            picker => picker.Culture,
            (picker, value) => picker.Culture = value
        );

    public static readonly StyledProperty<string?> DisplayFormatProperty =
        AvaloniaProperty.Register<DatePickerBase, string?>(nameof(DisplayFormat));

    public static readonly StyledProperty<string?> EditFormatProperty = AvaloniaProperty.Register<
        DatePickerBase,
        string?
    >(nameof(EditFormat));

    /// <summary>Overrides the current culture for both formatting and parsing.</summary>
    /// <remarks>Replace the instance to refresh formats that <see cref="CultureInfo.Equals(object)"/> ignores.</remarks>
    public CultureInfo? Culture
    {
        get;
        set
        {
            if (ReferenceEquals(field, value))
            {
                return;
            }

            var previous = field;
            field = value;
            RaisePropertyChanged(CultureProperty, previous, value);
        }
    }

    /// <summary>The .NET date format to display. By default the editable parts determine the format.</summary>
    public string? DisplayFormat
    {
        get => GetValue(DisplayFormatProperty);
        set => SetValue(DisplayFormatProperty, value);
    }

    /// <summary>
    /// The format used while editing. Falls back to <see cref="DisplayFormat"/>.
    /// The input format must include all editable components.
    /// </summary>
    public string? EditFormat
    {
        get => GetValue(EditFormatProperty);
        set => SetValue(EditFormatProperty, value);
    }

    public static readonly StyledProperty<bool> IsClearableProperty = AvaloniaProperty.Register<
        DatePickerBase,
        bool
    >(nameof(IsClearable), true);

    /// <summary>Allows the user to clear the value with the button or by deleting the text.</summary>
    public bool IsClearable
    {
        get => GetValue(IsClearableProperty);
        set => SetValue(IsClearableProperty, value);
    }

    /// <summary>Clears the value when clearing is enabled.</summary>
    public void Clear()
    {
        if (IsClearable)
        {
            ClearValue();
            RefreshText();
        }
    }

    /// <summary>Formats the committed value, returning null for an empty field.</summary>
    protected abstract string? FormatValue(bool editing);

    /// <summary>Explains invalid input in the current editing context.</summary>
    protected abstract string GetInputError();

    /// <summary>Applies nonempty input only if it represents a valid value.</summary>
    protected abstract bool TryApplyText(string text);

    /// <summary>Clears the typed value while retaining its binding.</summary>
    protected abstract void ClearValue();

    /// <summary>Updates a resting field without replacing an edit or dismissing a validation error.</summary>
    private protected void RefreshDisplayText()
    {
        if (
            _input is not null
            && (!_input.IsFocused || InputMode == DateInputMode.PickerOnly)
            && !HasInputError
        )
        {
            RefreshText();
        }
    }

    /// <summary>Displays the current value without parsing the formatted text as user input.</summary>
    protected void RefreshText()
    {
        if (_input is null || _updatingText)
        {
            return;
        }

        _updatingText = true;
        try
        {
            _invalidInput = false;
            DataValidationErrors.ClearErrors(_input);
            _input.Text = FormatValue(_input.IsFocused && InputMode != DateInputMode.PickerOnly);
        }
        finally
        {
            _updatingText = false;
        }
    }

    protected override void OnPropertyChanged(AvaloniaPropertyChangedEventArgs change)
    {
        base.OnPropertyChanged(change);
        if (change.Property == DataContextProperty || change.Property == InputModeProperty)
        {
            _popup?.Close();
            RefreshText();
        }
        else if (
            change.Property == CultureProperty
            || change.Property == DisplayFormatProperty
            || change.Property == EditFormatProperty
        )
        {
            RefreshText();
        }
    }

    protected override void OnGotFocus(FocusChangedEventArgs e)
    {
        base.OnGotFocus(e);
        if (_input is not null && e.Source == _input && !HasInputError)
        {
            RefreshText();
        }
    }

    protected override void OnApplyTemplate(TemplateAppliedEventArgs e)
    {
        if (_opener is not null)
        {
            _opener.Click -= OpenPicker;
        }

        _popup?.Close();
        _input?.RemoveHandler(PointerReleasedEvent, OnInputReleased);
        if (_input is not null)
        {
            _input.TextChanging -= OnTextChanging;
        }
        base.OnApplyTemplate(e);
        _input = e.NameScope.Get<TextBox>("PART_TextBox");
        _input.TextChanging += OnTextChanging;
        _input.AddHandler(PointerReleasedEvent, OnInputReleased, handledEventsToo: true);
        _popup = e.NameScope.Find<Popup>("PART_Popup");
        _opener = e.NameScope.Find<Button>("PART_OpenButton");
        if (_opener is not null)
        {
            _opener.Click += OpenPicker;
        }

        RefreshText();
    }

    protected override void OnDetachedFromVisualTree(VisualTreeAttachmentEventArgs e)
    {
        _popup?.Close();
        base.OnDetachedFromVisualTree(e);
    }

    private void OnTextChanging(object? sender, TextChangingEventArgs e)
    {
        if (_updatingText || _input is null)
        {
            return;
        }

        // A synchronous Value update must not reformat a partially typed number.
        _updatingText = true;
        try
        {
            _invalidInput = !TryApplyInput(_input.Text ?? string.Empty);
            if (!_invalidInput)
            {
                DataValidationErrors.ClearErrors(_input);
            }
        }
        finally
        {
            _updatingText = false;
        }
    }

    private void OnInputReleased(object? sender, PointerReleasedEventArgs e)
    {
        if (
            InputMode == DateInputMode.PickerOnly
            && e.InitialPressMouseButton == MouseButton.Left
            && e.Source is Visual source
            && source.FindAncestorOfType<Button>(includeSelf: true) is null
        )
        {
            OpenPicker();
        }
    }

    private void OpenPicker(object? sender, RoutedEventArgs e) => OpenPicker();

    private void OpenPicker()
    {
        if (_popup is not { IsOpen: false } popup || InputMode == DateInputMode.TextOnly)
        {
            return;
        }

        RefreshText();
        popup.Open();
        OnPickerOpened();
    }

    /// <summary>Moves keyboard focus to the initial selection in the popup.</summary>
    protected abstract void OnPickerOpened();

    /// <summary>Returns keyboard focus to the field after selection or cancellation.</summary>
    protected void ClosePicker()
    {
        _popup?.Close();
        _input?.Focus();
    }

    protected override void OnKeyDown(KeyEventArgs e)
    {
        base.OnKeyDown(e);
        if (_popup is { IsOpen: true })
        {
            if (e.Key == Key.Escape)
            {
                ClosePicker();
                e.Handled = true;
            }
            return;
        }

        if (e.Source != _input || e.Handled)
        {
            return;
        }

        if (
            InputMode != DateInputMode.TextOnly
            && (
                (e.Key == Key.Down && e.KeyModifiers is KeyModifiers.Alt or KeyModifiers.Control)
                || (InputMode == DateInputMode.PickerOnly && e.Key == Key.Enter)
            )
        )
        {
            OpenPicker();
            e.Handled = true;
        }
        else if (e.Key == Key.Enter)
        {
            FinishInput();
            e.Handled = true;
        }
        else if (e.Key == Key.Escape)
        {
            RefreshText();
            e.Handled = true;
        }
    }

    /// <summary>Open on release so the newly focused button cannot consume the same Space key.</summary>
    protected override void OnKeyUp(KeyEventArgs e)
    {
        base.OnKeyUp(e);
        if (e.Source == _input && InputMode == DateInputMode.PickerOnly && e.Key == Key.Space)
        {
            OpenPicker();
            e.Handled = true;
        }
    }

    protected override void OnLostFocus(FocusChangedEventArgs e)
    {
        base.OnLostFocus(e);
        if (e.Source == _input)
        {
            FinishInput();
        }
    }

    /// <summary>Reports invalid typing or a selection outside the typed value's range.</summary>
    protected void ShowInputError()
    {
        if (_input is not null)
        {
            DataValidationErrors.SetErrors(_input, [GetInputError()]);
        }
    }

    private void FinishInput()
    {
        if (_invalidInput)
        {
            ShowInputError();
            return;
        }

        RefreshText();
    }

    private bool TryApplyInput(string text)
    {
        if (!string.IsNullOrWhiteSpace(text))
        {
            return TryApplyText(text);
        }
        if (!IsClearable)
        {
            return false;
        }

        ClearValue();
        return true;
    }
}
