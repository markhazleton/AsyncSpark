---
devspark_version: 9.7.0
created: 2026-12-09
branch: 001-work-ps-002-cooperative-cancellation
---

# Cooperative cancellation through actual work

**Status**: Complete

## Intended outcome

The developer invoked `/devspark-specify ps-02`, resolved to roadmap item `ps-002`,
Cooperative cancellation through real work. Cancelled callers and operation deadlines must stop
the actual simulation/GET/bulk/remote work and release owned resources. Preserve successful
calculation results, existing routes, the labeled no-cancellation teaching contrast, and the
delivered weather cancellation guards.

## Material decisions and operating assumptions

- Complete this delta on .NET 10 with the current package graph. NuGet/v3 updates, appid
  redaction, public destination/admission policy, and .NET 11 migration are separate roadmap work.
- The developer explicitly authorized creating the delivery branch after intake. Work now continues
  on `001-work-ps-002-cooperative-cancellation`; this replaces the earlier main-branch instruction
  for this delivery. The prepared note was moved into the branch's matching work directory.
- Domain invariant: after cancellation is acknowledged, the cancelled operation does not continue
  its worker or schedule another attempt; resources/permits it owns are released.
- Architectural constraint: tokens reach actual waits, HTTP/body operations, and normal simulated
  work. A timeout on awaiting alone is insufficient. Caller cancellation and deadline expiration
  retain distinct outcomes, and cleanup metadata reports completed cleanup.
- Bulk interruption preserves the existing all-or-nothing result contract: return no partial
  results, with an explicit 408 deadline or 499 caller-cancellation outcome and no redirect that
  starts another batch. On resuming implementation, inspection showed the batch method has always
  returned results only after all calls finish; it exposes no partial-results contract. That code
  evidence resolves the earlier assumption that implementing cancellation required a new product
  decision. This is an implementation choice to preserve existing behavior, not inferred acceptance
  of a new partial-results feature from silence or the Implement command.

## Evidence and verification expectations

Intake verified the code on baseline `62dfe09`: AsyncMockService races a cancellation completion
source against a blocking worker; HttpGetCallService and its telemetry decorator catch cancellation;
RemoteController omits request cancellation; bulk admission waits omit tokens; WithCleanup constructs
response metadata before its finally block updates it. ApplicationTests uses a one-millisecond
deadline in the timeout scenario that failed on hosted Linux. Existing source and tests are the
implementation starting point; extend their patterns rather than creating a parallel demo.

Empirical verification: REQUIRED (regression-pinned, end-to-end)
Reason: defect recurrence and environment-dependent timing; prove real worker/transport termination and the actual host response, including hosted Linux verification.

Capture a deterministic failing regression before changing behavior, then show it passing. Exercise
the real application/service chain with controlled progress/time and local HTTP fixtures, not only
mocked controller results. Retain success/408/caller-cancellation semantics, verify no continuing work
or leaked permits, and preserve the constitutional 80% coverage gate. Do not count the historical
80/80 local run as evidence for changed code or the failing hosted run as a pass.

## Current implementation status and next action

Implementation started from the main update at `a0aa420` and is committed as `9a42f37`. The cancellation changes
are implemented: real asynchronous mock work, injectable time for deterministic deadlines,
GET/decorator cancellation propagation and response disposal, request-linked remote cancellation,
truthful cleanup metadata, bulk admission/in-flight cleanup, and explicit all-or-nothing bulk
interruption responses. Framework and package versions are
unchanged. Preserve the unrelated frontend modification present at implementation start.

Six deterministic regressions failed before the production edits and passed afterward. The latest
local suite passed 102/102, zero skipped, with 83.86% coverage (1,964/2,342 lines). Full Release solution
build passed with zero warnings/errors. Current knowledge/integrity and planning-reference checks
pass. These are Windows/local-host results, not hosted Linux evidence.

## Completion and delivery

The earlier bulk presentation question is resolved by preserving the existing result contract
described above. Cancellation response and host-level transport termination tests now pass.

Hosted Linux verification passed on committed source `9a42f376e8cc5a4e9f1648022b8a7fa26cff6f04`:
[GitHub Actions run 48406521663](https://github.com/markhazleton/AsyncSpark/actions/runs/48406521663).
All 102 tests passed, zero skipped, coverage 83.82% (1,963/2,342 lines), and the Release build had
zero warnings/errors. npm audit reported zero vulnerabilities, NuGet restore/audit succeeded,
and publish/artifact upload passed. Production deployment was skipped for this feature branch.
No local SDK/system installation was necessary. The host timeout regression no longer relies
on the prior one-millisecond scheduling assumption.

No implementation decisions or required verification remain open. The follow-up completion
commit changes this note and test evidence only; the Linux result remains applicable because
production code, tests, fixtures, dependencies, and configuration are unchanged.

Next: publish the completion evidence and create the requested pull request targeting main.
