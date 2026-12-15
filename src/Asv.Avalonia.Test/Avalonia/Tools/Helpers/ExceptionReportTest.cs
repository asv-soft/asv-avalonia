using System.Globalization;
using System.Text.RegularExpressions;
using Xunit;

namespace Asv.Avalonia.Test;

public class ExceptionReportTest
{
    [Fact]
    public void WriteToFile_DefaultPrefix_CreatesProcessScopedUniqueFileName()
    {
        // Arrange
        var dir = CreateTempDirectory();

        try
        {
            // Act
            ExceptionReport.WriteToFile(dir, "test report");

            // Assert
            var files = Directory.EnumerateFiles(dir, "#crash_*.log").ToArray();
            var file = Assert.Single(files);
            var fileName = Path.GetFileName(file);
            var expectedPid = Environment.ProcessId.ToString(CultureInfo.InvariantCulture);

            Assert.Matches(
                $@"^#crash_\d{{8}}_\d{{9}}_{Regex.Escape(expectedPid)}_\d{{4,}}\.log$",
                fileName
            );
            Assert.False(fileName.StartsWith("##crash__", StringComparison.Ordinal));
            Assert.Equal("test report", File.ReadAllText(file));
        }
        finally
        {
            Directory.Delete(dir, true);
        }
    }

    [Fact]
    public void WriteToFile_DefaultPrefix_KeepsSeparateFilesAndPrunesOldest()
    {
        // Arrange
        var dir = CreateTempDirectory();

        try
        {
            ExceptionReport.WriteToFile(dir, "first report", maxCrashFiles: 2);
            ExceptionReport.WriteToFile(dir, "second report", maxCrashFiles: 2);
            var secondPath = Directory
                .EnumerateFiles(dir, "#crash_*.log")
                .Single(file => File.ReadAllText(file) == "second report");

            // Act
            ExceptionReport.WriteToFile(dir, "third report", maxCrashFiles: 2);

            // Assert
            var files = Directory.EnumerateFiles(dir, "#crash_*.log").ToArray();
            Assert.Equal(2, files.Length);
            Assert.True(File.Exists(secondPath));
            Assert.Equal("second report", File.ReadAllText(secondPath));
            Assert.Contains(files, file => File.ReadAllText(file) == "third report");
            Assert.DoesNotContain(files, file => File.ReadAllText(file) == "first report");
        }
        finally
        {
            Directory.Delete(dir, true);
        }
    }

    [Fact]
    public async Task WriteToFile_DefaultPrefix_AllowsConcurrentWrites()
    {
        // Arrange
        var dir = CreateTempDirectory();

        try
        {
            var tasks = Enumerable
                .Range(0, 50)
                .Select(index =>
                    Task.Run(() => ExceptionReport.WriteToFile(dir, $"report {index}"))
                );

            // Act
            await Task.WhenAll(tasks);

            // Assert
            var files = Directory.EnumerateFiles(dir, "#crash_*.log").ToArray();
            Assert.Equal(10, files.Length);
            var contents = files.Select(File.ReadAllText).ToArray();
            Assert.All(
                contents,
                content => Assert.StartsWith("report ", content, StringComparison.Ordinal)
            );
            Assert.Equal(10, contents.Distinct().Count());
        }
        finally
        {
            Directory.Delete(dir, true);
        }
    }

    [Fact]
    public void WriteToFile_ExistingCrashFileIsLocked_PreservesNewReport()
    {
        // Arrange
        var dir = CreateTempDirectory();
        var lockedCrashFile = Path.Combine(dir, "#crash_0.log");

        try
        {
            using var lockStream = new FileStream(
                lockedCrashFile,
                FileMode.Create,
                FileAccess.ReadWrite,
                FileShare.None
            );

            // Act
            ExceptionReport.WriteToFile(dir, "new report", maxCrashFiles: 1);

            // Assert
            Assert.Contains(
                Directory.EnumerateFiles(dir, "#crash_*.log"),
                file => TryReadAllText(file) == "new report"
            );
        }
        finally
        {
            Directory.Delete(dir, true);
        }
    }

    [Fact]
    public void TryWrite_PrimaryDirectoryIsWritable_WritesToPrimaryDirectory()
    {
        // Arrange
        var dir = CreateTempDirectory();

        try
        {
            // Act
            var reportPath = ExceptionReport.TryWrite(dir, "primary report");

            // Assert
            Assert.NotNull(reportPath);
            var parentDir = Path.GetDirectoryName(reportPath);
            Assert.NotNull(parentDir);
            Assert.Equal(Path.GetFullPath(dir), Path.GetFullPath(parentDir));
            Assert.Equal("primary report", File.ReadAllText(reportPath));
        }
        finally
        {
            Directory.Delete(dir, true);
        }
    }

    [Fact]
    public void TryWrite_ExistingFilesHaveFutureTimestamps_KeepsCurrentReportWithinLimit()
    {
        // Arrange
        const int defaultLimit = 10;
        var dir = CreateTempDirectory();

        try
        {
            var futureUtc = DateTime.UtcNow.AddHours(1);
            for (var i = 0; i < defaultLimit; i++)
            {
                var oldPath = Path.Combine(dir, $"#crash_20990101_000000000_1_{i:D4}.log");
                File.WriteAllText(oldPath, $"old {i}");
                File.SetLastWriteTimeUtc(oldPath, futureUtc.AddSeconds(i));
            }

            // Act
            var reportPath = ExceptionReport.TryWrite(dir, "current report");

            // Assert
            Assert.NotNull(reportPath);
            Assert.True(File.Exists(reportPath));
            Assert.Equal("current report", File.ReadAllText(reportPath));
            Assert.Equal(defaultLimit, Directory.GetFiles(dir, "#crash_*.log").Length);
        }
        finally
        {
            Directory.Delete(dir, true);
        }
    }

    [Fact]
    public void WriteToFile_LimitIsOneAndExistingReportIsFutureDated_KeepsOnlyCurrentReport()
    {
        // Arrange
        var dir = CreateTempDirectory();

        try
        {
            var oldPath = ExceptionReport.TryWrite(dir, "old report");
            Assert.NotNull(oldPath);
            File.SetLastWriteTimeUtc(oldPath, DateTime.UtcNow.AddHours(1));

            // Act
            ExceptionReport.WriteToFile(dir, "current report", maxCrashFiles: 1);

            // Assert
            var file = Assert.Single(Directory.EnumerateFiles(dir, "#crash_*.log"));
            Assert.Equal("current report", File.ReadAllText(file));
        }
        finally
        {
            Directory.Delete(dir, true);
        }
    }

    [Fact]
    public void Build_ExceptionDataToStringThrows_PreservesOriginalException()
    {
        // Arrange
        var ex = new InvalidOperationException("original crash");
        ex.Data["bad"] = new ThrowingToStringValue();
        ex.Data["good"] = "kept-value";

        // Act
        var report = ExceptionReport.Build(ex);

        // Assert
        Assert.Contains("Type: System.InvalidOperationException", report);
        Assert.Contains("Message: original crash", report);
        Assert.Contains("good = kept-value", report);
        Assert.Contains("bad = [Failed to format: System.InvalidOperationException]", report);
    }

    [Fact]
    public void Build_ExceptionMessageThrows_PreservesExceptionType()
    {
        // Arrange
        var ex = new ThrowingMessageException();

        // Act
        var report = ExceptionReport.Build(ex);

        // Assert
        Assert.Contains($"Type: {typeof(ThrowingMessageException).FullName}", report);
        Assert.Contains("Message: [Failed to format: System.InvalidOperationException]", report);
    }

    [Fact]
    public void Build_AppendLineThrowsOnExceptionData_PropagatesException()
    {
        // Arrange
        var ex = new InvalidOperationException("boom");
        ex.Data["key"] = "value";

        // Act
        var exception = Record.Exception(() =>
            ExceptionReport.Build(
                ex,
                line =>
                {
                    if (line.Contains("key = value", StringComparison.Ordinal))
                    {
                        throw new IOException("sink failed");
                    }
                }
            )
        );

        // Assert
        Assert.IsType<IOException>(exception);
    }

    private static string CreateTempDirectory()
    {
        var dir = Path.Combine(Path.GetTempPath(), $"asv-avalonia-test-{Guid.NewGuid():N}");
        Directory.CreateDirectory(dir);
        return dir;
    }

    private static string? TryReadAllText(string path)
    {
        try
        {
            return File.ReadAllText(path);
        }
        catch (IOException)
        {
            return null;
        }
    }

    private sealed class ThrowingToStringValue
    {
        public override string ToString()
        {
            throw new InvalidOperationException("data format failed");
        }
    }

    private sealed class ThrowingMessageException : Exception
    {
        public override string Message =>
            throw new InvalidOperationException("message format failed");
    }
}
