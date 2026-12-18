using System.Globalization;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Metadata;
using Avalonia.Controls.Primitives;
using Avalonia.Data;
using Avalonia.Input;
using Avalonia.Interactivity;
using Calendar = Avalonia.Controls.Calendar;

namespace Asv.Avalonia;

/// <summary>
/// Displays one month in the culture's calendar. Browsing never changes the selection.
/// </summary>
[TemplatePart("PART_Header", typeof(TextBlock))]
[TemplatePart("PART_Unavailable", typeof(TextBlock))]
[TemplatePart("PART_PreviousButton", typeof(Button))]
[TemplatePart("PART_NextButton", typeof(Button))]
[TemplatePart("PART_Weekdays", typeof(UniformGrid))]
[TemplatePart("PART_Days", typeof(UniformGrid))]
[TemplatePart("PART_TodayButton", typeof(Button))]
[TemplatePart("PART_ClearButton", typeof(Button))]
public sealed class CalendarEditor : TemplatedControl
{
    private CalendarMonthView? _month;
    private DateOnly? _displayDate;

    public CalendarEditor()
    {
        AddHandler(Button.ClickEvent, OnButtonClick);
    }

    public static readonly StyledProperty<DateOnly?> SelectedDateProperty =
        AvaloniaProperty.Register<CalendarEditor, DateOnly?>(
            nameof(SelectedDate),
            defaultBindingMode: BindingMode.TwoWay
        );

    /// <summary>The selected day. A user selection preserves the two-way binding.</summary>
    public DateOnly? SelectedDate
    {
        get => GetValue(SelectedDateProperty);
        set => SetValue(SelectedDateProperty, value);
    }

    public static readonly StyledProperty<DateOnly?> DefaultDateProperty =
        AvaloniaProperty.Register<CalendarEditor, DateOnly?>(nameof(DefaultDate));

    /// <summary>The month to show for an empty selection. Defaults to the current month.</summary>
    public DateOnly? DefaultDate
    {
        get => GetValue(DefaultDateProperty);
        set => SetValue(DefaultDateProperty, value);
    }

    public static readonly DirectProperty<CalendarEditor, CultureInfo?> CultureProperty =
        DatePickerBase.CultureProperty.AddOwner<CalendarEditor>(
            editor => editor.Culture,
            (editor, value) => editor.Culture = value
        );

    /// <summary>Determines the calendar and date labels. Defaults to the current culture.</summary>
    /// <remarks>Equal cultures can have different calendars or first weekdays. Replace the instance to refresh the grid.</remarks>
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

    public static readonly StyledProperty<DayOfWeek?> FirstDayOfWeekProperty =
        AvaloniaProperty.Register<CalendarEditor, DayOfWeek?>(nameof(FirstDayOfWeek));

    /// <summary>Overrides the first weekday defined by the culture.</summary>
    public DayOfWeek? FirstDayOfWeek
    {
        get => GetValue(FirstDayOfWeekProperty);
        set => SetValue(FirstDayOfWeekProperty, value);
    }

    public static readonly StyledProperty<bool> IsTodayHighlightedProperty =
        Calendar.IsTodayHighlightedProperty.AddOwner<CalendarEditor>();

    /// <summary>Marks today independently of the current selection.</summary>
    public bool IsTodayHighlighted
    {
        get => GetValue(IsTodayHighlightedProperty);
        set => SetValue(IsTodayHighlightedProperty, value);
    }

    public static readonly StyledProperty<bool> IsClearableProperty =
        DatePickerBase.IsClearableProperty.AddOwner<CalendarEditor>();

    /// <summary>Allows the user to clear the selection.</summary>
    public bool IsClearable
    {
        get => GetValue(IsClearableProperty);
        set => SetValue(IsClearableProperty, value);
    }

    public static readonly StyledProperty<DateOnly?> MinDateProperty = AvaloniaProperty.Register<
        CalendarEditor,
        DateOnly?
    >(nameof(MinDate));

    /// <summary>First selectable day. Navigation remains unrestricted.</summary>
    public DateOnly? MinDate
    {
        get => GetValue(MinDateProperty);
        set => SetValue(MinDateProperty, value);
    }

    public static readonly StyledProperty<DateOnly?> MaxDateProperty = AvaloniaProperty.Register<
        CalendarEditor,
        DateOnly?
    >(nameof(MaxDate));

    /// <summary>Last selectable day. Navigation remains unrestricted.</summary>
    public DateOnly? MaxDate
    {
        get => GetValue(MaxDateProperty);
        set => SetValue(MaxDateProperty, value);
    }

    public static readonly StyledProperty<
        IReadOnlyList<(DateOnly Start, DateOnly End)>
    > BlackoutDatesProperty = AvaloniaProperty.Register<
        CalendarEditor,
        IReadOnlyList<(DateOnly Start, DateOnly End)>
    >(nameof(BlackoutDates), []);

    /// <summary>Inclusive exclusions. Assign a new list to refresh the visible days.</summary>
    public IReadOnlyList<(DateOnly Start, DateOnly End)> BlackoutDates
    {
        get => GetValue(BlackoutDatesProperty);
        set => SetValue(BlackoutDatesProperty, value);
    }

    protected override void OnApplyTemplate(TemplateAppliedEventArgs e)
    {
        base.OnApplyTemplate(e);
        _month = new CalendarMonthView(e.NameScope);
        RefreshMonth();
    }

    protected override void OnPropertyChanged(AvaloniaPropertyChangedEventArgs change)
    {
        base.OnPropertyChanged(change);
        if (
            change.Property == SelectedDateProperty
            || (change.Property == DefaultDateProperty && SelectedDate is null)
            || change.Property == CultureProperty
        )
        {
            _displayDate = null;
            RefreshMonth();
        }
        else if (
            change.Property == FirstDayOfWeekProperty
            || change.Property == IsTodayHighlightedProperty
            || change.Property == MinDateProperty
            || change.Property == MaxDateProperty
            || change.Property == BlackoutDatesProperty
        )
        {
            RefreshMonth();
        }
    }

    private void OnButtonClick(object? sender, RoutedEventArgs e)
    {
        if (e.Source is not Button { IsEffectivelyEnabled: true } button || _month is null)
        {
            return;
        }

        if (button == _month.ClearButton && IsClearable)
        {
            SetCurrentValue(SelectedDateProperty, null);
        }
        else if (button == _month.TodayButton)
        {
            SelectDate(DateOnly.FromDateTime(DateTime.Today));
        }
        else if (button is CalendarDayCell { Date: { } date } cell)
        {
            var method = cell.Classes.Contains(":focus-visible")
                ? NavigationMethod.Directional
                : NavigationMethod.Unspecified;
            SelectDate(date);
            if (cell.Date != date && SelectedDate == date)
            {
                _month.FocusDay(date, method);
            }
        }
        else if (button == _month.PreviousButton || button == _month.NextButton)
        {
            _displayDate =
                button == _month.PreviousButton ? _month.PreviousMonth : _month.NextMonth;
            RefreshMonth();
        }
    }

    private void SelectDate(DateOnly input)
    {
        var source = DatePickerValidator.GetSourceDate((SelectedDate, DefaultDate));
        var calendar = (Culture ?? CultureInfo.CurrentCulture).DateTimeFormat.Calendar;
        if (
            !DatePickerValidator.TryResolve(source, input, DateParts.All, calendar, out var date)
            || !IsAllowed(date)
        )
        {
            return;
        }

        if (SelectedDate == date)
        {
            _displayDate = null;
            RefreshMonth();
            return;
        }

        SetCurrentValue(SelectedDateProperty, date);
    }

    internal bool IsAllowed(DateOnly date) =>
        DatePickerValidator.IsAllowed(date, MinDate, MaxDate, BlackoutDates ?? []);

    private void RefreshMonth() => _month?.Update(this, _displayDate);
}
