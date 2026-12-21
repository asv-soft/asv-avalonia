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
    private string? _committedText;

    /// <summary>Notifies a hosting editor when the input differs from the formatted value.</summary>
    internal event Action<bool>? PendingTextChanged;

    /// <summary>Applies queued model changes before resolving a user edit, even for an equal value.</summary>
    internal event Action? ResolvingDate;

    private protected void OnResolvingDate() => ResolvingDate?.Invoke();

    internal bool HasPendingText => _input is not null && _input.Text != _committedText;

    internal bool IsEditing { get; private set; }

    internal bool HasInputError => _input is not null && DataValidationErrors.GetHasErrors(_input);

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

    /// <summary>Discards pending text and clears the value when clearing is enabled.</summary>
    public void Clear()
    {
        if (IsClearable)
        {
            OnResolvingDate();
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

    /// <summary>Refreshes the text on value changes unless the user is editing it.</summary>
    private protected void RefreshValueText()
    {
        if (!IsEditing)
        {
            RefreshText();
        }
    }

    /// <summary>Restores the committed value after cancellation or an external update.</summary>
    protected void RefreshText()
    {
        if (_input is null)
        {
            return;
        }

        IsEditing = false;
        DataValidationErrors.ClearErrors(_input);
        _committedText = FormatValue(_input.IsFocused && InputMode != DateInputMode.PickerOnly);
        _input.Text = _committedText;
        PendingTextChanged?.Invoke(false);
    }

    /// <summary>Discards a draft even when the replacement source has the same value.</summary>
    internal void ResetEdit(bool clearValue = false)
    {
        _popup?.Close();
        if (clearValue)
        {
            ClearValue();
        }
        RefreshText();
    }

    protected override void OnPropertyChanged(AvaloniaPropertyChangedEventArgs change)
    {
        base.OnPropertyChanged(change);
        if (change.Property == DataContextProperty || change.Property == InputModeProperty)
        {
            ResetEdit();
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
            IsEditing = InputMode != DateInputMode.PickerOnly;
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
        var pending = HasPendingText;
        if (pending)
        {
            IsEditing = true;
        }
        PendingTextChanged?.Invoke(pending);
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

        CommitInput(discardInvalid: true);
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

        // Focus returns before the selected value is applied.
        IsEditing = false;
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
            CommitInput();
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
            CommitInput();
        }
    }

    /// <summary>Reports invalid typing or a selection outside the typed value's range.</summary>
    protected internal void ShowInputError()
    {
        if (_input is not null)
        {
            DataValidationErrors.SetErrors(_input, [GetInputError()]);
        }
    }

    internal void CommitInput(bool discardInvalid = false)
    {
        if (_input is null)
        {
            return;
        }

        var text = _input.Text;
        if (text == _committedText)
        {
            RefreshText();
            return;
        }

        if (string.IsNullOrWhiteSpace(text))
        {
            if (IsClearable)
            {
                Clear();
                return;
            }
            if (!discardInvalid)
            {
                ShowInputError();
                return;
            }
        }
        else if (!TryApplyText(text) && !discardInvalid)
        {
            _input.Text = text;
            ShowInputError();
            return;
        }

        RefreshText();
    }
}
