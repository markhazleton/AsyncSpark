---
devspark_version: 9.7.0
updated: 2026-12-09
baseline_commit: 1485b36c4f738cd42df64defb3920c4ca2e24b64
---

# AsyncSpark evidence and remaining-work tracker

The [vision](vision.md) defines the product; the [roadmap](roadmap.md) and Prospective Specs define
delivery boundaries. This tracker summarizes evidence and remaining work. A delivered part does not
make its whole PS complete. Verified means the stated observation was demonstrated, not full-product
certification or production activation.

| Capability / work | Evidence status | Evidence and remaining action | Planning scope |
| --- | --- | --- | --- |
| Weather HTTPS, encoded queries, cooperative transport cancellation | Verified part delivered | `9155e54`; real-pipeline offline tests. Keep token guards when changing packages. | [ps-001](specs/ps-001-safe-public-demos.md), [ps-002](specs/ps-002-cooperative-cancellation.md) |
| Dependency security repair | Verified part delivered | `8e229ca`; recorded npm/NuGet audits reported no vulnerable packages. Refresh audits during each later upgrade. | [ps-004](specs/ps-004-webspark-v3-remote-api-pipeline.md), [ps-005](specs/ps-005-net11-runtime-and-package-alignment.md) |
| PR workflow and mandatory 80% gate | Configuration delivered; hosted verification failing | `39adcf2`; local final run passed 80/80 at 83.67%. [Hosted run 29](https://github.com/markhazleton/AsyncSpark/actions/runs/48361915562) passed build/audits but failed one timeout test: 79/80; deployment skipped. | [ps-003](specs/ps-003-repeatable-verification.md) |
| Real cancellation in mock/remote/GET/bulk paths | Partial | Weather fixed; blocking worker, GET/decorator cancellation swallowing, and resource ownership remain. Repair the hosted timeout case with controlled evidence. | [ps-002](specs/ps-002-cooperative-cancellation.md) |
| Public destinations and work limits | Incomplete | Bulk destination allowlist, redirect protection, validated ceilings, and shared admission remain. | [ps-001](specs/ps-001-safe-public-demos.md) |
| appid credential-safe diagnostics | Defect reproduced; repair pending | Published v3 sanitizer leaves a synthetic appid value visible. Sending the parameter works. Upstream redaction fix or verified application mitigation required. | [ps-001](specs/ps-001-safe-public-demos.md); [package review](package-review.md) |
| WebSpark v3 application adoption | Proposed | App still pins 2.5.0. Align OpenTelemetry/dependency floors, select resilience owner, configure actual client, and verify themes/weather. | [ps-004](specs/ps-004-webspark-v3-remote-api-pipeline.md) |
| WebSpark v3 use from .NET 11 | Isolated compatibility verified | Unchanged 3.0.0 restored, built, and ran on .NET 11.0.1 using net10.0 assets. Not a package TFM blocker; not proof of whole-app migration. | [package review](package-review.md), [ps-005](specs/ps-005-net11-runtime-and-package-alignment.md) |
| Serializer mismatch hypothesis | Withdrawn as a blanket defect | Both 2.5.0/3.0.0 request-result paths use System.Text.Json; v3 field mapping passed with the Newtonsoft option enabled. Retain actual-path fixture tests. | [assessment F11](assessment.md#f11-serializer-selection-needs-path-specific-verification) |
| Verified .NET 10 best-practice baseline | In progress through delivered parts; incomplete | Finish NuGet/v3 alignment and research-driven safety, cancellation, HTTP policy and verification outcomes on net10.0. Require green hosted CI and the unchanged 80% gate before the framework phase. | ps-001 through ps-004 |
| Full .NET 11 toolchain/artifacts | Proposed; follows the .NET 10 baseline | All five projects remain net10.0. Assess and migrate SDK, targets, appropriate packages, CI and artifacts after ps-001 through ps-004 are complete. | [ps-005](specs/ps-005-net11-runtime-and-package-alignment.md) |
| Hosted runtime and required checks | Unknown | App Service runtime/rollback not inspected; branch-protection read returned 403. No missing setting or successful deployment is assumed. | Release readiness; [ps-003](specs/ps-003-repeatable-verification.md) |
| Learning journey, telemetry, and measurements | Partial foundations; comparison pending | Existing UI/API examples need scenario-focused explanations and controlled comparisons; no application performance gain has been established. | Every increment; roadmap measurement horizon |

## Immediate sequence

First complete the .NET 10 best-practice baseline: repair worker cancellation and hosted verification,
close credential exposure and public-demo bounds, update compatible NuGet packages, and finish the
research-driven HTTP refactoring with v3. Then assess and migrate the verified application to .NET 11.
The existing compatibility probe is evidence only; it does not start the framework phase or establish
the whole application's readiness. The chosen order is not a package TFM restriction.

## Upstream follow-ups

| Follow-up | Required for what? | Current disposition |
| --- | --- | --- |
| Redact appid and consistently sanitize credential-bearing diagnostics | Safe credential-enabled integrations | Defect reproduced; no issue, patch, or release has been submitted by this planning update |
| Add explicit .NET 11 consumer tests/support documentation | Package support confidence | Recommended; an exact net11.0 asset is not required for the verified consumer path |
| Broader timeout, write-retry, and provider-isolation policy | The intended application contract | Decide in the v3 slice whether the host supplies these controls or a bounded package enhancement is appropriate |
