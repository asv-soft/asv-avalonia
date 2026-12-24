using System.Globalization;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Data;
using Avalonia.Media;

namespace Asv.Avalonia;

public partial class Calendar
{
    /// <summary>
    /// Defines the <see cref="SelectedDate"/> property.
    /// </summary>
    public static readonly StyledProperty<DateTime?> SelectedDateProperty =
        AvaloniaProperty.Register<Calendar, DateTime?>(
            nameof(SelectedDate),
            defaultBindingMode: BindingMode.TwoWay,
            coerce: (o, date) => ((Calendar)o).CoerceSelectedDate(date)
        );

    /// <summary>
    /// Gets or sets the first selected date, or <see langword="null"/> for an empty selection.
    /// </summary>
    /// <remarks>
    /// Setting a different date replaces the selection. Setting <see langword="null"/> clears it.
    /// The calendar ignores the time of day. A programmatically assigned blackout date remains
    /// selected and sets <see cref="HasInvalidSelection"/> to <see langword="true"/>.
    /// When the data context changes, an incoming value, including <see langword="null"/>,
    /// applies to the incoming <see cref="SelectedDates"/> list. If a two-way binding skips
    /// an equal value, the supplied list remains intact. Binding only this property restores
    /// just the first day in the calendar's local list.
    /// Explicit display limits expand to include the assigned date. Dates outside the active
    /// calendar's supported range remain selected but cannot be displayed.
    /// </remarks>
    public DateTime? SelectedDate
    {
        get => GetValue(SelectedDateProperty);
        set => SetValue(SelectedDateProperty, value);
    }

    /// <summary>
    /// Defines the <see cref="BlackoutDatesSource"/> property.
    /// </summary>
    public static readonly DirectProperty<
        Calendar,
        IEnumerable<CalendarDateRange>?
    > BlackoutDatesSourceProperty = AvaloniaProperty.RegisterDirect<
        Calendar,
        IEnumerable<CalendarDateRange>?
    >(
        nameof(BlackoutDatesSource),
        calendar => calendar.BlackoutDatesSource,
        (calendar, value) => calendar.BlackoutDatesSource = value
    );

    /// <summary>
    /// Gets or sets the external source of blackout ranges.
    /// </summary>
    /// <remarks>
    /// Clear local entries in <see cref="BlackoutDates"/> before assigning a source.
    /// Use an observable list to propagate changes. Set the source to <see langword="null"/>
    /// to resume editing <see cref="BlackoutDates"/> directly.
    /// </remarks>
    /// <exception cref="InvalidOperationException">
    /// A source is assigned while <see cref="BlackoutDates"/> contains local ranges.
    /// </exception>
    /// <exception cref="ArgumentNullException">The assigned source contains a null range.</exception>
    public IEnumerable<CalendarDateRange>? BlackoutDatesSource
    {
        get => BlackoutDates.Source;
        set
        {
            var old = BlackoutDatesSource;
            if (ReferenceEquals(old, value))
            {
                return;
            }

            BlackoutDates.SetSource(value);
            RaisePropertyChanged(BlackoutDatesSourceProperty, old, value);
        }
    }

    /// <summary>
    /// Defines the <see cref="HasInvalidSelection"/> property.
    /// </summary>
    public static readonly DirectProperty<Calendar, bool> HasInvalidSelectionProperty =
        AvaloniaProperty.RegisterDirect<Calendar, bool>(
            nameof(HasInvalidSelection),
            calendar => calendar.HasInvalidSelection
        );

    private bool _hasInvalidSelection;

    /// <summary>
    /// Gets a value indicating whether any selected date falls in a blackout range.
    /// </summary>
    /// <remarks>
    /// Adding a blackout range preserves the selection. Use this property to display a warning
    /// until the selection or the blackout ranges change.
    /// </remarks>
    public bool HasInvalidSelection => _hasInvalidSelection;

    /// <summary>
    /// Defines the <see cref="DisplayDate"/> property.
    /// </summary>
    public static readonly StyledProperty<DateTime> DisplayDateProperty = AvaloniaProperty.Register<
        Calendar,
        DateTime
    >(
        nameof(DisplayDate),
        defaultBindingMode: BindingMode.TwoWay,
        coerce: (o, date) => ((Calendar)o).CoerceDisplayDate(date)
    );

    /// <summary>
    /// Gets or sets the date that determines the period in view.
    /// </summary>
    /// <remarks>
    /// Browsing changes this date independently of <see cref="SelectedDate"/>.
    /// The date stays within the active calendar's supported range and the display bounds.
    /// During a data context change, only the final display date is published.
    /// </remarks>
    public DateTime DisplayDate
    {
        get => GetValue(DisplayDateProperty);
        set => SetValue(DisplayDateProperty, value);
    }

    /// <summary>
    /// Defines the <see cref="Culture"/> property.
    /// </summary>
    public static readonly DirectProperty<Calendar, CultureInfo> CultureProperty =
        AvaloniaProperty.RegisterDirect<Calendar, CultureInfo>(
            nameof(Culture),
            calendar => calendar.Culture,
            (calendar, value) => calendar.Culture = value,
            unsetValue: CultureInfo.CurrentCulture
        );

    /// <summary>
    /// Gets or sets the culture used for calendar calculations and date labels.
    /// </summary>
    /// <remarks>
    /// The calendar system comes from <see cref="DateTimeFormatInfo.Calendar"/>.
    /// Changing the culture preserves dates outside the new calendar's supported range.
    /// In the Japanese calendar, an era change
    /// affects the labels and keeps each month and year together in the grid.
    /// </remarks>
    /// <exception cref="ArgumentNullException">The assigned culture is <see langword="null"/>.</exception>
    public CultureInfo Culture
    {
        get => Context.Culture;
        set
        {
            ArgumentNullException.ThrowIfNull(value);

            // CultureInfo.Equals ignores the calendar selected in DateTimeFormat.
            if (!ReferenceEquals(value, Culture))
            {
                var old = Culture;
                _anchor = null;
                Context.SetCulture(value);
                Selection.ResetRange();
                RaisePropertyChanged(CultureProperty, old, value);
            }
        }
    }

    private const DayOfWeek CultureWeekStart = (DayOfWeek)(-1);

    /// <summary>
    /// Defines the <see cref="FirstDayOfWeek"/> property.
    /// </summary>
    public static readonly StyledProperty<DayOfWeek> FirstDayOfWeekProperty =
        AvaloniaProperty.Register<Calendar, DayOfWeek>(
            nameof(FirstDayOfWeek),
            CultureWeekStart,
            validate: value =>
                value == CultureWeekStart || value is >= DayOfWeek.Sunday and <= DayOfWeek.Saturday,
            coerce: (o, value) =>
                value == CultureWeekStart
                    ? ((Calendar)o).Culture.DateTimeFormat.FirstDayOfWeek
                    : value
        );

    /// <summary>
    /// Gets or sets the day shown in the first column of the week.
    /// </summary>
    /// <remarks>
    /// The default follows <see cref="Culture"/> until a day is explicitly specified.
    /// </remarks>
    public DayOfWeek FirstDayOfWeek
    {
        get => GetValue(FirstDayOfWeekProperty);
        set => SetValue(FirstDayOfWeekProperty, value);
    }

    /// <summary>
    /// Defines the <see cref="IsTodayHighlighted"/> property.
    /// </summary>
    public static readonly StyledProperty<bool> IsTodayHighlightedProperty =
        AvaloniaProperty.Register<Calendar, bool>(nameof(IsTodayHighlighted), true);

    /// <summary>
    /// Gets or sets a value indicating whether the calendar highlights today.
    /// </summary>
    public bool IsTodayHighlighted
    {
        get => GetValue(IsTodayHighlightedProperty);
        set => SetValue(IsTodayHighlightedProperty, value);
    }

    /// <summary>
    /// Defines the <see cref="HeaderBackground"/> property.
    /// </summary>
    public static readonly StyledProperty<IBrush?> HeaderBackgroundProperty =
        AvaloniaProperty.Register<Calendar, IBrush?>(nameof(HeaderBackground));

    /// <summary>
    /// Gets or sets the brush used to paint the calendar header.
    /// </summary>
    public IBrush? HeaderBackground
    {
        get => GetValue(HeaderBackgroundProperty);
        set => SetValue(HeaderBackgroundProperty, value);
    }

    /// <summary>
    /// Defines the <see cref="ShowAdjacentMonthDays"/> property.
    /// </summary>
    public static readonly StyledProperty<bool> ShowAdjacentMonthDaysProperty =
        AvaloniaProperty.Register<Calendar, bool>(nameof(ShowAdjacentMonthDays));

    /// <summary>
    /// Gets or sets a value indicating whether days from adjacent months appear in the grid.
    /// </summary>
    /// <remarks>
    /// The default is <see langword="false"/>. Showing adjacent days fills the existing weeks
    /// without adding rows to the grid.
    /// </remarks>
    public bool ShowAdjacentMonthDays
    {
        get => GetValue(ShowAdjacentMonthDaysProperty);
        set => SetValue(ShowAdjacentMonthDaysProperty, value);
    }

    /// <summary>
    /// Defines the <see cref="SelectionMode"/> property.
    /// </summary>
    public static readonly StyledProperty<CalendarSelectionMode> SelectionModeProperty =
        AvaloniaProperty.Register<Calendar, CalendarSelectionMode>(
            nameof(SelectionMode),
            CalendarSelectionMode.SingleDate
        );

    /// <summary>
    /// Gets or sets the kind of selection the calendar allows.
    /// </summary>
    /// <remarks>
    /// The default is <see cref="CalendarSelectionMode.SingleDate"/>. Changing the mode
    /// cancels pending gestures and preserves the selected dates. The mode applies to
    /// user input and <see cref="SelectRange"/>. Code can supply dates in every mode.
    /// </remarks>
    public CalendarSelectionMode SelectionMode
    {
        get => GetValue(SelectionModeProperty);
        set => SetValue(SelectionModeProperty, value);
    }

    /// <summary>
    /// Defines the <see cref="AllowTapRangeSelection"/> property.
    /// </summary>
    public static readonly StyledProperty<bool> AllowTapRangeSelectionProperty =
        AvaloniaProperty.Register<Calendar, bool>(nameof(AllowTapRangeSelection), true);

    /// <summary>
    /// Gets or sets a value indicating whether two taps can define a range.
    /// </summary>
    /// <remarks>
    /// This option is enabled by default and applies to both range selection modes.
    /// <see cref="SelectRange"/> can be used regardless of this setting.
    /// </remarks>
    public bool AllowTapRangeSelection
    {
        get => GetValue(AllowTapRangeSelectionProperty);
        set => SetValue(AllowTapRangeSelectionProperty, value);
    }

    /// <summary>
    /// Defines the <see cref="DisplayDateStart"/> property.
    /// </summary>
    public static readonly StyledProperty<DateTime?> DisplayDateStartProperty =
        AvaloniaProperty.Register<Calendar, DateTime?>(
            nameof(DisplayDateStart),
            defaultBindingMode: BindingMode.TwoWay
        );

    /// <summary>
    /// Gets or sets the earliest date the calendar can display, inclusive.
    /// </summary>
    /// <remarks>
    /// A value of <see langword="null"/> leaves the lower limit to the active calendar.
    /// An explicit limit expands to include every selected day and stays expanded after clearing
    /// the selection. The default binding mode is two-way.
    /// </remarks>
    public DateTime? DisplayDateStart
    {
        get => GetValue(DisplayDateStartProperty);
        set => SetValue(DisplayDateStartProperty, value);
    }

    /// <summary>
    /// Defines the <see cref="DisplayDateEnd"/> property.
    /// </summary>
    public static readonly StyledProperty<DateTime?> DisplayDateEndProperty =
        AvaloniaProperty.Register<Calendar, DateTime?>(
            nameof(DisplayDateEnd),
            defaultBindingMode: BindingMode.TwoWay
        );

    /// <summary>
    /// Gets or sets the latest date the calendar can display, inclusive.
    /// </summary>
    /// <remarks>
    /// A value of <see langword="null"/> leaves the upper limit to the active calendar.
    /// An explicit limit expands to include every selected day and stays expanded after clearing
    /// the selection. The default binding mode is two-way.
    /// </remarks>
    public DateTime? DisplayDateEnd
    {
        get => GetValue(DisplayDateEndProperty);
        set => SetValue(DisplayDateEndProperty, value);
    }

    /// <summary>
    /// Defines the <see cref="DisplayMode"/> property.
    /// </summary>
    public static readonly StyledProperty<CalendarMode> DisplayModeProperty =
        AvaloniaProperty.Register<Calendar, CalendarMode>(
            nameof(DisplayMode),
            CalendarMode.Month,
            defaultBindingMode: BindingMode.TwoWay
        );

    /// <summary>
    /// Gets or sets the current view of days, months or years.
    /// </summary>
    /// <remarks>
    /// Navigation skips hidden levels. Choosing a year from the day view's year header
    /// returns directly to the day view. Keyboard navigation descends one visible level at a time.
    /// </remarks>
    public CalendarMode DisplayMode
    {
        get => GetValue(DisplayModeProperty);
        set => SetValue(DisplayModeProperty, value);
    }

    /// <summary>
    /// Defines the <see cref="DayVisible"/> property.
    /// </summary>
    public static readonly StyledProperty<bool> DayVisibleProperty = AvaloniaProperty.Register<
        Calendar,
        bool
    >(nameof(DayVisible), true);

    /// <summary>
    /// Gets or sets a value indicating whether the user can choose individual days.
    /// </summary>
    /// <remarks>
    /// When days are hidden, the most detailed view shows months or years.
    /// In <see cref="CalendarSelectionMode.SingleRange"/> mode, the user can select only fully
    /// available periods. In <see cref="CalendarSelectionMode.MultipleRange"/> mode, selecting
    /// a period adds only the available days within it.
    /// </remarks>
    public bool DayVisible
    {
        get => GetValue(DayVisibleProperty);
        set => SetValue(DayVisibleProperty, value);
    }

    /// <summary>
    /// Defines the <see cref="MonthVisible"/> property.
    /// </summary>
    public static readonly StyledProperty<bool> MonthVisibleProperty = AvaloniaProperty.Register<
        Calendar,
        bool
    >(nameof(MonthVisible), true);

    /// <summary>
    /// Gets or sets a value indicating whether the user can choose a month.
    /// </summary>
    /// <remarks>
    /// When months are hidden, navigation skips the month selection grid.
    /// </remarks>
    public bool MonthVisible
    {
        get => GetValue(MonthVisibleProperty);
        set => SetValue(MonthVisibleProperty, value);
    }

    /// <summary>
    /// Defines the <see cref="YearVisible"/> property.
    /// </summary>
    public static readonly StyledProperty<bool> YearVisibleProperty = AvaloniaProperty.Register<
        Calendar,
        bool
    >(nameof(YearVisible), true);

    /// <summary>
    /// Gets or sets a value indicating whether the user can choose a year.
    /// </summary>
    /// <remarks>
    /// When years are hidden, day and month navigation stays within the active year.
    /// </remarks>
    public bool YearVisible
    {
        get => GetValue(YearVisibleProperty);
        set => SetValue(YearVisibleProperty, value);
    }
}
