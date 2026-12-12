---
id: asyncspark-verification-guide
type: authoritative-reference
title: Build, security, and verification
source_of_truth:
  - .github/workflows/main_asyncspark.yml
  - .github/scripts/check-coverage.ps1
  - .github/scripts/publish-zip.ps1
  - Directory.Build.props
  - NuGet.Config
  - AsyncSpark.Tests
---

# Build, security, and verification

Use the .NET 11 SDK, Node.js 24, npm, and PowerShell 7. From the repository root:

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
WebSpark.Bootswatch 2.x no longer brings the affected ASP.NET Core 2.3 packages, so no explicit
WebUtilities compatibility floor is needed. The serviced ASP.NET Core OpenAPI package supplies the
patched Microsoft.OpenApi dependency. npm updates must preserve the lockfile and pass both
the audit and the webpack build.

MSTest tests cover the weather transport contract and mapping, caller/deadline cancellation,
retry cancellation, response contracts, application pages, monitoring, OpenAPI generation,
and the coverage gate. Host integration tests replace outbound HTTP handlers and the weather
provider with offline fixtures, so real provider credentials or network calls are unnecessary.

Pull requests into main run the build, tests, security audits, and coverage gate. Test and
coverage evidence is uploaded even when verification fails. Successful non-PR runs also create
a publish ZIP. Repository branch protection must require the build check to enforce verification
before merging; workflow configuration alone does not configure that setting.

## Publish ZIP and manual Azure VM deployment

Create the package locally from the repository root using PowerShell 7, the .NET 11 SDK, and
Node.js 24:

```powershell
pwsh -NoProfile -File .github/scripts/publish-zip.ps1
```

The helper installs/audits the locked npm dependencies and publishes the Release web application
to a fresh temporary directory before creating `artifacts/AsyncSpark.Web.zip` and
`artifacts/AsyncSpark.Web.zip.sha256`. It fails if publish or required-output validation fails.
The output directory is git-ignored. `-OutputDirectory <path>` selects another output location.
`-NoBuild` reuses an existing Release build and frontend assets, skipping restore/build/npm;
use it only after the verification commands above, as CI does.

The ZIP contains the publish files at its root: application DLL, dependency/runtime manifests,
dependency assemblies, configuration defaults, and `wwwroot` assets. It is framework-dependent
with no platform-specific apphost, following [.NET's portable DLL publishing model](https://learn.microsoft.com/en-us/dotnet/core/deploying/).
The VM needs the ASP.NET Core 11 runtime for its operating system and architecture. An SDK or
Node.js installation is not needed on the VM. Windows IIS hosting additionally needs the matching
ASP.NET Core Hosting Bundle.

For CI output, download `AsyncSpark.Web-publish` from the successful Actions run. It is retained
for seven days. GitHub's download wraps the ZIP/checksum in an artifact archive: extract that
download first, then deploy the contained `AsyncSpark.Web.zip`. Alternatively:

```powershell
gh run download <run-id> --repo markhazleton/AsyncSpark --name AsyncSpark.Web-publish --dir artifacts
Get-FileHash artifacts/AsyncSpark.Web.zip -Algorithm SHA256
```

Compare the hash with `AsyncSpark.Web.zip.sha256` after transfer. On Linux, use
`sha256sum -c AsyncSpark.Web.zip.sha256` from the directory containing both files.

Manual deployment and rollback are operator actions:

1. Retain the previous working release and the VM's external configuration. Stop the app's
   existing IIS site/application pool or service before switching releases.
2. Extract the publish ZIP into a new versioned release directory. Configure the service's
   working directory to that folder; do not copy repository source or build output instead.
3. Set `ASPNETCORE_ENVIRONMENT=Production` and supply production settings/secrets through the
   VM's protected configuration or secret provider. Provide `OpenWeatherMapApiKey` if enabling weather calls.
   `CsvOutputFolder` is no longer used: the app turns it off because the HTTP library would save the
   API key to that folder. Delete any `curl_commands.*` files left from earlier releases. Keep
   machine-specific secrets outside the ZIP.
4. Start the application using the existing IIS or service configuration. For a direct loopback
   smoke check from the extracted directory, run `dotnet AsyncSpark.Web.dll --urls http://127.0.0.1:5000`.
   Keep public HTTPS and reverse-proxy/process supervision in the VM's hosting configuration.
5. Verify `/health`, `/Home/Index`, and `/api-test-spark/` through the intended public HTTPS endpoint.
   Record the deployed commit/artifact checksum and observed results. If checks fail, stop the
   service, switch back to the retained release/configuration, restart, and recheck health.

GitHub Actions has no Azure login, OIDC permission, App Service upload, VM connection, or
production deployment step. Package verification proves the artifact can run; it does not claim
that a VM deployment or production health check has occurred.
