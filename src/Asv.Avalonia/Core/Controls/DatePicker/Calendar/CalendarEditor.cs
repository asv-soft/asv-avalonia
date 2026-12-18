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
/// Edits the selected date parts in the culture's calendar. Browsing never changes the selection.
/// </summary>
[TemplatePart("PART_Header", typeof(TextBlock))]
[TemplatePart("PART_HeaderButton", typeof(Button))]
[TemplatePart("PART_Periods", typeof(UniformGrid))]
[TemplatePart("PART_Unavailable", typeof(TextBlock))]
[TemplatePart("PART_PreviousButton", typeof(Button))]
[TemplatePart("PART_NextButton", typeof(Button))]
[TemplatePart("PART_Weekdays", typeof(UniformGrid))]
[TemplatePart("PART_Days", typeof(UniformGrid))]
[TemplatePart("PART_TodayButton", typeof(Button))]
[TemplatePart("PART_ClearButton", typeof(Button))]
public sealed class CalendarEditor : TemplatedControl
{
    private CalendarEditorView? _view;
    private CalendarMode? _mode;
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

    /// <summary>Supplies the initial view and hidden date parts for an empty selection. Defaults to today.</summary>
    public DateOnly? DefaultDate
    {
        get => GetValue(DefaultDateProperty);
        set => SetValue(DefaultDateProperty, value);
    }

    public static readonly StyledProperty<DateParts> PartsProperty =
        CalendarPickerBase.PartsProperty.AddOwner<CalendarEditor>();

    /// <summary>Controls the available grids and which parts of the date can change.</summary>
    public DateParts Parts
    {
        get => GetValue(PartsProperty);
        set => SetValue(PartsProperty, value);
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
        _view = new CalendarEditorView(e.NameScope);
        RefreshView();
    }

    protected override void OnPropertyChanged(AvaloniaPropertyChangedEventArgs change)
    {
        base.OnPropertyChanged(change);
        if (
            change.Property == SelectedDateProperty
            || (change.Property == DefaultDateProperty && SelectedDate is null)
            || change.Property == PartsProperty
            || change.Property == CultureProperty
        )
        {
            ResetView();
        }
        else if (
            change.Property == FirstDayOfWeekProperty
            || change.Property == IsTodayHighlightedProperty
            || change.Property == MinDateProperty
            || change.Property == MaxDateProperty
            || change.Property == BlackoutDatesProperty
        )
        {
            RefreshView();
        }
    }

    /// <summary>A click commits only at the finest level enabled by the editable parts.</summary>
    internal CalendarMode SelectionMode =>
        Parts.HasFlag(DateParts.Day) ? CalendarMode.Month
        : Parts.HasFlag(DateParts.Month) ? CalendarMode.Year
        : CalendarMode.Decade;

    internal CalendarMode Mode => _mode ?? SelectionMode;

    internal CalendarMode? ParentMode =>
        Mode switch
        {
            CalendarMode.Month when Parts.HasFlag(DateParts.Month) => CalendarMode.Year,
            CalendarMode.Month or CalendarMode.Year when Parts.HasFlag(DateParts.Year) =>
                CalendarMode.Decade,
            _ => null,
        };

    internal DateOnly SourceDate => DatePickerValidator.GetSourceDate((SelectedDate, DefaultDate));

    private void ResetView()
    {
        _mode = null;
        _displayDate = null;
        RefreshView();
    }

    private void RefreshView() => _view?.Update(this, _displayDate ?? SourceDate);

    private void OnButtonClick(object? sender, RoutedEventArgs e)
    {
        if (e.Source is not Button { IsEffectivelyEnabled: true } button || _view is null)
        {
            return;
        }

        var method = button.Classes.Contains(":focus-visible")
            ? NavigationMethod.Directional
            : NavigationMethod.Unspecified;
        if (button == _view.ClearButton && IsClearable)
        {
            SetCurrentValue(SelectedDateProperty, null);
        }
        else if (button == _view.TodayButton)
        {
            SelectDate(DateOnly.FromDateTime(DateTime.Today));
        }
        else if (button == _view.PreviousButton || button == _view.NextButton)
        {
            _displayDate = button == _view.PreviousButton ? _view.Previous : _view.Next;
            RefreshView();
        }
        else if (button == _view.HeaderButton && ParentMode is { } parent)
        {
            _mode = parent;
            RefreshView();
            _view.FocusDate(_displayDate ?? SourceDate, method);
        }
        else if (button is CalendarPeriodCell { Target: { } target } && Mode != SelectionMode)
        {
            _mode =
                Mode == CalendarMode.Decade && Parts.HasFlag(DateParts.Month)
                    ? CalendarMode.Year
                    : CalendarMode.Month;
            _displayDate = target;
            RefreshView();
            _view.FocusDate(target, method);
        }
        else
        {
            var input = button switch
            {
                CalendarDayCell day => day.Date,
                CalendarPeriodCell period => period.Target,
                _ => null,
            };
            if (input is { } date)
            {
                SelectDate(date);
                if (SelectedDate is { } selected)
                {
                    _view.FocusDate(selected, method);
                }
            }
        }
    }

    private void SelectDate(DateOnly input)
    {
        if (!TrySelect(input, out var date))
        {
            return;
        }

        if (SelectedDate == date)
        {
            ResetView();
            return;
        }

        SetCurrentValue(SelectedDateProperty, date);
    }

    /// <summary>Checks limits after restoring hidden components, including for the Today shortcut.</summary>
    internal bool TrySelect(DateOnly input, out DateOnly date) =>
        DatePickerValidator.TryResolve(
            SourceDate,
            input,
            Parts,
            (Culture ?? CultureInfo.CurrentCulture).DateTimeFormat.Calendar,
            out date
        ) && DatePickerValidator.IsAllowed(date, MinDate, MaxDate, BlackoutDates ?? []);

    /// <summary>Adjacent cells must not silently substitute a hidden month, year or era.</summary>
    internal bool CanSelectDay(DateOnly day) => TrySelect(day, out var date) && day == date;
}
