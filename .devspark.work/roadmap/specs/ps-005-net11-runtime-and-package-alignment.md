---
id: ps-005
title: Verified .NET 11 application and package alignment
status: proposed
order: 50
depends_on: [ps-001, ps-002, ps-003, ps-004]
blockers: []
delivery: []
---

# ps-005: Verified .NET 11 application and package alignment

<!-- DevSpark version: 9.7.0 -->

## Outcome

All AsyncSpark applications build, test, and publish reproducibly on the approved .NET 11 toolchain,
with a compatible, audited package graph. The examples continue to teach the same C# remote API
contracts defined by the [vision](../vision.md).

## Current Reality

All five projects target net10.0 and no root SDK pin exists. Dependency security fixes, mandatory
coverage enforcement, and offline host tests are delivered, but hosted CI has a remaining timeout
failure. The Dockerfile and timestamp-based build identity still need alignment.

The [package review](../package-review.md) proves that published WebSpark 3.0.0 works in an isolated
net11.0 consumer using its net10.0 assembly. The entire AsyncSpark solution and production host have
not been validated on .NET 11.

## Scope and Independence

Pin the serviced SDK/roll-forward policy; align project targets, shared build settings, appropriate
ASP.NET dependencies, CI, publishing, and the supported container path. Review framework breaking
changes, OpenAPI consumers, deterministic version metadata, nullable settings, and implicit usings.
Preserve real library-consumer compatibility obligations if they exist.

Keep WebSpark's compatible existing asset unless a demonstrated API requirement needs a native
target. Package major versions do not all need to match the application's framework major.
V3 adoption and research-driven refactoring finish on .NET 10 first. This outcome then assesses and
migrates that verified baseline. No preview async opt-in or unmeasured transport tuning is included.

## Future Health

Retain a reversible, reproducible application artifact and equivalent remote API behavior.
Performance comparisons require controlled workloads and belong to the later measurement increment.
Do not claim that local SDK availability proves Azure hosting support.

## Dependencies and Decisions

The developer-approved sequence requires the .NET 10 outcomes in ps-001 through ps-004 first:
safety, cooperative cancellation, repeatable verification, and the updated/refactored HTTP pipeline.
These are delivery prerequisites, not evidence that WebSpark needs a native net11.0 assembly.
Retain the existing compatibility probe, and start further framework assessment/implementation after
the baseline is verified. Confirm actual supported hosting and container configuration; runtime
deployment and rollback exercises belong to product release preparation.

## Completion Expectations

The full solution passes .NET 11 build/test/coverage and security checks; generated API documents,
MVC learning surfaces, optional-weather degradation, console examples, and publish/container artifacts
are verified. The minimum 80% coverage requirement is unchanged. Record which compatible package
assets were selected. Completion requires reviewed and merged implementation, not package publication
or production deployment.
