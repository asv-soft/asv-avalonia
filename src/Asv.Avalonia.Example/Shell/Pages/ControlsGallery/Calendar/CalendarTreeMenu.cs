using Asv.Modeling;

namespace Asv.Avalonia.Example;

public sealed class CalendarTreeMenu : TreePageMenuItem
{
    public CalendarTreeMenu()
        : base(
            CalendarPageViewModel.PageId,
            RS.CalendarPage_Title,
            CalendarPageViewModel.PageIcon,
            new NavId(CalendarPageViewModel.PageId),
            NavId.Empty
        )
    {
        Order = int.MaxValue;
    }
}
