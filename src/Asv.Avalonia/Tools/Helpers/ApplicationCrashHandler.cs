using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using ZLogger;

namespace Asv.Avalonia;

internal static class ApplicationCrashHandler
{
    public static void Handle(Exception e, IHost? host)
    {
        IAppPath? appPath;
        try
        {
            appPath = host?.Services.GetService<IAppPath>();
        }
        catch (Exception)
        {
            appPath = null;
        }

        string? reportPath = null;
        string content;
        try
        {
            reportPath = ExceptionReport.TryWrite(e, out content, appPath);
        }
        catch (Exception ex)
        {
            content = $"Application crashed: {e.GetType().FullName} ({ex.GetType().FullName})";
        }

        TryLogApplicationCrash(host, e, reportPath);
        TryWriteCrashToConsole(content, reportPath);
    }

    private static void TryWriteCrashToConsole(string content, string? reportPath)
    {
        try
        {
            Console.Error.WriteLine(content);
            Console.Error.WriteLine(
                reportPath is null
                    ? "Could not save the crash report."
                    : $"Crash report: {reportPath}"
            );
        }
        catch (Exception)
        {
            return;
        }
    }

    private static void TryLogApplicationCrash(IHost? host, Exception e, string? reportPath)
    {
        ILogger? logger = null;
        try
        {
            logger = host?.Services.GetService<ILoggerFactory>()?.CreateLogger(nameof(AppHost));

            if (reportPath is null)
            {
                logger?.ZLogCritical(e, $"Application crashed: {e.Message}");
            }
            else
            {
                logger?.ZLogCritical(
                    e,
                    $"Application crashed: {e.Message}. Crash report: {reportPath}"
                );
            }
        }
        catch (Exception)
        {
            TryLogCrashFallback(logger, e, reportPath);
        }
    }

    private static void TryLogCrashFallback(ILogger? logger, Exception e, string? reportPath)
    {
        if (logger is null)
        {
            return;
        }

        try
        {
            var typeName = e.GetType().FullName;
            if (reportPath is null)
            {
                logger.ZLogCritical($"Application crashed: {typeName}");
            }
            else
            {
                logger.ZLogCritical($"Application crashed: {typeName}. Crash report: {reportPath}");
            }
        }
        catch (Exception)
        {
            return;
        }
    }
}
