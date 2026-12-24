using Avalonia.Controls;
using R3;

namespace Asv.Avalonia;

public sealed class PropertyDatePickerReactive : PropertyViewModel
{
    public PropertyDatePickerReactive(
        string id,
        ReactiveProperty<DateTime?> model,
        bool enableUndo = true
    )
        : base(id)
    {
        ArgumentNullException.ThrowIfNull(model);
        Value = new BindableReactiveProperty<DateTime?>().AddTo(ref DisposableBag);
        var core = new DatePropertyCore(model, Undo, "Value", enableUndo).AddTo(ref DisposableBag);

        model
            .Subscribe(
                ApplyValueFromModel,
                result =>
                {
                    if (result.Exception is { } error)
                    {
                        ApplyErrorFromModel(error);
                    }
                }
            )
            .AddTo(ref DisposableBag);
        Value.Skip(1).Subscribe(core.Apply).AddTo(ref DisposableBag);
    }

    public BindableReactiveProperty<DateTime?> Value { get; }

    public CalendarDatePickerFormat SelectedDateFormat { get; init; } =
        CalendarDatePickerFormat.Short;
    public string CustomDateFormatString { get; init; } = "yyyy-MM-dd";

    private void ApplyValueFromModel(DateTime? date)
    {
        ClearModelErrors();
        Value.Value = date;
        MarkUpdated();
    }
}
