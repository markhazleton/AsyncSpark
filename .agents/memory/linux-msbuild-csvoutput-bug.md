---
name: Linux MSBuild CsvOutputFolder Backslash Bug
description: Why Windows-style CsvOutputFolder paths break MSBuild **/*.resx globbing on Linux
---

Never let `CsvOutputFolder` resolve to a Windows-style path with backslashes (such as `c:\temp\WebSpark\CsvOutput`) when running `AsyncSpark.Web` on Linux.

**Why:** On Linux, `WebSpark.HttpClientUtility` creates a literal directory named `c:\temp\WebSpark\CsvOutput` inside `AsyncSpark.Web/`. Backslashes in a project subdirectory name cause subsequent `dotnet build` / `dotnet run` invocations to fail with `MSB3552: Resource file "**/*.resx" cannot be found`.

**How to apply:** Keep `CsvOutputFolder` overridden to a POSIX path outside the project directory (e.g. `/tmp/WebSpark/CsvOutput`) in `AsyncSpark.Web/appsettings.Development.json` (and any Linux deployment environment config). If `MSB3552` ever recurs, remove any literal backslash-named folder inside `AsyncSpark.Web/`.
