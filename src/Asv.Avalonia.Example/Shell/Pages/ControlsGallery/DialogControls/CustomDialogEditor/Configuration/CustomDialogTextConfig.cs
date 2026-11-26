namespace Asv.Avalonia.Example;

public sealed class CustomDialogTextConfig
{
    public bool IsEnabled { get; set; }
    public string Value { get; set; } = string.Empty;
    public bool IsRequired { get; set; }
    public CustomDialogTextConfig? Child { get; set; }
}

internal static class CustomDialogDesignData
{
    public static CustomDialogTextConfig CreateText()
    {
        DesignTime.ThrowIfNotDesignMode();
        return new CustomDialogTextConfig
        {
            IsEnabled = true,
            Value = "Editable text — level 1",
            IsRequired = true,
            Child = new CustomDialogTextConfig
            {
                IsEnabled = true,
                Value = "Editable text — level 2",
                Child = new CustomDialogTextConfig
                {
                    IsEnabled = true,
                    Value = "Editable text — level 3",
                    IsRequired = true,
                },
            },
        };
    }
}
