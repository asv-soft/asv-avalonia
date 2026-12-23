using Asv.Avalonia.Example;
using Asv.Modeling;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Input;
using Avalonia.Threading;
using Avalonia.VisualTree;
using Microsoft.Extensions.DependencyInjection;
using R3;
using Xunit;

namespace Asv.Avalonia.Test;

public class CalendarGalleryTest
{
    [AvaloniaFact]
    public void RegisterControlsGallery_DefaultConfiguration_ResolvesCalendarMenuModelAndView()
    {
        // Arrange
        using var host = MockAppHost.Build(builder =>
            builder.ExampleApp.Shell.Pages.RegisterControlsGallery()
        );
        var services = host.Services;

        // Act
        var menu = services
            .GetKeyedServices<ITreePageMenuItem>(ControlsGalleryPageExtension.Contract)
            .ToArray();
        var factory = services.GetRequiredKeyedService<
            ViewModelFactoryDelegate<
                IControlsGallerySubPage,
                ITreeSubPageContext<IControlsGalleryPage>
            >
        >(CalendarPageViewModel.PageId);
        using var model = factory(new GalleryContext());
        var control = services.GetRequiredKeyedService<Control>(
            ViewLocator.GetServiceKeyForView<CalendarPageViewModel>()
        );

        // Assert
        Assert.Contains(menu, item => item is CalendarTreeMenu);
        Assert.IsType<CalendarPageViewModel>(model);
        Assert.IsType<CalendarPageView>(control);
    }

    [AvaloniaFact]
    public async Task OpenGallery_DefaultMenu_PlacesCalendarLast()
    {
        // Arrange
        using var scene = new GalleryNavigationScene();

        // Act
        var gallery = await scene.OpenGallery();

        // Assert
        Assert.IsType<CalendarTreeMenu>(gallery.TreeView.Items.Last().Base);
    }

    [AvaloniaFact]
    public async Task Layout_SwitchGalleryNodes_KeepsAdjacentMonthDays()
    {
        // Arrange
        using var scene = new GalleryNavigationScene();
        var gallery = await scene.OpenGallery();
        CheckBox Adjacent() =>
            scene
                .Window.GetVisualDescendants()
                .OfType<CheckBox>()
                .Single(c => Equals(c.Content, Example.RS.CalendarPage_Adjacent));

        scene.SelectNode(CalendarPageViewModel.PageId);
        var first = (CalendarPageViewModel)gallery.SelectedPage.Value!;
        var focused = Adjacent().Focus();
        scene.Window.KeyPress(Key.Space, RawInputModifiers.None, PhysicalKey.Space, null);
        scene.Window.KeyRelease(Key.Space, RawInputModifiers.None, PhysicalKey.Space, null);
        var enabled = first.ShowAdjacentMonthDays.Value;

        // Act
        scene.SelectNode(InfoBoxControlsPageViewModel.PageId);
        var other = gallery.SelectedPage.Value;
        scene.SelectNode(CalendarPageViewModel.PageId);

        // Assert
        Assert.True(focused);
        Assert.True(enabled);
        Assert.IsType<InfoBoxControlsPageViewModel>(other);
        Assert.NotSame(first, gallery.SelectedPage.Value);
        Assert.True(Adjacent().IsChecked);
        var calendar = scene.Window.GetVisualDescendants().OfType<Calendar>().Single();
        Assert.True(calendar.ShowAdjacentMonthDays);
    }

    [AvaloniaTheory]
    [InlineData(CalendarSelectionMode.SingleRange, true)]
    [InlineData(CalendarSelectionMode.SingleRange, false)]
    [InlineData(CalendarSelectionMode.MultipleRange, true)]
    [InlineData(CalendarSelectionMode.MultipleRange, false)]
    public async Task Layout_SwitchTabsOrNodes_PreservesSelectionOrder(
        CalendarSelectionMode mode,
        bool switchTabs
    )
    {
        // Arrange
        using var provider = UseFrames(out var frames);
        using var scene = new GalleryNavigationScene();
        await scene.Navigate(SettingsPageViewModel.PageId);
        var gallery = await scene.OpenGallery();
        scene.SelectNode(CalendarPageViewModel.PageId);
        var model = (CalendarPageViewModel)gallery.SelectedPage.Value!;
        model.SelectionMode.Value = mode;
        var first = new DateTime(2027, 3, 10);
        var calendar = scene.Window.GetVisualDescendants().OfType<Calendar>().Single();
        calendar.SelectRange(first, first.AddDays(-4));
        if (mode == CalendarSelectionMode.MultipleRange)
        {
            calendar.SelectRange(first.AddDays(4), first.AddDays(7));
        }
        DateTime[] expected =
            mode == CalendarSelectionMode.MultipleRange
                ? [D(10), D(9), D(8), D(7), D(6), D(14), D(15), D(16), D(17)]
                : [D(10), D(9), D(8), D(7), D(6)];
        var beforeSwitch = CalendarSelectionStore.CaptureDates(calendar.SelectedDates);
        frames.Advance();

        // Act
        if (switchTabs)
        {
            await scene.Navigate(SettingsPageViewModel.PageId);
            await scene.Navigate(ControlsGalleryPageViewModel.PageId);
        }
        else
        {
            scene.SelectNode(InfoBoxControlsPageViewModel.PageId);
            scene.SelectNode(CalendarPageViewModel.PageId);
        }

        // Assert
        Assert.Equal(expected, beforeSwitch);
        var restored = scene.Window.GetVisualDescendants().OfType<Calendar>().Single();
        Assert.NotSame(calendar, restored);
        Assert.Equal(first, restored.SelectedDate);
        Assert.Equal(expected, restored.SelectedDates);
    }

    [AvaloniaFact]
    public void Layout_NewPage_RestoresCalendarAndSettings()
    {
        // Arrange
        using var provider = UseFrames(out var frames);
        using var layout = new GalleryLayout();
        using (var scene = layout.Open())
        {
            scene.SelectCalendar<System.Globalization.JapaneseCalendar>();
            scene.Model.WeekStartIndex.Value = 3;
            scene.Model.SelectionMode.Value = CalendarSelectionMode.SingleRange;
            scene.Model.DayVisible.Value = false;
            scene.Model.IsTodayHighlighted.Value = false;
            scene.Model.AllowTapRangeSelection.Value = false;
            scene.Model.ShowAdjacentMonthDays.Value = true;
            scene.Model.DisplayDate.Value = new DateTime(2019, 5, 1);
            scene.Model.DisplayMode.Value = CalendarMode.Decade;
            scene.Model.SelectedDates.Add(new DateTime(1989, 1, 7));
            frames.Advance();
        }

        // Act
        using var restored = layout.Open();

        // Assert
        Assert.IsType<System.Globalization.JapaneseCalendar>(
            restored.Calendar.Culture.DateTimeFormat.Calendar
        );
        Assert.Same(
            restored.Model.Sample.Value,
            restored.View.GetControl<ComboBox>("CalendarSystem").SelectedItem
        );
        Assert.Equal(DayOfWeek.Tuesday, restored.Calendar.FirstDayOfWeek);
        Assert.Equal(CalendarSelectionMode.SingleRange, restored.Calendar.SelectionMode);
        Assert.False(restored.Calendar.DayVisible);
        Assert.True(restored.Calendar.MonthVisible);
        Assert.True(restored.Calendar.YearVisible);
        Assert.False(restored.Calendar.IsTodayHighlighted);
        Assert.False(restored.Calendar.AllowTapRangeSelection);
        Assert.True(restored.Calendar.ShowAdjacentMonthDays);
        Assert.Equal(new DateTime(2019, 5, 1), restored.Calendar.DisplayDate);
        Assert.Equal(CalendarMode.Decade, restored.Calendar.DisplayMode);
        Assert.Equal(new DateTime(1989, 1, 7), restored.Calendar.SelectedDate);
    }

    [AvaloniaTheory]
    [InlineData(false)]
    [InlineData(true)]
    public void Layout_RangeExample_RestoresBlackoutsAndSelection(bool clear)
    {
        // Arrange
        using var provider = UseFrames(out var frames);
        using var layout = new GalleryLayout();
        DateTime[] expected;
        DateTime[] beforeReopening;
        using (var scene = layout.Open())
        {
            scene.Click("RangeExample");
            scene.Model.MonthVisible.Value = false;
            scene.Model.YearVisible.Value = false;
            scene.Model.BlockMarch9.Value = true;
            if (clear)
            {
                scene.Click("Clear");
            }
            expected = clear ? [] : ExampleDates();
            beforeReopening = CalendarSelectionStore.CaptureDates(scene.Calendar.SelectedDates);
            frames.Advance();
        }

        // Act
        using var restored = layout.Open();

        // Assert
        Assert.Equal(expected, beforeReopening);
        Assert.Equal(CalendarSelectionMode.MultipleRange, restored.Calendar.SelectionMode);
        Assert.False(restored.Calendar.MonthVisible);
        Assert.False(restored.Calendar.YearVisible);
        Assert.True(restored.Model.BlockMarch9.Value);
        Assert.True(restored.Calendar.BlackoutDates.Contains(new DateTime(2027, 3, 9)));
        Assert.True(restored.Calendar.BlackoutDates.Contains(new DateTime(2027, 3, 11)));
        Assert.Equal(!clear, restored.Calendar.HasInvalidSelection);
        Assert.Equal(expected, restored.Calendar.SelectedDates);
    }

    [AvaloniaTheory]
    [InlineData(CalendarSelectionMode.SingleRange)]
    [InlineData(CalendarSelectionMode.MultipleRange)]
    public void Layout_EditRestoredRangeWithSameFirstDate_PersistsNewEnd(CalendarSelectionMode mode)
    {
        // Arrange
        using var provider = UseFrames(out var frames);
        using var layout = new GalleryLayout();
        var first = new DateTime(2027, 3, 8);
        using (var scene = layout.Open())
        {
            scene.Model.SelectionMode.Value = mode;
            scene.Calendar.SelectRange(first, first.AddDays(3));
            scene.Model.BlockMarch9.Value = true;
        }

        // Act
        bool removed;
        using (var reopened = layout.Open())
        {
            reopened.Model.BlockMarch9.Value = false;
            removed = reopened.Calendar.SelectedDates.Remove(first.AddDays(3));
            frames.Advance();
        }
        using var restored = layout.Open();

        // Assert
        Assert.True(removed);
        Assert.Equal([first, first.AddDays(1), first.AddDays(2)], restored.Calendar.SelectedDates);
        Assert.False(restored.Calendar.HasInvalidSelection);
        Assert.Empty(restored.Calendar.BlackoutDates);
    }

    [AvaloniaFact]
    public void Layout_ReverseRangeEditedTwice_RestoresBlockedDayAndOrder()
    {
        // Arrange
        using var provider = UseFrames(out var frames);
        using var layout = new GalleryLayout();

        // Act
        using (var scene = layout.Open())
        {
            scene.Model.SelectionMode.Value = CalendarSelectionMode.SingleRange;
            scene.Calendar.SelectRange(D(10), D(7));
            scene.Model.BlockMarch9.Value = true;
        }

        DateTime[] beforeEdit;
        bool removed;
        using (var reopened = layout.Open())
        {
            beforeEdit = CalendarSelectionStore.CaptureDates(reopened.Model.SelectedDates);
            removed = reopened.Model.SelectedDates.Remove(D(7));
            frames.Advance();
        }

        using var restored = layout.Open();

        // Assert
        Assert.Equal([D(10), D(9), D(8), D(7)], beforeEdit);
        Assert.True(removed);
        Assert.Equal([D(10), D(9), D(8)], restored.Calendar.SelectedDates);
        Assert.Same(restored.Model.SelectedDates, restored.Calendar.SelectedDates);
        Assert.True(restored.Calendar.HasInvalidSelection);
        Assert.Equal(3, restored.Model.SelectedDates.Count);
        Assert.Equal("3", restored.View.GetControl<TextBlock>("SelectionCount").Text);
        Assert.True(restored.View.GetControl<TextBlock>("SelectionWarning").IsVisible);
    }

    [AvaloniaTheory]
    [InlineData(CalendarSelectionMode.SingleRange)]
    [InlineData(CalendarSelectionMode.SingleDate)]
    [InlineData(CalendarSelectionMode.None)]
    public void Layout_SelectionBeforeView_PreservesEntriesWithoutSaving(CalendarSelectionMode mode)
    {
        // Arrange
        using var provider = UseFrames(out var frames);
        using var layout = new GalleryLayout();
        using var root = new ViewModelRootTrackingTest.RootFixture();
        using var page = new GalleryPage();
        page.SetParent(root.Shell);
        using var manager = new LayoutManager<IViewModel>(
            page,
            new JsonTokenLayoutStore(layout.RootDirectory)
        );
        using var model = new CalendarPageViewModel(new GalleryContext());
        var saves = new List<SaveLayoutEvent<IViewModel>>();
        using var subscription = model.Events.Catch<SaveLayoutEvent<IViewModel>>(saves.Add);
        var first = D(10).AddHours(8);
        manager.Store.Save(
            new NavPath(model.Id),
            nameof(CalendarPageViewModel),
            new CalendarPageViewModelConfig
            {
                CultureName = "en-US",
                CalendarName = "GregorianCalendar",
                SelectionMode = mode,
                SelectedDates = [first, D(8), D(10).AddHours(18)],
            }
        );

        // Act
        model.SetParent(page);
        Dispatcher.UIThread.RunJobs();
        frames.Advance();

        // Assert
        Assert.Equal(mode, model.SelectionMode.Value);
        Assert.Equal([first, D(8), D(10).AddHours(18)], model.SelectedDates);
        Assert.Equal(D(10), model.SelectedDate.Value);
        Assert.Equal("2027-03-10", model.SelectedValue.Value);
        Assert.Empty(saves);
    }

    [AvaloniaFact]
    public void Layout_EditThenDetachAfterFrame_PersistsOrderTimesAndDuplicates()
    {
        // Arrange
        using var provider = UseFrames(out var frames);
        using var layout = new GalleryLayout();
        bool removed;

        // Act
        using (var scene = layout.Open())
        {
            scene.Model.SelectionMode.Value = CalendarSelectionMode.None;
            scene.Model.SelectedDates.Add(D(10).AddHours(8));
            scene.Model.SelectedDates.Add(D(8));
            scene.Model.SelectedDates.Add(D(10).AddHours(18));
            scene.Flush();

            var dates = scene.Model.SelectedDates;
            var last = dates[2];
            removed = dates.Remove(last);
            dates.Insert(1, last);
            dates.Add(last);
            frames.Advance();
            scene.Model.SetParent(null);
        }

        using var restored = layout.Open();

        // Assert
        Assert.True(removed);
        Assert.Equal(CalendarSelectionMode.None, restored.Calendar.SelectionMode);
        Assert.Equal(
            [D(10).AddHours(8), D(10).AddHours(18), D(8), D(10).AddHours(18)],
            restored.Calendar.SelectedDates
        );
        Assert.Equal(D(10), restored.Model.SelectedDate.Value);
    }

    [AvaloniaFact]
    public void Layout_RangeSelection_SavesOneSnapshotPerFrameAndTracksReplacement()
    {
        // Arrange
        using var provider = UseFrames(out var frames);
        using var scene = new GalleryScene();
        scene.Model.SelectionMode.Value = CalendarSelectionMode.SingleRange;
        var saves = new List<SaveLayoutEvent<IViewModel, CalendarPageViewModelConfig>>();
        using var subscription = scene.Model.Events.Catch<
            SaveLayoutEvent<IViewModel, CalendarPageViewModelConfig>
        >(saves.Add);

        // Act
        scene.Calendar.SelectRange(D(1), D(31));
        var beforeFrame = saves.ToArray();
        frames.Advance();

        var firstFrame = saves.ToArray();

        saves.Clear();
        scene.Calendar.SelectedDates[1] = D(5);
        var beforeReplacementFrame = saves.ToArray();
        frames.Advance();
        var replacementFrame = saves.ToArray();

        frames.Advance();

        // Assert
        var expected = Enumerable.Range(1, 31).Select(D).ToArray();
        Assert.Empty(beforeFrame);
        Assert.Equal(expected, Assert.Single(firstFrame).LayoutData.SelectedDates);
        Assert.Empty(beforeReplacementFrame);
        expected[1] = D(5);
        Assert.Equal(expected, Assert.Single(replacementFrame).LayoutData.SelectedDates);
        Assert.Single(saves);
    }

    [AvaloniaFact]
    public void Layout_ResetAfterReopening_PersistsDefaults()
    {
        // Arrange
        using var provider = UseFrames(out var frames);
        using var layout = new GalleryLayout();
        using (var scene = layout.Open())
        {
            scene.Model.ShowExampleCommand.Execute(default);
            scene.Model.WeekStartIndex.Value = 4;
            scene.Model.BlockMarch9.Value = true;
            scene.Model.YearVisible.Value = false;
        }

        // Act
        using (var scene = layout.Open())
        {
            scene.Reopen();
            scene.Click("Reset");
            frames.Advance();
        }
        using var restored = layout.Open();

        // Assert
        Assert.Same(restored.Model.Samples[0], restored.Model.Sample.Value);
        Assert.Equal(0, restored.Model.WeekStartIndex.Value);
        Assert.True(restored.Calendar.YearVisible);
        Assert.Equal(CalendarSelectionMode.SingleDate, restored.Calendar.SelectionMode);
        Assert.Equal(DateTime.Today, restored.Calendar.DisplayDate);
        Assert.Empty(restored.Calendar.SelectedDates);
        Assert.Empty(restored.Calendar.BlackoutDates);
    }

    [AvaloniaFact]
    public void ShowExample_CustomWeekStart_RestoresDefaultAndShowsBlackout()
    {
        // Arrange
        using var scene = new GalleryScene();
        var weekStart = scene.View.GetControl<ComboBox>("WeekStart");
        weekStart.SelectedIndex = 7;
        var index = scene.Model.WeekStartIndex.Value;
        var firstDay = scene.Calendar.FirstDayOfWeek;

        // Act
        scene.Model.ShowExampleCommand.Execute(default);

        // Assert
        Assert.Equal(7, index);
        Assert.Equal(DayOfWeek.Saturday, firstDay);
        Assert.Equal("12", scene.View.GetControl<TextBlock>("SelectionCount").Text);
        Assert.Equal(0, weekStart.SelectedIndex);
        Assert.True(scene.View.GetControl<TextBlock>("BlockedHint").IsVisible);
    }

    [AvaloniaFact]
    public void DataContext_ReplacedAfterExample_RebindsSettingsAndDetachesOldCommands()
    {
        // Arrange
        using var scene = new GalleryScene();
        var first = scene.Model;
        var second = scene.Track(new CalendarPageViewModel(new GalleryContext()));
        var weekStart = scene.View.GetControl<ComboBox>("WeekStart");
        weekStart.SelectedIndex = 7;
        first.ShowExampleCommand.Execute(default);
        second.WeekStartIndex.Value = 3;
        second.ShowAdjacentMonthDays.Value = true;

        // Act
        scene.View.DataContext = second;
        scene.Flush();
        var initialDates = CalendarSelectionStore.CaptureDates(scene.Calendar.SelectedDates);
        var blocked = scene.Calendar.BlackoutDates.ToArray();
        first.ResetCommand.Execute(default);
        first.ShowExampleCommand.Execute(default);

        // Assert
        Assert.Empty(initialDates);
        Assert.Same(second.ResetCommand, scene.View.GetControl<Button>("Reset").Command);
        Assert.Equal(3, weekStart.SelectedIndex);
        Assert.Equal(DayOfWeek.Tuesday, scene.Calendar.FirstDayOfWeek);
        Assert.True(scene.Calendar.ShowAdjacentMonthDays);
        Assert.Empty(blocked);
        Assert.False(scene.View.GetControl<TextBlock>("BlockedHint").IsVisible);
        Assert.Empty(scene.Calendar.SelectedDates);
        Assert.Empty(scene.Calendar.BlackoutDates);
    }

    [AvaloniaFact]
    public void DataContext_PreconfiguredModelReplacesCurrent_PreservesSampleAndSelection()
    {
        // Arrange
        using var scene = new GalleryScene();
        var next = scene.Track(new CalendarPageViewModel(new GalleryContext()));
        next.ShowExampleCommand.Execute(default);
        var initialDates = CalendarSelectionStore.CaptureDates(next.SelectedDates);
        next.BlockMarch9.Value = true;
        var sample = next.Sample.Value;
        var samples = new List<CalendarSample>();
        using var subscription = next.Sample.Subscribe(samples.Add);

        // Act
        scene.View.DataContext = next;
        scene.Flush();

        // Assert
        Assert.Equal(ExampleDates(), initialDates);
        Assert.Same(sample, Assert.Single(samples));
        Assert.Same(sample, scene.View.GetControl<ComboBox>("CalendarSystem").SelectedItem);
        Assert.Equal(new DateTime(2027, 3, 5), next.SelectedDate.Value);
        Assert.Equal(next.SelectedDate.Value, scene.Calendar.SelectedDate);
        Assert.True(next.BlockMarch9.Value);
        Assert.Equal(2, scene.Calendar.BlackoutDates.Count);
    }

    [AvaloniaTheory]
    [InlineData(null)]
    [InlineData(5)]
    [InlineData(20)]
    public void DataContext_RangeReplacedBySingleDate_PreservesBothModels(int? day)
    {
        // Arrange
        using var scene = new GalleryScene();
        var first = scene.Model;
        first.ShowExampleCommand.Execute(default);
        var next = scene.Track(new CalendarPageViewModel(new GalleryContext()));
        DateTime? incoming = day.HasValue ? new DateTime(2027, 3, day.Value) : null;
        if (incoming is { } selected)
        {
            next.SelectedDates.Add(selected);
        }
        var outgoingDates = new List<DateTime?>();
        using var subscription = first.SelectedDate.AsObservable().Subscribe(outgoingDates.Add);
        var changes = 0;
        scene.Calendar.SelectedDatesChanged += (_, _) => changes++;

        // Act
        scene.View.DataContext = next;
        scene.Flush();

        // Assert
        Assert.Equal(new DateTime(2027, 3, 5), Assert.Single(outgoingDates));
        Assert.Equal(incoming, next.SelectedDate.Value);
        Assert.Equal(incoming, scene.Calendar.SelectedDate);
        Assert.Equal(CalendarSelectionMode.SingleDate, scene.Calendar.SelectionMode);
        DateTime[] expected = incoming is { } date ? [date] : [];
        Assert.Equal(expected, scene.Calendar.SelectedDates);
        Assert.Equal(1, changes);
    }

    [AvaloniaFact]
    public void SelectedDates_AfterModelReplacement_UpdatesAndClearsNewModel()
    {
        // Arrange
        using var scene = new GalleryScene();
        scene.Model.ShowExampleCommand.Execute(default);
        var second = scene.Track(new CalendarPageViewModel(new GalleryContext()));
        scene.View.DataContext = second;
        scene.Flush();
        var date = new DateTime(2027, 3, 11);

        // Act
        scene.Calendar.SelectedDates.Add(date);
        var selected = second.SelectedDate.Value;
        var count = scene.View.GetControl<TextBlock>("SelectionCount").Text;
        second.ClearCommand.Execute(default);

        // Assert
        Assert.Equal(date, selected);
        Assert.Equal("1", count);
        Assert.Empty(scene.Calendar.SelectedDates);
    }

    [AvaloniaFact]
    public void DataContext_ClearedExampleReopened_KeepsBlackoutWithoutReselectingRange()
    {
        // Arrange
        using var scene = new GalleryScene();
        scene.Model.ShowExampleCommand.Execute(default);
        scene.Model.ClearCommand.Execute(default);

        // Act
        scene.View.DataContext = null;
        scene.View.DataContext = scene.Model;
        scene.Flush();

        // Assert
        Assert.Empty(scene.Calendar.SelectedDates);
        Assert.Single(scene.Calendar.BlackoutDates);
        Assert.Equal("0", scene.View.GetControl<TextBlock>("SelectionCount").Text);
        Assert.False(scene.View.GetControl<Button>("Clear").IsEffectivelyEnabled);
    }

    [AvaloniaFact]
    public void DataContext_ReturnToEditedExample_RestoresOnlyItsSelection()
    {
        // Arrange
        using var scene = new GalleryScene();
        scene.Model.ShowExampleCommand.Execute(default);
        scene.Model.ClearCommand.Execute(default);
        var first = new DateTime(2027, 3, 5);
        var last = new DateTime(2027, 3, 22);
        scene.Calendar.SelectedDates.Add(first);
        scene.Calendar.SelectRange(last, last.AddDays(-1));
        var other = scene.Track(new CalendarPageViewModel(new GalleryContext()));
        other.SelectionMode.Value = CalendarSelectionMode.MultipleRange;
        other.SelectedDates.Add(first);

        // Act
        scene.View.DataContext = other;
        scene.Flush();
        var otherDates = CalendarSelectionStore.CaptureDates(scene.Calendar.SelectedDates);
        scene.View.DataContext = scene.Model;
        scene.Flush();

        // Assert
        Assert.Equal(first, Assert.Single(otherDates));
        Assert.Equal([first, last, last.AddDays(-1)], scene.Calendar.SelectedDates);
        Assert.Equal("3", scene.View.GetControl<TextBlock>("SelectionCount").Text);
    }

    [AvaloniaTheory]
    [InlineData(CalendarSelectionMode.SingleRange)]
    [InlineData(CalendarSelectionMode.MultipleRange)]
    public void RangeExample_ViewRecreated_PreservesInvalidSelection(CalendarSelectionMode mode)
    {
        // Arrange
        using var scene = new GalleryScene();
        var first = new DateTime(2027, 3, 5);
        scene.Model.SelectionMode.Value = mode;
        scene.Model.DisplayDate.Value = first;
        scene.Calendar.SelectRange(first, first.AddDays(4));
        scene.Model.BlockMarch9.Value = true;
        var wasInvalid = scene.Calendar.HasInvalidSelection;

        // Act
        scene.Window.Content = null;
        var view = new CalendarPageView { DataContext = scene.Model };
        scene.Window.Content = view;
        scene.Flush();

        // Assert
        var calendar = view.GetControl<Calendar>("Preview");
        Assert.True(wasInvalid);
        Assert.Equal(mode, calendar.SelectionMode);
        Assert.Equal(first, scene.Model.SelectedDate.Value);
        Assert.Equal(Enumerable.Range(0, 5).Select(i => first.AddDays(i)), calendar.SelectedDates);
        Assert.Equal("5", view.GetControl<TextBlock>("SelectionCount").Text);
        Assert.True(view.GetControl<TextBlock>("SelectionWarning").IsVisible);
        Assert.True(calendar.BlackoutDates.Contains(first.AddDays(4)));
    }

    [AvaloniaFact]
    public void Settings_OnlyYearVisible_UpdatesPreviewAndLocksLastPart()
    {
        // Arrange
        using var scene = new GalleryScene();
        var view = scene.View;
        var mode = view.GetControl<ComboBox>("Selection");
        var initialMode = mode.SelectedItem;
        var days = scene.Calendar.GetVisualDescendants().OfType<CalendarDayButton>().ToArray();

        // Act
        mode.SelectedItem = CalendarSelectionMode.MultipleRange;
        view.GetControl<CheckBox>("ShowDay").IsChecked = false;
        view.GetControl<CheckBox>("ShowMonth").IsChecked = false;

        // Assert
        Assert.NotEmpty(days);
        Assert.Equal(CalendarSelectionMode.SingleDate, initialMode);
        Assert.Equal(CalendarSelectionMode.MultipleRange, scene.Calendar.SelectionMode);
        Assert.False(view.GetControl<CheckBox>("ShowYear").IsEnabled);
        Assert.Equal(CalendarMode.Decade, scene.Calendar.DisplayMode);
    }

    [AvaloniaFact]
    public void RangeExample_RepeatedAfterReopening_ShowsOneRangeWithOneBlackout()
    {
        // Arrange
        using var scene = new GalleryScene();
        var view = scene.View;
        view.GetControl<ComboBox>("Selection").SelectedItem = CalendarSelectionMode.MultipleRange;
        view.GetControl<CheckBox>("ShowDay").IsChecked = false;
        view.GetControl<CheckBox>("ShowMonth").IsChecked = false;
        scene.Reopen();

        // Act
        scene.Click("RangeExample");
        var mode = scene.Calendar.SelectionMode;
        var firstCount = scene.Calendar.SelectedDates.Count;
        var displayedCount = view.GetControl<TextBlock>("SelectionCount").Text;
        scene.Click("RangeExample");

        // Assert
        Assert.Equal(CalendarSelectionMode.MultipleRange, mode);
        Assert.Equal(12, firstCount);
        Assert.Equal("12", displayedCount);
        Assert.Equal(12, scene.Calendar.SelectedDates.Count);
        Assert.Single(scene.Calendar.BlackoutDates);
        Assert.True(scene.Calendar.BlackoutDates.Contains(new DateTime(2027, 3, 11)));
        Assert.Equal("12", view.GetControl<TextBlock>("SelectionCount").Text);
        Assert.True(view.GetControl<Border>("Settings").Bounds.Right < view.Bounds.Width);
        Assert.Equal("2027-03-05", view.GetControl<TextBlock>("SelectedValue").Text);
    }

    [AvaloniaFact]
    public void RangeExample_BlackoutToggled_WarnsWithoutChangingSelection()
    {
        // Arrange
        using var scene = new GalleryScene();
        scene.Click("RangeExample");
        var toggle = scene.View.GetControl<CheckBox>("BlockMarch9");
        var warning = scene.View.GetControl<TextBlock>("SelectionWarning");
        var dates = ExampleDates();
        var beforeToggle = CalendarSelectionStore.CaptureDates(scene.Calendar.SelectedDates);

        // Act
        toggle.IsChecked = true;
        scene.Flush();
        var visible = warning.IsEffectivelyVisible;
        var count = scene.View.GetControl<TextBlock>("SelectionCount").Text;
        var selected = scene.Model.SelectedDate.Value;
        toggle.IsChecked = false;
        scene.Flush();

        // Assert
        Assert.Equal(dates, beforeToggle);
        Assert.True(visible);
        Assert.Equal("12", count);
        Assert.Equal(new DateTime(2027, 3, 5), selected);
        Assert.False(warning.IsVisible);
        Assert.Equal(dates, scene.Calendar.SelectedDates);
        Assert.Equal(new DateTime(2027, 3, 11), Assert.Single(scene.Calendar.BlackoutDates).Start);
    }

    [AvaloniaFact]
    public void RangeExample_RepeatedWithConflict_ResetsToggleAndWarning()
    {
        // Arrange
        using var scene = new GalleryScene();
        scene.Click("RangeExample");
        var toggle = scene.View.GetControl<CheckBox>("BlockMarch9");
        toggle.IsChecked = true;

        // Act
        scene.Click("RangeExample");

        // Assert
        Assert.False(toggle.IsChecked);
        Assert.False(scene.View.GetControl<TextBlock>("SelectionWarning").IsVisible);
        Assert.Single(scene.Calendar.BlackoutDates);
        Assert.Equal(12, scene.Calendar.SelectedDates.Count);
    }

    [AvaloniaFact]
    public void Clear_RangeExampleAfterReopening_EmptiesPreviewAndCounter()
    {
        // Arrange
        using var scene = new GalleryScene();
        scene.Reopen();
        scene.Click("RangeExample");
        scene.Click("RangeExample");

        // Act
        scene.Click("Clear");

        // Assert
        Assert.Empty(scene.Calendar.SelectedDates);
        Assert.Equal("0", scene.View.GetControl<TextBlock>("SelectionCount").Text);
    }

    [AvaloniaFact]
    public void CalendarSystem_AllSamplesAfterReopening_ApplyCultureAndWeekStart()
    {
        // Arrange
        using var scene = new GalleryScene();
        scene.Reopen();
        scene.Click("RangeExample");
        scene.Click("Clear");
        var samples = scene.View.GetControl<ComboBox>("CalendarSystem");
        var results =
            new List<(
                CalendarSample Sample,
                System.Globalization.CultureInfo Culture,
                DayOfWeek FirstDay
            )>();

        // Act
        for (var i = 0; i < samples.ItemCount; i++)
        {
            samples.SelectedIndex = i;
            scene.Flush();
            results.Add(
                (scene.Model.Sample.Value, scene.Calendar.Culture, scene.Calendar.FirstDayOfWeek)
            );
        }

        // Assert
        Assert.Equal(scene.Model.Samples.Count, results.Count);
        for (var i = 0; i < results.Count; i++)
        {
            var (sample, culture, firstDay) = results[i];
            Assert.Same(scene.Model.Samples[i], sample);
            Assert.Same(sample.Culture, culture);
            Assert.Equal(culture.DateTimeFormat.FirstDayOfWeek, firstDay);
        }
    }

    [AvaloniaFact]
    public void LocalizedValue_JapaneseEraTransition_ShowsEraForSelectedDay()
    {
        // Arrange
        using var scene = new GalleryScene();
        scene.Reopen();
        scene.SelectCalendar<System.Globalization.JapaneseCalendar>();
        var localized = scene.View.GetControl<TextBlock>("LocalizedValue");

        // Act
        scene.Calendar.SelectedDate = new DateTime(1989, 1, 7);
        var before = localized.Text;
        scene.Calendar.SelectedDate = new DateTime(1989, 1, 8);

        // Assert
        Assert.Contains("昭和", before);
        Assert.Contains("平成", localized.Text);
    }

    [AvaloniaFact]
    public void CalendarSystem_HebrewLeapYear_ShowsThirteenMonths()
    {
        // Arrange
        using var scene = new GalleryScene();
        scene.Reopen();

        // Act
        scene.SelectCalendar<System.Globalization.HebrewCalendar>();

        // Assert
        Assert.Equal(
            13,
            scene
                .Calendar.GetVisualDescendants()
                .OfType<CalendarButton>()
                .Count(b => b.IsEffectivelyVisible)
        );
    }

    [AvaloniaFact]
    public void Reset_NarrowWindowAfterReopening_RestoresDefaultPreviewWithSettingsOnSecondRow()
    {
        // Arrange
        using var scene = new GalleryScene();
        scene.Reopen();
        scene.Click("RangeExample");
        scene.Calendar.DayVisible = false;
        scene.Window.Width = 430;
        scene.Flush();
        var settingsRow = Grid.GetRow(scene.View.GetControl<Border>("Settings"));

        // Act
        scene.Click("Reset");

        // Assert
        Assert.Equal(1, settingsRow);
        Assert.Equal(DateTime.Today, scene.Calendar.DisplayDate);
        Assert.Equal(CalendarSelectionMode.SingleDate, scene.Calendar.SelectionMode);
        Assert.Empty(scene.Calendar.BlackoutDates);
        Assert.True(
            scene.Calendar.DayVisible && scene.Calendar.MonthVisible && scene.Calendar.YearVisible
        );
    }

    [AvaloniaFact]
    public void Today_YearVisibilityRestored_NavigatesWithoutChangingSelection()
    {
        // Arrange
        using var scene = new GalleryScene();
        scene.Reopen();
        scene.Window.Width = 430;
        scene.Flush();
        scene.Click("Reset");
        var today = scene.View.GetControl<Button>("Today");
        scene.Calendar.SelectedDate = new DateTime(1989, 1, 8);

        // Act
        scene.Calendar.YearVisible = false;
        var enabledWithoutYear = today.IsEffectivelyEnabled;
        scene.Calendar.YearVisible = true;
        var enabledWithYear = today.IsEffectivelyEnabled;
        scene.Click("Today");

        // Assert
        Assert.False(enabledWithoutYear);
        Assert.True(enabledWithYear);
        Assert.Equal(DateTime.Today, scene.Calendar.DisplayDate);
        Assert.Equal(new DateTime(1989, 1, 8), scene.Calendar.SelectedDate);
    }

    private static DateTime D(int day) => new(2027, 3, day);

    private static DateTime[] ExampleDates() =>
        [D(5), D(6), D(7), D(8), D(9), D(10), D(12), D(13), D(14), D(15), D(16), D(17)];

    private static IDisposable UseFrames(out FakeFrameProvider frames)
    {
        var previous = ObservableSystem.DefaultFrameProvider;
        frames = new FakeFrameProvider();
        ObservableSystem.DefaultFrameProvider = frames;
        return Disposable.Create(() => ObservableSystem.DefaultFrameProvider = previous);
    }

    private sealed class GalleryContext : ITreeSubPageContext<IControlsGalleryPage>
    {
        public NavArgs Args => default;
        public IControlsGalleryPage Context => throw new NotSupportedException();
    }

    private sealed class GalleryPage() : ViewModel(ControlsGalleryPageViewModel.PageId);

    private sealed class GalleryLayout : IDisposable
    {
        private readonly DirectoryInfo _folder = Directory.CreateTempSubdirectory();

        public string RootDirectory => _folder.FullName;

        public GalleryScene Open() => new(new JsonTokenLayoutStore(_folder.FullName));

        public void Dispose() => _folder.Delete(recursive: true);
    }

    private sealed class GalleryNavigationScene : UiTestScene
    {
        private readonly MobileShellViewModel _shell;

        public GalleryNavigationScene()
            : base(width: 1100, height: 900, themes: [AvaloniaTheme], show: false)
        {
            var layout = Track(new GalleryLayout());
            var host = Track(
                MockAppHost.Build(builder =>
                {
                    builder.Environment.ContentRootPath = layout.RootDirectory;
                    builder.Services.Configure<HomePageOptions>(o =>
                        o.PageId = ControlsGalleryPageViewModel.PageId
                    );
                    builder.Services.AddSingleton<IAppPath, AppPath>();
                    builder.Services.AddSingleton<IThemeService>(NullThemeService.Instance);
                    builder.Services.AddSingleton<IDialogService>(NullDialogService.Instance);
                    builder.Services.AddSingleton<IExtensionService, ExtensionService>();
                    builder.ExampleApp.Shell.Pages.RegisterControlsGallery();
                    builder.Pages.RegisterSettingsPage(_ => { });
                })
            );
            _shell = Track(ActivatorUtilities.CreateInstance<MobileShellViewModel>(host.Services));
            AddDataTemplate(ActivatorUtilities.CreateInstance<ViewLocator>(host.Services));
            Window.Content = new ShellView { DataContext = _shell };
        }

        public async Task<ControlsGalleryPageViewModel> OpenGallery()
        {
            await Navigate(ControlsGalleryPageViewModel.PageId);
            Show();
            return Assert.IsType<ControlsGalleryPageViewModel>(_shell.SelectedPage.Value);
        }

        public async Task Navigate(string id)
        {
            await _shell.Navigate(new NavId(id), TestContext.Current.CancellationToken);
            Flush();
        }

        public void SelectNode(string id)
        {
            var gallery = Assert.IsType<ControlsGalleryPageViewModel>(_shell.SelectedPage.Value);
            var tree = Window.GetVisualDescendants().OfType<TreeView>().Single();
            tree.SelectedItem = gallery.TreeView.FindNode(node =>
                node.Base.NavigateTo == new NavId(id)
            );
            Flush();
        }
    }

    private sealed class GalleryScene : UiTestScene
    {
        public GalleryScene(ILayoutStore? store = null)
            : base(width: 790, height: 680, themes: [AvaloniaTheme], show: false)
        {
            GalleryPage? page = null;
            if (store != null)
            {
                var root = Track(new ViewModelRootTrackingTest.RootFixture());
                page = Track(new GalleryPage());
                page.SetParent(root.Shell);
                Track(new LayoutManager<IViewModel>(page, store));
            }

            // Dispose the child while its parent and layout store can still receive saves.
            Model = Track(new CalendarPageViewModel(new GalleryContext()));
            Model.SetParent(page);
            View = new CalendarPageView { DataContext = Model };
            Window.Content = View;
            Show();
            Calendar = View.GetControl<Calendar>("Preview");
        }

        public CalendarPageViewModel Model { get; }
        public CalendarPageView View { get; }
        public Calendar Calendar { get; }

        public void Reopen()
        {
            Window.Content = null;
            Window.Content = View;
            Flush();
        }

        public void SelectCalendar<TCalendar>()
            where TCalendar : System.Globalization.Calendar
        {
            var sample = Model.Samples.First(s => s.Culture.DateTimeFormat.Calendar is TCalendar);
            View.GetControl<ComboBox>("CalendarSystem").SelectedItem = sample;
            Flush();
        }

        public void Click(string name)
        {
            var button = View.GetControl<Button>(name);
            Assert.True(button.Focus());
            PressKey(Key.Enter, PhysicalKey.Enter);
            Flush();
        }
    }
}
