---
devspark_version: 9.7.0
updated: 2026-12-09
---
# .NET 11 readiness assessment

Current repository baseline: `1485b36`. This assessment combines the original static review of the
[research report](../research/deep-research-report.md) with delivered audit repairs and the
[WebSpark v3 package review](package-review.md). The [vision](vision.md) focuses the work on
demonstrating C# async best practices when calling remote APIs.

Local verification recorded 80/80 tests and 83.67% line coverage, with successful build/publish and
clean dependency audits. The corresponding [hosted run](https://github.com/markhazleton/AsyncSpark/actions/runs/48361915562)
passed audit/build but failed a remote timeout assertion (79/80); deployment was skipped.
An isolated .NET 11 consumer proved v3 package compatibility, not full AsyncSpark readiness.
Full application migration, production-host support, and performance comparisons remain unverified.
The [tracker](tracker.md) distinguishes delivered parts from outstanding outcomes.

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
| WebSpark integration | Current app uses 2.5.0; weather ct propagation is delivered. Published v3 moves resilience into the named HttpClient and adds HybridCache. Its isolated .NET 11 consumer probe passed; adoption and explicit host policy remain. See the package review. |

| JSON/source generation | The blanket weather serializer-mismatch claim is withdrawn: the 2.5.0/3.0.0 request-result paths use System.Text.Json. Retain actual-path fixtures; JsonTypeInfo is an optional later improvement for measured paths. |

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

### F01: Finish outbound destination and credential protection

**Urgency: immediate.** [BulkCallsController](../../AsyncSpark.Web/Controllers/BulkCallsController.cs)
still accepts an arbitrary endpoint from a form. Antiforgery does not constrain destinations;
redirects and connection-time address behavior also require a deliberate policy.

Weather HTTPS and escaped query values were delivered in `9155e54`. The remaining diagnostic
credential issue is separate: the published v3 URL sanitizer does not recognize OpenWeatherMap's
appid name. The parameter is correctly sent, but a synthetic value survived sanitization in the
[package probe](package-review.md#what-is-wrong-with-appid).
Returned-error redaction does not protect earlier library logs.

**Change:** select trusted bulk targets, validate redirects, bound work, and isolate internal demo
traffic. Obtain an upstream diagnostic redaction fix or implement an effective tested mitigation.
Do not rename appid or alter its outbound value. Verify logs, traces, errors, UI and debug exports
with synthetic secrets. This is a safety obligation, not a framework-compatibility blocker.

[OWASP SSRF guidance](https://cheatsheetseries.owasp.org/cheatsheets/Server_Side_Request_Forgery_Prevention_Cheat_Sheet.html)
supports destination and redirect controls.

### F02: Preserve delivered weather cancellation through future changes

**State: delivered part; retain regression coverage.** `9155e54` added tokens to current/forecast
contracts, MVC/API consumers and package calls. Tests through the real request pipeline observe
cancellation reaching the local HTTP handler. The adapter checks cancellation before and after the
call, preserving caller semantics when the package converts cancellation into a result.

The isolated v3 probe confirmed that conversion still occurs: the handler stopped and the service
returned a 408 result. Keep token guards and caller/deadline distinctions during adoption.
This closes the original weather propagation gap; it does not close the separate worker/GET/bulk
gaps in F03/F04/F08.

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

### F09: Runtime, build, and deployment still need full alignment

**Urgency: required for the application migration.** All five projects remain net10.0; no root SDK
pin exists. Shared build properties now enforce dependency audits but do not yet establish uniform
nullable settings, deterministic identity or the complete .NET 11 toolchain.

Published WebSpark 3.0.0 ran successfully in a net11.0 consumer on runtime 11.0.1 with its compatible
net10.0 asset. A package net11.0 target is not a demonstrated blocker. Package support CI/documentation
would improve confidence; the whole application and hosting environment still need verification.

The [Dockerfile](../../AsyncSpark.Web/Dockerfile) still uses .NET 6 images, references a removed
project and lacks a Node/Webpack stage. Timestamp-based versions remain. CI now publishes the web
project explicitly, but its .NET SDK/TFMs still target the existing platform.

**Change:** implement [ps-005](specs/ps-005-net11-runtime-and-package-alignment.md): pin the serviced
SDK, align targets and appropriate packages, preserve compatible library assets, validate breaking
changes and build artifacts. Inspect actual Azure runtime support and rollback during release
preparation. Framework, package-adoption and redaction acceptance remain distinct.

### F10: Delivered verification configuration still needs green hosted evidence

**Urgency: immediate.** `39adcf2` delivered PR validation, bounded jobs/tests, direct fail-closed
Cobertura checking at the unchanged 80% threshold, offline host/pipeline tests and failure artifacts.
`8e229ca` delivered compatible security updates and strict restore audits.

The local suite passed 80/80 at 83.67% coverage. The
[hosted run](https://github.com/markhazleton/AsyncSpark/actions/runs/48361915562) passed audits/build
but returned 200 where the remote timeout test expected 408; 79/80 tests passed and deployment was
skipped. Do not represent local success as hosted success.

**Change:** repair the actual cancellation path and the timing-sensitive test with controlled
progress/time; retain the response contract and coverage gate. Verify a clean checkout and hosted
run. Required-check settings remain unknown after a 403; YAML alone does not establish them.

### F11: Serializer selection needs path-specific verification

**State: blanket defect claim withdrawn.** The global UseNewtonsoftJson option does not establish
that weather responses are deserialized by Newtonsoft. Both
[2.5.0](https://github.com/markhazleton/WebSpark.HttpClientUtility/blob/v2.5.0/WebSpark.HttpClientUtility/RequestResult/HttpRequestResultService.cs)
and
[3.0.0](https://github.com/markhazleton/WebSpark.HttpClientUtility/blob/v3.0.0/WebSpark.HttpClientUtility/RequestResult/HttpRequestResultService.cs)
request-result implementations use System.Text.Json directly.
The published-v3 probe mapped a JsonPropertyName field while the Newtonsoft option was enabled.

**Change:** keep current-weather, forecast and error fixtures against the actual registered path,
including Bootswatch's consumers before a global converter change. Handle malformed/null provider
responses explicitly. Do not schedule a weather serializer rewrite from the configuration flag alone.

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
