---
devspark_version: 9.7.0
reviewed: 2026-12-09
package: WebSpark.HttpClientUtility
version: 3.0.0
source_commit: 8006315fbf1fca6d9578ad9932fbe4751887ae6a
---

# WebSpark v3: compatibility, responsibilities, and credential redaction

## Evidence and scope

Reviewed the [NuGet 3.0.0 page](https://www.nuget.org/packages/WebSpark.HttpClientUtility/3.0.0),
registration metadata, downloaded package, and the repository at the
[v3.0.0 release](https://github.com/markhazleton/WebSpark.HttpClientUtility/releases/tag/v3.0.0).
The package was published December 3, 2026. Its embedded source commit matches that release tag.
AsyncSpark currently references 2.5.0 in the web and weather projects.

Offline probes ran against the published package in temporary projects; no AsyncSpark project was
retargeted, no real provider was contacted, and no real API key was used.

## Does the package block .NET 11?

No framework-compatibility blocker was reproduced. The package contains net8.0, net9.0, and net10.0
assemblies. An isolated net11.0 application restored, built, and ran on .NET 11.0.1 using
`lib/net10.0/WebSpark.HttpClientUtility.dll` for both compile and runtime assets.

This follows [NuGet's compatible-framework selection](https://learn.microsoft.com/en-us/dotnet/standard/library-guidance/nuget-package-compatibility-rules):
an exact assembly for the application's target framework is not always required.
The probe establishes this package path, not whole-application, Bootswatch, container, or Azure compatibility.

Adding .NET 11 to the package's CI and support documentation would make its tested support explicit.
A native net11.0 target is useful if the library adopts .NET 11-specific APIs; it is not a prerequisite
for AsyncSpark consuming the existing compatible assembly. Framework migration and v3 adoption are
separate changes, with their own verification.

## How v3 maps to the research

The [registration implementation](https://github.com/markhazleton/WebSpark.HttpClientUtility/blob/v3.0.0/WebSpark.HttpClientUtility/ServiceCollectionExtensions.cs)
uses a named factory client, exposes its builder, and places retry/circuit breaking inside HTTP transport.
Authentication is applied per attempt. Its built-in resilience remains disabled by default and, when
enabled, supplies retry plus circuit breaking rather than the full standard timeout/limiter pipeline.
Weather and Bootswatch use the same library client by default; provider isolation needs an explicit decision.

[HybridCache integration](https://github.com/markhazleton/WebSpark.HttpClientUtility/blob/v3.0.0/WebSpark.HttpClientUtility/RequestResult/HttpRequestResultServiceCache.cs)
coalesces concurrent misses, returns payload copies, and caches successful GET/HEAD responses only.
The default cache duration is zero; AsyncSpark explicitly sets weather durations to 90/30 minutes.

The [response service](https://github.com/markhazleton/WebSpark.HttpClientUtility/blob/v3.0.0/WebSpark.HttpClientUtility/RequestResult/HttpRequestResultService.cs)
uses ResponseHeadersRead and disposes responses. The
[streaming helper](https://github.com/markhazleton/WebSpark.HttpClientUtility/blob/v3.0.0/WebSpark.HttpClientUtility/Streaming/StreamingHelper.cs)
streams above the configured Content-Length threshold and buffers smaller or unknown-length bodies.
The host still owns body deadlines, size limits, admission, and provider quotas.

JsonTypeInfo overloads and a fake network handler support measured serialization improvements and
production-pipeline tests. The host owns telemetry identity and exports. These capabilities advance
the report's architecture; they do not establish application performance gains.

## Published-package probe results

| Probe | Observed result | Planning consequence |
| --- | --- | --- |
| .NET 11 restore/build/run | Pass; compatible net10.0 asset selected | No need to wait for a package net11.0 target |
| GET returning 503 then 200 | Two network attempts, final 200 | Real HTTP failures reach resilience |
| POST returning 503 then 200 | Two network attempts, final 200 | Add method-aware retry policy before enabling resilience for writes |
| Cancellation during send | Local handler stopped; service returned a 408 result without propagating an exception | Retain AsyncSpark's pre/post token checks and caller/deadline distinction |
| JsonPropertyName with UseNewtonsoftJson enabled | Provider field mapped correctly | The option alone does not establish a weather serializer defect |
| URL sanitizer with synthetic appid value | Value remained visible | Credential redaction requires repair |
| Restore with existing OpenTelemetry 1.15.3 pins | NU1605 downgrade errors | Align dependencies with v3 rather than suppressing conflicts |

V3 requires OpenTelemetry components at least 1.20.1 and Microsoft.Extensions dependencies at least
10.0.15, with Http.Resilience/HybridCache 10.11.1. These are dependency floors, not a recommendation
to pin every dependency forever or force every package to major version 11.

## What is wrong with appid?

The parameter is supported on the wire. OpenWeatherMap documents `appid` as its required API-key
parameter, including for [city-name requests](https://openweathermap.org/api/current#name).
Do not rename it to `apikey` or replace it with an undocumented header.

The defect is diagnostic redaction. The package's
[LoggingUtility.IsSensitiveParameter](https://github.com/markhazleton/WebSpark.HttpClientUtility/blob/v3.0.0/WebSpark.HttpClientUtility/Utilities/Logging/LoggingUtility.cs)
uses a case-insensitive substring list containing names such as key, token, secret, and auth.
`appid` matches none of them. SanitizeUrl therefore preserves its value when producing request logs.
AsyncSpark's redaction of returned error strings does not protect logs emitted earlier inside the library.

The same sensitive-name omission exists in the
[2.5.0 sanitizer](https://github.com/markhazleton/WebSpark.HttpClientUtility/blob/v2.5.0/WebSpark.HttpClientUtility/Utilities/Logging/LoggingUtility.cs).
This is an existing integration concern, not a defect introduced only by the v3 upgrade.

For a synthetic request:

```text
Outbound request: .../weather?q=Dallas&appid=dummy-review-key
Desired log:     .../weather?q=Dallas&appid=[REDACTED]
Observed helper: .../weather?q=Dallas&appid=dummy-review-key
```

This establishes an exposure path, not evidence that a real key was exposed in this deployment.

## Required package follow-up and application ownership

The upstream correction should recognize appid case-insensitively, ideally allow provider-specific
sensitive query names, and use robust query parsing. All diagnostic surfaces must use the same safe
representation: request/error logs, traces, cURL/debug exports, cache diagnostics, and UI output.
Regression coverage should include casing, repeated/encoded query names, and failure paths, and prove
that the outbound request still contains the original provider credential.

Until a patched version is available and verified, AsyncSpark needs an effective, tested diagnostic
redaction boundary or must prevent credential-bearing diagnostics for that integration. Filtering only
returned error messages is insufficient. A package upgrade or a framework upgrade does not repair this
behavior by itself. Redaction safety gates credential-enabled demo release, not net11.0 compilation.

Unsafe-method retries, total/attempt/body deadlines, concurrency/rate limits, and provider partitioning
also need explicit application policy or an agreed package enhancement. Do not stack another pipeline
on top of package resilience accidentally. Do not remove AsyncSpark's direct Polly dependency while
its other demos still use it.

## Serializer finding correction

The request-result service uses System.Text.Json directly in both
[2.5.0](https://github.com/markhazleton/WebSpark.HttpClientUtility/blob/v2.5.0/WebSpark.HttpClientUtility/RequestResult/HttpRequestResultService.cs)
and 3.0.0. The earlier assessment's blanket serializer-mismatch claim is withdrawn.
Keep current/forecast/error fixture verification, but do not prescribe a serializer rewrite from
UseNewtonsoftJson alone or change Bootswatch behavior without testing its actual path.

## Reproduction

The temporary directory `asyncspark-webspark-v3-review` contains the downloaded package and isolated
net10.0/net11.0 probes. Recreate these small probes when implementing; the temporary files are not
required delivery artifacts. The .NET 11 probe used SDK 11.0.101 and runtime 11.0.1, a fake primary
handler, and the unchanged published 3.0.0 package.
