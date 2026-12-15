using Avalonia;
using Avalonia.Controls;
using Avalonia.Data;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Threading;

namespace Asv.Avalonia;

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

    private static void OnCalendarClosed(object? sender, EventArgs e)
    {
        if (sender is CalendarDatePicker picker)
        {
            // The native picker closes its popup before restoring the selection on Escape.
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
        else if (e.Source is TextBox input)
        {
            // Uncommitted input can differ from CalendarDatePicker.Text even when both dates are null.
            var committed = picker.GetValue(CommittedTextProperty) ?? string.Empty;
            if (input.Text != committed)
            {
                e.Handled = true;
                input.SetCurrentValue(TextBox.TextProperty, committed);
            }
        }
    }

    private static void OnSelectedDateChanged(object? sender, SelectionChangedEventArgs e)
    {
        if (sender is not CalendarDatePicker picker)
        {
            return;
        }

        // Avalonia queues text updates for a selection but clears the text synchronously.
        if (picker.SelectedDate is null && e.AddedItems.Count > 0)
        {
            picker.SetCurrentValue(CalendarDatePicker.TextProperty, string.Empty);
        }
        picker.SetValue(CommittedTextProperty, picker.Text);
    }
}
