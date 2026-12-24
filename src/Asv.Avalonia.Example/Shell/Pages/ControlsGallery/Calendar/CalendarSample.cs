using System.Globalization;

namespace Asv.Avalonia.Example;

public sealed class CalendarSample(CultureInfo culture)
{
    public CultureInfo Culture { get; } = culture;

    public static IReadOnlyList<CalendarSample> CreateSamples()
    {
        var result = new List<CalendarSample> { new(CultureInfo.CurrentCulture) };
        foreach (
            var name in new[] { "ru-RU", "en-US", "ja-JP", "he-IL", "ar-SA", "fa-IR", "th-TH" }
        )
        {
            var culture = new CultureInfo(name);
            foreach (var calendar in culture.OptionalCalendars)
            {
                if (
                    result.Any(s =>
                        s.Culture.Name == name
                        && s.Culture.DateTimeFormat.Calendar.GetType() == calendar.GetType()
                    )
                )
                {
                    continue;
                }

                var sample = (CultureInfo)culture.Clone();
                sample.DateTimeFormat.Calendar = calendar;
                result.Add(new CalendarSample(sample));
            }
        }
        return result;
    }

    public override string ToString() =>
        $"{Culture.Name}  ·  {Culture.DateTimeFormat.Calendar.GetType().Name}";
}
