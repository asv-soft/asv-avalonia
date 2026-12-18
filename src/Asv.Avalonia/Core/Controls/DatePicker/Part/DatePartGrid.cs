using System.Globalization;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Input;

namespace Asv.Avalonia;

/// <summary>Displays standalone numbers without constructing a calendar date for each choice.</summary>
internal sealed class DatePartGrid(INameScope parts)
{
    private readonly Popup _popup = parts.Get<Popup>("PART_Popup");
    private readonly Border _panel = parts.Get<Border>("PART_GridPanel");
    private readonly TextBlock _heading = parts.Get<TextBlock>("PART_Heading");
    private readonly Button _previous = parts.Get<Button>("PART_PreviousButton");
    private readonly Button _next = parts.Get<Button>("PART_NextButton");
    private readonly UniformGrid _values = parts.Get<UniformGrid>("PART_Values");
    private int _start;

    public bool IsOpen => _popup.IsOpen;

    public void Open(DatePartPicker owner)
    {
        var (minimum, maximum) = owner.Range;
        var initial = owner.Value ?? (owner.Part == DatePart.Year ? DateTime.Today.Year : minimum);
        if (minimum > maximum)
        {
            _values.Children.Clear();
            _heading.Text = RS.DatePicker_NoValues;
            _previous.IsVisible = _next.IsVisible = false;
            _panel.Focus(NavigationMethod.Directional);
            return;
        }

        var value = Math.Clamp(initial, minimum, maximum);
        ShowPage(owner, value);
        Focus(value);
    }

    /// <summary>Changing the decade only moves the view. The selected number remains unchanged.</summary>
    public bool Browse(DatePartPicker owner, Button button)
    {
        if (button != _previous && button != _next)
        {
            return false;
        }

        var (minimum, maximum) = owner.Range;
        var value = Math.Clamp(button == _previous ? _start - 1 : _start + 10, minimum, maximum);
        ShowPage(owner, value);
        if (!button.IsEnabled)
        {
            Focus(value);
        }

        return true;
    }

    public bool Move(DatePartPicker owner, int value, Key key)
    {
        var step = key switch
        {
            Key.Left => -1,
            Key.Right => 1,
            Key.Up => -_values.Columns,
            Key.Down => _values.Columns,
            _ => 0,
        };
        if (step == 0)
        {
            return false;
        }

        var target = value + step;
        if (owner.IsAllowed(target))
        {
            if (target < _start || target >= _start + _values.Children.Count)
            {
                ShowPage(owner, target);
            }
            Focus(target);
        }
        return true;
    }

    private void Focus(int value) =>
        _values.Children[value - _start].Focus(NavigationMethod.Directional);

    private void ShowPage(DatePartPicker owner, int anchor)
    {
        var culture = owner.Culture ?? CultureInfo.CurrentCulture;
        var (minimum, maximum) = owner.Range;
        var years = owner.Part == DatePart.Year;
        var count = owner.Part switch
        {
            DatePart.Day => 31,
            DatePart.Month => 12,
            _ => 10,
        };
        _start = years ? anchor - (anchor % 10) : 1;
        _previous.IsVisible = _next.IsVisible = years;
        _previous.IsEnabled = _start > minimum;
        _next.IsEnabled = _start + count <= maximum;
        _heading.Text = owner.Part switch
        {
            DatePart.Day => RS.DatePicker_ChooseDay,
            DatePart.Month => RS.DatePicker_ChooseMonth,
            _ => $"{Math.Max(1, _start)} – {_start + count - 1}",
        };

        _values.Columns = owner.Part switch
        {
            DatePart.Day => 7,
            DatePart.Month => 3,
            _ => 5,
        };
        if (_values.Children.Count != count)
        {
            _values.Children.Clear();
            for (var i = 0; i < count; i++)
            {
                _values.Children.Add(new Button());
            }
        }

        var month = owner.Part == DatePart.Month;
        for (var i = 0; i < count; i++)
        {
            var cell = (Button)_values.Children[i];
            var value = _start + i;
            cell.IsVisible = value != 0;
            cell.Tag = value;
            cell.IsEnabled = owner.IsAllowed(value);
            cell.Classes.Set("selected", owner.Value == value);
            cell.Content = month
                ? culture.DateTimeFormat.GetAbbreviatedMonthName(value)
                : value.ToString(culture);
            AutomationProperties.SetName(
                cell,
                month ? culture.DateTimeFormat.GetMonthName(value) : value.ToString(culture)
            );
        }
    }
}
