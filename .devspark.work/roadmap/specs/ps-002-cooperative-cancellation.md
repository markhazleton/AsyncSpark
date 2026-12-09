---
id: ps-002
title: Cooperative cancellation through real work
status: proposed
order: 20
depends_on: []
blockers: []
delivery: []
---

# ps-002: Cooperative cancellation through real work

<!-- DevSpark version: 9.7.0 -->

## Outcome

Request cancellation and deadlines stop the actual provider/simulation work and release resources.
This fulfills the [vision](../vision.md) across the remaining mock, GET, bulk and remote paths.

## Current Reality

Weather/forecast tokens now reach the real request pipeline, and the adapter preserves caller
cancellation even when the package returns an error result. That part is verified and delivered in `9155e54`, with host coverage added in `39adcf2`.
The mock still races cancellation against a blocking worker; GET/decorator catch-all paths can hide
cancellation. The hosted remote timeout test returned 200 rather than its expected 408 in
[run 29](https://github.com/markhazleton/AsyncSpark/actions/runs/48361915562).

## Scope and Independence

Correct the normal simulation and remaining GET, bulk and remote cancellation/resource contracts.
Preserve provider cancellation, linked deadlines and explicit termination reasons through waiting,
network/body work and cleanup. Replace timing-sensitive test assumptions with controlled evidence
that real work stops; preserve the intended success/timeout response assertions.
The outcome can ship on the existing runtime and package.

## Future Health

A cancelled await must not leave a worker running. Preserve Task-based contracts and distinguish
caller cancellation, deadline expiration and upstream failure. Keep deliberate anti-pattern examples
separate, opt-in and bounded. Do not depend on a newer runtime to repair application semantics.

## Dependencies and Decisions

Coordinate hosted verification with [ps-003](ps-003-repeatable-verification.md).
V3 also converts transport cancellation to a result, so the weather adapter's token guards remain
important during [ps-004](ps-004-webspark-v3-remote-api-pipeline.md).

## Completion Expectations

Controlled providers and instrumented workers demonstrate activity stopping, attempts ceasing, and
permits/resources releasing after cancellation. Deadlines cover admission and body processing.
Cleanup metadata describes completed cleanup. Tests pass locally and in hosted CI without relying on
a one-millisecond scheduler race, and the response/telemetry contract preserves termination reasons.
