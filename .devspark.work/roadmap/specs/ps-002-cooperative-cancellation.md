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

## Outcome

Request cancellation and deadlines stop the actual provider/simulation work and release resources.
This closes F02/F03 and cancellation aspects of F04/F08 in the [assessment](../assessment.md), following
the [roadmap](../roadmap.md).

## Current Reality

Weather tokens are checked around uncancellable service calls. The package exposes a token that
the adapter does not pass. Mock cancellation races the await while leaving a blocking worker alive.
GET/decorator catch-all paths can hide cancellation.

## Scope and Independence

Correct cancellation contracts across the weather, GET, bulk, remote, and normal simulation paths.
Dispose operation-owned cancellation resources and make cleanup outcomes truthful.
Preserve documented educational contrasts without making them the normal reusable service path.
Ship on the existing framework if the runtime upgrade has not yet landed.

## Future Health

A timeout on waiting must not be mistaken for cancellation of work. Preserve Task-based library
contracts and distinguish caller cancellation, deadline expiration, and upstream failure.

## Dependencies and Decisions

No delivered prerequisite. Coordinate behavior with the independent safety and verification work.
Confirm how the installed package maps cancellation to results before relying on exception semantics.

## Completion Expectations

Controlled providers and instrumented workers demonstrate that activity stops, attempts cease, and
permits/resources release after cancellation. Deadlines include body processing and admission waits.
The response/telemetry contract preserves the reason for termination, and no background worker
continues merely because the caller stopped awaiting it.
