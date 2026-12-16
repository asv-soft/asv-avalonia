using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Templates;
using Avalonia.Data;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Threading;

namespace Asv.Avalonia;

/// <summary>
/// Commits typed dates and confirmed calendar selections for a two-way
/// <see cref="CalendarDatePicker.SelectedDate"/> binding with an explicit source update trigger.
/// </summary>
public static class CalendarDatePickerHelper
{
    private static readonly AttachedProperty<string?> CommittedTextProperty =
        AvaloniaProperty.RegisterAttached<CalendarDatePicker, string?>(
            "CommittedText",
            typeof(CalendarDatePickerHelper)
        );

    public static readonly AttachedProperty<bool> CommitOnCloseProperty =
        AvaloniaProperty.RegisterAttached<CalendarDatePicker, bool>(
            "CommitOnClose",
            typeof(CalendarDatePickerHelper)
        );

    static CalendarDatePickerHelper()
    {
        CommitOnCloseProperty.Changed.AddClassHandler<CalendarDatePicker>(
            (picker, change) =>
            {
                if (change.GetNewValue<bool>())
                {
                    picker.SetValue(CommittedTextProperty, picker.Text);
                    picker.PropertyChanged += OnPropertyChanged;
                    picker.CalendarClosed += OnCalendarClosed;
                    picker.SelectedDateChanged += OnSelectedDateChanged;
                    picker.AddHandler(
                        InputElement.KeyDownEvent,
                        OnKeyDown,
                        RoutingStrategies.Tunnel
                    );
                }
                else
                {
                    picker.ClearValue(CommittedTextProperty);
                    picker.PropertyChanged -= OnPropertyChanged;
                    picker.CalendarClosed -= OnCalendarClosed;
                    picker.SelectedDateChanged -= OnSelectedDateChanged;
                    picker.RemoveHandler(InputElement.KeyDownEvent, OnKeyDown);
                }
            }
        );
    }

    public static bool GetCommitOnClose(CalendarDatePicker picker) =>
        picker.GetValue(CommitOnCloseProperty);

    public static void SetCommitOnClose(CalendarDatePicker picker, bool value) =>
        picker.SetValue(CommitOnCloseProperty, value);

    /// <summary>The native Text property can be empty until the typed date is parsed.</summary>
    internal static bool HasPendingText(CalendarDatePicker picker, TextBox input) =>
        (input.Text ?? string.Empty) != (picker.GetValue(CommittedTextProperty) ?? string.Empty);

    /// <summary>
    /// A model update can leave the visible selection unchanged, for example when
    /// a blocked day appears empty. Discard stale input before focus leaves the row.
    /// </summary>
    internal static void DiscardPendingText(CalendarDatePicker picker)
    {
        var input = picker.GetTemplateDescendants().OfType<TextBox>().FirstOrDefault();
        if (input is not null && HasPendingText(picker, input))
        {
            RestoreText(picker, input);
        }
    }

    private static void RestoreText(CalendarDatePicker picker, TextBox input) =>
        input.SetCurrentValue(
            TextBox.TextProperty,
            picker.GetValue(CommittedTextProperty) ?? string.Empty
        );

    private static void OnPropertyChanged(object? sender, AvaloniaPropertyChangedEventArgs e)
    {
        if (
            e.Property == CalendarDatePicker.SelectedDateProperty
            && sender is CalendarDatePicker picker
        )
        {
            Commit(picker);
        }
    }

    /// <summary>
    /// Defers the commit because the native picker closes its popup before restoring
    /// the previous selection on Escape.
    /// </summary>
    private static void OnCalendarClosed(object? sender, EventArgs e)
    {
        if (sender is CalendarDatePicker picker)
        {
            Dispatcher.UIThread.Post(() => Commit(picker));
        }
    }

    private static void Commit(CalendarDatePicker picker)
    {
        if (!picker.IsDropDownOpen && GetCommitOnClose(picker))
        {
            BindingOperations
                .GetBindingExpressionBase(picker, CalendarDatePicker.SelectedDateProperty)
                ?.UpdateSource();
        }
    }

    /// <summary>
    /// Cancels a calendar preview or restores the last committed text on Escape.
    /// The input can contain pending text even when the selected date is still empty.
    /// </summary>
    private static void OnKeyDown(object? sender, KeyEventArgs e)
    {
        if (e.Key != Key.Escape || sender is not CalendarDatePicker picker)
        {
            return;
        }

        if (picker.IsDropDownOpen)
        {
            e.Handled = true;
            picker.SetCurrentValue(CalendarDatePicker.IsDropDownOpenProperty, false);
            picker.Focus();
            BindingOperations
                .GetBindingExpressionBase(picker, CalendarDatePicker.SelectedDateProperty)
                ?.UpdateTarget();
        }
        else if (e.Source is TextBox input && HasPendingText(picker, input))
        {
            e.Handled = true;
            RestoreText(picker, input);
        }
    }

    /// <summary>
    /// Discards stale text after a rapid clear. Avalonia queues text updates for
    /// a selection but clears the text synchronously.
    /// </summary>
    private static void OnSelectedDateChanged(object? sender, SelectionChangedEventArgs e)
    {
        if (sender is not CalendarDatePicker picker)
        {
            return;
        }

        if (picker.SelectedDate is null && e.AddedItems.Count > 0)
        {
            picker.SetCurrentValue(CalendarDatePicker.TextProperty, string.Empty);
        }
        picker.SetValue(CommittedTextProperty, picker.Text);
    }
}
