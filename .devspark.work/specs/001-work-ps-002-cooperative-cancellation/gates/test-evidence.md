---
devspark_version: 9.7.0
---

# Cancellation test evidence

Local runs below used HEAD `a0aa42045433fca1e7ab71f020777e0134de6e4d` with a dirty working tree.
They are local evidence, distinct from the clean hosted run below.

## Hosted Linux verification

- commit: 9a42f376e8cc5a4e9f1648022b8a7fa26cff6f04
- tree: clean GitHub Actions checkout
- command: `dotnet test AsyncSpark.Tests/AsyncSpark.Tests.csproj --configuration Release --collect:"XPlat Code Coverage" --logger trx --results-directory ./TestResults --no-build --no-restore --blame-hang-timeout 60s`
- result: 102 passed, 0 failed, 0 skipped; exit 0
- run_at: 2026-12-09T21:13:46Z
- run_by: GitHub Actions workflow_dispatch, requested by implement
- environment: Ubuntu 26.04 GitHub-hosted runner, net10.0
- source: [workflow run 48406521663](https://github.com/markhazleton/AsyncSpark/actions/runs/48406521663), build job 148670195561

`dotnet build AsyncSpark.sln --configuration Release --no-restore` passed with zero warnings/errors.
`./.github/scripts/check-coverage.ps1 -ResultsDirectory ./TestResults` passed at 83.82%
(1,963/2,342 lines; required 80%). npm audit reported zero vulnerabilities; NuGet restore/audit,
publish, and artifact upload succeeded. The deployment job was skipped on the feature branch.
The job log confirms checkout SHA `9a42f376e8cc5a4e9f1648022b8a7fa26cff6f04`.

The subsequent completion commit changes only this evidence and work.md. Reuse of this hosted
result is valid: no tested behavior, dependency, test, shared fixture, configuration, or environment
changes after this run. No separate independent review or deployed-environment pass is claimed.

## Completed bulk response and host regression

- commit: a0aa42045433fca1e7ab71f020777e0134de6e4d
- tree: dirty
- command: `dotnet test AsyncSpark.Tests/AsyncSpark.Tests.csproj -c Release --no-restore --collect:"XPlat Code Coverage" --results-directory C:/Users/markh/AppData/Local/Temp/asyncspark-cancellation-complete --logger trx --blame-hang-timeout 60s --verbosity quiet`
- result: 102 passed, 0 failed, 0 skipped; exit 0
- run_at: 2026-12-09T21:10:16Z
- run_by: implement
- environment: Windows, net10.0, local/in-process application host with offline handlers

Coverage check: `pwsh -NoProfile -File .github/scripts/check-coverage.ps1 -ResultsDirectory C:/Users/markh/AppData/Local/Temp/asyncspark-cancellation-complete`
passed at 83.86% (1,964/2,342 lines; required 80%).
`dotnet build AsyncSpark.sln -c Release --no-restore --verbosity quiet` passed, zero warnings/errors.

The bulk response tests were added before the response fix:
`dotnet test AsyncSpark.Tests/AsyncSpark.Tests.csproj -c Release --no-restore --filter FullyQualifiedName~BulkCancellationTests --results-directory C:/Users/markh/AppData/Local/Temp/asyncspark-bulk-before --logger trx --verbosity quiet`
failed 10/10, exit 1. The same filter after the fix, using `asyncspark-bulk-after`, passed 10/10,
exit 0. It covers GET/POST, action-token/request-abort/deadline, caller precedence, withheld partial
results, no redirect, no further admission, actual in-flight termination, and timer disposal.

The full suite also exercises the actual application/GET/decorator/HTTP-handler chain during
deadline expiry and client disconnect. The initial host test run passed 11/12 and failed one assertion
because HttpClient throws the derived TaskCanceledException. The corrected assertion accepts
OperationCanceledException and its derived types; both host scenarios pass in the full 102-test run.

## Earlier local suite

- commit: a0aa42045433fca1e7ab71f020777e0134de6e4d
- tree: dirty
- command: `dotnet test AsyncSpark.Tests/AsyncSpark.Tests.csproj -c Release --no-restore --collect:"XPlat Code Coverage" --results-directory C:/Users/markh/AppData/Local/Temp/asyncspark-cancellation-verified --logger trx --blame-hang-timeout 60s --verbosity quiet`
- result: 92 passed, 0 failed, 0 skipped; exit 0
- run_at: 2026-12-09T19:42:07Z
- run_by: implement
- environment: Windows, net10.0, local/in-process application host with offline handlers

`pwsh -NoProfile -File .github/scripts/check-coverage.ps1 -ResultsDirectory C:/Users/markh/AppData/Local/Temp/asyncspark-cancellation-verified`
passed: 83.68%, 1,948/2,328 instrumented lines; required threshold remains 80%.
No coverage exclusions were added. Full `dotnet build AsyncSpark.sln -c Release --no-restore --verbosity quiet`
also passed with zero warnings/errors. The existing frontend file hash remained
`418145F47972F4B84AEACA65EE01082B77B19EDA8F7542EAB2848ECCBC339B45`.

## Focused regression proof

Before production edits, the following command returned exit 1 with 6 failed, 0 passed, 0 skipped:

```powershell
dotnet test AsyncSpark.Tests/AsyncSpark.Tests.csproj -c Release --no-restore --filter 'FullyQualifiedName~HttpGetCancellationTests|FullyQualifiedName~RemoteCancellationTests|FullyQualifiedName~WithCleanup_ExecutesCleanup' --results-directory C:/Users/markh/AppData/Local/Temp/asyncspark-cancellation-before --logger trx --verbosity quiet
```

The failures demonstrated swallowed GET/decorator cancellation, an undisposed response, ignored
request abort, and incorrect cleanup flags on success/cancellation. Running the same filter after
the fixes (results directory `asyncspark-cancellation-after`) returned exit 0: 6 passed, 0 failed/skipped.

The complete suite additionally verifies actual worker termination, no rescheduled work, body-read
cancellation and disposal, caller/deadline precedence, the controlled host timeout, and bulk
admission/in-flight cleanup. At this earlier point bulk presentation was not yet implemented;
the newer response and host regressions above provide its evidence.

## Evidence limits

Earlier local WSL/Docker checks could not provide Linux evidence; the hosted run above now supplies
it. Provider traffic remains replaced by offline HTTP handlers, so no live provider or production
deployment validation is claimed. No independent verification/closeout gate is asserted by this record.
