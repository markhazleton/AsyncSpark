---
devspark_version: 9.7.0
updated: 2026-12-09
---
# Roadmap: C# remote API async best practices

## Vision

[Vision](vision.md): a runnable demonstration where C# developers learn remote API async contracts
through readable code, safe examples, controlled provider faults, and observable outcomes.
First establish a verified .NET 10 best-practice baseline. Then assess and migrate to .NET 11
as a separate platform change; the learning outcome determines the architecture.

## Current Reality

| Evidence state | Current observation |
| --- | --- |
| Verified delivered parts | Weather HTTPS, query encoding, token propagation and caller/deadline handling; dependency security repairs; offline host/transport tests; PR validation and an unchanged mandatory 80% coverage gate. Commits: `8e229ca`, `9155e54`, `39adcf2`. |
| Verified local result | Final recorded solution run passed 80/80 tests at 83.67% line coverage; build/publish passed. This is local evidence, not a green hosted run. |
| Hosted failure | [Run 29](https://github.com/markhazleton/AsyncSpark/actions/runs/48361915562) passed dependency audits and build, then failed the remote timeout assertion: expected 408, received 200. 79/80 tests passed; deployment was skipped. |
| Partial / remaining | Public bulk destination/work controls, actual mock/GET/bulk cancellation, resource ownership, explicit transport policy, credential-safe diagnostics, and complete learning explanations. |
| Package state | Web/weather still reference 2.5.0. Published v3 implements much of the researched transport design but needs explicit adoption and policy verification. |
| Compatibility evidence | An isolated net11.0 consumer restored, built and ran unchanged WebSpark 3.0.0 using its net10.0 assembly. The package's missing native net11.0 asset is not a demonstrated migration blocker. |
| Framework / operations | All five projects remain net10.0. Full .NET 11 application, container, hosting and rollback verification are pending; required-check settings could not be read (403). |

The [tracker](tracker.md) records delivery evidence and outstanding work. The
[assessment](assessment.md) and [v3 package review](package-review.md) explain the current gaps.
The original research is architecture input, not proof of the application's current behavior.

## Vision Delta

| Area | Treatment | Remaining outcome | Increment |
| --- | --- | --- | --- |
| Public API safety | Improve | Approved destinations, redirect controls, bounded work and credential-safe diagnostics | [ps-001](specs/ps-001-safe-public-demos.md) |
| End-to-end cancellation | Improve | Stop actual mock/GET/bulk/remote work and release resources | [ps-002](specs/ps-002-cooperative-cancellation.md) |
| Verification | Improve | Green hosted tests and repeatable coverage evidence; resolve the timing-sensitive failure | [ps-003](specs/ps-003-repeatable-verification.md) |
| Reusable HTTP infrastructure | Modernize | Adopt v3 with compatible packages, explicit provider policy and preserved application behavior | [ps-004](specs/ps-004-webspark-v3-remote-api-pipeline.md) |
| Framework / toolchain | Modernize | Full .NET 11 solution, CI and reproducible artifacts | [ps-005](specs/ps-005-net11-runtime-and-package-alignment.md) |
| Teaching experience | Improve | A focused scenario explains C#, expected outcomes, safe defaults and observable evidence | Every increment |
| Measurement / streaming | Investigate | Comparable workloads, coherent telemetry and justified memory/throughput changes | Later measurement horizon |
| Runtime Async / specialized protocols | Investigate | Optional evidence-backed experiments after the ordinary .NET 11 baseline | Long term |

## Strategy

Evolve the existing MVC/API application and domain adapters. Use direct C# examples and WebSpark
examples to explain the same contracts; do not turn the demo into an unrestricted HTTP proxy.
Retain ordinary Task-based async/await, factory-managed connections, and library ConfigureAwait(false).

Adopt v3's useful transport/cache improvements rather than reimplementing them, with one deliberate
resilience owner per provider boundary. Its named client and builder are the configuration surface.
The built-in retry/breaker pipeline is opt-in and does not supply all required timeout/rate policies.

Complete the research-driven refactoring and compatible NuGet updates, including v3 adoption, on
.NET 10 first. Establish green hosted CI, credential-safe diagnostics, coherent remote API policy,
and a reproducible functional baseline before starting the .NET 11 migration.

The later framework change is a separate reviewable delta. Existing compatibility probes remain
useful evidence, but further .NET 11 implementation follows the .NET 10 baseline. This is the
developer's delivery sequence, not a limitation imposed by a missing package net11.0 target.

Keep request credentials unchanged for the provider and redact their diagnostic representation.
The appid issue is a logging-security defect, not unsupported query transmission. A verified package
patch or effective app-side mitigation is needed for credential-enabled release.

## Journey

### Phase 1: verified .NET 10 best-practice baseline

This phase includes NuGet updates and the applicable recommendations from the deep-research report:
correct async/cancellation, HTTP lifetime and disposal, safe resilience, bounded work, explicit
outcomes, credential-safe observability, and demonstrated DTO/streaming behavior. Changes stay on
net10.0. Refresh compatible packages and verify them together rather than changing version numbers alone.

#### Immediate: restore trustworthy, safe examples

[ps-002](specs/ps-002-cooperative-cancellation.md) repairs the blocking simulation and preserves
cancellation through remote/GET/bulk layers. Coordinate it with
[ps-003](specs/ps-003-repeatable-verification.md) so timeout tests use controlled progress/time rather
than relying on a one-millisecond scheduling assumption. Keep the returned-status assertion meaningful.

Finish [ps-001](specs/ps-001-safe-public-demos.md): destination and redirect policy, finite validated
inputs, shared provider admission, and diagnostic credential protection. Weather HTTPS is already
delivered; the remaining appid redaction exposure must not be marked fixed by that change.

#### Increment 4: verified WebSpark v3 remote API behavior on .NET 10

[ps-004](specs/ps-004-webspark-v3-remote-api-pipeline.md) owns the coherent application adoption:
package alignment, the actual WebSpark client, provider failure boundaries, safe method-aware retry,
total/attempt/body budgets, explicit results, caching semantics, and offline pipeline verification.
Align existing OpenTelemetry pins; do not suppress NU1605 or duplicate retry layers.

The package review narrows the serializer question: both 2.5.0 and 3.0.0 request-result services use
System.Text.Json directly. Preserve DTO/error fixtures and verify other converter paths, including
Bootswatch, rather than assuming a global option establishes a weather-mapping failure.

Retain package cancellation guards. Repair remaining Polly demo backoff/jitter, async-void callbacks,
shared timing, broad retry predicates and response/content ownership within the affected HTTP slice.
Show learners which behavior belongs to the host, package, transport and provider.

Phase 1 is established when the remaining outcomes in ps-001 through ps-004 are verified, local and
hosted build/test/security checks pass, the unchanged 80% coverage gate passes, and the current
remote API examples have a reproducible .NET 10 baseline. Later optional optimizations need not all
be completed to establish this baseline.

### Phase 2 / increment 5: assess and migrate the verified baseline to .NET 11

Begin after Phase 1. Recheck .NET 11 compatibility, breaking changes and hosting requirements using
the verified .NET 10 application as the comparison point; then perform the platform migration.

[ps-005](specs/ps-005-net11-runtime-and-package-alignment.md) makes the full platform delta explicit:
SDK pin/roll-forward, five TFMs, appropriate package versions, consistent nullable/build settings,
deterministic identity, CI, frontend publishing and container artifacts. Review breaking changes and
OpenAPI consumers. Keep preview async opt-in off.

The isolated v3 compatibility probe passed. Full application validation remains necessary, but there
is no evidence that WebSpark needs a new TFM to permit migration. Add package consumer CI for .NET 11
as an upstream confidence improvement, not an invented compilation prerequisite.

### Later: measured learning and optimization

Establish controlled remote workloads: payload sizes, delays, failure/throttling distribution,
concurrency, cache state, logs/exporters and warm/cold connections. Observe attempts, queue waits,
cancellation, circuit state, allocations/memory, throughput and p50/p95/p99.

Address whole-response buffering where measured; enforce body limits and deadlines, including
unknown-length responses. Evaluate JSON metadata, connection tuning, HTTP/2 startup settings and
compression only against actual scenarios. Runtime Async and AOT remain optional separate experiments.

## Experiments and Uncertainties

- Settled: unchanged v3 can run in a .NET 11 consumer; the exact compatible asset is recorded.
- Settled: appid is accepted by the provider but missed by the package URL sanitizer.
- Settled: enabling v3 resilience retried a synthetic POST; cancellation returned a 408 result.
- Open: full weather/theme compatibility after dependency alignment, provider circuit isolation, body
  budgets/limits, and application behavior under faults.
- Open: actual App Service runtime/slot configuration and required-check settings.
- Open: measured optimization budgets and any real .NET 10 library-consumer obligations.

## Decisions

- 2026-12-09: Developer confirms .NET 10 best practices first, including NuGet updates and
  research-driven refactoring; .NET 11 assessment and migration follow the verified baseline.
- 2026-12-09: Developer defines the product as a C# remote API async best-practices demonstration.
  Created the separate vision and evidence tracker.
- 2026-12-09: Treat v3 adoption as increment 4 and .NET 11 alignment as increment 5. The package
  compatibility probe supports this separation; neither requires a native net11.0 package target.
- 2026-12-09: Track appid redaction as credential safety across diagnostics, separately from correct
  outbound authentication. No upstream issue or package change was made by this roadmap update.
- 2026-12-09: Correct the unsupported blanket serializer-mismatch finding using actual 2.5.0/3.0.0 source.

## Release Readiness

Feature/spec completion is reviewed and merged behavior, not publication or deployment. Product
promotion separately verifies the selected host runtime, staging smoke tests, health/status/docs/static
assets, optional-weather degradation, safe enabled demos, credential redaction and rollback artifact.
An available local SDK or compatible package asset does not prove hosting readiness.

## Delivered

No complete Prospective Spec is claimed. The audit repairs delivered parts of the existing items;
the tracker records their commits and outstanding evidence. Hosted CI remains failing, so the local
80/80 result is not represented as a successful production delivery.

## Next Delivery Input

Repair the cancellation/hosted-test scenario under [ps-002](specs/ps-002-cooperative-cancellation.md)
and [ps-003](specs/ps-003-repeatable-verification.md), alongside credential safety in
[ps-001](specs/ps-001-safe-public-demos.md). V3 and .NET 11 now have their own bounded proposed specs.
Complete the .NET 10 phase before starting ps-005.
