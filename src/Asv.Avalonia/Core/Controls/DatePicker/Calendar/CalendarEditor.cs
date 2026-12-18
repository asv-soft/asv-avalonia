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

    /// <summary>Accept fallback focus without adding a Tab stop before the calendar buttons.</summary>
    static CalendarEditor()
    {
        FocusableProperty.OverrideDefaultValue<CalendarEditor>(true);
        IsTabStopProperty.OverrideDefaultValue<CalendarEditor>(false);
    }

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

    public static readonly StyledProperty<DateParts> PartsProperty = AvaloniaProperty.Register<
        CalendarEditor,
        DateParts
    >(nameof(Parts), DateParts.All);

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
            var restoreFocus = IsKeyboardFocusWithin;
            ResetView();
            if (
                restoreFocus
                && _view?.FindDate(SourceDate)?.Focus(NavigationMethod.Directional) != true
            )
            {
                Focus(NavigationMethod.Directional);
            }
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

    /// <summary>The hosting field owns the typed value and can reject an unrepresentable timestamp.</summary>
    internal event Action<DateOnly?>? DateChosen;

    /// <summary>Keep Escape available inside the popup even when all calendar actions are disabled.</summary>
    internal void FocusSelection()
    {
        ApplyTemplate();
        ResetView();
        if (_view?.FocusDate(SourceDate, NavigationMethod.Directional) != true)
        {
            Focus(NavigationMethod.Directional);
        }
    }

    private void ResetView()
    {
        _mode = null;
        _displayDate = null;
        RefreshView();
    }

    private void RefreshView() => _view?.Update(this, _displayDate ?? SourceDate);

    /// <summary>Arrow keys move focus only. Buttons handle pointer, Enter and Space activation.</summary>
    protected override void OnKeyDown(KeyEventArgs e)
    {
        base.OnKeyDown(e);
        if (
            e.Handled
            || e.Source is not CalendarDayCell and not CalendarPeriodCell
            || e.Source is not Button { Parent: UniformGrid grid } cell
            || _view is null
        )
        {
            return;
        }

        var step = e.Key switch
        {
            Key.Left => -1,
            Key.Right => 1,
            Key.Up => -grid.Columns,
            Key.Down => grid.Columns,
            _ => 0,
        };
        if (step == 0)
        {
            return;
        }

        e.Handled = true;
        var index = grid.Children.IndexOf(cell) + step;
        for (var i = index; i >= 0 && i < grid.Children.Count; i += step)
        {
            if (grid.Children[i] is not Button { IsEnabled: true, IsVisible: true } next)
            {
                continue;
            }

            if (!next.Classes.Contains(":inactive"))
            {
                next.Focus(NavigationMethod.Directional);
                return;
            }

            FocusPage(next is CalendarDayCell day ? day.Date : ((CalendarPeriodCell)next).Target);
            return;
        }

        if (cell is CalendarDayCell { Date: { } current })
        {
            FocusPage(FindNextDay(current, step));
        }
        else if (cell is CalendarPeriodCell period && Parts.HasFlag(DateParts.Year))
        {
            FocusPage(FindNextPeriod(period.Period, step));
        }
    }

    /// <summary>Skip whole blackout ranges while keeping vertical moves on the same weekday.</summary>
    private DateOnly? FindNextDay(DateOnly current, int step)
    {
        var number = current.DayNumber + step;
        while (number >= 0 && number <= DateOnly.MaxValue.DayNumber)
        {
            var date = DateOnly.FromDayNumber(number);
            if (date < MinDate || date > MaxDate)
            {
                break;
            }

            if (DatePickerValidator.FindBlackout(date, BlackoutDates ?? []) is not { } range)
            {
                return CanSelectDay(date) ? date : null;
            }

            var boundary = step < 0 ? range.Start : range.End;
            var steps = ((boundary.DayNumber - number) / step) + 1;
            number += steps * step;
        }

        return null;
    }

    /// <summary>Preserve the arrow stride when disabled cells or page edges interrupt a row.</summary>
    private DateOnly? FindNextPeriod(CalendarPeriod period, int step)
    {
        var calendar = (Culture ?? CultureInfo.CurrentCulture).DateTimeFormat.Calendar;
        while (period.Move(step, Mode == CalendarMode.Decade, calendar) is { } next)
        {
            if (Mode == SelectionMode && (step < 0 ? next.End < MinDate : next.Start > MaxDate))
            {
                break;
            }

            if (
                GetPeriodTarget(next, calendar) is { } target
                && (Mode != SelectionMode || TrySelect(target.Start, out _))
            )
            {
                return target.Start;
            }

            period = next;
        }

        return null;
    }

    internal CalendarPeriod? GetPeriodTarget(
        CalendarPeriod period,
        System.Globalization.Calendar calendar
    ) =>
        Parts == DateParts.DayYear
            ? CalendarMonth.FindInYear(period, SourceDate, calendar)
            : period;

    private void FocusPage(DateOnly? date)
    {
        if (date is { } target)
        {
            _displayDate = target;
            RefreshView();
            _view?.FocusDate(target, NavigationMethod.Directional);
        }
    }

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
            CommitSelection(null);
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
                if (DateChosen is null && SelectedDate is { } selected)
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

        CommitSelection(date);
    }

    private void CommitSelection(DateOnly? date)
    {
        if (DateChosen is { } choose)
        {
            choose(date);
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
