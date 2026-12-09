---
id: ps-003
title: Repeatable verification before runtime migration
status: proposed
order: 30
depends_on: []
blockers:
  - "Hosted remote timeout test returns 200 instead of 408; repair required."
delivery: []
---

# ps-003: Repeatable verification before runtime migration

<!-- DevSpark version: 9.7.0 -->

## Outcome

Local and hosted checks produce trustworthy, reproducible evidence for the C# remote API contracts
and the later platform migration. The [vision](../vision.md) is supported by a real passing gate.

## Current Reality

PR validation, a mandatory Cobertura gate, security audits, job/hang limits, offline DI/host tests and
failure evidence uploads are delivered in `39adcf2`; security dependency repairs are in `8e229ca`. The final recorded local suite passed 80/80 tests at 83.67%
coverage, and build/publish passed. The unchanged hosted commit passed audit/build but finished
79/80 because RemoteOperation_ReturnsSuccessAndTimeout returned 200 rather than 408.
Deployment was skipped. Required-check settings remain unverified after a 403 response.

## Scope and Independence

Repair hosted portability/determinism, prove a clean checkout follows the documented checks, and
retain current test and coverage evidence. Missing/malformed reports fail, PRs cannot deploy, and
the 80% threshold is unchanged. Test registered production behavior with controlled remote fixtures.
Detailed performance comparisons belong to the later measurement horizon, not this verification slice.

## Future Health

Retain MSTest/Moq, observable behavior assertions and offline fixtures. Do not skip failures, weaken
timeouts' expected outcomes, reduce coverage, or expand exclusions to obtain a pass. Preserve
test/coverage artifacts on failed runs and record local versus hosted results distinctly.

## Dependencies and Decisions

Coordinate the failing remote scenario with [ps-002](ps-002-cooperative-cancellation.md).
Inspect branch protection separately when administration access is available; a 403 is not evidence
that required checks are absent. No framework upgrade is needed to complete this outcome.

## Completion Expectations

Documented checks pass from a clean checkout and in hosted CI. Invalid coverage fails; valid coverage
meets the existing threshold. Evidence identifies the commit, runtime, package set and provider
fixtures. PR validation cannot deploy production. Do not mark this complete from local results while
the corresponding hosted run is failing.
