using Asv.Avalonia.Test;
using Avalonia;
using Avalonia.Headless;
using Xunit;

[assembly: AvaloniaTestApplication(typeof(AvaloniaTestApplication))]
[assembly: CollectionBehavior(DisableTestParallelization = true)]

namespace Asv.Avalonia.Test;

public static class AvaloniaTestApplication
{
    public static AppBuilder BuildAvaloniaApp() =>
        AppBuilder
            .Configure<Application>()
            .UseHeadless(new AvaloniaHeadlessPlatformOptions())
            .UseR3();
}
