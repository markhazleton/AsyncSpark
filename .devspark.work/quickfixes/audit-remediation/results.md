---
devspark_version: 9.7.0
validated_at: 2026-12-09
baseline_commit: cf3d648754811db314b588e2f3ffe1140ec21f7b
status: repository-fixes-verified
---

# Audit validation and remediation

All five grouped findings were confirmed against the current code or fresh execution.
Their repository repairs are implemented and verified. GitHub required-check settings remain
unverified because the connected integration cannot read branch protection.

## Finding outcomes

| Finding | Validation | Repair and evidence |
| --- | --- | --- |
| TEST1 | Reproduced the original five failures in 33 tests. Baseline coverage was below 80%; the workflow lacked PR triggering and could pass without parsed coverage. | Replaced cross-assembly dynamic assertions with serialized response-contract assertions and made the Polly timeout delegate cooperative. Added behavioral service, controller, host, and coverage-gate tests. Final result: 80 passed, zero failed/skipped, 83.67% line coverage. PR validation now runs, and missing/malformed/below-threshold coverage fails. |
| SEC1 | Both weather endpoints constructed plain HTTP requests with unescaped query values. | HTTPS, independently escaped location/key values, constructor guards, and credential redaction in returned/logged provider error strings. Request-contract tests verify the exact escaped URI; tests through the real WebSpark pipeline verify the HTTPS provider host. |
| ASYNC1 | Weather interfaces and adapter calls omitted cancellation; linked controller deadlines could not reach transport work. | Optional tokens now flow through both weather operations, MVC/API callers, retry execution and waits, and the request library. Pre/post cancellation checks preserve cancellation when the library returns a result. Caller cancellation returns 499; operation deadlines return 408. Tests cancel active work through the actual WebSpark pipeline to a local HTTP handler for current conditions and forecasts. |
| PKG1 | Fresh public-feed restore confirmed the advisory-bearing OpenAPI and WebUtilities graph; npm confirmed nine affected development packages. WebUtilities came from Bootswatch's older ASP.NET dependencies. | Serviced ASP.NET Core OpenAPI 10.0.16 resolves Microsoft.OpenApi 2.13.0. An explicit WebUtilities 2.3.14 floor repairs the legacy transitive path. Compatible npm lockfile updates removed the nine advisories. Both live security checks now report zero vulnerable packages. |
| DELTA4 | README linked directly to an individual archived audit and temporary research report. | Replaced both with current knowledge guides. Research/archive locations remain described without durable links to individual lifecycle artifacts. Knowledge build/integrity checks pass. |

No finding was withdrawn. The original audit's observations remain preserved; this is its subsequent
remediation record, not a rewrite of the failed baseline or certification of every constitutional rule.

## Verification

| Check | Result |
| --- | --- |
| NuGet restore with repository configuration | All five projects restored successfully |
| Release solution build, including webpack | Pass; zero warnings/errors |
| Complete MSTest run with Coverlet | 80 passed; zero failed; zero skipped |
| Unchanged whole-application coverage gate | 1,942 / 2,321 lines = 83.67%; required 80% |
| Coverage failure behavior | Missing, malformed, invalid counters, missing counters and 79.9% fail; 80% and 95% pass |
| Real request pipeline cancellation | Current conditions and forecast both cancel the local HTTP handler before completion |
| npm clean lockfile install | `npm ci` passes; zero vulnerabilities |
| Live npm audit | Zero vulnerabilities at all severities |
| Live NuGet audit, direct and transitive, all five projects | Zero reported vulnerable packages |
| Release web publish to temporary directory | Pass; no deployment |
| Knowledge index build and integrity | Pass; zero findings |
| Workflow/XML/reference checks and Git whitespace check | Pass |

Coverage includes generated OpenAPI support. No tests were skipped, no coverage exclusions were
added, and the constitutional threshold remains 80%. Host tests use offline fixtures for external
services; transport tests use the production WebSpark decorator configuration and a local HTTP
handler. No real weather credentials or live weather calls were required.

The repository now fixes package and audit sources to NuGet.org. This removes dependency on an
unrelated user-level private feed that returned 401 during initial validation. Restore audits all
transitive packages and fails on vulnerability or advisory-data retrieval errors. CI also audits npm.

Reproduce the checks using the [verification guide](../../../.knowledge/guides/VERIFICATION_GUIDE.md).
Raw test evidence is in the operating system's temporary `asyncspark-repair-transport` directory;
publish output is in `asyncspark-repair-publish`. These directories are not prerequisites for future runs.

## Remaining external verification

A GET of GitHub's main branch-protection endpoint returned `403 Resource not accessible by
integration`. The connection lacks administration access, so this does not establish whether
required checks are configured or missing. Verify that main requires the workflow's `build` check
before merging. Workflow changes are locally validated; a hosted Actions run awaits a push/PR.

The .NET 11 migration remains separate roadmap work. These repairs retain net10.0, update its
serviced dependency graph, and establish a passing baseline. Verification did not switch branches,
commit, push, deploy, mutate repository settings, or read the archive. The developer subsequently
authorized grouped commits and a push on main as a separate delivery step.
