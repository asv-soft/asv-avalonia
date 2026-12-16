using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.LogicalTree;
using Avalonia.Threading;
using R3;

namespace Asv.Avalonia;

public partial class PropertyCalendarDatePickerView : UserControl
{
    private IDisposable? _modelChanges;
    private IDisposable? _pointerPressed;

    public PropertyCalendarDatePickerView()
    {
        InitializeComponent();
        Loaded += (_, _) =>
        {
            ObserveModel();
            _pointerPressed = TopLevel
                .GetTopLevel(this)
                ?.AddDisposableHandler(
                    PointerPressedEvent,
                    OnPointerPressedOutside,
                    RoutingStrategies.Tunnel
                );
        };
        Unloaded += (_, _) =>
        {
            _pointerPressed?.Dispose();
            _modelChanges?.Dispose();
        };
        AddHandler(KeyDownEvent, OnEditorKeyDown, RoutingStrategies.Bubble, true);
        LostFocus += OnEditorLostFocus;
        PART_DatePicker.AddHandler(TextBox.TextChangedEvent, OnTextChanged);
        PART_DatePicker.DateValidationError += (_, _) =>
            (DataContext as PropertyCalendarDatePickerReactive)?.Cancel();
        PART_DatePicker.TemplateApplied += (_, _) => ApplyBlackoutDates();
    }

    private void OnClearDateClick(object? sender, RoutedEventArgs e) => Focus();

    private void ObserveModel()
    {
        _modelChanges?.Dispose();
        _modelChanges = (DataContext as PropertyCalendarDatePickerReactive)
            ?.Value.Skip(1)
            .Subscribe(_ => CalendarDatePickerHelper.DiscardPendingText(PART_DatePicker));
    }

    /// <summary>
    /// Clicking a label or empty space can leave focus in the input. Release it first
    /// so the native picker parses and validates the text before the draft is applied.
    /// The popup's dismiss layer can intercept clicks over the editor itself.
    /// </summary>
    private void OnPointerPressedOutside(object? sender, PointerPressedEventArgs e)
    {
        if (
            DataContext is not PropertyCalendarDatePickerReactive property
            || (property.IsSync && !PART_DatePicker.IsDropDownOpen)
            || !IsEffectivelyVisible
            || e.Source is not ILogical source
            || PART_Editor.IsLogicalAncestorOf(source)
        )
        {
            return;
        }

        var point = e.GetCurrentPoint(PART_Editor);
        if (
            !point.Properties.IsLeftButtonPressed
            || new Rect(PART_Editor.Bounds.Size).Contains(point.Position)
        )
        {
            return;
        }

        if (IsKeyboardFocusWithin && sender is TopLevel topLevel)
        {
            topLevel.FocusManager?.Focus(null);
        }
        ApplyAfterInput(property, false);
    }

    private void OnEditorKeyDown(object? sender, KeyEventArgs e)
    {
        if (DataContext is not PropertyCalendarDatePickerReactive property)
        {
            return;
        }

        if (e.Key is Key.Escape or Key.Enter && !property.IsSync)
        {
            e.Handled = true;
        }

        if (e.Key == Key.Escape)
        {
            property.Cancel();
        }
        else if (e.Key == Key.Enter && e.Source is not Button { Name: "PART_ClearDate" })
        {
            ApplyAfterInput(property, false);
        }
    }

    /// <summary>The calendar popup belongs to this row even when hosted in another visual tree.</summary>
    private void OnEditorLostFocus(object? sender, FocusChangedEventArgs e)
    {
        if (
            DataContext is PropertyCalendarDatePickerReactive property
            && (e.NewFocusedElement is not ILogical next || !this.IsLogicalAncestorOf(next))
        )
        {
            ApplyAfterInput(property, true);
        }
    }

    /// <summary>
    /// Popup dismissal queues a binding update. Use input priority so that update
    /// runs first even when the pointer press arrives before the popup closes.
    /// </summary>
    private void ApplyAfterInput(PropertyCalendarDatePickerReactive property, bool leaving)
    {
        Dispatcher.UIThread.Post(
            () =>
            {
                if (ReferenceEquals(DataContext, property) && (!leaving || !IsKeyboardFocusWithin))
                {
                    property.ApplyFromUser();
                }
            },
            DispatcherPriority.Input
        );
    }

    private void OnTextChanged(object? sender, TextChangedEventArgs e)
    {
        if (e.Source is TextBox input && DataContext is PropertyCalendarDatePickerReactive property)
        {
            property.UpdateEditState(
                input.IsFocused && CalendarDatePickerHelper.HasPendingText(PART_DatePicker, input)
            );
        }
    }

    /// <summary>
    /// Clears the previous editor's restrictions before the incoming date is bound.
    /// </summary>
    protected override void OnDataContextBeginUpdate()
    {
        PART_DatePicker.BlackoutDates?.Clear();
        base.OnDataContextBeginUpdate();
    }

    protected override void OnDataContextEndUpdate()
    {
        base.OnDataContextEndUpdate();
        ApplyBlackoutDates();
        if (IsLoaded)
        {
            ObserveModel();
        }
    }

    private void ApplyBlackoutDates()
    {
        if (PART_DatePicker.BlackoutDates is not { } dates)
        {
            return;
        }

        dates.Clear();
        if (DataContext is PropertyCalendarDatePickerReactive property)
        {
            foreach (var range in property.ExcludedDates)
            {
                dates.Add(range);
            }
        }
    }
}
