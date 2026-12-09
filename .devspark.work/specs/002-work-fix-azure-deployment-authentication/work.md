---
devspark_version: 9.7.0
created: 2026-12-09
branch: 002-work-fix-azure-deployment-authentication
---

# Publish ZIP for manual Azure VM deployment

**Status**: Complete

## Intended outcome and authorized scope change

The developer explicitly changed the target from repairing App Service OIDC to a local publish
ZIP for manual deployment on an Azure VM. Continue on the existing authorized branch. Generate
a runnable framework-dependent .NET 10 ZIP locally and in successful non-PR CI runs; remove the
automatic Azure login/deployment job. Preserve build/tests/audits and the 80% coverage gate.

Domain invariant: the ZIP contains the complete web publish output at its root, including
dependency manifests/assemblies and frontend assets, and is launched with `dotnet AsyncSpark.Web.dll`
on a VM with the appropriate ASP.NET Core 10 runtime. Publishing never connects to Azure or
deploys production. Machine-specific production settings/secrets remain external to the generated package.

## Material decisions and basis

Baseline: `6131de0702663f1bb230f3a587dd0c9d80bf557c`.
The original [failed workflow](https://github.com/markhazleton/AsyncSpark/actions/runs/48408988713)
passed 102 tests and 83.82% coverage, then failed App Service Azure login. Interactive Azure
discovery subsequently found no visible App Services in the authenticated MakeBoldSolutions
subscription. The developer's explicit new hosting instruction supersedes that identity-repair
objective and its OIDC verification requirement; no further Azure target/sign-in decision blocks
this work. No cloud resources, identities, roles, secrets, or GitHub environment settings changed.

Use the existing GitHub PowerShell-helper location for one shared local/CI packaging script.
Publish to a fresh temporary directory, create the ZIP and SHA-256 checksum under ignored
`artifacts/`, and retain the downloadable CI package for seven days. A portable DLL avoids
guessing the VM OS or architecture; this is not a self-contained runtime distribution.

The explicit manual-VM direction replaces the constitution's automatic-main/App-Service mandates.
Update those delivery clauses in place and increment its major version as its amendment rule
requires; retain all unrelated principles and the normal PR approval requirement.

## Verification and completion

Empirical verification: REQUIRED (end-to-end).
Reason: publish composition and launch from the extracted ZIP are observable delivery contracts.

Required evidence: actual local ZIP generation, expected root files and assets, checksum match,
successful extraction/startup/health check without repository source, workflow checks confirming
that packaging follows successful verification and that Azure authentication/deployment is gone,
and applicable build/test/coverage results. Keep Knowledge and README aligned with the resulting
delivery behavior. The operator's VM deployment, public HTTPS health checks, and rollback are
post-deployment activities described in the verification guide, not pre-merge artifact proof.

Implementation and local verification are complete. The workflow creates a ZIP only after its
existing build/test/security/coverage checks; it has no deploy job, Azure credentials, OIDC
permission, or production connection. README, the verification guide, and constitution v2.0.0
describe the explicitly authorized manual-VM delivery model.

Observed evidence on 2026-12-09, baseline HEAD above with a dirty working tree:

- `pwsh -NoProfile -File .github/scripts/publish-zip.ps1`: exit 0; npm audit found zero
  vulnerabilities, audited NuGet restore/build/publish succeeded, and the real local ZIP was made.
  An initial sandbox-only attempt could not read the installed npm wrapper; the authorized run
  with tool access succeeded without changing the helper to bypass auditing.
- Local ZIP: `artifacts/AsyncSpark.Web.zip`, 9,234,789 bytes, SHA-256
  `65757d0c1ed5929196e27ea062f999a39e590b9443a9d5cbb44da96ed87c22b9`.
- `pwsh -NoProfile -File .github/scripts/publish-zip.ps1 -NoBuild -OutputDirectory artifacts/ci-validation`:
  exit 0, proving the exact CI helper mode. Its ZIP SHA-256 is
  `19f706caeaa19786ee74ee34190ea97da0e283bf519b633d06d849ec3872c27f`.
- Both ZIPs passed checksum/83-entry inspection: root DLLs/manifests/dependencies/wwwroot present,
  framework-dependent ASP.NET Core runtime configuration, no apphost or repository/build inputs.
  Each was extracted into a fresh ignored directory and launched in Production from that directory,
  using external writable CSV configuration. `/health` returned 200 Healthy; CSS, `/Home/Index`,
  and `/scalar/v1` returned 200. The test processes were stopped. This is Windows local-integration
  evidence, not a deployed Azure VM or hosted Actions pass.
- `dotnet test AsyncSpark.Tests/AsyncSpark.Tests.csproj -c Release --no-restore --collect:"XPlat Code Coverage" --results-directory C:/Users/markh/AppData/Local/Temp/asyncspark-publish-zip-tests --logger trx --blame-hang-timeout 60s --verbosity quiet`:
  102 passed, 0 failed, 0 skipped; exit 0.
- `pwsh -NoProfile -File .github/scripts/check-coverage.ps1 -ResultsDirectory C:/Users/markh/AppData/Local/Temp/asyncspark-publish-zip-tests`:
  83.86% (1,964/2,342 lines), required 80%; exit 0.
- Parsed workflow assertions passed: only the read-only build job remains, coverage precedes
  packaging, PRs skip package generation/upload, the ZIP/checksum are required upload inputs,
  and no Azure authentication/deployment references remain. Initial command quoting was corrected
  before the successful assertion run; no workflow check was bypassed.
- Knowledge build/integrity, planning-reference checks, and whitespace checks pass. Generated CSS
  was restored to its original byte hash; no application or package version changed.

Changes are local and uncommitted. A hosted Actions run of this delta has not been started.
Framework/package versions, cloud infrastructure, unrelated secret cleanup, and roadmap
reconciliation remain outside this change. Manual VM deployment and public health/rollback
verification remain the operator's post-deployment activity, with the guide as the handoff.

Next: review and commit the helper/workflow/guide/governance/work-note delta, then use the normal PR
path. The requested local ZIP is ready for manual deployment on a VM with the required runtime.
