using System.Globalization;
using Avalonia;
using Avalonia.Automation.Peers;
using Avalonia.Controls;
using Avalonia.Controls.Metadata;
using Avalonia.Controls.Primitives;
using Avalonia.Data;

namespace Asv.Avalonia;

/// <summary>
/// Displays a calendar for browsing dates and selecting a day or ranges of days.
/// </summary>
/// <remarks>
/// <see cref="DayVisible"/>, <see cref="MonthVisible"/> and <see cref="YearVisible"/>
/// control which parts of a date the user can choose. Each selected value remains a complete date.
/// </remarks>
[PseudoClasses(":invalid-selection")]
[TemplatePart("PART_Root", typeof(Panel))]
[TemplatePart("PART_CalendarItem", typeof(CalendarItem))]
public partial class Calendar : TemplatedControl
{
    private CalendarItem? _item;
    private DataContextUpdate? _update;
    private DataContextUpdate? _pendingDisplay;

    private sealed class DataContextUpdate(Calendar calendar)
    {
        public DateTime Display { get; } = calendar.DisplayDate;
        public bool HasDisplayInput { get; set; }

        // Nested changes share the last published mode until display completion.
        public CalendarMode Mode { get; } =
            calendar._update?.Mode ?? calendar._pendingDisplay?.Mode ?? calendar.DisplayMode;
        public bool HasContextChange { get; set; }
        public EventArgs? DeferredContextChange { get; set; }
        public IList<DateTime>? Dates { get; set; }
        public bool IsLocal { get; set; }
        public Optional<DateTime?> Date { get; set; }
        public List<(DateTime Start, DateTime End)>? Ranges { get; set; }
        public IList<DateTime> Source => Dates ?? calendar.Selection.SelectedDates;
    }

    static Calendar()
    {
        FocusableProperty.OverrideDefaultValue<Calendar>(true);
    }

    /// <summary>
    /// Initializes a new instance of the <see cref="Calendar"/> class.
    /// </summary>
    public Calendar()
    {
        _navigation = new CalendarNavigation(Context);

        // An outgoing list edit must not supply the scalar for the incoming context.
        Selection = new CalendarSelection(Context, canRefreshSource: () => _update == null);
        _publishedDates = Selection.SelectedDates;

        // Derived controls can override property defaults without raising change notifications.
        Selection.SetMode(SelectionMode);
        Context.SetVisibleParts(DayVisible, MonthVisible, YearVisible);
        Selection.SetDate(SelectedDate);
        UpdateBounds();
        NormalizeDisplayMode();
        Context.CalendarChanged += OnCalendarChanged;

        Selection.Synchronizing += OnSelectionSynchronizing;
        Selection.Invalidated += RefreshSelection;
        Selection.Changed += OnSelectionChanged;
        SetCurrentValue(DisplayDateProperty, DateTime.Today);
        CoerceValue(FirstDayOfWeekProperty);
    }

    internal CalendarContext Context { get; } = new(CultureInfo.CurrentCulture);
    internal CalendarSelection Selection { get; }
    internal CalendarStrategy Strategy => Context.Strategy;

    /// <inheritdoc/>
    protected override AutomationPeer OnCreateAutomationPeer() => new CalendarAutomationPeer(this);

    /// <inheritdoc/>
    protected override void OnApplyTemplate(TemplateAppliedEventArgs e)
    {
        base.OnApplyTemplate(e);
        if (_item is not null)
        {
            _item.Owner = null;
        }

        _item = e.NameScope.Find<CalendarItem>("PART_CalendarItem");
        if (_item is not null)
        {
            _item.Owner = this;
            _item.Refresh();
        }
    }

    /// <inheritdoc/>
    protected override void OnDataContextBeginUpdate()
    {
        base.OnDataContextBeginUpdate();
        BeginContextUpdate();
    }

    private DataContextUpdate BeginContextUpdate()
    {
        _update = new DataContextUpdate(this);
        _pendingDisplay = null;
        Selection.ResetRange();
        _item?.CancelPress();
        return _update;
    }

    /// <inheritdoc/>
    protected override void OnDataContextChanged(EventArgs e)
    {
        // Avalonia skips BeginUpdate for nested changes and after a failed EndUpdate.
        var update = _update is { HasContextChange: false } pending
            ? pending
            : BeginContextUpdate();
        update.HasContextChange = true;

        // Avalonia raises this event before the list binding receives PropertyChanged.
        if (BindingOperations.GetBindingExpressionBase(this, SelectedDatesProperty) != null)
        {
            update.DeferredContextChange = e;
            return;
        }
        base.OnDataContextChanged(e);
    }

    /// <inheritdoc/>
    protected override void OnDataContextEndUpdate()
    {
        base.OnDataContextEndUpdate();
        if (_update is not { } update)
        {
            return;
        }

        try
        {
            if (update.DeferredContextChange is { } change)
            {
                base.OnDataContextChanged(change);
            }
        }
        finally
        {
            // A nested context change can finish this update inside the event handler.
            if (_update == update)
            {
                ApplyContext(update);
            }
        }
    }

    private void ApplyContext(DataContextUpdate update)
    {
        try
        {
            _anchor = null;
            _returnMode = default;
            Context.SetVisibleParts(DayVisible, MonthVisible, YearVisible);
            NormalizeDisplayMode();
            if (_update != update)
            {
                return;
            }
            update.Date = ResolveSelectedDate(update);
            if (_update != update)
            {
                return;
            }

            Selection.SetMode(SelectionMode);
            ValidateSourceOrRecover(update);
            PrepareSelectionBounds(update);
        }
        finally
        {
            if (_update == update)
            {
                _update = null;
            }
        }

        Selection.AttachSource(update.Source, update.IsLocal);
        _pendingDisplay = update;
        Selection.ApplySelection(update.Date, update.Ranges);
    }

    private void ValidateSourceOrRecover(DataContextUpdate update)
    {
        if (update.Dates == null)
        {
            return;
        }

        try
        {
            CalendarSelectionStore.ValidateSource(update.Dates);
        }
        catch (NotSupportedException) when (_update == update)
        {
            // Keep the attached selection and clamp the display before observers can redraw it.
            _update = null;
            UpdateBounds();
            SetCurrentValue(DisplayDateProperty, ClampDisplayDate(DisplayDate));
            UpdateSelectionValidity();
            _item?.Refresh();
            throw;
        }
    }

    private void CompleteDisplay()
    {
        if (_pendingDisplay is { } update)
        {
            _pendingDisplay = null;
            ApplyDisplay(update);
        }
    }

    private void ApplyDisplay(DataContextUpdate update)
    {
        NotifyDisplayModeChanged(update.Mode);

        // A mode observer can queue display input for a newer context.
        if (_pendingDisplay != null)
        {
            return;
        }

        // TwoWay may skip an equal input that the previous bounds clamped.
        if (
            update.HasDisplayInput
            || BindingOperations.GetBindingExpressionBase(this, DisplayDateProperty) != null
        )
        {
            CoerceValue(DisplayDateProperty);
        }
        else
        {
            // The stored input may predate a previous clamp.
            SetCurrentValue(DisplayDateProperty, ClampDisplayDate(DisplayDate));
        }
        _item?.Refresh();
    }

    private void NormalizeDisplayMode()
    {
        if (!_navigation.IsModeVisible(DisplayMode))
        {
            SetCurrentValue(DisplayModeProperty, Detail);
        }
    }

    private DateTime CoerceDisplayDate(DateTime date)
    {
        if ((_update ?? _pendingDisplay) is { } update)
        {
            update.HasDisplayInput = true;
            return _update?.Display ?? DisplayDate;
        }
        return ClampDisplayDate(date);
    }

    private DateTime? CoerceSelectedDate(DateTime? date)
    {
        if (_update is { } update)
        {
            // Publish the scalar only after the incoming list has replaced the old source.
            update.Date = date?.Date;
            update.Ranges = null;
            return Selection.SelectedDate;
        }
        return date?.Date;
    }

    private Optional<DateTime?> ResolveSelectedDate(DataContextUpdate update)
    {
        if (update.Date.HasValue)
        {
            return update.Date;
        }
        var binding = BindingOperations.GetBindingExpressionBase(this, SelectedDateProperty);
        if (binding != null && update.Dates == null && Selection.HasLocalSource)
        {
            // Only a scalar-only binding resets the local range when TwoWay skips an equal input.
            if (update.Ranges == null)
            {
                binding.UpdateTarget();
            }
            return update.Date.GetValueOrDefault(SelectedDate);
        }
        return default;
    }

    private void OnCalendarChanged()
    {
        _anchor = null;
        Selection.ResetRange();
        if (_update == null && _pendingDisplay == null)
        {
            SetCurrentValue(DisplayDateProperty, ClampDisplayDate(DisplayDate));
        }
    }

    /// <inheritdoc/>
    protected override void OnPropertyChanged(AvaloniaPropertyChangedEventArgs change)
    {
        base.OnPropertyChanged(change);

        // Changing the first day of the week can redraw the grid with the new calendar.
        if (
            _update == null
            && (
                change.Property == DisplayDateStartProperty
                || change.Property == DisplayDateEndProperty
                || change.Property == CultureProperty
            )
        )
        {
            UpdateBounds();
            if (_pendingDisplay == null)
            {
                SetCurrentValue(DisplayDateProperty, ClampDisplayDate(DisplayDate));
            }
        }

        if (
            change.Property == CultureProperty
            && !this.GetBaseValue(FirstDayOfWeekProperty).HasValue
        )
        {
            SetCurrentValue(FirstDayOfWeekProperty, CultureWeekStart);
        }
        if (_update != null)
        {
            return;
        }
        if (change.Property == SelectedDateProperty)
        {
            Selection.SetDate(SelectedDate);
        }
        else if (change.Property == SelectionModeProperty)
        {
            _anchor = null;
            _item?.CancelPress();
            Selection.SetMode(SelectionMode);
        }
        else if (change.Property == AllowTapRangeSelectionProperty)
        {
            Selection.ResetRange();
        }

        if (_pendingDisplay != null)
        {
            // Selection and limit observers can change navigation after the bindings ran.
            if (
                change.Property == DayVisibleProperty
                || change.Property == MonthVisibleProperty
                || change.Property == YearVisibleProperty
            )
            {
                Context.SetVisibleParts(DayVisible, MonthVisible, YearVisible);
                SetCurrentValue(DisplayModeProperty, Detail);
            }
            else if (change.Property == DisplayModeProperty)
            {
                NormalizeDisplayMode();
            }
            return;
        }

        if (
            change.Property.OwnerType == typeof(Calendar)
            && change.Property != HasInvalidSelectionProperty
            && change.Property != BlackoutDatesSourceProperty
        )
        {
            NavigationChanged(change);
            _item?.Refresh();
        }
    }
}
