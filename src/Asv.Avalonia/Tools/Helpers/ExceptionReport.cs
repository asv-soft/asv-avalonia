using System.Collections;
using System.Diagnostics.CodeAnalysis;
using System.Globalization;
using System.Reflection;
using System.Security;
using System.Text;

namespace Asv.Avalonia;

public static class ExceptionReport
{
    private const int DefaultMaxCrashFiles = 10;
    private const string DefaultCrashFolderName = "crashes";
    private const string DefaultFilePrefix = "#crash_";
    private const string DefaultExtension = "log";
    private const int CrashFileWriteAttemptCount = 3;

    private static readonly Lock CrashFileHistorySync = new();
    private static long _crashFileSequence;

    [RequiresUnreferencedCode(
        "Reads Exception.TargetSite metadata, which can be removed by trimming."
    )]
    public static string? TryWrite(Exception ex, out string reportContent, IAppPath? appPath = null)
    {
        reportContent = BuildSafe(ex);
        return TryWrite(TryGetDefaultCrashDirectory(appPath), reportContent);
    }

    [RequiresUnreferencedCode(
        "Reads Exception.TargetSite metadata, which can be removed by trimming."
    )]
    public static string? TryWrite(string? primaryDir, Exception ex, out string reportContent)
    {
        reportContent = BuildSafe(ex);
        return TryWrite(primaryDir, reportContent);
    }

    public static string? TryWrite(string? primaryDir, string reportContent)
    {
        if (!string.IsNullOrWhiteSpace(primaryDir))
        {
            var primaryPath = TryWriteToDirectory(primaryDir, reportContent);
            if (primaryPath is not null)
            {
                return primaryPath;
            }
        }

        var userStoragePath = TryWriteToUserStorageDirectory(reportContent);
        if (userStoragePath is not null)
        {
            return userStoragePath;
        }

        return TryWriteToTempDirectory(reportContent);
    }

    [RequiresUnreferencedCode(
        "Reads Exception.TargetSite metadata, which can be removed by trimming."
    )]
    public static void WriteToFile(
        string dir,
        Exception ex,
        out string reportContent,
        int maxCrashFiles = DefaultMaxCrashFiles,
        string filePrefix = DefaultFilePrefix,
        string ext = DefaultExtension
    )
    {
        reportContent = BuildSafe(ex);
        WriteToFile(dir, reportContent, maxCrashFiles, filePrefix, ext);
    }

    public static void WriteToFile(
        string dir,
        string reportContent,
        int maxCrashFiles = DefaultMaxCrashFiles,
        string filePrefix = DefaultFilePrefix,
        string ext = DefaultExtension
    )
    {
        if (File.Exists(dir))
        {
            dir = Path.GetDirectoryName(dir) ?? AppContext.BaseDirectory;
        }

        WriteReportToFile(dir, reportContent, maxCrashFiles, filePrefix, ext);
    }

    [RequiresUnreferencedCode(
        "Reads Exception.TargetSite metadata, which can be removed by trimming."
    )]
    public static string Build(Exception ex)
    {
        var sb = new StringBuilder(32 * 1024);
        Build(ex, sb);
        return sb.ToString();
    }

    [RequiresUnreferencedCode(
        "Reads Exception.TargetSite metadata, which can be removed by trimming."
    )]
    public static void Build(Exception ex, Action<string> appendLine)
    {
        AppendHeader(appendLine);
        AppendEnvironment(appendLine);
        AppendExceptionRecursive(appendLine, ex, 0);
    }

    [RequiresUnreferencedCode(
        "Reads Exception.TargetSite metadata, which can be removed by trimming."
    )]
    public static void Build(Exception ex, StreamWriter wrt) => Build(ex, wrt.WriteLine);

    [RequiresUnreferencedCode(
        "Reads Exception.TargetSite metadata, which can be removed by trimming."
    )]
    public static void Build(Exception ex, StringBuilder sb) =>
        Build(ex, str => sb.AppendLine(str));

    private static string? TryGetDefaultCrashDirectory(IAppPath? appPath)
    {
        try
        {
            return appPath?.GetAppPathFolder(DefaultCrashFolderName);
        }
        catch (Exception)
        {
            return null;
        }
    }

    private static string? TryWriteToDirectory(string dir, string reportContent)
    {
        try
        {
            return WriteReportToFile(dir, reportContent);
        }
        catch (Exception)
        {
            return null;
        }
    }

    private static string? TryWriteToUserStorageDirectory(string reportContent)
    {
        try
        {
            var userData = Environment.GetFolderPath(
                Environment.SpecialFolder.LocalApplicationData,
                Environment.SpecialFolderOption.DoNotVerify
            );
            if (!Path.IsPathFullyQualified(userData))
            {
                return null;
            }

            var entryName = Assembly.GetEntryAssembly()?.GetName().Name;
            var appName = string.IsNullOrWhiteSpace(entryName) ? "Asv.Avalonia" : entryName;
            var directory = Path.Combine(userData, appName, "CrashReports");
            return WriteReportToFile(directory, reportContent);
        }
        catch (Exception)
        {
            return null;
        }
    }

    private static string? TryWriteToTempDirectory(string reportContent)
    {
        try
        {
            var directory = Directory.CreateTempSubdirectory("asv-crash-");
            var path = CreateUniqueReportFile(
                directory.FullName,
                reportContent,
                DefaultFilePrefix,
                DefaultExtension
            );
            if (path is null)
            {
                Directory.Delete(directory.FullName, false);
            }

            return path;
        }
        catch (Exception)
        {
            return null;
        }
    }

    private static string? WriteReportToFile(
        string dir,
        string reportContent,
        int maxCrashFiles = DefaultMaxCrashFiles,
        string filePrefix = DefaultFilePrefix,
        string ext = DefaultExtension
    )
    {
        lock (CrashFileHistorySync)
        {
            Directory.CreateDirectory(dir);
            var normalizedExt = ext.TrimStart('.');
            if (string.IsNullOrWhiteSpace(normalizedExt))
            {
                normalizedExt = DefaultExtension;
            }

            var writtenPath = CreateUniqueReportFile(dir, reportContent, filePrefix, normalizedExt);
            if (writtenPath is not null)
            {
                PruneOldCrashFiles(dir, maxCrashFiles, filePrefix, normalizedExt, writtenPath);
            }

            return writtenPath;
        }
    }

    private static string? CreateUniqueReportFile(
        string dir,
        string reportContent,
        string filePrefix,
        string ext
    )
    {
        for (var attempt = 0; attempt < CrashFileWriteAttemptCount; attempt++)
        {
            var seq = Interlocked.Increment(ref _crashFileSequence);
            var stamp = DateTime.UtcNow.ToString(
                "yyyyMMdd_HHmmssfff",
                CultureInfo.InvariantCulture
            );
            var suffix = attempt > 0 ? $"_{Guid.NewGuid():N}" : string.Empty;
            var fileName = string.Format(
                CultureInfo.InvariantCulture,
                "{0}{1}_{2}_{3:D4}{4}.{5}",
                filePrefix,
                stamp,
                Environment.ProcessId,
                seq,
                suffix,
                ext
            );
            var path = Path.Combine(dir, fileName);
            var tempPath = Path.Combine(dir, $".{Guid.NewGuid():N}.tmp");
            var createdTempFile = false;
            var published = false;

            try
            {
                using (
                    var stream = new FileStream(
                        tempPath,
                        FileMode.CreateNew,
                        FileAccess.Write,
                        FileShare.None
                    )
                )
                {
                    createdTempFile = true;
                    using var writer = new StreamWriter(stream, Encoding.UTF8);
                    writer.Write(reportContent);
                }

                File.Move(tempPath, path, overwrite: false);
                published = true;
                return path;
            }
            catch (IOException) when (attempt < CrashFileWriteAttemptCount - 1)
            {
                // Retry with a fresh name on collision or transient conflict.
            }
            catch (Exception ex) when (IsStorageFailure(ex))
            {
                return null;
            }
            finally
            {
                if (createdTempFile && !published)
                {
                    TryDeleteFile(tempPath);
                }
            }
        }

        return null;
    }

    private static void PruneOldCrashFiles(
        string dir,
        int maxCrashFiles,
        string filePrefix,
        string ext,
        string currentPath
    )
    {
        var keepCount = Math.Max(1, maxCrashFiles);
        var currentFileName = Path.GetFileName(currentPath);

        string[] toDelete;
        try
        {
            toDelete = Directory
                .EnumerateFiles(dir, $"{filePrefix}*.{ext}")
                .Where(file =>
                    !string.Equals(
                        Path.GetFileName(file),
                        currentFileName,
                        StringComparison.Ordinal
                    )
                )
                .OrderByDescending(File.GetLastWriteTimeUtc)
                .ThenByDescending(Path.GetFileName, StringComparer.Ordinal)
                .Skip(keepCount - 1)
                .ToArray();
        }
        catch (Exception ex) when (IsStorageFailure(ex))
        {
            return;
        }

        foreach (var file in toDelete)
        {
            TryDeleteFile(file);
        }
    }

    private static void TryDeleteFile(string path)
    {
        try
        {
            if (File.Exists(path))
            {
                File.Delete(path);
            }
        }
        catch (Exception ex) when (IsStorageFailure(ex))
        {
            // Best-effort cleanup must not break crash reporting.
        }
    }

    private static bool IsStorageFailure(Exception ex) =>
        ex
            is IOException
                or UnauthorizedAccessException
                or SecurityException
                or ArgumentException
                or NotSupportedException;

    [RequiresUnreferencedCode(
        "Reads Exception.TargetSite metadata, which can be removed by trimming."
    )]
    private static string BuildSafe(Exception ex)
    {
        try
        {
            return Build(ex);
        }
        catch (Exception formatEx)
        {
            return $"APPLICATION CRASH REPORT (MINIMAL){Environment.NewLine}"
                + $"Timestamp (UTC): {DateTime.UtcNow:O}{Environment.NewLine}"
                + $"Process: {Environment.ProcessId}{Environment.NewLine}"
                + $"Exception Type: {ex.GetType().FullName}{Environment.NewLine}"
                + $"HResult: 0x{ex.HResult:X8}{Environment.NewLine}"
                + $"Formatting Error: {formatEx.GetType().FullName}";
        }
    }

    private static void AppendHeader(Action<string> appendLine)
    {
        appendLine("====================================================");
        appendLine("                APPLICATION CRASH REPORT            ");
        appendLine("====================================================");
        appendLine($"Timestamp (UTC): {DateTime.UtcNow:O}");
        appendLine($"Timestamp (Local): {DateTime.Now:O}");
        appendLine($"Process: {Environment.ProcessId}");
        appendLine($"Thread: {Thread.CurrentThread.ManagedThreadId}");
        appendLine("====================================================");
        appendLine(string.Empty);
    }

    private static void AppendEnvironment(Action<string> appendLine)
    {
        appendLine("ENVIRONMENT");
        appendLine("----------------------------------------------------");

        string[] lines;
        try
        {
            var entryAsm = Assembly.GetEntryAssembly();
            lines =
            [
                $"App: {entryAsm?.GetName().Name}",
                $"Version: {entryAsm?.GetName().Version}",
                $"BaseDirectory: {AppContext.BaseDirectory}",
                $"OS: {Environment.OSVersion}",
                $".NET: {Environment.Version}",
                $"64bit OS: {Environment.Is64BitOperatingSystem}",
                $"64bit Process: {Environment.Is64BitProcess}",
                $"Machine: {Environment.MachineName}",
                $"User: {Environment.UserName}",
                $"ProcessorCount: {Environment.ProcessorCount}",
                $"CurrentDirectory: {Environment.CurrentDirectory}",
                $"CommandLine: {Environment.CommandLine}",
            ];
        }
        catch (Exception)
        {
            lines = ["[Environment details unavailable]"];
        }

        foreach (var line in lines)
        {
            appendLine(line);
        }

        appendLine(string.Empty);
    }

    [RequiresUnreferencedCode(
        "Reads Exception.TargetSite metadata, which can be removed by trimming."
    )]
    private static void AppendExceptionRecursive(Action<string> appendLine, Exception ex, int level)
    {
        var indent = new string(' ', level * 2);

        appendLine($"{indent}EXCEPTION LEVEL {level}");
        appendLine($"{indent}----------------------------------------------------");
        appendLine($"{indent}Type: {ex.GetType().FullName}");
        appendLine($"{indent}Message: {SafeFormat(() => ex.Message)}");
        appendLine($"{indent}HResult: 0x{ex.HResult:X8}");
        appendLine($"{indent}Source: {SafeFormat(() => ex.Source)}");

        var targetSite = SafeFormat(() =>
            ex.TargetSite is null
                ? null
                : $"{ex.TargetSite.DeclaringType?.FullName}.{ex.TargetSite.Name}"
        );
        if (!string.IsNullOrEmpty(targetSite))
        {
            appendLine($"{indent}TargetSite: {targetSite}");
        }

        List<string>? dataLines = null;
        try
        {
            if (ex.Data is { Count: > 0 })
            {
                dataLines = new List<string>(ex.Data.Count);
                foreach (DictionaryEntry entry in ex.Data)
                {
                    dataLines.Add(
                        $"{indent}  {SafeFormat(() => entry.Key)} = {SafeFormat(() => entry.Value)}"
                    );
                }
            }
        }
        catch (Exception dataEx)
        {
            dataLines ??= [];
            dataLines.Add($"{indent}  [Failed to format: {dataEx.GetType().FullName}]");
        }

        if (dataLines is not null)
        {
            appendLine($"{indent}Data:");
            foreach (var line in dataLines)
            {
                appendLine(line);
            }
        }

        var stackTrace = SafeFormat(() => ex.StackTrace);
        if (!string.IsNullOrWhiteSpace(stackTrace))
        {
            appendLine($"{indent}StackTrace:");
            AppendStackTrace(appendLine, stackTrace, indent + "  ");
        }

        if (ex is AggregateException agg)
        {
            var i = 0;
            foreach (var inner in agg.InnerExceptions)
            {
                appendLine(string.Empty);
                appendLine($"{indent}Aggregate Inner #{i}");
                AppendExceptionRecursive(appendLine, inner, level + 1);
                i++;
            }
        }
        else if (ex.InnerException is not null)
        {
            appendLine(string.Empty);
            appendLine($"{indent}InnerException:");
            AppendExceptionRecursive(appendLine, ex.InnerException, level + 1);
        }
    }

    private static string SafeFormat(Func<object?> getter)
    {
        try
        {
            return getter()?.ToString() ?? string.Empty;
        }
        catch (Exception ex)
        {
            return $"[Failed to format: {ex.GetType().FullName}]";
        }
    }

    private static void AppendStackTrace(Action<string> appendLine, string stack, string indent)
    {
        using var reader = new StringReader(stack);

        while (reader.ReadLine() is { } line)
        {
            appendLine(indent + line.Trim());
        }
    }
}
