# FAQ

## Where are crash reports saved? {id="crash-reports"}

When an unhandled exception reaches `Main`, `AppHost.HandleApplicationCrash(Exception)` writes a diagnostic crash
report via `ExceptionReport.TryWrite`. Startup exceptions caught by `PluginBootloader` while loading or initializing
plugins use the same `ExceptionReport.TryWrite` flow.

### Default location

By default, crash reports are written inside the application's own storage:

* **Application crashes (`AppHost.HandleApplicationCrash`)**: `<ContentRootPath>/data/crashes/` (resolved through
  `IAppPath` when available; if the crash occurs before the host is built or after it is disposed, it falls back
  directly to the fallback locations below).
* **Plugin startup crashes (`PluginBootloader`)**: the plugin's own directory (for example `plugins/<plugin-folder>/`
  or the directory containing the plugin assembly).

### Fallback locations

If the default directory is unavailable or cannot be written to (for example, when the application is installed in a
read-only directory such as `Program Files`), `ExceptionReport.TryWrite` automatically falls back to a per-user
`CrashReports` folder under `Environment.SpecialFolder.LocalApplicationData` (where `<AppName>` is the entry assembly
name, or `Asv.Avalonia` if unavailable):

| Platform | Fallback directory |
|----------|--------------------|
| Windows  | `%\LOCALAPPDATA%\<AppName>\CrashReports\` |
| macOS    | `~/Library/Application Support/<AppName>/CrashReports/` |
| Linux    | `$XDG_DATA_HOME/<AppName>/CrashReports/` (defaults to `~/.local/share/<AppName>/CrashReports/`) |

If the per-user directory is also unavailable or cannot be written to, `ExceptionReport.TryWrite` falls back to a newly
created `asv-crash-*` subdirectory inside the system temporary directory (`Path.GetTempPath()`).

### File naming and retention

Each crash creates a new, immutable file so multiple processes starting simultaneously or repeated crashes do not
overwrite or rename previous reports:

```text
#crash_<yyyyMMdd_HHmmssfff>_<pid>_<seq>[_<guid>].log
```

* `<yyyyMMdd_HHmmssfff>` — UTC timestamp down to milliseconds.
* `<pid>` — OS process identifier (`Environment.ProcessId`).
* `<seq>` — per-process sequence number.
* `<guid>` — optional disambiguation suffix added on a retry after a file conflict.

By default, up to 10 most recent crash report files are kept in the target directory (both the default folder and the
per-user `CrashReports` fallback) and older files are deleted automatically.

### Logs and console output

In addition to saving the file, `AppHost.HandleApplicationCrash` also:

1. Logs a `Critical` entry under the `AppHost` logger category with the exact path to the saved crash report file,
   provided the application host and logging pipeline are available. Buffered or asynchronous file log sinks may not
   flush before process termination, so treat the crash report file itself as the primary diagnostic record.
2. Writes the crash report content and the saved file path (or a failure notice) to standard error (`stderr`).

File storage, critical logging, and `stderr` output are isolated from each other. If formatting an exception property
or `Exception.Data` entry fails, the failing value is replaced with a diagnostic marker and the rest of the report is
still written; if full formatting fails, a minimal report containing at least the original exception type is emitted.
