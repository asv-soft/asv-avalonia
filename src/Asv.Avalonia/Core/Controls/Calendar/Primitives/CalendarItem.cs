using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Metadata;
using Avalonia.Controls.Primitives;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Layout;
using Avalonia.VisualTree;

namespace Asv.Avalonia;

/// <summary>
/// Presents the navigation header and date grids in a <see cref="Calendar"/> template.
/// </summary>
/// <remarks>
/// The calendar connects to this control through the <c>PART_CalendarItem</c> template part.
/// </remarks>
[TemplatePart("PART_PreviousButton", typeof(Button))]
[TemplatePart("PART_NextButton", typeof(Button))]
[TemplatePart("PART_MonthView", typeof(Grid))]
[TemplatePart("PART_MonthButton", typeof(Button))]
[TemplatePart("PART_YearButton", typeof(Button))]
[TemplatePart("PART_YearView", typeof(Grid))]
[TemplatePart("PART_Weekdays", typeof(Grid))]
public sealed class CalendarItem : TemplatedControl
{
    private Button? _previous;
    private Button? _next;
    private Button? _month;
    private Button? _year;
    private Grid? _periods;
    private Grid? _days;
    private Grid? _titles;

    private (IPointer Pointer, DateTime? Day)? _press;
    private KeyModifiers _modifiers;

    internal Calendar? Owner { get; set; }

    /// <summary>
    /// Initializes a new instance of the <see cref="CalendarItem"/> class.
    /// </summary>
    public CalendarItem()
    {
        AddHandler(Button.ClickEvent, HandleClick);
        AddHandler(PointerPressedEvent, Press, RoutingStrategies.Tunnel);
        AddHandler(PointerReleasedEvent, Release, RoutingStrategies.Tunnel);
    }

    private void Press(object? sender, PointerPressedEventArgs e)
    {
        _modifiers = e.KeyModifiers;
        _press = e.GetCurrentPoint(this).Properties.IsLeftButtonPressed
            ? (e.Pointer, HitDay(e))
            : null;
    }

    internal void CancelPress()
    {
        var pointer = _press?.Pointer;
        _press = null;
        _modifiers = default;

        // The button can still raise Click on release after the drag start is cleared.
        if (pointer?.Captured is Visual captured && this.IsVisualAncestorOf(captured))
        {
            pointer.Capture(null);
        }
    }

    private DateTime? HitDay(PointerEventArgs e)
    {
        var hit = this.InputHitTest(e.GetPosition(this)) as Visual;
        var day = hit?.FindAncestorOfType<CalendarDayButton>(true);
        return day is { IsEffectivelyEnabled: true, DataContext: DateTime date } ? date : null;
    }

    private void Release(object? sender, PointerReleasedEventArgs e)
    {
        var pressed = _press?.Day;
        _press = null;
        if (
            Owner is { Selection.IsRange: true } owner
            && pressed is { } start
            && HitDay(e) is { } end
            && end != start
        )
        {
            owner.Choose(end, _modifiers, start);
        }
    }

    /// <inheritdoc/>
    protected override void OnApplyTemplate(TemplateAppliedEventArgs e)
    {
        base.OnApplyTemplate(e);
        _previous = e.NameScope.Find<Button>("PART_PreviousButton");
        _next = e.NameScope.Find<Button>("PART_NextButton");
        _month = e.NameScope.Find<Button>("PART_MonthButton");
        _year = e.NameScope.Find<Button>("PART_YearButton");
        _periods = e.NameScope.Find<Grid>("PART_YearView");
        _days = e.NameScope.Find<Grid>("PART_MonthView");
        _titles = e.NameScope.Find<Grid>("PART_Weekdays");
        if (_titles != null && _days != null)
        {
            for (var i = 0; i < 7; i++)
            {
                var title = new TextBlock
                {
                    HorizontalAlignment = HorizontalAlignment.Center,
                    VerticalAlignment = VerticalAlignment.Center,
                    FontSize = 11,
                    Opacity = 0.55,
                };
                Grid.SetColumn(title, i);
                _titles.Children.Add(title);
            }

            for (var i = 0; i < 42; i++)
            {
                var day = new CalendarDayButton();
                Grid.SetColumn(day, i % 7);
                Grid.SetRow(day, i / 7);
                _days.Children.Add(day);
            }
        }

        Refresh();
    }

    private void HandleClick(object? sender, RoutedEventArgs e)
    {
        if (
            Owner is not { } owner
            || e.Source is not Button { IsEffectivelyVisible: true, IsEffectivelyEnabled: true }
        )
        {
            return;
        }

        owner.Focus();
        if (e.Source is CalendarDayButton { DataContext: DateTime date })
        {
            owner.Choose(date, _modifiers);
        }
        else if (e.Source is CalendarButton { DataContext: DateTime period })
        {
            owner.EnterPeriod(period, _modifiers);
        }
        else if (e.Source == _month)
        {
            owner.Open(CalendarMode.Year);
        }
        else if (e.Source == _year && owner.DisplayMode != CalendarMode.Decade)
        {
            owner.Open(CalendarMode.Decade);
        }
        else if (e.Source == _previous || e.Source == _next)
        {
            if (owner.Step(e.Source == _next ? 1 : -1) is { } target)
            {
                owner.Browse(target);
            }
        }
    }

    internal void Refresh()
    {
        if (
            Owner is not { } owner
            || _days == null
            || _titles == null
            || _month == null
            || _year == null
            || _previous == null
            || _next == null
        )
        {
            return;
        }

        var strategy = owner.Strategy;
        var date = owner.DisplayDate.Date;
        var first = strategy.GetMonthPeriod(date).Start;
        var format = owner.Culture.DateTimeFormat;
        _previous.IsEnabled = owner.Step(-1) != null;
        _next.IsEnabled = owner.Step(1) != null;
        _previous.IsVisible = _next.IsVisible = owner.CanStep;
        var days = owner.DisplayMode == CalendarMode.Month;
        var years = owner.DisplayMode == CalendarMode.Decade;
        _month.IsVisible = days && owner.MonthVisible;
        _year.IsVisible = owner.YearVisible;
        _month.Content = owner.Culture.TextInfo.ToTitleCase(strategy.FormatDate(first, "MMMM"));
        _year.Content = days
            ? strategy.GetYearLabel(first)
            : strategy.GetYearLabel(strategy.GetYearPeriod(date));
        _year.Classes.Set("plain", years);
        _year.IsHitTestVisible = !years;
        _days.IsVisible = _titles.IsVisible = days;
        if (_periods != null)
        {
            _periods.IsVisible = !days;
        }
        if (!days)
        {
            RefreshPeriods(owner, years);
            return;
        }

        var start = (int)owner.FirstDayOfWeek;
        for (var i = 0; i < 7; i++)
        {
            ((TextBlock)_titles.Children[i]).Text = format.ShortestDayNames[(start + i) % 7];
        }

        var index = 0;
        foreach (
            var day in CalendarGrid.BuildDays(
                strategy,
                date,
                owner.FirstDayOfWeek,
                owner.ShowAdjacentMonthDays
            )
        )
        {
            var button = (CalendarDayButton)_days.Children[index++];
            button.Update(owner, day);
        }
        while (index < _days.Children.Count)
        {
            _days.Children[index++].IsVisible = false;
        }
    }

    private void RefreshPeriods(Calendar owner, bool years)
    {
        if (_periods == null || _year == null)
        {
            return;
        }

        var firstLabel = string.Empty;
        var lastLabel = string.Empty;
        var index = 0;
        var periods = years
            ? CalendarGrid.BuildYears(owner.Strategy, owner.DisplayDate)
            : CalendarGrid.BuildMonths(owner.Strategy, owner.DisplayDate);
        foreach (var cell in periods)
        {
            if (index == _periods.Children.Count)
            {
                var button = new CalendarButton();
                Grid.SetColumn(button, index % 3);
                Grid.SetRow(button, index / 3);
                _periods.Children.Add(button);
            }
            if (years && cell.Period.HasValue && !cell.IsAdjacent)
            {
                firstLabel = firstLabel.Length == 0 ? cell.Label : firstLabel;
                lastLabel = cell.Label;
            }
            ((CalendarButton)_periods.Children[index++]).Update(owner, cell);
        }
        while (index < _periods.Children.Count)
        {
            _periods.Children[index++].IsVisible = false;
        }
        if (years)
        {
            _year.Content = $"{firstLabel} – {lastLabel}";
        }
    }
}
