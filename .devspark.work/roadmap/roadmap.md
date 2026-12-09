# Roadmap: reliable and measurable AsyncSpark on .NET 11

Proposed on 2026-12-09. Based on the current working tree and the
[code/research assessment](assessment.md). This is planning material; no runtime upgrade or
production change has been implemented.

## Destination

Evolve AsyncSpark into a .NET 11 reference application whose safe async patterns work through the
entire request, HTTP transport, cancellation, retries, and resource lifecycle. Keep its educational
contrasts while making the publicly hosted default bounded, observable, and testable.

"Optimal" means the best measured behavior for this application's workloads: correctness first,
predictable work and memory limits, reliable delivery, and then demonstrable throughput/allocation
improvements. A runtime version alone is not evidence of those outcomes.

## Current reality

The application has useful foundations: ASP.NET Core MVC/API, IHttpClientFactory, interface-based
weather/GET services, a timing decorator, health checks, Scalar, and MSTest/Moq. All projects still
target .NET 10; local .NET 11 tooling is already installed.

The review found genuine cancellation propagation gaps, an HTTP weather URL containing a key,
unrestricted bulk destinations, unbounded input counts, ineffective client configuration, inconsistent
retry ownership, response/resource leaks, a serializer mismatch, and delivery drift. CI does not run
on PRs and can continue without parseable coverage. See findings F01-F12 in the
[assessment](assessment.md) for file and line evidence.

## Target design

| Boundary | Proposed responsibility |
| --- | --- |
| HTTP controllers/MVC | Validate bounded input, pass request cancellation, translate explicit outcomes, expose safe educational examples. |
| Application services | Own the operation deadline, partial-success contract, bounded fan-out, and provider-specific decisions. |
| Weather adapter | Keep IWeatherService and WebSpark initially; HTTPS, encoded locations, correct JSON mapping, cancellation into the package. |
| Transport registration | Explicit named/typed clients for weather, approved bulk targets, and internal demo traffic; one resilience owner each. |
| Resilience | Provider-aware retry safety and finite budgets; deliberate cancellation/error semantics; no duplicate outer/inner retry loops. |
| Resource ownership | Request-local timing; responses, content, streams, CTS, and semaphores disposed by an identified owner. |
| Telemetry | One coherent host/export setup plus required package instruments, redacted request data, correlated attempts and final outcomes. |
| Platform/delivery | Approved SDK and package versions, .NET 11 projects/CI/deployment alignment, reproducible artifacts, verified runtime support. |

Retain Task-based APIs and ordinary await. Keep ConfigureAwait(false) in reusable libraries as the
constitution requires. Continue using factory-managed connections. Specific DNS lifetimes, HTTP/2
settings, source generation, and streaming need workload evidence rather than blanket adoption.

## Change map

| Area | Treatment | Required change | Delivery slice |
| --- | --- | --- | --- |
| Outbound safety | Improve | HTTPS, approved destinations, redirect controls, finite public work limits. | [ps-001](specs/ps-001-safe-public-demos.md) |
| Cancellation | Improve | Cancel actual provider and simulated work; preserve cancellation through result/decorator layers. | [ps-002](specs/ps-002-cooperative-cancellation.md) |
| Verification | Add | PR checks, mandatory coverage parsing, integration/transport baseline, bounded CI. | [ps-003](specs/ps-003-repeatable-verification.md) |
| HTTP architecture | Improve | Select the registered client, resolve serializer behavior, establish one tested resilience owner. | Increment 4 |
| Runtime/toolchain | Modernize | .NET 11 SDK, TFMs/dependencies, build/container/hosting alignment. | Increment 5 |
| Observability/performance | Improve | Measure real workloads, eliminate unnecessary buffering/work, tune only measured bottlenecks. | Increment 6 |
| Teaching content | Keep and correct | Preserve contrasts; update claims, examples, tests, and current knowledge with behavior changes. | Every increment |
| Runtime Async | Investigate | Separate preview experiment after an ordinary .NET 11 baseline. | Optional increment 7 |

## Journey and suggested pull-request boundaries

### 1. Make public demos safe on the existing runtime

[ps-001: safe public demos](specs/ps-001-safe-public-demos.md) can start independently.

Change weather URLs to HTTPS with encoded parameters. Constrain bulk requests to named approved
targets; keep internal loopback traffic as a separate trusted client. Validate upper and lower bounds
for work counts, concurrency, retries, timeouts, and locations. Disable or validate redirects.
Avoid exposing raw credentials, remote bodies, or exception details.

Use finite defaults and a shared admission limit, not only a fresh semaphore for each request.
Keep deliberately unsafe educational examples opt-in and bounded. This is valuable even if the
.NET 11 upgrade is delayed.

**Evidence to ship:** controlled malicious/invalid inputs cannot reach unapproved destinations or
start unbounded work; missing optional weather credentials still allow unrelated pages to start.

### 2. Make cancellation stop the underlying operation

[ps-002: cooperative cancellation](specs/ps-002-cooperative-cancellation.md) can begin alongside
the safety work.

Add token parameters to weather/forecast services and pass them into WebSpark's existing ct parameter.
Use a linked operation deadline across waiting, attempts, body processing, and fan-out. Replace
the normal mock worker's blocking sleep/token race with a genuinely cancellable simulation.
Propagate cancellation through the GET service and decorator; do not return a success-looking envelope.

Dispose CTS and registrations. Link RemoteController and bulk actions to RequestAborted. Make
cleanup response metadata reflect completed cleanup. Do not replace propagation with a timeout
on the await alone.

**Evidence to ship:** a fake provider and instrumented worker both stop after cancellation; no more
attempts are scheduled, locks/permits are released, and timeout versus client cancellation is recorded.

### 3. Establish repeatable verification and a performance baseline

[ps-003: repeatable verification](specs/ps-003-repeatable-verification.md) can start immediately;
it need not wait for increments 1-2.

Add pull_request validation. Fail on missing reports, zero usable coverage input, or parse errors,
while retaining the required 80% threshold. Pin the reporting tool and add job/test timeouts.
Separate PR validation from production deployment and verify the repository's required-check settings.

Add offline fixtures and actual DI/host integration coverage for weather JSON, cancellation, retry
selection, body disposal, destination controls, and middleware. Existing hand-built policy tests
remain useful demonstrations but do not prove the registered production pipeline.
Use fake/controllable time for retry tests.

Record the baseline workload and environment: same payloads, upstream delays, fault distribution,
concurrency, caching mode, logging/export configuration, and warm/cold connections.

**Evidence to ship:** a clean checkout runs the checks; a deliberately invalid coverage input fails;
saved baseline evidence is clearly separated from assumptions. No current coverage percentage is
asserted by this roadmap.

### 4. Consolidate HTTP behavior and result contracts

Prioritize this once cancellation behavior is covered. It can ship on .NET 10 or 11.

- Replace unnamed client selection with explicit named/typed registrations and configuration tests.
- Keep WebSpark as the initial weather boundary. Verify its actual DI graph, cancellation result
  mapping, caching, serializer, and resilience behavior.
- Prefer one host-owned Microsoft.Extensions.Http.Resilience pipeline for application-owned HTTP.
  For WebSpark, either let the package own the pipeline or disable package resilience and own it in
  the host if supported. Avoid an extra retry layer simply to match a fashionable API.
- Resolve System.Text.Json attributes versus the current Newtonsoft option with current/forecast/error
  fixtures before switching. Keep an intentional compatibility profile for any real Newtonsoft need.
- Define typed results with explicit failure metadata. Remove silent deserialization fallback and
  cancellation swallowing; adapt views and documentation in the same increment.
- Repair the Polly demo's fixed delay, missing jitter, async-void retry callback, request-wide CTS,
  shared stopwatch, response disposal, and broad status predicates.
- Preserve a narrowly scoped, replay-safe POST calculation demonstration if useful. General HTTP
  write retries require a proven provider contract. Add a bounded total budget and define body-read
  behavior explicitly; document that header-level budgets alone are insufficient for streaming.
- Remove unused controller-owned policy setup after its consumers have moved. Return the actual
  submitted bulk batch results instead of triggering another batch after redirect.

**Evidence to ship:** integration tests exercise effective registrations; transient and permanent
failures diverge correctly; caller cancellation is preserved; attempts are bounded and not multiplied;
an ordinary unsafe POST is not replayed; malformed JSON and partial batch failure are visible.

### 5. Ship the conventional .NET 11 application

Prepare this in parallel with correctness work after the verification baseline exists. Its production
release should include increments 1-2; HTTP consolidation can be a separate release if remaining
legacy behavior is explicitly tested and bounded.

1. Add a root global.json for the approved .NET 11 SDK/roll-forward policy. SDK 11.0.101 is already
   installed locally; recheck the serviced SDK and dependency versions when implementing.
2. Align all five target frameworks to net11.0 by default. If the core/weather libraries have actual
   .NET 10 consumers, multi-target those libraries deliberately and test both targets.
3. Centralize shared build settings, nullable/implicit usings including tests, analyzer policy,
   deterministic builds, and version metadata. Replace timestamp-dependent assembly identity.
4. Review Microsoft.Extensions/ASP.NET/OpenAPI packages and third-party compatibility. A net10.0
   dependency asset is not automatically incompatible with a net11.0 host; prove behavior.
5. Update CI's .NET SDK and use a supported Node LTS compatible with the locked frontend toolchain.
   Build frontend assets once; publish AsyncSpark.Web.csproj explicitly, with no unintended rebuild.
6. Repair the .NET 6 Dockerfile, removed project reference, Node build stage, and runtime/port
   assumptions. Test the container startup and non-root/health behavior if containers remain supported.
7. Check the actual Azure App Service runtime/configuration. Use framework-dependent hosting only
   when supported; select self-contained or container delivery deliberately if needed.
8. Review .NET/ASP.NET breaking changes. Explicitly test Scalar and consumers against the newer
   OpenAPI default; pin the document version if consumer compatibility requires it.
9. Smoke-test health, status, Scalar/OpenAPI, all MVC demos, optional-weather degradation, and the
   console program. Publish to a staging slot when available; otherwise use an isolated test app.
   Compare health and errors before production promotion and retain a tested rollback artifact.

**Evidence to ship:** .NET 11 build/test/coverage and package audits pass; deployed runtime identity is
confirmed; web/static assets work; deployment can roll back. Keep application Runtime Async opt-in off.

[App Service runtime documentation](https://learn.microsoft.com/en-us/azure/app-service/configure-language-dotnetcore)
describes inspection; this review did not check the live resource.

### 6. Measure and optimize the stable .NET 11 baseline

Configure and verify host-level telemetry without duplicating WebSpark's outbound instrumentation.
Measure final outcomes, attempts, queue waits, circuit state, active work, connections, allocations,
GC, throughput, and tail latency. Redact URI query credentials and diagnostic bodies.

Remove whole-response buffering from the encoding middleware. Bound response sizes, use streaming
for genuinely large bodies with a token covering body consumption, and test memory under slow readers.
Use System.Text.Json source metadata where it reduces measured overhead without breaking DTO contracts.
Review shared mutable weather caches and replace them with bounded, predictable ownership.

Tune connection and concurrency limits from measurements and provider quotas. A connection limit or
HTTP/2 stream setting is not a requests-per-second quota. Compare .NET 10 versus ordinary .NET 11
under equivalent workloads; then compare each optimization against the .NET 11 baseline.

**Evidence to ship:** a reproducible comparison with payload/traffic/runtime settings, error and
cancellation rates, p50/p95/p99, throughput, memory/allocation, and provider attempt counts.
Agree on regression budgets from the baseline before interpreting results. Do not claim a percentage
gain from the research's framework microbenchmarks.

### 7. Optional .NET 11 experiments

Evaluate application Runtime Async only after increment 6 establishes an ordinary .NET 11 baseline.
Use an isolated experiment with cancellation, exception/finally/disposal, dependency, tracing/profiler,
and workload compatibility checks. The intended preview opt-in is `<Features>runtime-async=on</Features>`.
Default to keeping it off unless the experiment demonstrates a useful gain and preview adoption is
explicitly accepted. [.NET 11 release guidance](https://devblogs.microsoft.com/dotnet/announcing-dotnet-11/)
makes this distinction explicit.

Evaluate HTTP/2 startup tuning or request compression only for a provider that needs/supports it.
Evaluate AOT only for a suitable isolated service or console tool if startup/deployment size becomes
a real goal; the current MVC/Razor/Newtonsoft application is not an automatic whole-app AOT candidate.

## Dependencies and scheduling

- Increments 1, 2, and 3 are independently startable. Prioritize immediate safety exposure while
  establishing the verification baseline.
- Increment 4 benefits from increment 2's cancellation semantics and increment 3's tests; it does not
  require .NET 11.
- Increment 5 needs repeatable verification. Its production promotion requires safe bounded behavior
  and real cancellation, or an explicit scoped limitation accepted through normal project review.
- Increment 6 needs a comparable baseline and one comprehensible HTTP configuration.
- Increment 7 is optional and never blocks the ordinary .NET 11 release.

These are delivery boundaries, not sprint-duration estimates. Split broad increments when their
independent outcomes become clear; do not combine security fixes with a large serializer/runtime
rewrite merely to fit a date.

## Decisions still needed

| Decision | Proposed starting position | Evidence needed |
| --- | --- | --- |
| Bulk destination flexibility | Configured trusted demo targets. | Whether arbitrary public URLs are an actual product requirement. |
| WebSpark versus host resilience ownership | Retain WebSpark adapter; one owner per transport. | DI/handler inspection and contract tests of installed package. |
| Public library compatibility | net11.0; multi-target core/weather only for real consumers. | Consumer inventory and compatibility obligations. |
| Hosting | Keep existing App Service model when .NET 11 support is verified. | Actual runtime, plan/slot support, staging and rollback exercise. |
| Limits and deadlines | Finite validated defaults; shared provider admission. | Provider quotas, acceptable latency, cancellation and load baseline. |
| Serializer | System.Text.Json for current DTO attributes. | Recorded provider fixtures and actual adapter behavior. |
| Preview features | Off for initial production release. | Isolated benefit/compatibility evidence and explicit acceptance. |

Current [governance](../../.knowledge/governance/constitution.md) already allows .NET 11.
Any clarification to anti-pattern exceptions or retry policy should be reviewed as a governance
change, without weakening the existing 80% testing and HTTPS obligations.

## Next delivery input

Start with [ps-001](specs/ps-001-safe-public-demos.md), while
[ps-003](specs/ps-003-repeatable-verification.md) establishes repeatable evidence.
Use [ps-002](specs/ps-002-cooperative-cancellation.md) for the cancellation correction.

All three are proposed and unimplemented. No implementation branches, external work items,
deployment changes, or framework settings have been created by this review.
