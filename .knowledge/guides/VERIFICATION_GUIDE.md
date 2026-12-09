---
id: asyncspark-verification-guide
type: authoritative-reference
title: Build, security, and verification
source_of_truth:
  - .github/workflows/main_asyncspark.yml
  - .github/scripts/check-coverage.ps1
  - Directory.Build.props
  - NuGet.Config
  - AsyncSpark.Tests
---

# Build, security, and verification

Use the .NET 10 SDK, Node.js 24, npm, and PowerShell 7. From the repository root:

```powershell
npm ci --prefix AsyncSpark.Web
npm audit --prefix AsyncSpark.Web --audit-level=low
dotnet restore AsyncSpark.sln
dotnet build AsyncSpark.sln --configuration Release --no-restore
dotnet test AsyncSpark.Tests/AsyncSpark.Tests.csproj --configuration Release --no-build --no-restore --collect:"XPlat Code Coverage" --logger trx --results-directory ./TestResults --blame-hang-timeout 60s
pwsh -NoProfile -File .github/scripts/check-coverage.ps1 -ResultsDirectory ./TestResults
```

Use a fresh results directory for each run. The gate requires one combined Cobertura report,
deduplicates identical attachments, and compares the unrounded covered/valid line counters
against 80%. Missing, malformed, empty, inconsistent, or ambiguous reports fail validation.
Coverage includes the instrumented application and generated OpenAPI support; no custom
coverage exclusions are configured.

NuGet restores use NuGet.org for packages and advisory data. Restore audits all transitive
dependencies and treats vulnerability advisories and unavailable audit data as errors.
Keep the explicit WebUtilities compatibility floor until the Bootswatch dependency graph no
longer brings the affected 2.3 packages. The serviced ASP.NET Core OpenAPI package supplies the
patched Microsoft.OpenApi dependency. npm updates must preserve the lockfile and pass both
the audit and the webpack build.

MSTest tests cover the weather transport contract and mapping, caller/deadline cancellation,
retry cancellation, response contracts, application pages, monitoring, OpenAPI generation,
and the coverage gate. Host integration tests replace outbound HTTP handlers and the weather
provider with offline fixtures, so real provider credentials or network calls are unnecessary.

Pull requests into main run the build, tests, security audits, and coverage gate. Test and
coverage evidence is uploaded even when verification fails. Deployment is restricted to
successful non-PR runs on main. Repository branch protection must require the build check
to enforce this before merging; workflow configuration alone does not configure that setting.
