using System.ComponentModel;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.LogicalTree;
using Avalonia.VisualTree;
using R3;

namespace Asv.Avalonia;

/// <summary>Hosts the same typed field in compact and extended property editors.</summary>
public partial class PropertyDatePickerView : UserControl
{
    private IDisposable? _binding;
    private IDisposable? _outsideClick;

    public PropertyDatePickerView()
    {
        InitializeComponent();
        AddHandler(KeyDownEvent, OnInputKey, RoutingStrategies.Tunnel);
        LostFocus += OnEditorLostFocus;
    }

    protected override void OnAttachedToVisualTree(VisualTreeAttachmentEventArgs e)
    {
        base.OnAttachedToVisualTree(e);
        _outsideClick = TopLevel
            .GetTopLevel(this)
            ?.AddDisposableHandler(PointerPressedEvent, OnOutsideClick, RoutingStrategies.Tunnel);
        BindEditor();
    }

    protected override void OnDetachedFromVisualTree(VisualTreeAttachmentEventArgs e)
    {
        _outsideClick?.Dispose();
        UnbindEditor();
        base.OnDetachedFromVisualTree(e);
    }

    protected override void OnDataContextChanged(EventArgs e)
    {
        UnbindEditor();
        base.OnDataContextChanged(e);
        if (this.IsAttachedToVisualTree())
        {
            BindEditor();
        }
    }

    private void UnbindEditor()
    {
        _binding?.Dispose();
        _binding = null;
        PART_Field.Content = null;
    }

    private void BindEditor()
    {
        _binding = DataContext switch
        {
            PropertyCalendarPickerReactive<DateOnly> date => BindPicker(
                date,
                new DatePickerForDateOnly(),
                DatePickerForDateOnly.ValueProperty
            ),
            PropertyCalendarPickerReactive<DateTime> date => BindPicker(
                date,
                new DatePickerForDateTime(),
                DatePickerForDateTime.ValueProperty
            ),
            PropertyCalendarPickerReactive<DateTimeOffset> date => BindPicker(
                date,
                new DatePickerForDateTimeOffset(),
                DatePickerForDateTimeOffset.ValueProperty
            ),
            PropertyDatePartPickerReactive part => BindPicker(
                part,
                new DatePartPicker(),
                DatePartPicker.ValueProperty
            ),
            _ => null,
        };
    }

    private IDisposable BindPicker<T>(
        PropertyDatePickerReactive<T> property,
        DatePickerBase picker,
        AvaloniaProperty<T?> target
    )
        where T : struct
    {
        picker.Culture = property.Culture;
        var binding = picker.BindValue(target, property.Value);
        property.DraftRejected += picker.ShowInputError;
        picker.PendingTextChanged += OnPendingText;
        property.PropertyChanged += OnPropertyChanged;
        PART_Field.Content = picker;
        return Disposable.Create(() =>
        {
            property.PropertyChanged -= OnPropertyChanged;
            property.DraftRejected -= picker.ShowInputError;
            picker.PendingTextChanged -= OnPendingText;
            binding.Dispose();
            property.HasPendingText = false;
        });

        void OnPendingText(bool pending) => property.HasPendingText = pending;

        void OnPropertyChanged(object? sender, PropertyChangedEventArgs e)
        {
            if (e.PropertyName == nameof(property.Culture))
            {
                picker.Culture = property.Culture;
            }
            if (
                e.PropertyName == nameof(property.IsSync)
                && property.IsSync
                && (picker.HasPendingText || picker.HasInputError)
            )
            {
                picker.ResetEdit();
            }
        }
    }

    private void OnApply(object? sender, RoutedEventArgs e) => Confirm();

    private void Confirm()
    {
        if (
            DataContext is IDatePickerEditor { IsSync: false } editor
            && PART_Field.Content is DatePickerBase picker
        )
        {
            picker.CommitInput();
            editor.ApplyFromUser();
        }
    }

    private void OnInputKey(object? sender, KeyEventArgs e)
    {
        if (
            e.Source is not TextBox
            || DataContext is not IDatePickerEditor editor
            || PART_Field.Content is not DatePickerBase picker
        )
        {
            return;
        }

        if (e.Key == Key.Escape)
        {
            picker.ResetEdit();
            editor.Cancel();
            e.Handled = true;
        }
        else if (e.Key == Key.Enter && !editor.IsSync)
        {
            Confirm();
            e.Handled = true;
        }
    }

    /// <summary>The popup is part of the editor even when hosted in another visual tree.</summary>
    private void OnEditorLostFocus(object? sender, FocusChangedEventArgs e)
    {
        if (e.NewFocusedElement is not ILogical next || !this.IsLogicalAncestorOf(next))
        {
            Confirm();
        }
    }

    /// <summary>Labels and blank areas can receive a click without taking keyboard focus.</summary>
    private void OnOutsideClick(object? sender, PointerPressedEventArgs e)
    {
        if (
            DataContext is not IDatePickerEditor { IsSync: false }
            || !IsEffectivelyVisible
            || e.Source is not ILogical source
            || this.IsLogicalAncestorOf(source)
        )
        {
            return;
        }

        var point = e.GetCurrentPoint(this);
        if (point.Properties.IsLeftButtonPressed && !new Rect(Bounds.Size).Contains(point.Position))
        {
            Confirm();
        }
    }
}
