using System.Globalization;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Metadata;
using Avalonia.Controls.Primitives;
using Avalonia.Data.Converters;
using Avalonia.Threading;
using Avalonia.VisualTree;

namespace Asv.Avalonia;

/// <summary>Shares calendar date editing across pickers with different typed values.</summary>
[TemplatePart("PART_Calendar", typeof(CalendarEditor))]
public abstract class CalendarPickerBase : DatePickerBase
{
    private CalendarEditor? _calendar;
    private ITimer? _midnightTimer;

    internal TimeProvider Clock { get; init; } = TimeProvider.System;

    /// <summary>Allows the binding to apply queued model changes before resolving hidden parts.</summary>
    internal event Action? ResolvingDate;

    public static readonly StyledProperty<bool> UseRelativeDatesProperty =
        AvaloniaProperty.Register<CalendarPickerBase, bool>(nameof(UseRelativeDates));

    /// <summary>Shows yesterday, today and tomorrow relative to the system's local day. Off by default.</summary>
    /// <remarks>Only applies to complete dates at rest. An explicit text converter takes precedence.</remarks>
    public bool UseRelativeDates
    {
        get => GetValue(UseRelativeDatesProperty);
        set => SetValue(UseRelativeDatesProperty, value);
    }

    private bool CanShowRelativeDates =>
        UseRelativeDates && Parts == DateParts.All && TextConverter is null;

    public static readonly StyledProperty<DateParts> PartsProperty =
        CalendarEditor.PartsProperty.AddOwner<CalendarPickerBase>();

    /// <summary>Only these components can change, regardless of the display format.</summary>
    public DateParts Parts
    {
        get => GetValue(PartsProperty);
        set => SetValue(PartsProperty, value);
    }

    public static readonly StyledProperty<DayOfWeek?> FirstDayOfWeekProperty =
        CalendarEditor.FirstDayOfWeekProperty.AddOwner<CalendarPickerBase>();

    /// <summary>Overrides the first weekday defined by the culture.</summary>
    public DayOfWeek? FirstDayOfWeek
    {
        get => GetValue(FirstDayOfWeekProperty);
        set => SetValue(FirstDayOfWeekProperty, value);
    }

    public static readonly StyledProperty<bool> IsTodayHighlightedProperty =
        CalendarEditor.IsTodayHighlightedProperty.AddOwner<CalendarPickerBase>();

    /// <summary>Marks today independently of the current selection.</summary>
    public bool IsTodayHighlighted
    {
        get => GetValue(IsTodayHighlightedProperty);
        set => SetValue(IsTodayHighlightedProperty, value);
    }

    public static readonly StyledProperty<DateOnly?> MinDateProperty =
        CalendarEditor.MinDateProperty.AddOwner<CalendarPickerBase>();

    /// <summary>First selectable day. Navigation remains unrestricted.</summary>
    public DateOnly? MinDate
    {
        get => GetValue(MinDateProperty);
        set => SetValue(MinDateProperty, value);
    }

    public static readonly StyledProperty<DateOnly?> MaxDateProperty =
        CalendarEditor.MaxDateProperty.AddOwner<CalendarPickerBase>();

    /// <summary>Last selectable day. Navigation remains unrestricted.</summary>
    public DateOnly? MaxDate
    {
        get => GetValue(MaxDateProperty);
        set => SetValue(MaxDateProperty, value);
    }

    public static readonly StyledProperty<
        IReadOnlyList<(DateOnly Start, DateOnly End)>
    > BlackoutDatesProperty = CalendarEditor.BlackoutDatesProperty.AddOwner<CalendarPickerBase>();

    /// <summary>Inclusive exclusions. Assign a new list to refresh the visible days.</summary>
    public IReadOnlyList<(DateOnly Start, DateOnly End)> BlackoutDates
    {
        get => GetValue(BlackoutDatesProperty);
        set => SetValue(BlackoutDatesProperty, value);
    }

    public static readonly StyledProperty<IValueConverter?> TextConverterProperty =
        AvaloniaProperty.Register<CalendarPickerBase, IValueConverter?>(nameof(TextConverter));

    /// <summary>
    /// Overrides both formats with a two-way conversion between <see cref="DateOnly"/> and text.
    /// Return <see cref="AvaloniaProperty.UnsetValue"/> for invalid input.
    /// </summary>
    public IValueConverter? TextConverter
    {
        get => GetValue(TextConverterProperty);
        set => SetValue(TextConverterProperty, value);
    }

    /// <summary>Reads the calendar components of the typed value and its default on demand.</summary>
    protected abstract (DateOnly? Selected, DateOnly? Default) GetCalendarDates();

    private protected bool SetTimestamp<T>(
        DirectPropertyBase<T> property,
        ref T storage,
        T value,
        IEqualityComparer<T> comparer
    )
    {
        if (comparer.Equals(storage, value))
        {
            return false;
        }

        var previous = storage;
        storage = value;
        RaisePropertyChanged(property, previous, value);
        RefreshCalendar();
        return true;
    }

    /// <summary>Updates the optional calendar without replacing pending text.</summary>
    protected void RefreshCalendar()
    {
        if (_calendar is { } calendar)
        {
            var (selected, fallback) = GetCalendarDates();
            calendar.SelectedDate = selected;
            calendar.DefaultDate = fallback;
        }
    }

    /// <summary>Extracts the calendar day without converting the source to a different time zone.</summary>
    internal static DateOnly? ToDateOnly(DateTime? value) =>
        value is { } date ? DateOnly.FromDateTime(date) : null;

    /// <summary>
    /// Writes the resolved day while preserving the remaining components.
    /// Returns false if the resulting timestamp cannot be represented.
    /// </summary>
    protected abstract bool TryApplyDate(DateOnly date);

    protected override void OnApplyTemplate(TemplateAppliedEventArgs e)
    {
        if (_calendar is not null)
        {
            _calendar.DateChosen -= OnDateChosen;
        }

        base.OnApplyTemplate(e);
        _calendar = e.NameScope.Find<CalendarEditor>("PART_Calendar");
        if (_calendar is not null)
        {
            _calendar.DateChosen += OnDateChosen;
            RefreshCalendar();
        }
    }

    protected override void OnPickerOpened()
    {
        RefreshCalendar();
        _calendar?.FocusSelection();
    }

    private void OnDateChosen(DateOnly? date)
    {
        ClosePicker();
        if (date is null)
        {
            Clear();
        }
        else if (
            TryApplySelection(GetEditSource(), date.Value, Culture ?? CultureInfo.CurrentCulture)
        )
        {
            ApplyValue();
        }
        else
        {
            ShowInputError();
        }
    }

    protected override string? FormatValue(bool editing) =>
        GetCalendarDates().Selected is { } date ? FormatDate(date, editing) : null;

    protected override string GetInputError()
    {
        var source = DatePickerValidator.GetSourceDate(GetCalendarDates());
        if (
            !DatePickerValidator.IsSupported(
                source,
                (Culture ?? CultureInfo.CurrentCulture).DateTimeFormat.Calendar
            )
        )
        {
            if (Parts != DateParts.All)
            {
                return RS.DatePicker_DateUnavailable;
            }

            source = DateOnly.FromDateTime(DateTime.Today);
        }

        return string.Format(RS.DatePicker_InvalidDate, FormatDate(source, true));
    }

    private DateOnly GetEditSource()
    {
        ResolvingDate?.Invoke();
        return DatePickerValidator.GetSourceDate(GetCalendarDates());
    }

    protected override bool TryApplyText(string text)
    {
        var source = GetEditSource();
        var culture = Culture ?? CultureInfo.CurrentCulture;
        return ParseDate(text, source, culture) is { } input
            && TryApplySelection(source, input, culture);
    }

    private bool TryApplySelection(DateOnly source, DateOnly input, CultureInfo culture) =>
        DatePickerValidator.TryResolve(
            source,
            input,
            Parts,
            culture.DateTimeFormat.Calendar,
            out var date
        )
        && DatePickerValidator.IsAllowed(date, MinDate, MaxDate, BlackoutDates ?? [])
        && TryApplyDate(date);

    private DateOnly? ParseDate(string text, DateOnly source, CultureInfo culture)
    {
        if (TextConverter is { } converter)
        {
            return converter.ConvertBack(text, typeof(DateOnly), null, culture) as DateOnly?;
        }

        return DatePickerFormatter.TryParse(
            text,
            GetFormat(true, culture),
            culture,
            Parts,
            source,
            out var input
        )
            ? input
            : null;
    }

    protected override void OnPropertyChanged(AvaloniaPropertyChangedEventArgs change)
    {
        base.OnPropertyChanged(change);
        if (change.Property == PartsProperty || change.Property == TextConverterProperty)
        {
            UpdateMidnightTimer();
            RefreshText();
        }
        else if (change.Property == UseRelativeDatesProperty)
        {
            UpdateMidnightTimer();
            RefreshDisplayText();
        }
    }

    protected override void OnAttachedToVisualTree(VisualTreeAttachmentEventArgs e)
    {
        base.OnAttachedToVisualTree(e);
        if (CanShowRelativeDates)
        {
            UpdateMidnightTimer();
            RefreshDisplayText();
        }
    }

    protected override void OnDetachedFromVisualTree(VisualTreeAttachmentEventArgs e)
    {
        _midnightTimer?.Dispose();
        _midnightTimer = null;
        base.OnDetachedFromVisualTree(e);
    }

    /// <summary>Schedule each local midnight separately because a day need not last 24 hours.</summary>
    private void UpdateMidnightTimer()
    {
        if (!CanShowRelativeDates || !this.IsAttachedToVisualTree())
        {
            _midnightTimer?.Dispose();
            _midnightTimer = null;
            return;
        }

        var now = Clock.GetLocalNow();
        var midnight = now.Date.AddDays(1);
        var zone = Clock.LocalTimeZone;
        var offset = zone.IsAmbiguousTime(midnight)
            ? zone.GetAmbiguousTimeOffsets(midnight).Max()
            : zone.GetUtcOffset(midnight);
        var delay = new DateTimeOffset(midnight, offset) - now;
        _midnightTimer ??= Clock.CreateTimer(
            _ => Dispatcher.UIThread.Post(OnMidnight),
            null,
            Timeout.InfiniteTimeSpan,
            Timeout.InfiniteTimeSpan
        );
        _midnightTimer.Change(delay, Timeout.InfiniteTimeSpan);
    }

    private void OnMidnight()
    {
        if (_midnightTimer is null)
        {
            return;
        }

        UpdateMidnightTimer();
        RefreshDisplayText();
    }

    private string FormatDate(DateOnly date, bool editing)
    {
        var culture = Culture ?? CultureInfo.CurrentCulture;
        if (!DatePickerValidator.IsSupported(date, culture.DateTimeFormat.Calendar))
        {
            return RS.DatePicker_DateUnavailable;
        }

        if (!editing && CanShowRelativeDates)
        {
            var today = DateOnly.FromDateTime(Clock.GetLocalNow().DateTime);
            if (DatePickerFormatter.GetRelativeLabel(date, today, Culture) is { } label)
            {
                return label;
            }
        }

        return TextConverter?.Convert(date, typeof(string), null, culture) as string
            ?? date.ToString(GetFormat(editing, culture), culture);
    }

    private string GetFormat(bool editing, CultureInfo culture) =>
        (editing ? EditFormat : null)
        ?? DisplayFormat
        ?? DatePickerFormatter.GetDefaultFormat(Parts, culture);
}
