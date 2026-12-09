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

## Outcome

Public demo requests have trusted destinations and finite work limits while weather credentials use
HTTPS. This closes F01/F07 in the [assessment](../assessment.md) and advances the safe-default
destination in the [roadmap](../roadmap.md).

## Current Reality

Bulk requests accept arbitrary URLs, work counts, and concurrency. Weather requests include a key
in a plain-HTTP URL. Per-request semaphores do not provide a shared provider ceiling.

## Scope and Independence

Deliver input/admission/destination safeguards on the current runtime. Keep the internal loopback
demo separately trusted and keep optional weather availability. The increment can ship without
a framework or serializer migration.

## Future Health

Preserve teaching comparisons through explicit, finite settings. Avoid an unrestricted generic proxy
as the default public capability. Do not embed provider quotas as unexplained constants.

## Dependencies and Decisions

No delivered prerequisite. Proposed destination policy is a configured set of trusted endpoints.
Confirm broader URL requirements only if they affect the product; arbitrary-internet access requires
additional connection-level and egress safeguards.

## Completion Expectations

Invalid and excessive inputs do not start work. Unapproved destinations and redirect escapes cannot
be reached through the bulk feature. Provider credentials are not transported over HTTP or exposed
in diagnostics. Limits apply across simultaneous requests. Optional integration failure does not
prevent unrelated pages from starting.
