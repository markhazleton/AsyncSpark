---
devspark_version: 9.7.0
created: 2026-12-09
---

# Audit validation and repair plan

The developer authorized validating and fixing the five findings in the
[current audit](../../audit/2026-12-09_results.md). Preserve the audit's original observations and
record fresh evidence here and in a remediation report.

## Intended outcomes

1. Confirm the five failing tests, coverage gap, weather HTTP/token defects, advisory-bearing
   dependency resolutions, and durable README links against current code and fresh execution.
2. Restore meaningful response-contract and cooperative-timeout assertions. Add behavioral tests
   for untested application paths until the unchanged 80% whole-application line threshold passes.
   Do not skip failures, reduce thresholds, or broaden coverage exclusions.
3. Use HTTPS and encoded weather query values, propagate cancellation through all weather callers,
   and verify that cancellation reaches actual provider work.
4. Refresh dependency graphs and repair confirmed advisories with compatible updates. Distinguish
   stale restore-graph observations from actual retained dependencies.
5. Enforce PR test/coverage validation and fail on missing or malformed coverage. Keep deployment
   restricted to main/manual contexts. Inspect required-check settings if repository access permits.
6. Replace temporary/historical README artifact links with current guides. Update current knowledge
   for changed behavior, without linking durable code or knowledge back to this plan.

## Execution and acceptance

- Record a fresh baseline before editing the failing paths.
- Repair weather transport/cancellation and the five broken tests first.
- Refresh and audit npm/NuGet; make only necessary compatible dependency changes.
- Add offline service/controller/middleware/host behavior coverage and test the real coverage gate.
- Run Release build, the complete test suite with coverage, registry security checks, knowledge
  validation, and focused documentation/workflow checks.
- Record which findings were confirmed, corrected, or withdrawn and the verification evidence.

The .NET 11 platform migration remains a separate roadmap increment. The repair authorization did
not include a branch switch, commit, push, deployment, archive read, or change to the constitution's
acceptance threshold. The developer subsequently authorized grouped commits and a push on main.

## Completion

The repository repair steps are complete. All five findings were confirmed and repaired.
The final suite passes 80/80 tests with 83.67% line coverage; the full Release build and web
publish pass, current npm/NuGet audits report zero vulnerable packages, and knowledge checks
report no findings. The original 80% threshold and coverage scope were preserved.

See [validation evidence and remaining external verification](results.md). GitHub branch-protection
reads returned 403, so required-check settings are unverified; no missing setting was assumed.
