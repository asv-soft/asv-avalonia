using System;
using System.Linq;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Markup.Xaml.Styling;
using Avalonia.Styling;
using Avalonia.Themes.Fluent;
using Avalonia.Threading;
using Avalonia.VisualTree;
using Xunit;

namespace Asv.Avalonia.Test;

public class CalendarTest
{
    [AvaloniaTheory]
    [InlineData(2, 4)]
    [InlineData(3, 5)]
    [InlineData(5, 6)]
    public void ShowAdjacentMonthDays_Enabled_FillsWeeksWithoutChangingHeight(int month, int weeks)
    {
        // Arrange
        using var view = new CalendarView(new DateTime(2027, month, 1));
        var calendar = view.Calendar;
        var grid = view.Part<Grid>("PART_MonthView");
        var height = grid.Bounds.Height;
        var count = view.Days.Length;

        // Act
        calendar.ShowAdjacentMonthDays = true;
        view.Layout();

        // Assert
        Assert.Equal(weeks * 40, height);
        Assert.Equal(DateTime.DaysInMonth(2027, month), count);
        Assert.Equal(weeks * 7, view.Days.Length);
        Assert.Equal(weeks * 40, grid.Bounds.Height);
    }

    [AvaloniaFact]
    public void RequestedThemeVariant_DarkWindow_UpdatesCalendarTheme()
    {
        // Arrange
        using var view = new CalendarView(new DateTime(2027, 3, 1));
        var calendar = view.Calendar;

        // Act
        view.Window.RequestedThemeVariant = ThemeVariant.Dark;
        Dispatcher.UIThread.RunJobs();

        // Assert
        Assert.Equal(ThemeVariant.Dark, calendar.ActualThemeVariant);
    }

    [AvaloniaFact]
    public void NextButton_BrowsingMonth_ReusesDayButtonsWithoutSelectingDate()
    {
        // Arrange
        using var view = new CalendarView(new DateTime(2027, 3, 1));
        var calendar = view.Calendar;
        var day = view.Day(10);

        // Act
        view.Click(view.Part<Button>("PART_NextButton"));

        // Assert
        Assert.Null(calendar.SelectedDate);
        Assert.Equal(4, calendar.DisplayDate.Month);
        Assert.Contains(day, view.Days);
    }

    [AvaloniaFact]
    public void DayClick_AfterMonthNavigation_SelectsDateInDisplayedMonth()
    {
        // Arrange
        using var view = new CalendarView(new DateTime(2027, 3, 1));
        var calendar = view.Calendar;
        view.Click(view.Part<Button>("PART_NextButton"));

        // Act
        view.Click(view.Day(10));

        // Assert
        Assert.Equal(new DateTime(2027, 4, 10), calendar.SelectedDate);
    }

    [AvaloniaFact]
    public void DayClick_AfterRetemplating_IgnoresDetachedButtons()
    {
        // Arrange
        using var view = new CalendarView(new DateTime(2027, 3, 1));
        var calendar = view.Calendar;
        view.Click(view.Part<Button>("PART_NextButton"));
        view.Click(view.Day(10));
        var old = view.Day(11);
        var template = calendar.Template;

        // Act
        calendar.Template = null;
        calendar.ApplyTemplate();
        calendar.Template = template;
        view.Layout();
        old.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        var afterDetachedClick = calendar.SelectedDate;
        view.Click(view.Day(12));

        // Assert
        Assert.Equal(10, afterDetachedClick?.Day);
        Assert.Equal(12, calendar.SelectedDate?.Day);
    }
}

internal sealed class CalendarView : IDisposable
{
    public CalendarView(DateTime displayDate)
    {
        Calendar = new Calendar { DisplayDate = displayDate, FirstDayOfWeek = DayOfWeek.Monday };
        Window = new Window { Width = 450, Height = 430 };
        Window.Styles.Add(new FluentTheme());
        var uri = new Uri("avares://Asv.Avalonia/Core/Controls/Calendar/Calendar.axaml");
        Window.Styles.Add(new StyleInclude(uri) { Source = uri });
        Window.Content = Calendar;
        Window.Show();
        Layout();
    }

    public Calendar Calendar { get; }
    public Window Window { get; }
    public CalendarDayButton[] Days =>
        Calendar
            .GetVisualDescendants()
            .OfType<CalendarDayButton>()
            .Where(d => d.IsVisible)
            .ToArray();

    public CalendarDayButton Day(int day) =>
        Days.Single(d =>
            d.DataContext is DateTime date
            && date.Month == Calendar.DisplayDate.Month
            && date.Day == day
        );

    public CalendarButton[] Periods =>
        Calendar.GetVisualDescendants().OfType<CalendarButton>().Where(b => b.IsVisible).ToArray();

    public CalendarButton Period(int number) =>
        Periods.Single(b =>
            b.DataContext is DateTime date
            && (Calendar.DisplayMode == CalendarMode.Decade ? date.Year : date.Month) == number
        );

    public T Part<T>(string name)
        where T : Control =>
        Calendar.GetVisualDescendants().OfType<T>().Single(c => c.Name == name);

    public void Layout()
    {
        Window.UpdateLayout();
        Dispatcher.UIThread.RunJobs();
    }

    public Point Center(Control control) =>
        control.TranslatePoint(
            new Point(control.Bounds.Width / 2, control.Bounds.Height / 2),
            Window
        )
        ?? throw new InvalidOperationException(
            $"Cannot translate the center of {control} to the test window."
        );

    public void Click(Control control, RawInputModifiers modifiers = RawInputModifiers.None)
    {
        Layout();
        var point = Center(control);
        Window.MouseDown(point, MouseButton.Left, modifiers);
        Window.MouseUp(point, MouseButton.Left, modifiers);
        Layout();
    }

    public void Dispose() => Window.Close();
}
