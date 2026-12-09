---
id: ps-001
title: Safe public async demonstrations
status: proposed
order: 10
depends_on: []
blockers: []
delivery: []
---

# ps-001: Safe public async demonstrations

<!-- DevSpark version: 9.7.0 -->

## Outcome

Public C# remote API examples use trusted destinations, finite work limits and credential-safe
diagnostics. This advances the [vision](../vision.md) and closes the remaining F01/F07 safety gaps.

## Current Reality

Weather HTTPS and escaped queries are delivered in `9155e54`. Bulk requests still accept arbitrary destinations,
counts and concurrency, and per-request semaphores do not impose a shared ceiling.
The [package review](../package-review.md) reproduced appid remaining visible after v3 URL sanitization.
Outbound appid authentication works; returned-error redaction does not protect library request logs.

## Scope and Independence

Deliver approved destination/redirect policy, bounded inputs and shared admission for public examples.
Keep internal loopback traffic separately trusted and optional weather availability independent.
Protect every credential-bearing diagnostic surface with a verified upstream fix or effective
application mitigation, while preserving the exact provider parameter on outbound requests.
These safety outcomes can ship on the current framework and package.

## Future Health

Teaching comparisons remain explicit and finite. Query parameters are provider contracts; diagnostic
redaction must not rename appid or send a masked value to the provider. Keep the safe default useful
without permitting arbitrary proxying or imposing unexplained provider quotas.

## Dependencies and Decisions

No framework or new package target is required. Coordinate upstream redaction and its application
verification with [ps-004](ps-004-webspark-v3-remote-api-pipeline.md). Until that protection is proven,
credential-enabled diagnostic paths are not ready for release; this does not block .NET 11 preparation.

## Completion Expectations

Unapproved destinations, redirect escapes and excessive work do not start network operations.
Limits apply across simultaneous requests. Synthetic-key tests prove that request logs, errors,
traces, cURL/debug exports, cache diagnostics and UI output contain no credential, including case,
encoding and repeated-parameter variants, while the provider receives the unchanged key.
Optional integration failure does not prevent unrelated pages from starting.
