---
id: ps-003
title: Repeatable verification before runtime migration
status: proposed
order: 30
depends_on: []
blockers: []
delivery: []
---

# ps-003: Repeatable verification before runtime migration

## Outcome

Pull requests produce trustworthy build/test/coverage evidence and a reproducible baseline for the
.NET 11 migration. This closes F10 and establishes the evidence needed for later
[roadmap](../roadmap.md) increments.

## Current Reality

CI runs on main pushes/manual dispatch. Coverage parsing can warn and continue. Tests demonstrate
individual policies/controllers but do not establish the registered production HTTP behavior.
No measured baseline was produced by the [assessment](../assessment.md).

## Scope and Independence

Add bounded PR validation, reliable coverage enforcement, pinned tools, and controlled integration
fixtures. Separate validation from production deployment. Record comparable workload/environment
parameters so later performance claims can be assessed. Keep the present runtime until its
separate migration is ready.

## Future Health

Retain MSTest/Moq and the existing 80% coverage requirement. Prefer tests of observable integration
behavior and controllable time over repeated wall-clock sleeps or tests that duplicate the code.

## Dependencies and Decisions

No delivered prerequisite. Branch-protection configuration must be inspected separately from YAML.
Agree on baseline workloads and performance acceptance budgets before optimization comparisons.

## Completion Expectations

A clean checkout runs the documented checks. Missing/unparseable coverage fails; valid coverage
must meet the existing threshold. PR validation cannot deploy production. Test and baseline evidence
identify the exact runtime, dependencies, payloads, traffic, cache state, and logging configuration.
