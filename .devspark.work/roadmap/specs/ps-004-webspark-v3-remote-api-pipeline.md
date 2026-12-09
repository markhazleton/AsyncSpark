---
id: ps-004
title: Verified WebSpark v3 remote API pipeline
status: proposed
order: 40
depends_on: [ps-003]
blockers: []
delivery: []
---

# ps-004: Verified WebSpark v3 remote API pipeline

<!-- DevSpark version: 9.7.0 -->

## Outcome

AsyncSpark demonstrates a coherent, tested remote API pipeline using WebSpark.HttpClientUtility v3,
with visible provider policy and preserved weather/Bootswatch behavior. This advances the
[vision](../vision.md) and HTTP architecture increment in the [roadmap](../roadmap.md).

## Current Reality

Web/weather reference 2.5.0. Weather HTTPS, encoding, and token propagation are delivered.
The [package review](../package-review.md) verifies v3's transport redesign and compatible asset use
on .NET 11, along with unsafe-method retry defaults, cancellation-to-result conversion, dependency
conflicts, and incomplete appid redaction. No application v3 upgrade has been delivered.

## Scope and Independence

Align the affected package graph, configure the actual named client, and choose one resilience owner.
Preserve cancellation and explicit result semantics, finite operation/body budgets, safe write retry
rules, and provider boundaries. Verify caching changes, DTO mapping, authentication, telemetry identity,
and Bootswatch through real DI with offline providers. Update the teaching explanation with behavior.

Complete this slice on .NET 10 as part of the developer-approved best-practice baseline, including
compatible NuGet updates and applicable research-driven HTTP refactoring. Native .NET 11 APIs,
generic crawling and speculative performance rewrites are outside this outcome.

## Future Health

Keep factory-managed transport and the domain adapter. A package abstraction must not hide policy
that the learner needs to understand. Credential-enabled paths require a verified upstream redaction
fix or effective application mitigation; upgrading alone is insufficient.

## Dependencies and Decisions

Repeatable verification is the delivered prerequisite. Coordinate credential protection with
[ps-001](ps-001-safe-public-demos.md) and cancellation with [ps-002](ps-002-cooperative-cancellation.md).
Finish this outcome before [ps-005](ps-005-net11-runtime-and-package-alignment.md) under the approved
delivery sequence. The existing v3 package is not itself a framework-compatibility blocker.
Decide whether to retain package retry/breaker behavior with explicit safeguards, or replace it once
at the exposed builder with a host-owned pipeline. Separate provider failure domains where needed.

## Completion Expectations

Registered-pipeline tests prove bounded attempts, transient/permanent distinctions, no accidental
write replay, caller/body cancellation, response disposal, cache isolation, and correct mapping.
Weather and themes work without real provider calls in tests, secrets never appear in captured
diagnostics, package audits pass, and the unchanged 80% coverage gate passes. The outcome is
independently complete without waiting for a framework release or production deployment.
