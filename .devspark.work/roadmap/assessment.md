# .NET 11 readiness assessment

Reviewed: 2026-12-09. Repository HEAD: `8c145da`, plus the current uncommitted working tree.

This is a static review of the [research report](../research/deep-research-report.md), application code,
project files, existing tests, CI, Dockerfile, and the installed WebSpark.HttpClientUtility 2.5.0 package
documentation. No application build, test suite, load test, dependency upgrade, or Azure inspection was
performed. Existing coverage, production behavior, package compatibility on .NET 11, and performance
remain unmeasured. The resulting [roadmap](roadmap.md) is a proposal.

## Research verdict

The report is a sound architectural reference. Its strongest recommendations match the actual gaps:
cancellation throughout the operation, deliberate retry ownership, bounded work, response disposal,
and transport configuration owned by the host.

| Report topic | Assessment for AsyncSpark |
| --- | --- |
| Release status | Verified against Microsoft's current support policy: .NET 11 is released; 11.0.1 and .NET 10.0.16 are listed as current runtime patches on this review date. Both listed support windows end 2028-11-14. Moving to 11 is a capability/performance choice, not a longer support window. |
| Runtime Async | Keep as an optional experiment after the ordinary `net11.0` release. Application opt-in remains preview, even though framework libraries use it. |
| HttpClient lifetime | Keep `IHttpClientFactory`. Existing factory-created clients already share managed handlers; disposing those clients is valid. There is no justification for replacing every client with a singleton. |
| Polly modernization | Adopt explicit modern HTTP resilience on application-owned transports. The repo already references Polly 8.6.6; its legacy policy syntax does not mean Polly 7 is installed. No `Microsoft.Extensions.Http.Polly` package reference was found. |
| WebSpark integration | Retain its adapter initially. The installed API already accepts `ct`. Its shipped XML documents `EnableResilience` as false by default, so the current registration's caching/telemetry settings do not establish resilience. |
| JSON/source generation | First resolve the existing serializer-contract mismatch with fixtures. Source generation is an optional later improvement for measured paths. |
| Streaming samples | Adapt before copying: the sample client sets an infinite HttpClient timeout, while the create/stream/pagination samples do not establish a body deadline themselves. Require a bounded caller token or an operation deadline spanning headers and body. |
| Numeric tuning | The sample connection lifetime, socket count, retry count, and timing budgets are examples. Derive AsyncSpark values from measurements and provider quotas. |
| Evidence portability | The report contains opaque `turn...` citation markers instead of a portable bibliography. Use the direct primary-source links below when implementing; recheck package versions at that time. |
| Feature relevance | Pagination, compressed request bodies, custom connection eviction, Native AOT, and Runtime Async are optional capabilities, not prerequisites for this MVC/weather demonstration. |

Sources: [Microsoft support policy](https://dotnet.microsoft.com/en-us/platform/support/policy),
[.NET 11 announcement](https://devblogs.microsoft.com/dotnet/announcing-dotnet-11/),
[HttpClient guidelines](https://learn.microsoft.com/en-us/dotnet/fundamentals/networking/http/httpclient-guidelines),
[HTTP resilience guidance](https://learn.microsoft.com/en-us/dotnet/core/resilience/http-resilience).

## Findings requiring changes

Urgency below expresses this review's proposed implementation order. It is not a claim that a
particular production exploit, outage, or regression was reproduced.

### F01: Protect outbound destinations and credentials first

**Urgency: immediate.** [BulkCallsController](../../AsyncSpark.Web/Controllers/BulkCallsController.cs#L103)
accepts an arbitrary endpoint from a form and sends it to the server-side HTTP service. No destination
allowlist or connection-level address restriction is visible in that path. The antiforgery attribute
does not constrain the destination. Redirects and DNS changes also need consideration.

[OpenWeatherMapWeatherService](../../AsyncSpark.Weather/Services/OpenWeatherMapWeatherService.cs#L10)
uses plain HTTP and interpolates the API key and unescaped location into the query string.

**Change:** use HTTPS and encoded query construction for weather; select bulk targets from a small
configured set of trusted demo endpoints. Disable redirects for that client unless each hop is
validated. Keep the internal Polly loopback transport separate from public destination policy.
For any future arbitrary-internet mode, require connection-time address restrictions and egress
controls rather than relying on URL parsing alone. Redact API-key query values and diagnostic bodies.

[OWASP SSRF guidance](https://cheatsheetseries.owasp.org/cheatsheets/Server_Side_Request_Forgery_Prevention_Cheat_Sheet.html)
supports allowlists and redirect controls.

### F02: Weather timeouts currently cannot cancel the weather request

**Urgency: immediate.** [IWeatherService](../../AsyncSpark.Weather/Interfaces/IWeatherService.cs#L5)
has no cancellation parameter. The implementation calls the package without `ct`.
[GetWeatherWithTimeout](../../AsyncSpark.Web/Controllers/Api/WeatherPatternsController.cs#L105)
creates a linked token but checks it only after the weather call has finished. Retry and multi-city
paths likewise check tokens around work without passing them into that work.

**Change:** add and propagate `CancellationToken` through current weather, forecast, MVC, retry,
and fan-out callers into `HttpSendRequestResultAsync(request, ct: token)`. Verify the package's
cancellation-to-result behavior and preserve caller cancellation at the adapter boundary. A
`WaitAsync` wrapper alone would stop waiting without proving that network work stopped.

### F03: Mock cancellation can leave the underlying worker running

**Urgency: immediate.** [AsyncMockService](../../AsyncSpark/Services/AsyncMockService.cs#L80)
races a completion source against `LongRunningOperation`. That operation uses `Task.Run` and
`Thread.Sleep` and receives no cancellation token. A cancelled await can therefore leave the worker
running. The token registration is also not disposed.

**Change:** make the normal simulation use cancellable asynchronous delays and stop the actual
operation. If CPU-bound or intentionally bad examples are retained, name and isolate them explicitly,
bound their workload, and keep the safe path as the default. Cancellation tests must observe worker
termination, not only a controller's returned status.

### F04: Cancellation and failures are swallowed by the GET service and decorator

**Urgency: high.** [HttpGetCallService](../../AsyncSpark/HttpGetCall/HttpGetCallService.cs#L22)
catches every exception, including cancellation, and returns the same result envelope without an
explicit failure state. Its response is not disposed. It buffers JSON into a string and falls back
to `dynamic` on deserialization errors. The
[telemetry decorator](../../AsyncSpark/HttpGetCall/HttpGetCallServiceTelemetry.cs#L22)
also catches everything and returns a result.

**Change:** define a typed payload plus explicit outcome/status/error metadata, preserve cancellation,
dispose responses, and remove silent dynamic fallback. Adapt MVC views deliberately. Keep timing in
the decorator and record cancelled/failed outcomes accurately. Streaming is useful only with a size
limit and a body deadline; retain simple bounded buffering for small responses if measurements favor it.

### F05: The configured HTTP client is not the one reviewed callers use

**Urgency: high.** [Program](../../AsyncSpark.Web/Program.cs#L37) registers a named `"default"`
client with a 30-second timeout. [HttpGetCallService](../../AsyncSpark/HttpGetCall/HttpGetCallService.cs#L26),
[BaseController](../../AsyncSpark.Web/Controllers/BaseController.cs#L48), and
[PollyController](../../AsyncSpark.Web/Controllers/PollyController.cs#L30) call parameterless
`CreateClient()`, selecting the unnamed client.

**Change:** use explicit named/typed registrations for weather, approved bulk targets, and the
loopback demo. Test the effective client configuration. Preserve factory lifetime management;
add custom connection/DNS settings only for a documented need.

### F06: Retry behavior is inconsistent and the Polly demo's backoff is broken

**Urgency: high.** [PollyController](../../AsyncSpark.Web/Controllers/PollyController.cs#L35)
retries every unsuccessful HTTP status, including permanent failures. `Math.Pow(1, retryAttempt)`
always yields 1; `Random.Next(0, 1)` always yields 0. The advertised exponential backoff/jitter is
therefore a fixed half-second delay. Its `async` lambda is supplied as `onRetry`, the synchronous
callback, creating an async-void callback whose completion is not awaited.

[WeatherPatternsController](../../AsyncSpark.Web/Controllers/Api/WeatherPatternsController.cs#L188)
retries exceptions, while its weather adapter commonly represents upstream failures as
`Success = false`. The package's resilience is not explicitly enabled in
[Program](../../AsyncSpark.Web/Program.cs#L27). Merely having retry-related appsettings does not prove
those options are bound.

**Change:** assign exactly one resilience owner per transport; use tested operation-aware pipelines,
finite attempts, exponential jitter, appropriate transient conditions, and a coherent total budget.
Use modern awaited callbacks. The demo POST currently performs a calculation; keep any explicit
retry demonstration restricted to that documented replay-safe operation. Do not generalize it to
arbitrary POST requests. Turning on package resilience underneath the current outer retry loop could
multiply attempts; remove or disable one owner first.

### F07: Input bounds and provider-wide admission are missing

**Urgency: immediate.** [BulkCallsController](../../AsyncSpark.Web/Controllers/BulkCallsController.cs#L25)
accepts user-controlled concurrency and iteration counts, waits on its semaphore without a token,
and wraps already-asynchronous I/O in `Task.Run`. Zero concurrency can prevent progress; very large
inputs can consume excessive resources. CTS and semaphore ownership are not disposed.

[Multi-city weather](../../AsyncSpark.Web/Controllers/Api/WeatherPatternsController.cs#L285)
materializes a task for every supplied city. The
[concurrency demos](../../AsyncSpark.Web/Controllers/Api/ConcurrencyPatternsController.cs#L196)
also accept work parameters without a visible validated ceiling.

**Change:** validate positive, finite upper bounds for concurrency, iterations, city count, timeout,
and retries. Combine per-request limits with a shared per-provider admission limit and request-rate
quota; a fresh semaphore per request does not bound the whole server. Include retry attempts in the
provider budget. Prefer bounded direct asynchronous workers, deterministic result ordering, and
explicit partial-success reporting.

The bulk POST also discards its computed results and redirects to
[Index](../../AsyncSpark.Web/Controllers/BulkCallsController.cs#L74), which performs another default
batch. Return/persist the submitted batch's own bounded results instead.

### F08: Resources and diagnostics have request-lifetime defects

**Urgency: high.** [PollyController](../../AsyncSpark.Web/Controllers/PollyController.cs#L12)
shares a static stopwatch across requests, holds a CTS without disposing it, reads response bodies
without a cancellation token, and replaces content without disposing the previous content.
Responses discarded during retries also need explicit ownership. Full request/response body logging
is enabled in normal code.

[RemoteController](../../AsyncSpark.Web/Controllers/Api/RemoteController.cs#L79) creates an
undisposed timeout CTS and does not link it with request cancellation.
[WithCleanup](../../AsyncSpark.Web/Controllers/Api/CancellationPatternsController.cs#L272)
constructs its response before `finally` updates the cleanup flag, so returned metadata can disagree
with the actual cleanup logs.

**Change:** use request-local timing, structured request/content/response disposal, linked cancellation,
sanitized diagnostics, and truthful response metadata. Keep 408 demo semantics if desired; separately
define upstream timeout mapping and disconnected-client logging rather than assuming a client can
receive a 499 response after disconnecting.

### F09: Runtime, build, and deployment are not aligned

**Urgency: required for .NET 11.** All five projects target `net10.0`; no root `global.json` or
shared build properties are present. The local machine already has SDK 11.0.101 and runtime 11.0.1.
This establishes local tool availability, not application compatibility.

The [Dockerfile](../../AsyncSpark.Web/Dockerfile#L3) still uses .NET 6 SDK/runtime images, copies a
nonexistent `OpenWeatherMapClient` project, and has no Node/Webpack build stage. The web project
requires `npm run build` before build. Several project files explicitly disable deterministic builds
and use wall-clock-generated assembly versions.

**Change:** pin an approved .NET 11 SDK, align project/dependency versions, enable nullable/implicit
usings consistently including tests, use reproducible build/version metadata, and validate breaking
changes. Repair Docker or deliberately retire that delivery path. Build frontend assets once and
publish the web project explicitly. Verify actual Azure runtime availability and configuration before
choosing framework-dependent deployment; otherwise evaluate a supported self-contained/container
delivery. Do not infer Azure support from the local SDK.

### F10: CI does not currently establish the promised pull-request gate

**Urgency: immediate.** The [workflow](../../.github/workflows/main_asyncspark.yml#L6)
runs on main pushes and manual dispatch, not `pull_request`. Coverage parse failure emits a warning
and continues. It installs an unpinned reporting tool, builds/publishes the solution broadly, and
has no explicit job timeout. Existing tests use real sleeps and handcrafted Polly policies;
they do not prove the production DI HTTP pipeline, weather transport, or middleware behavior.

**Change:** run build/test/coverage on PRs, make missing/unparseable coverage fail, preserve the
constitution's 80% requirement, pin tools, bound jobs, and publish test/coverage evidence.
Add offline handler and host integration tests for the real registered pipeline. Use controllable
time for retry/cancellation tests. Keep production deployment limited to approved main/manual paths.
Verify branch protection separately; YAML alone does not establish required checks.

### F11: Serialization settings and weather models disagree

**Urgency: verify early.** [Program](../../AsyncSpark.Web/Program.cs#L31) selects Newtonsoft.Json,
while [weather models](../../AsyncSpark.Weather/Models/CurrentConditionsResponse.cs#L8) and
[forecast models](../../AsyncSpark.Weather/Models/ForecastResponse.cs#L10) use
`System.Text.Json`'s `JsonPropertyName`. Names such as `main`, `coord`, `list`, and `city` need deliberate
mapping. This is a concrete configuration mismatch; an actual production mapping failure was not
reproduced.

**Change:** use recorded current-weather, forecast, and error fixtures to establish the actual package
behavior. Standardize this integration on System.Text.Json unless a documented compatibility need
requires a separate Newtonsoft configuration. Treat null/malformed provider responses explicitly.

### F12: Observability and memory behavior need measured verification

**Urgency: improve after correctness.**
[EncodingMiddleware](../../AsyncSpark.Web/Middleware/EncodingMiddleware.cs#L41) buffers every non-API
response in memory to add charset metadata. That includes non-API static/documentation paths because
it runs before static files. Configure encoding at the response source or use header callbacks
without copying whole bodies.

[Program](../../AsyncSpark.Web/Program.cs#L27) enables package telemetry, but no explicit host-owned
ASP.NET tracing/resource/export configuration is visible. The package may configure outbound telemetry;
inspect it before adding overlapping instrumentation. The custom request logger adds correlation
logging but does not itself establish a complete distributed trace/export setup.

**Change:** verify one incoming span, correlated outbound attempts, request-local timing, low-cardinality
provider labels, redaction, and expected failure/cancellation outcomes. Record p50/p95/p99 latency,
allocation/GC, active work, retry amplification, connection queueing, and provider quota behavior.
No percentage performance gain is established by this review.

## Preserve and clarify

- Keep MVC/Razor, the five-project structure, MSTest/Moq, factory-managed clients, interfaces, and
  decorators where they provide value. A framework migration does not require a UI or architecture rewrite.
- Preserve intentionally contrasting educational examples, but contain them behind explicit settings
  and finite work limits. Clarify that token racing is not cooperative worker cancellation.
- [FireAndForgetUtility](../../AsyncSpark/FireAndForget/FireAndForgetUtility.cs#L21) is used by the console
  demo. Its continuation can itself be cancelled by the work token, preventing fault observation.
  Observe task faults independently and make the console await shutdown. Add a bounded hosted queue
  only if real web background jobs are introduced; an in-memory queue is not durable delivery.
- [OpenWeatherController](../../AsyncSpark.Web/Controllers/OpenWeatherController.cs#L47) mutates shared
  cached lists. Prefer bounded immutable snapshots or synchronization and explicit cache freshness.
- Keep optional weather/configuration degradation in
  [StartupService](../../AsyncSpark.Web/Services/StartupService.cs). Invalid security/admission settings
  should disable the affected capability safely, without making optional weather credentials a
  requirement for unrelated pages to start.
- The constitution already permits .NET 10 or later. Clarify its runtime references, cancellation
  expectations for deliberate anti-pattern examples, and retry rules through the normal governance
  process. Do not silently weaken its testing, security, or library await requirements.

## Primary sources used for decisions

- [Microsoft support policy](https://dotnet.microsoft.com/en-us/platform/support/policy): release and servicing status.
- [.NET 11 release announcement](https://devblogs.microsoft.com/dotnet/announcing-dotnet-11/): stable release, preview Runtime Async, and OpenAPI default changes.
- [HttpClient lifetime guidance](https://learn.microsoft.com/en-us/dotnet/fundamentals/networking/http/httpclient-guidelines): retain managed connection reuse.
- [HTTP resilience guidance](https://learn.microsoft.com/en-us/dotnet/core/resilience/http-resilience): explicit resilience ownership and method-aware retries.
- [ASP.NET Core performance guidance](https://learn.microsoft.com/en-us/aspnet/core/fundamentals/best-practices?view=aspnetcore-11.0): asynchronous request work and background-work lifetime.
- [OWASP SSRF prevention](https://cheatsheetseries.owasp.org/cheatsheets/Server_Side_Request_Forgery_Prevention_Cheat_Sheet.html): destination and redirect controls.
- [App Service runtime configuration](https://learn.microsoft.com/en-us/azure/app-service/configure-language-dotnetcore): inspect actual runtime support before deployment.
- [Node release policy](https://nodejs.org/en/about/previous-releases): choose a supported LTS build runtime when updating CI/container tooling.
