using System.Globalization;
using Asv.Modeling;
using Avalonia.Controls;
using Material.Icons;
using ObservableCollections;
using R3;

namespace Asv.Avalonia.Example;

public sealed class CalendarPageViewModelConfig
{
    public string? CultureName { get; set; }
    public string? CalendarName { get; set; }
    public int WeekStartIndex { get; set; }
    public CalendarSelectionMode SelectionMode { get; set; } = CalendarSelectionMode.SingleDate;
    public bool DayVisible { get; set; } = true;
    public bool MonthVisible { get; set; } = true;
    public bool YearVisible { get; set; } = true;
    public bool IsTodayHighlighted { get; set; } = true;
    public bool AllowTapRangeSelection { get; set; } = true;
    public bool ShowAdjacentMonthDays { get; set; }
    public DateTime DisplayDate { get; set; } = DateTime.Today;
    public CalendarMode DisplayMode { get; set; } = CalendarMode.Month;
    public DateTime[] SelectedDates { get; set; } = [];
    public bool HasExampleBlackout { get; set; }
    public bool BlockMarch9 { get; set; }
}

public sealed class CalendarPageViewModel : ControlsGallerySubPage
{
    public const string PageId = "calendar";
    public const MaterialIconKind PageIcon = MaterialIconKind.CalendarMonth;

    private readonly ObservableList<DateTime> _selectedDates = [];
    private readonly ObservableList<CalendarDateRange> _blackoutDates = [];
    private readonly CalendarDateRange _exampleBlackout = new(new DateTime(2027, 3, 11));
    private bool _isRestoringLayout;

    public CalendarPageViewModel(ITreeSubPageContext<IControlsGalleryPage> context)
        : base(PageId, context)
    {
        Sample = new BindableReactiveProperty<CalendarSample>(Samples[0]).AddTo(ref DisposableBag);
        WeekStartIndex = new BindableReactiveProperty<int>(0).AddTo(ref DisposableBag);
        SelectionMode = new BindableReactiveProperty<CalendarSelectionMode>(
            CalendarSelectionMode.SingleDate
        ).AddTo(ref DisposableBag);
        DayVisible = new BindableReactiveProperty<bool>(true).AddTo(ref DisposableBag);
        MonthVisible = new BindableReactiveProperty<bool>(true).AddTo(ref DisposableBag);
        YearVisible = new BindableReactiveProperty<bool>(true).AddTo(ref DisposableBag);
        IsTodayHighlighted = new BindableReactiveProperty<bool>(true).AddTo(ref DisposableBag);
        AllowTapRangeSelection = new BindableReactiveProperty<bool>(true).AddTo(ref DisposableBag);
        ShowAdjacentMonthDays = new BindableReactiveProperty<bool>(false).AddTo(ref DisposableBag);
        DisplayDate = new BindableReactiveProperty<DateTime>(DateTime.Today).AddTo(
            ref DisposableBag
        );
        DisplayMode = new BindableReactiveProperty<CalendarMode>(CalendarMode.Month).AddTo(
            ref DisposableBag
        );
        SelectedDates = _selectedDates.ToWritableNotifyCollectionChanged().AddTo(ref DisposableBag);
        BlackoutDates = _blackoutDates.ToNotifyCollectionChangedSlim().AddTo(ref DisposableBag);
        BlockMarch9 = new BindableReactiveProperty<bool>(false).AddTo(ref DisposableBag);
        var conflict = new CalendarDateRange(new DateTime(2027, 3, 9));
        BlockMarch9
            .Subscribe(blocked =>
            {
                if (blocked)
                {
                    _blackoutDates.Add(conflict);
                }
                else
                {
                    _blackoutDates.Remove(conflict);
                }
            })
            .AddTo(ref DisposableBag);

        Sample.Subscribe(ApplySample).AddTo(ref DisposableBag);
        FirstDayOfWeek = Sample
            .CombineLatest(
                WeekStartIndex,
                (sample, index) =>
                    index > 0
                        ? (DayOfWeek)(index - 1)
                        : sample.Culture.DateTimeFormat.FirstDayOfWeek
            )
            .ToBindableReactiveProperty()
            .AddTo(ref DisposableBag);
        IsRange = SelectionMode
            .Select(mode =>
                mode is CalendarSelectionMode.SingleRange or CalendarSelectionMode.MultipleRange
            )
            .ToBindableReactiveProperty()
            .AddTo(ref DisposableBag);
        ShowRangeHint = SelectionMode
            .Select(mode => mode == CalendarSelectionMode.MultipleRange)
            .ToBindableReactiveProperty()
            .AddTo(ref DisposableBag);
        var selectedDate = _selectedDates
            .ObserveChanged()
            .Select(_ => _selectedDates.Count == 0 ? (DateTime?)null : _selectedDates[0].Date)
            .ToBindableReactiveProperty()
            .AddTo(ref DisposableBag);
        SelectedDate = selectedDate;
        LocalizedDate = selectedDate
            .CombineLatest(Sample, FormatLocalized)
            .ToBindableReactiveProperty()
            .AddTo(ref DisposableBag);
        SelectedValue = selectedDate
            .Select(date => date.HasValue ? FormatDate(date.Value) : "—")
            .ToBindableReactiveProperty<string>()
            .AddTo(ref DisposableBag);
        DisplayValue = DisplayDate
            .Select(FormatDate)
            .ToBindableReactiveProperty<string>()
            .AddTo(ref DisposableBag);
        ClearCommand = selectedDate
            .Select(date => date.HasValue)
            .ToReactiveCommand(_ => _selectedDates.Clear())
            .AddTo(ref DisposableBag);
        TodayCommand = Observable
            .CombineLatest(
                selectedDate,
                MonthVisible,
                YearVisible,
                (date, month, year) => !date.HasValue || (month && year)
            )
            .ToReactiveCommand(_ => ShowToday())
            .AddTo(ref DisposableBag);
        ResetCommand = new ReactiveCommand(_ => Reset()).AddTo(ref DisposableBag);
        ShowExampleCommand = new ReactiveCommand(_ => ShowExample()).AddTo(ref DisposableBag);
        RegisterLayout();
    }

    public static CalendarSelectionMode[] Modes => Enum.GetValues<CalendarSelectionMode>();
    public static string[] WeekStarts =>
        [RS.CalendarPage_Default, .. CultureInfo.CurrentUICulture.DateTimeFormat.DayNames];

    public IReadOnlyList<CalendarSample> Samples { get; } = CalendarSample.CreateSamples();
    public BindableReactiveProperty<CalendarSample> Sample { get; }
    public BindableReactiveProperty<int> WeekStartIndex { get; }
    public BindableReactiveProperty<CalendarSelectionMode> SelectionMode { get; }
    public BindableReactiveProperty<bool> DayVisible { get; }
    public BindableReactiveProperty<bool> MonthVisible { get; }
    public BindableReactiveProperty<bool> YearVisible { get; }
    public BindableReactiveProperty<bool> IsTodayHighlighted { get; }
    public BindableReactiveProperty<bool> AllowTapRangeSelection { get; }
    public BindableReactiveProperty<bool> ShowAdjacentMonthDays { get; }
    public BindableReactiveProperty<DateTime> DisplayDate { get; }
    public BindableReactiveProperty<CalendarMode> DisplayMode { get; }
    public IList<DateTime> SelectedDates { get; }
    public IReadOnlyBindableReactiveProperty<DateTime?> SelectedDate { get; }
    public IReadOnlyBindableReactiveProperty<DayOfWeek> FirstDayOfWeek { get; }
    public IReadOnlyBindableReactiveProperty<bool> IsRange { get; }
    public IReadOnlyBindableReactiveProperty<bool> ShowRangeHint { get; }
    public IReadOnlyBindableReactiveProperty<string?> LocalizedDate { get; }
    public IReadOnlyBindableReactiveProperty<string> SelectedValue { get; }
    public IReadOnlyBindableReactiveProperty<string> DisplayValue { get; }
    public NotifyCollectionChangedSynchronizedViewList<CalendarDateRange> BlackoutDates { get; }
    public BindableReactiveProperty<bool> BlockMarch9 { get; }

    public ReactiveCommand TodayCommand { get; }
    public ReactiveCommand ResetCommand { get; }
    public ReactiveCommand ClearCommand { get; }
    public ReactiveCommand ShowExampleCommand { get; }

    private void RegisterLayout()
    {
        var changes = Observable.Merge(
            Changed(Sample),
            Changed(WeekStartIndex),
            Changed(SelectionMode),
            Changed(DayVisible),
            Changed(MonthVisible),
            Changed(YearVisible),
            Changed(IsTodayHighlighted),
            Changed(AllowTapRangeSelection),
            Changed(ShowAdjacentMonthDays),
            Changed(DisplayDate),
            Changed(DisplayMode),
            _selectedDates
                .ObserveChanged()
                .Where(_ => !_isRestoringLayout)
                .Select(_ => Unit.Default)
                .ThrottleLastFrame(1),
            _blackoutDates.ObserveChanged().Select(_ => Unit.Default)
        );
        Layout
            .Register(
                nameof(CalendarPageViewModel),
                LoadLayout,
                SaveLayout,
                changes.Where(_ => !_isRestoringLayout)
            )
            .AddTo(ref DisposableBag);
        Layout.LoadWhenRootAttached(RootTracking).AddTo(ref DisposableBag);

        static Observable<Unit> Changed<T>(Observable<T> property) =>
            property.Skip(1).Select(_ => Unit.Default);
    }

    private CalendarPageViewModelConfig SaveLayout() =>
        new()
        {
            CultureName = Sample.Value.Culture.Name,
            CalendarName = Sample.Value.Culture.DateTimeFormat.Calendar.GetType().Name,
            WeekStartIndex = WeekStartIndex.Value,
            SelectionMode = SelectionMode.Value,
            DayVisible = DayVisible.Value,
            MonthVisible = MonthVisible.Value,
            YearVisible = YearVisible.Value,
            IsTodayHighlighted = IsTodayHighlighted.Value,
            AllowTapRangeSelection = AllowTapRangeSelection.Value,
            ShowAdjacentMonthDays = ShowAdjacentMonthDays.Value,
            DisplayDate = DisplayDate.Value,
            DisplayMode = DisplayMode.Value,
            SelectedDates = [.. _selectedDates],
            HasExampleBlackout = _blackoutDates.Contains(_exampleBlackout),
            BlockMarch9 = BlockMarch9.Value,
        };

    private void LoadLayout(CalendarPageViewModelConfig config)
    {
        var sample = Samples.FirstOrDefault(s =>
            s.Culture.Name == config.CultureName
            && s.Culture.DateTimeFormat.Calendar.GetType().Name == config.CalendarName
        );
        if (sample == null)
        {
            return;
        }

        _isRestoringLayout = true;
        try
        {
            // Switching samples resets the dates, display mode and blackout ranges.
            Sample.Value = sample;
            WeekStartIndex.Value = config.WeekStartIndex;
            SelectionMode.Value = config.SelectionMode;
            DayVisible.Value = config.DayVisible;
            MonthVisible.Value = config.MonthVisible;
            YearVisible.Value = config.YearVisible;
            IsTodayHighlighted.Value = config.IsTodayHighlighted;
            AllowTapRangeSelection.Value = config.AllowTapRangeSelection;
            ShowAdjacentMonthDays.Value = config.ShowAdjacentMonthDays;
            DisplayDate.Value = config.DisplayDate;
            DisplayMode.Value = config.DisplayMode;
            _selectedDates.Clear();
            _selectedDates.AddRange(config.SelectedDates);
            ClearBlackouts();
            if (config.HasExampleBlackout)
            {
                _blackoutDates.Add(_exampleBlackout);
            }
            BlockMarch9.Value = config.BlockMarch9;
        }
        finally
        {
            _isRestoringLayout = false;
        }
    }

    private void ClearBlackouts()
    {
        BlockMarch9.Value = false;
        _blackoutDates.Clear();
    }

    private void ApplySample(CalendarSample sample)
    {
        _selectedDates.Clear();
        ClearBlackouts();
        var calendar = sample.Culture.DateTimeFormat.Calendar;
        DisplayDate.Value = calendar switch
        {
            JapaneseCalendar => new DateTime(1989, 1, 8),
            HebrewCalendar => calendar.ToDateTime(5787, 1, 1, 0, 0, 0, 0),
            _ => DateTime.Today,
        };
        DisplayMode.Value =
            calendar is HebrewCalendar && MonthVisible.Value ? CalendarMode.Year : DetailMode;
    }

    private CalendarMode DetailMode =>
        DayVisible.Value ? CalendarMode.Month
        : MonthVisible.Value ? CalendarMode.Year
        : CalendarMode.Decade;

    private void ShowToday()
    {
        DisplayDate.Value = DateTime.Today;
        DisplayMode.Value = DetailMode;
    }

    private void Reset()
    {
        _selectedDates.Clear();
        ClearBlackouts();
        DayVisible.Value = MonthVisible.Value = YearVisible.Value = true;
        SelectionMode.Value = CalendarSelectionMode.SingleDate;
        IsTodayHighlighted.Value = AllowTapRangeSelection.Value = true;
        ShowAdjacentMonthDays.Value = false;
        WeekStartIndex.Value = 0;
        Sample.Value = Samples[0];
        ShowToday();
    }

    private void ShowExample()
    {
        Reset();
        Sample.Value = Samples.First(s => s.Culture.DateTimeFormat.Calendar is GregorianCalendar);
        SelectionMode.Value = CalendarSelectionMode.MultipleRange;
        DisplayDate.Value = new DateTime(2027, 3, 5);
        _blackoutDates.Add(_exampleBlackout);
        _selectedDates.AddRange(
            Enumerable
                .Range(5, 13)
                .Select(day => new DateTime(2027, 3, day))
                .Where(day => day != _exampleBlackout.Start)
        );
    }

    private static string FormatDate(DateTime date) =>
        date.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);

    private static string? FormatLocalized(DateTime? selected, CalendarSample sample)
    {
        if (selected is not { } date)
        {
            return null;
        }
        var format = sample.Culture.DateTimeFormat;
        var pattern = format.LongDatePattern;
        if (format.Calendar.Eras.Length > 1 && !pattern.Contains('g'))
        {
            pattern = "gg " + pattern;
        }
        try
        {
            return date.ToString(pattern, sample.Culture);
        }
        catch (ArgumentException) when (format.Calendar is JapaneseCalendar)
        {
            // ICU can omit an era for dates at the start of the supported range.
            return FormatDate(date);
        }
    }
}
