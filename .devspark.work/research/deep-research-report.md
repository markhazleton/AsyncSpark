# Async HTTP in .NET 11: Architecture, Resilience, and Implementation Guidance

**Updated:** December 12, 2026. **Primary target:** .NET 11 (STS). The guidance also applies to .NET 10 (LTS) unless marked.

This revision targets .NET 11 and adds a full guide to [replacing legacy Polly policies](#replacing-legacy-polly-policies), the [industry standards](#industry-standards-behind-the-guidance) behind the advice, and [what AsyncSpark now implements](#how-asyncspark-applies-this). It also replaces the original citation markers, which readers could not open, with links to sources.

## Executive findings and release status

As of **December 12, 2026**, both target runtimes are production releases. **.NET 11 is STS**, released November 10, 2026; the current patch is **11.0.1** (SDK 11.0.101), released December 8, 2026. **.NET 10 is LTS**, released November 11, 2025; the current patch is **10.0.16**, also released December 8, 2026. Both December patches are security releases. Support for both ends on **November 14, 2028**, so choosing .NET 10 over .NET 11 currently buys no additional support time.[^support][^releases]

The most important architectural conclusion is that **.NET 10 did not introduce a new canonical way to use `HttpClient`**. The stable lifetime choices remain the two Microsoft has documented for several releases: either use a long-lived/static/singleton `HttpClient` backed by `SocketsHttpHandler` with an appropriate `PooledConnectionLifetime`, or obtain short-lived `HttpClient` instances from `IHttpClientFactory`, which pools the underlying handlers. Repeatedly creating and disposing a handler-owning `HttpClient` per operation remains wrong for sustained workloads because it destroys connection pools and can contribute to port exhaustion.[^httpclient][^factory]

For enterprise applications already using dependency injection, **`IHttpClientFactory` plus named or typed clients remains the most operationally convenient default**, particularly when centralized configuration, logging, resilience pipelines, and multiple upstream APIs matter. A long-lived client with `SocketsHttpHandler.PooledConnectionLifetime` is equally legitimate when DI/factory capabilities add little value—for example, a reusable library, a small utility, or a service with one stable upstream. Microsoft's guidance explicitly presents these as alternatives rather than saying factory use is mandatory.[^httpclient][^factory]

The major modernization issue in 2026 is instead **resilience configuration**. New HTTP code should use `Microsoft.Extensions.Http.Resilience`, which is built on Polly v8. **Polly itself is not deprecated**: Polly 8.9.1 is current and underlies Microsoft's packages. What is superseded is the v7-style `Policy` API and the integration package `Microsoft.Extensions.Http.Polly`. Microsoft's documentation and the package readme both call that package deprecated. On December 12, 2026, its 11.0.1 NuGet metadata did not carry a deprecation flag, so `dotnet list package --deprecated` may not report it; search for it explicitly. This migration began with .NET 8 and is not a .NET 11 feature.[^resilience][^http-polly][^polly-migration]

The second important modernization is conceptual: retries must be **HTTP-operation aware** rather than indiscriminately attached to a client. Microsoft's standard resilience handler retries transient failures for all HTTP methods unless configured otherwise. For public APIs, a safer default is to call `DisableForUnsafeHttpMethods()` and only enable write retries when the provider documents idempotency semantics or an idempotency key makes replay safe. Polly's own documentation emphasizes that a lost response after a successful `POST` can otherwise result in duplicate effects.[^http-resilience][^polly-retry]

The core C# async rules have **not been displaced by .NET 10 or .NET 11**. I/O should stay asynchronous through the call chain; `.Result`, `.Wait()`, and similar sync-over-async bridges remain scalability and deadlock hazards; wrapping `HttpClient` calls in `Task.Run` does not make I/O "more asynchronous" and adds unnecessary ThreadPool scheduling in ASP.NET Core. `Task` remains the normal public return type; `ValueTask` remains an optimization for measured scenarios where synchronous completion is sufficiently common to justify its additional constraints.[^aspnet-practices][^fowler][^valuetask]

**Runtime Async remains a preview feature for applications even though .NET 11 itself is GA.** The runtime libraries are built with it, and `net11.0` applications can opt in with `<Features>runtime-async=on</Features>` without setting `EnablePreviewFeatures`. Some articles describe it as GA; Microsoft's announcement and documentation both still say preview. It does **not** justify rewriting ordinary `async`/`await`, switching APIs to `ValueTask`, removing awaits, or changing `ConfigureAwait` policy.[^runtime-async][^announce11]

For most production API integrations, the recommended 2026 baseline is therefore:

| Concern | Recommended default |
|---|---|
| Client lifetime | Typed/named factory client for DI-heavy apps; otherwise long-lived client with `SocketsHttpHandler.PooledConnectionLifetime`.[^httpclient][^factory] |
| DNS | Bound **connection** lifetime, not client lifetime alone; select the lifetime from provider/network behavior rather than copying an arbitrary value.[^httpclient] |
| Async API | `Task`/`Task<T>`, `await` end to end, `CancellationToken` on public async operations.[^aspnet-practices][^valuetask] |
| Resilience | `Microsoft.Extensions.Http.Resilience`; one deliberate resilience pipeline per client.[^resilience][^http-resilience] |
| Retry | Transient reads only by default; exponential backoff + jitter; honor `Retry-After`; writes only when replay is demonstrably safe.[^retry-after][^polly-retry] |
| Streaming | `ResponseHeadersRead` plus explicit body cancellation/timeout and response disposal for large or streamed responses.[^completion][^httpclient-api] |
| Fan-out | Explicit bounded concurrency plus provider-rate governance; not unbounded `Task.WhenAll`.[^foreachasync][^rate-limiter] |
| Serialization | `System.Net.Http.Json`/`System.Text.Json`; source-generated metadata for Native AOT and where profiling justifies it.[^json-sourcegen] |
| Observability | Built-in System.Net metrics/traces + OpenTelemetry; preserve default redaction and avoid logging credentials/payloads by default.[^metrics][^redact-headers] |
| Dynamic endpoints | Treat as SSRF-sensitive: constrain scheme/destination, validate redirects, and defend against DNS rebinding.[^owasp-ssrf] |

## What actually changed in .NET 10 and .NET 11

The distinction between **new runtime capability** and **existing guidance that remains current** matters more here than the major-version number. Several practices often described as ".NET 10 best practices" actually originated in .NET 8 or .NET 9.

| Version / era | Relevant change | Status in December 2026 | Architectural significance |
|---|---|---|---|
| .NET Core 2.1+ | `SocketsHttpHandler` became the core HTTP implementation and exposed connection-pool controls such as `PooledConnectionLifetime`. | Long-established stable behavior. | Foundation for today's long-lived-client/DNS guidance; **not new in .NET 10**.[^httpclient] |
| .NET 6 | `Parallel.ForEachAsync` available for async fan-out. | Stable. | Useful for bounded I/O concurrency when `MaxDegreeOfParallelism` is explicitly set; **not new in 10/11**.[^foreachasync] |
| .NET 8 ecosystem | `Microsoft.Extensions.Http.Resilience` and the Polly v8 resilience model became the modern Microsoft HTTP-resilience direction; source-generation-aware streaming JSON APIs were also already available. | Stable and preferred. | This is the replacement path for legacy `Microsoft.Extensions.Http.Polly`; it predates .NET 10.[^resilience][^json-sourcegen] |
| .NET 9 | `IHttpClientFactory` changed its default primary handler to `SocketsHttpHandler` where supported, with `PooledConnectionLifetime` aligned to `HandlerLifetime`; factory HTTP logging also moved to redact header values by default. | Stable and inherited by .NET 10/11. | Reduces stale-DNS risk when a factory-created client is unintentionally retained, but Microsoft still advises against capturing typed clients in singletons. These are **.NET 9 changes**, not .NET 10 changes.[^default-handler][^redact-headers] |
| .NET 10 | Networking received throughput/allocation optimizations and API additions, but no replacement for the existing `HttpClient` lifetime model. Browser/WASM HTTP streaming became default; trimmed deployments can omit HTTP/3 support by default. | Stable. | Server-side ASP.NET/Worker code should not mistake the browser streaming change for a general server `HttpClient` behavioral change. Native AOT/trimmed applications relying on HTTP/3 need explicit validation.[^browser-streaming][^perf10][^http3-trim] |
| .NET 11 | HTTP request-body compression wrappers, `InitialHttp2MaxConcurrentStreams`, HTTP/2 Windows-auth downgrade behavior, DNS/networking additions, QUIC work, and lower allocation/transport overhead. | Stable APIs where documented as shipped, with exceptions noted below. | Useful targeted controls, but they do not overturn the basic lifetime, async, cancellation, or resilience architecture.[^net11-libraries][^perf11] |
| .NET 11 | `SocketsHttpHandler.InitialHttp2MaxConcurrentStreams` can constrain HTTP/2 streams before the server's initial SETTINGS frame arrives. | Shipped in .NET 11. | Valuable when a known upstream has a smaller HTTP/2 stream limit and a cold connection could otherwise generate an initial burst. After SETTINGS arrives, the server-advertised limit governs.[^net11-libraries] |
| .NET 11 | `GZipCompressedContent`, `BrotliCompressedContent`, and `ZstandardCompressedContent` can stream-compress outgoing request bodies. | Shipped in .NET 11. | Use only when the public API explicitly supports the corresponding request `Content-Encoding`; it is not a universal optimization.[^net11-libraries] |
| .NET 11 | `SocketsHttpHandler.ShouldEvictConnection` provides per-connection eviction decisions. | Shipped in .NET 11. | Keep `PooledConnectionLifetime` as the simple default. Use custom eviction only for a demonstrated routing or DNS requirement.[^net11-libraries] |
| .NET 11 | `http.client.open_connections` and `http.client.active_requests` changed from `UpDownCounter` to `ObservableUpDownCounter`. | Stable behavioral change. | OpenTelemetry, Prometheus, `dotnet-counters`, `dotnet-monitor`, and Aspire already pull observable instruments and are unaffected; custom direct `MeterListener` code may require adjustment.[^metrics] |
| .NET 11 packages | `Microsoft.Extensions.Http.Resilience` 11.0 added a sliding-window **retry budget** that caps retries as a share of traffic. | **Experimental** (`EXTEXP0001`). | Directly addresses retry storms. Evaluate it for high-traffic clients, but do not make an experimental API a baseline requirement.[^ext-release] |
| .NET 11 | `IHost.RunAsync`, `StopAsync`, and `WaitForShutdownAsync` fail when a `BackgroundService` fails and the host is set to stop. | Behavioral change. | A failed worker now produces a failing exit code. Check orchestrator restart rules for API-polling workers.[^net11-breaking] |
| .NET 11 | Runtime Async moves much async suspension/resumption implementation into the runtime. | **Preview for application opt-in**; runtime/shared-framework code uses it. | Potential performance/diagnostic benefits, but normal C# async API design rules remain unchanged.[^runtime-async][^announce11] |

The .NET 10 performance work should be viewed as **runtime efficiency improvement, not application architecture guidance**. Stephen Toub's .NET 10 performance review documents optimizations across networking—including `HttpClient`, HTTP/2/HPACK, socket paths, and trimming opportunities—but these do not imply that applications should invent new client-lifetime or asynchronous patterns.[^perf10]

Likewise, .NET 11 contains measurable networking gains, but benchmark scope matters. Microsoft's .NET 11 performance article reports, among many microbenchmarks, a 16 KB TLS 1.3 round trip on Ubuntu 24.04 under WSL2 improving from about **68.04 μs in .NET 10 to 57.39 μs in .NET 11**, and one `HttpClient` benchmark reducing allocations from about **3.44 KB to 2.87 KB**. Those results demonstrate lower framework overhead under the benchmark conditions; they do **not** imply a comparable percentage reduction in real public-API latency, where DNS, WAN RTT, TLS reuse, provider processing, throttling, and payload size generally dominate.[^perf11]

The same qualification applies to `ResponseHeadersRead`. Independent .NET expert Steve Gordon demonstrated meaningful allocation reductions in local benchmarks by avoiding automatic body buffering, especially for larger responses. That supports using the mode when streaming or processing large payloads, but it does not mean every small JSON API call should be rewritten around explicit streams. The additional ownership and timeout responsibilities should be justified by payload size, throughput, or memory pressure.[^gordon]

## Recommended architecture and async model

A useful way to design external API access in 2026 is to treat the integration as five separate concerns: **client configuration, request construction, transport lifetime, resilience, and domain mapping**. `HttpClient` should not become a mutable global bag containing per-user authentication, request-specific headers, business retries, pagination state, and arbitrary dynamic URLs.

For an ASP.NET Core service with multiple public integrations, a typed client remains a strong default because the dependency has a meaningful domain interface and the host already provides DI. Keep the typed client transient/scoped through normal consumption rather than storing it in a singleton. `IHttpClientFactory` has a DI scope for handlers that is distinct from ASP.NET request scopes, and handler instances can outlive individual requests; therefore a delegating handler must not cache request-scoped data such as `HttpContext`, per-request tokens, tenant identity, or other mutable state across calls. Microsoft specifically documents this handler-scope mismatch.[^factory][^httpclient-api]

For a `BackgroundService` or other singleton, prefer injecting `IHttpClientFactory` and calling `CreateClient` when an operation begins, or deliberately build a long-lived `HttpClient` backed by a `SocketsHttpHandler` whose `PooledConnectionLifetime` is configured. Avoid injecting a typed client into the singleton and holding it indefinitely unless you have explicitly configured connection lifetime to accommodate that ownership model. Microsoft's guidance warns that capturing typed clients can defeat timely DNS refresh.[^default-handler][^factory]

For reusable libraries, the cleanest ownership boundary is normally to accept an `HttpClient` from the caller, or offer a constructor taking an `HttpMessageHandler`/client while documenting ownership. That keeps host-specific DI, proxies, credentials, tracing, certificate policy, and test substitution outside the library. A library that creates a fresh handler-owning `HttpClient` for each operation effectively prevents the host from managing transport lifetime efficiently. Microsoft's long-lived/factory guidance supports this separation.[^httpclient]

`PooledConnectionLifetime` should be treated as a **routing/DNS refresh control**, not a folklore constant. `HttpClient` resolves DNS when a connection is created and does not track DNS TTL continuously. Once a connection's configured lifetime expires and its current request completes, it is replaced, causing subsequent connection establishment to resolve again. Microsoft's own sample uses 15 minutes only as an illustration and explicitly says the value should reflect expected network/DNS changes.[^httpclient]

`MaxConnectionsPerServer` solves a different problem. Under HTTP/1.1, large bursts can cause many connections to be opened if no cap is configured; Microsoft recommends considering a reasonable maximum. This is **not equivalent to provider rate limiting**: HTTP/2 multiplexing can carry many streams over a connection, and an upstream's "100 requests/second" contract cannot be enforced by merely limiting sockets. Application-level concurrency/rate control remains necessary.[^httpclient-api][^rate-limiter]

Authentication and dynamic headers should generally be request-local. Static headers that truly apply to every call—such as a stable `User-Agent` or vendor API version—can be set during client registration. Rotating bearer tokens, tenant IDs, correlation values, and per-user credentials should be placed on `HttpRequestMessage` or supplied by a carefully scoped authentication handler. Microsoft explicitly warns that `DefaultRequestHeaders` should not be mutated while requests are outstanding.[^default-headers][^factory]

Cookie-based integrations require a separate decision. Factory handler pooling can share a `CookieContainer` across otherwise unrelated consumers, and handler recycling can discard cookies. Microsoft therefore recommends either disabling automatic cookie handling or avoiding `IHttpClientFactory` when cookie state is significant. A dedicated handler/client with a deliberately owned `CookieContainer` is often a clearer session boundary.[^factory]

The async model itself should remain uncomplicated. Public async operations should normally return `Task`/`Task<T>`, accept a `CancellationToken`, and propagate it into `SendAsync`, stream reads, JSON deserialization, pagination, semaphore/rate-limiter waits, and retry-aware operations. Do not wrap `HttpClient.SendAsync` in `Task.Run`; networking is already asynchronous. Do not bridge to `.Result`, `.Wait()` or `GetAwaiter().GetResult()` in normal server paths. ASP.NET Core guidance explicitly calls out sync-over-async and unnecessary `Task.Run` as scalability problems.[^aspnet-practices][^fowler]

`ValueTask` remains a specialist optimization, not the "modern .NET 11 async return type." Stephen Toub's guidance notes both its potential allocation benefit when operations often complete synchronously and the extra consumption restrictions/costs it introduces. Runtime Async in .NET 11 supports both `Task` and `ValueTask`; Microsoft explicitly says choosing between them remains an API design decision. For external HTTP operations—which normally do suspend—`Task<T>` should remain the default unless profiling proves otherwise.[^valuetask][^runtime-async]

`ConfigureAwait(false)` also did not become obsolete. The more accurate modern rule is that **blanket application-wide use is unnecessary**, especially in ASP.NET Core, while general-purpose libraries that should not depend on a consumer synchronization context can still benefit from using it internally. Toub's detailed guidance distinguishes application code from library code rather than recommending universal use or universal removal.[^configureawait]

A deployment-oriented decision matrix is therefore:

| Workload | Preferred client model | Key reason |
|---|---|---|
| ASP.NET Core API calling several known providers | Typed client or named factory client | Centralized DI, configuration, resilience, logging and clear provider boundaries.[^factory][^http-resilience] |
| `BackgroundService` singleton | Named client via `IHttpClientFactory` per operation, or consciously long-lived client | Avoid retaining transient typed clients; maintain connection/DNS lifecycle explicitly.[^factory] |
| Reusable NuGet/library | Caller-supplied `HttpClient`/handler | Keeps transport ownership and host policy with the consuming application.[^httpclient] |
| Small service/CLI with one upstream | Long-lived client + `SocketsHttpHandler.PooledConnectionLifetime` | Simple, officially supported, avoids unnecessary factory machinery.[^httpclient] |
| Cookie/session-driven provider | Dedicated client/handler and cookie container | Factory handler pooling can mix or expire cookie state.[^factory] |
| User-controlled/dynamic URL fetcher | Dedicated hardened client/policy boundary | SSRF controls, redirects, DNS validation and destination restrictions differ materially from fixed-provider clients.[^owasp-ssrf] |

## Resilience, timeouts, streaming, concurrency, and protocol behavior

`Microsoft.Extensions.Http.Resilience` should be the starting point for resilience in new .NET 11 applications. Its standard handler composes, from outermost to innermost, a rate limiter, total timeout, retry, circuit breaker, and per-attempt timeout. Current documented defaults include a limit of 1,000 concurrent requests with no queue, a 30-second total timeout, three retry attempts with a 2-second base delay, exponential backoff and jitter, a circuit breaker that opens for 5 seconds at a 10% failure ratio (minimum 100 requests in 30 seconds), a 10-second attempt timeout, and transient handling for HTTP 408, 429, 5xx responses, `HttpRequestException`, and Polly timeout exceptions. Those defaults are sensible starting points, not API-provider-independent service-level objectives.[^http-resilience]

A critical detail is that the standard handler **retries every HTTP method by default**. For a public API client, the recommended baseline is therefore to disable retries for unsafe methods and opt writes back in only when semantics are known. `POST`, `PUT`, `PATCH`, and `DELETE` may be safe in a particular API, but HTTP method names alone do not prove that. A provider-supported idempotency key, conditional request (`If-Match`/ETag), natural operation key, or status-check/reconciliation protocol is a stronger basis for retrying state changes.[^http-resilience][^polly-retry]

The modern retry behavior is also better than the traditional "sleep 1 second, try three times" recipe. `HttpRetryStrategyOptions` uses exponential backoff and jitter in the Microsoft HTTP integration and honors `Retry-After` by default. `Retry-After` should generally outrank locally calculated delay for a 429 or provider throttling response because the provider has more information about its recovery window.[^retry-after][^transient]

Retries consume provider quota and capacity. If a service is already overloaded or rate-limiting, retries from thousands of callers can make the incident worse. Circuit breaking, bounded concurrency, and local rate limiting are therefore complementary to retry rather than optional adornments. Microsoft's standard pipeline deliberately includes both rate limiting and circuit breaking around retry.[^http-resilience]

Hedging deserves even stronger restraint. The Microsoft resilience stack supports hedging, but by design hedging can launch additional attempts to reduce tail latency. **It follows that hedging can multiply traffic and quota consumption**; this is an architectural inference from the strategy's behavior rather than a claim that every hedge doubles traffic. For public APIs, restrict it to idempotent reads, preferably against independently routable endpoints, and validate provider contract, quota, and cost before enabling it. Microsoft's resilience guidance treats hedging as an alternative pipeline rather than something to stack casually with the standard handler.[^polly-hedging][^http-resilience]

Timeout design should distinguish **caller cancellation, total operation budget, attempt budget, connection establishment, and response-body consumption**. `HttpCompletionOption.ResponseHeadersRead` changes an especially important boundary: `HttpClient.Timeout` covers the request only until response headers have been obtained; the body then needs its own cancellation/time budget. Microsoft's API documentation explicitly warns about this.[^completion]

Consequently, a production integration should select one coherent timeout hierarchy. For example, an inbound ASP.NET request might provide the outer cancellation token; the resilience pipeline may enforce a 20-second total upstream budget and 7-second attempt budget; streamed body processing may have its own linked cancellation deadline. Avoid layering several unrelated shorter timeouts that can fire unpredictably and make telemetry ambiguous. This hierarchy is an architectural recommendation derived from the distinct timeout boundaries documented by `HttpClient` and the resilience handler.[^http-resilience][^completion]

`ResponseHeadersRead` should be favored when the response may be large, when progressive processing matters, or when buffering would materially increase memory. Once used, the caller owns more of the lifecycle: dispose `HttpResponseMessage` promptly, consume or abandon the stream correctly, and propagate cancellation while reading. Microsoft's `HttpClient` documentation explicitly recommends streaming rather than default buffering for very large downloads; independent benchmarking supports the allocation benefit.[^httpclient-api][^gordon]

For JSON, `System.Text.Json` can deserialize incrementally from a stream, including via `DeserializeAsyncEnumerable` for suitable JSON arrays/top-level values. Source-generated `JsonTypeInfo<T>` overloads reduce reflection requirements and are particularly important for Native AOT, where reflection-based serialization may be unavailable after trimming. These capabilities predate .NET 10 and must not be presented as new .NET 10 features.[^json-sourcegen][^json-stream]

Concurrency must be explicitly bounded. `Task.WhenAll` is appropriate when the input set is already known and small; it does not itself provide a concurrency cap. For a large set, `Parallel.ForEachAsync` with an explicit `MaxDegreeOfParallelism`, a `Channel<T>` worker pool, a `SemaphoreSlim`, or `System.Threading.RateLimiting` provides a more controllable admission boundary. `Parallel.ForEachAsync` defaults are tied to processor count, which is a CPU-oriented heuristic and is rarely the correct public-API quota for I/O; set the degree based on measured upstream latency, quota, downstream capacity, and your own resource budget.[^foreachasync][^rate-limiter]

A provider rate such as "600 requests/minute" also cannot reliably be enforced fleet-wide by a per-process limiter if 20 application replicas independently send traffic. Local limiting is still useful for burst protection, but global quotas may require distributed coordination, workload partitioning, or provider-specific quota allocation. This is a systems-design consequence of per-process rate limiting rather than a .NET-specific runtime behavior. Microsoft's client-side rate-limiter guidance demonstrates in-process enforcement.[^rate-limiter]

HTTP/2 and HTTP/3 should generally remain transport details managed by `SocketsHttpHandler`, with configuration driven by evidence. In .NET 11, `InitialHttp2MaxConcurrentStreams` is useful where the cold-start period before the server's SETTINGS frame can otherwise exceed a known provider stream limit. It is **not a replacement for application-level concurrency limits**.[^net11-libraries]

For trimmed .NET 10 deployments, HTTP/3 deserves explicit build validation because .NET 10 introduced a trimming-related behavior change under which HTTP/3 support may be removed by default. This matters primarily to Native AOT/trimmed applications that specifically depend on HTTP/3; it is not a reason for ordinary ASP.NET Core applications to force HTTP/3.[^http3-trim][^perf10]

Observability should capture the operation that matters to stakeholders: provider name, logical endpoint/operation, final outcome, HTTP status, total latency, attempt count, retry delay, rate-limit wait time, circuit state, connection queueing, and cancellation source. System.Net exposes built-in metrics for client requests and connections, and .NET 11's observable-counter change matters only to custom low-level `MeterListener` code; standard OpenTelemetry-style pull collectors continue to work.[^metrics]

Keep redaction conservative. Factory logging has redacted HTTP header values by default since .NET 9, and Microsoft's extended HTTP logging integrates with data-classification/redaction controls. Do not undo those defaults merely for debugging; authorization headers, API keys, signed query strings, cookies, payload fields, and response bodies commonly contain secrets or regulated data.[^redact-headers][^metrics]

Finally, dynamic public endpoints create an SSRF boundary. When callers can influence destinations, OWASP recommends positive destination controls where possible, constraining scheme/host/port, disabling or revalidating redirects, and defending against DNS rebinding rather than checking a hostname once and assuming it remains safe. If arbitrary internet destinations are genuinely required, reject loopback, link-local, private, metadata-service, and other non-public destinations at connection time; URL-string validation alone is insufficient.[^owasp-ssrf]

## Replacing legacy Polly policies

The question is usually asked as "should we replace Polly?" The answer is **no: keep the Polly v8 engine and replace the v7-style API around it**. Microsoft's two resilience packages are built on Polly.[^resilience]

### Choose the replacement

| You are protecting | Use | Package |
|---|---|---|
| An ordinary `HttpClient` call | `AddStandardResilienceHandler()` | `Microsoft.Extensions.Http.Resilience` |
| An `HttpClient` with unusual requirements | `AddResilienceHandler("name", ...)` | `Microsoft.Extensions.Http.Resilience` |
| Latency-sensitive, replay-safe reads with alternate endpoints | `AddStandardHedgingHandler()` | `Microsoft.Extensions.Http.Resilience` |
| A database, queue, SDK, or other non-HTTP operation | `AddResiliencePipeline(...)` from DI | `Microsoft.Extensions.Resilience`, or `Polly.Extensions` |
| A library or tool without DI | `new ResiliencePipelineBuilder()...Build()` | `Polly.Core` |

Check first whether the client SDK already retries. Many do, and Azure guidance is to turn one layer off rather than run both.[^transient]

### Map the old API to the new one

| Polly v7 style | Polly v8 / Microsoft replacement | What changes |
|---|---|---|
| `Policy.Handle<T>().WaitAndRetryAsync(...)` | `AddRetry(new RetryStrategyOptions { ... })` | Options replace positional arguments and lambdas. |
| `HandleResult(...)` / `OrResult(...)` | `ShouldHandle = new PredicateBuilder<T>().Handle<E>().HandleResult(...)` | Exceptions and results share one predicate. |
| `Math.Pow(2, n)` plus `Random` | `BackoffType = Exponential`, `UseJitter = true`, optional `MaxDelay` | Polly calculates a decorrelated jitter; no hand-written arithmetic. |
| `Policy.WrapAsync(outer, inner)` | Chain `Add...` calls on one builder | The first strategy added is the outermost. |
| `Policy.TimeoutAsync(...)` | `AddTimeout(...)` | Cancellation is cooperative: the callback must use the supplied token. |
| `Policy.BulkheadAsync(...)` | `AddConcurrencyLimiter(...)` | Provided by `Polly.RateLimiting`. |
| `CircuitBreakerAsync(...)` | `AddCircuitBreaker(...)` | Based on failure ratio and throughput, not a consecutive-failure count. |
| `Context["key"]` | `ResilienceContext.Properties` with `ResiliencePropertyKey<T>` | Typed keys; contexts come from a pool and must be returned. |
| `PolicyRegistry` | `AddResiliencePipeline(key, ...)` and `ResiliencePipelineProvider<TKey>` | Resolved through DI. |
| `AddPolicyHandler(...)`, `AddTransientHttpErrorPolicy(...)` | `AddStandardResilienceHandler(...)` | Removes `Microsoft.Extensions.Http.Polly`. |

These mappings follow the Polly maintainers' migration guide and Microsoft's HTTP resilience guidance.[^polly-migration][^http-resilience]

### Recommended HTTP configuration

```csharp
builder.Services
    .AddHttpClient<WeatherClient>(client =>
        client.BaseAddress = new Uri("https://api.example.com/"))
    .AddStandardResilienceHandler(options =>
    {
        // The default retries every method, including POST.
        options.Retry.DisableForUnsafeHttpMethods();
    })
    // Only needed when one client calls several hosts.
    .SelectPipelineByAuthority();
```

The order is fixed: rate limiter, total timeout, retry, circuit breaker, attempt timeout. The total timeout therefore covers every attempt and every delay. With the defaults, four 10-second attempts cannot all run to their limit, because the 30-second total expires first. Set the numbers from the caller's latency budget, not from habit.[^http-resilience]

`DisableForUnsafeHttpMethods()` disables retries for `POST`, `PATCH`, `PUT`, `DELETE`, and `CONNECT`. This is deliberately conservative. HTTP defines `PUT` and `DELETE` as idempotent even though they are not safe, so a team that has confirmed the provider's behavior can use `DisableFor(HttpMethod.Post, HttpMethod.Patch)` instead.[^http-resilience][^rfc9110]

### Recommended non-HTTP configuration

```csharp
builder.Services.AddResiliencePipeline("orders-db", pipeline => pipeline
    .AddTimeout(TimeSpan.FromSeconds(15))          // total budget
    .AddRetry(new RetryStrategyOptions
    {
        ShouldHandle = new PredicateBuilder()
            .Handle<TimeoutRejectedException>()
            .Handle<DbException>(ex => ex.IsTransient),
        MaxRetryAttempts = 3,
        BackoffType = DelayBackoffType.Exponential,
        Delay = TimeSpan.FromMilliseconds(200),
        MaxDelay = TimeSpan.FromSeconds(2),
        UseJitter = true
    })
    .AddTimeout(TimeSpan.FromSeconds(4)));         // each attempt

public sealed class OrderReader(ResiliencePipelineProvider<string> pipelines)
{
    private readonly ResiliencePipeline _pipeline = pipelines.GetPipeline("orders-db");

    public async Task<Order> GetAsync(int id, CancellationToken cancellationToken) =>
        await _pipeline.ExecuteAsync(
            async token => await LoadAsync(id, token), // use token, not cancellationToken
            cancellationToken);
}
```

Polly throws `TimeoutRejectedException`, which does not derive from `System.TimeoutException`. Include it in a custom `ShouldHandle`, or timed-out attempts will not be retried.[^http-resilience]

### Retry budgets

A per-request retry limit does not protect an overloaded provider: with three retries, an outage can multiply traffic by up to four. The 11.x resilience package adds an opt-in, experimental `RetryBudget`. With its defaults, once a 10-second window holds at least 10 requests, retries are limited to 10% of requests, and the original failure is returned when the budget is spent. The budget belongs to one pipeline instance, so it does not coordinate across replicas. Custom pipelines must use `AddRetryWithBudget`; plain `AddRetry` rejects options that set a budget. Using it requires acknowledging `EXTEXP0001`.[^ext-release][^package]

### Migration procedure

1. **Inventory.** Search for `Policy.`, `IAsyncPolicy`, `AddPolicyHandler`, `AddTransientHttpErrorPolicy`, `PolicyRegistry`, and `Microsoft.Extensions.Http.Polly`. Also list retries inside SDKs, gateways, and service meshes.
2. **Upgrade to Polly 8 first.** v7-style policies continue to run in the `Polly` package, so behavior can be checked before any rewrite.
3. **Choose one owner for retries on each call.** Delete the others.
4. **Write behavior tests.** Assert attempt counts for a transient read, a permanent failure, and a write. Assert that cancellation during backoff prevents another attempt.
5. **Replace HTTP policies** with the standard handler and everything else with a pipeline, one client at a time.
6. **Remove the old packages.** Once no v7-style code remains, depend on `Polly.Core` instead of `Polly`, and remove `Microsoft.Extensions.Http.Polly`.
7. **Watch production.** Polly v8 has built-in telemetry. Compare attempt volume and tail latency with the previous release.

### Defects to look for during migration

- **Retries that can never fire.** A policy that handles exceptions does nothing around a service that converts failures into result objects.
- **Backoff that is not exponential.** `Math.Pow(1, n)` is always 1. `Random.Next(0, 1)` is always 0.
- **Pipelines rebuilt for every request.** A circuit breaker created per request never sees enough failures to open.
- **Ignored tokens.** A callback that captures the caller's token instead of the pipeline's token cannot be stopped by an attempt timeout.
- **Reused request content.** A custom pipeline around `HttpClient` should create the request or content inside the callback.
- **One circuit for several providers.** A shared client needs `SelectPipelineByAuthority()` so that one provider's outage does not block another.

## Industry standards behind the guidance

| Standard or source | Requirement used here |
|---|---|
| RFC 9110, HTTP Semantics | Defines safe and idempotent methods and `Retry-After`. Clients should not automatically retry a non-idempotent request unless they know it is actually idempotent or can tell that the original was never applied. It obsoletes RFC 7231, which Microsoft's HTTP resilience page still cites.[^rfc9110] |
| Azure Architecture Center | Use finite retries, exponential backoff with jitter for background work, and `Retry-After`. Avoid duplicated retry layers. Pair retries with a circuit breaker.[^transient][^retry-storm] |
| OWASP SSRF Prevention | Prefer allowlists for caller-influenced destinations and disable redirect following.[^owasp-ssrf] |
| OpenTelemetry semantic conventions | .NET documents its `http.client.*` instruments against these conventions, so standard tooling can consume them.[^metrics] |

For interactive requests, Azure's guidance differs from its background default: use immediate or regular-interval retries, and keep the total within the end-to-end latency requirement.[^transient]

## How AsyncSpark applies this

| Area | Implementation on December 12, 2026 |
|---|---|
| Weather and theme HTTP calls | `AddProviderResilience` in `AsyncSpark.Web/Extensions/ResilienceExtensions.cs` adds the standard handler, disables unsafe-method retries, and separates pipelines by host. |
| Interactive Polly page | `AddPollyDemoPipeline` registers one shared `ResiliencePipeline<HttpResponseMessage>` with a 30-second total timeout, three jittered exponential retries, and a 10-second attempt timeout. Per-request logs travel in `ResilienceContext`. |
| `GET /api/weather/with-retry` | Contains no retry code. The earlier exception-based policy could not fire on an HTTP failure, because the weather service returns failures as results. The `maxRetries` parameter and `retryInfo` response were removed. |
| WebSpark.HttpClientUtility | `EnableResilience` stays off, so the application owns the only retry layer. |
| Verification | `RegisteredPipelineTests` checks recovery, attempt counts for reads and writes, circuit isolation by host, cancellation during backoff, and the demo page. |

Known limits:

- The demo retries a `POST`. That is acceptable only because its endpoint is a simulation with no side effects.
- The bulk-call demo has a two-second batch deadline and does not retry, because retries would distort a load demonstration.
- The [package review](../roadmap/package-review.md) found that WebSpark.HttpClientUtility 3.0.0 can log the OpenWeatherMap `appid` value. Factory logging redacts query strings, but that does not cover the library's own log messages. This update does not resolve that finding.
- Circuit state, concurrency limits, and retry budgets are per process. They do not enforce a fleet-wide provider quota.

## Production implementation patterns

The following baseline targets .NET 11 with `Microsoft.Extensions.Http.Resilience` **11.1.0**, the current release on December 12, 2026. A .NET 10 application should target `net10.0` and can use the 10.11.1 package. Follow your own dependency-update process rather than copying these versions indefinitely.[^package]

```xml
<Project Sdk="Microsoft.NET.Sdk.Web">

  <PropertyGroup>
    <TargetFramework>net11.0</TargetFramework>
    <Nullable>enable</Nullable>
    <ImplicitUsings>enable</ImplicitUsings>
  </PropertyGroup>

  <ItemGroup>
    <PackageReference Include="Microsoft.Extensions.Http.Resilience"
                      Version="11.1.0" />
  </ItemGroup>

</Project>
```

A typed client can establish transport, static headers, connection lifetime, and the resilience boundary centrally. The five-minute connection lifetime and connection count below are **examples to tune**, not recommended magic constants. Microsoft's documentation explicitly says `PooledConnectionLifetime` should reflect actual DNS/network behavior.[^httpclient][^http-resilience]

```csharp
using System.Net;
using Microsoft.Extensions.Http.Resilience;
using Polly;

var builder = WebApplication.CreateBuilder(args);

builder.Services
    .AddHttpClient<PublicApiClient>(client =>
    {
        client.BaseAddress = new Uri("https://api.example.com/");
        client.DefaultRequestHeaders.UserAgent.ParseAdd(
            "Contoso.PublicApiIntegration/1.0");

        // The resilience pipeline below owns total/attempt budgets.
        // Avoid introducing a shorter competing HttpClient.Timeout.
        client.Timeout = Timeout.InfiniteTimeSpan;
    })
    .ConfigurePrimaryHttpMessageHandler(() => new SocketsHttpHandler
    {
        PooledConnectionLifetime = TimeSpan.FromMinutes(5),
        MaxConnectionsPerServer = 32,
        AutomaticDecompression =
            DecompressionMethods.GZip |
            DecompressionMethods.Brotli
    })
    .AddStandardResilienceHandler(options =>
    {
        options.TotalRequestTimeout.Timeout = TimeSpan.FromSeconds(30);
        options.AttemptTimeout.Timeout = TimeSpan.FromSeconds(10);

        options.Retry.MaxRetryAttempts = 3;
        options.Retry.BackoffType = DelayBackoffType.Exponential;
        options.Retry.UseJitter = true;

        // Default safety position for public APIs:
        // retry reads, not state-changing methods.
        options.Retry.DisableForUnsafeHttpMethods();
    });

var app = builder.Build();
app.Run();
```

The standard resilience handler already honors `Retry-After` by default and handles common transient statuses; custom retry predicates should therefore be added only when the provider's contract requires them. Stacking several resilience handlers is specifically discouraged by Microsoft because it can create accidental retry amplification or hard-to-reason timeout composition.[^retry-after][^http-resilience]

The client itself should keep authentication request-specific, use `ResponseHeadersRead` where streaming is useful, dispose responses, and propagate cancellation through both header acquisition and body processing.

```csharp
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Runtime.CompilerServices;
using System.Text.Json;
using System.Text.Json.Serialization;

public sealed class PublicApiClient(HttpClient httpClient)
{
    public async Task<Widget> GetWidgetAsync(
        string widgetId,
        string bearerToken,
        CancellationToken cancellationToken)
    {
        using var request = new HttpRequestMessage(
            HttpMethod.Get,
            $"widgets/{Uri.EscapeDataString(widgetId)}");

        request.Headers.Authorization =
            new AuthenticationHeaderValue("Bearer", bearerToken);

        using var response = await httpClient.SendAsync(
            request,
            HttpCompletionOption.ResponseHeadersRead,
            cancellationToken);

        response.EnsureSuccessStatusCode();

        // ResponseHeadersRead means the body has its own lifetime.
        using var bodyTimeout =
            CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);

        bodyTimeout.CancelAfter(TimeSpan.FromSeconds(15));

        await using var stream =
            await response.Content.ReadAsStreamAsync(bodyTimeout.Token);

        return await JsonSerializer.DeserializeAsync(
                   stream,
                   PublicApiJsonContext.Default.Widget,
                   bodyTimeout.Token)
               ?? throw new JsonException("API returned an empty widget.");
    }
}

public sealed record Widget(string Id, string Name);
public sealed record CreateWidget(string Name);

[JsonSerializable(typeof(Widget))]
[JsonSerializable(typeof(CreateWidget))]
internal partial class PublicApiJsonContext : JsonSerializerContext;
```

This pattern deliberately does not mutate `DefaultRequestHeaders.Authorization`, because shared clients may have concurrent requests and Microsoft says default headers must not be mutated while requests are outstanding.[^default-headers]

Writes should have a different resilience posture from reads. With `DisableForUnsafeHttpMethods()`, the `POST` below will not automatically retry. If the provider explicitly defines an idempotency-key contract, the key can be attached per request and a provider-specific retry policy can then be introduced after confirming exactly which failures are replay-safe. An arbitrary `Idempotency-Key` header has no universal semantics unless the receiving API implements it. Polly's retry guidance explicitly calls for idempotent operations or duplicate-detection mechanisms before replaying effects.[^polly-retry]

```csharp
public async Task<Widget> CreateWidgetAsync(
    CreateWidget command,
    string bearerToken,
    string? providerIdempotencyKey,
    CancellationToken cancellationToken)
{
    using var request = new HttpRequestMessage(HttpMethod.Post, "widgets");

    request.Headers.Authorization =
        new AuthenticationHeaderValue("Bearer", bearerToken);

    if (!string.IsNullOrWhiteSpace(providerIdempotencyKey))
    {
        // Only use this when the specific provider documents this header.
        request.Headers.TryAddWithoutValidation(
            "Idempotency-Key",
            providerIdempotencyKey);
    }

    request.Content = JsonContent.Create(
        command,
        PublicApiJsonContext.Default.CreateWidget);

    using var response = await httpClient.SendAsync(
        request,
        HttpCompletionOption.ResponseHeadersRead,
        cancellationToken);

    response.EnsureSuccessStatusCode();

    await using var stream =
        await response.Content.ReadAsStreamAsync(cancellationToken);

    return await JsonSerializer.DeserializeAsync(
               stream,
               PublicApiJsonContext.Default.Widget,
               cancellationToken)
           ?? throw new JsonException("API returned an empty widget.");
}
```

For providers returning a streamed JSON array, process elements incrementally rather than materializing the entire collection. `DeserializeAsyncEnumerable` is an established `System.Text.Json` capability and source-generated metadata is compatible with Native AOT-oriented designs.[^json-stream][^json-sourcegen]

```csharp
public async IAsyncEnumerable<Widget> StreamWidgetsAsync(
    string bearerToken,
    [EnumeratorCancellation] CancellationToken cancellationToken = default)
{
    using var request = new HttpRequestMessage(HttpMethod.Get, "widgets");

    request.Headers.Authorization =
        new AuthenticationHeaderValue("Bearer", bearerToken);

    using var response = await httpClient.SendAsync(
        request,
        HttpCompletionOption.ResponseHeadersRead,
        cancellationToken);

    response.EnsureSuccessStatusCode();

    await using var stream =
        await response.Content.ReadAsStreamAsync(cancellationToken);

    await foreach (var widget in JsonSerializer.DeserializeAsyncEnumerable(
                       stream,
                       PublicApiJsonContext.Default.Widget,
                       cancellationToken: cancellationToken))
    {
        if (widget is not null)
        {
            yield return widget;
        }
    }
}
```

Pagination is usually better expressed as an `IAsyncEnumerable<T>` as well, provided each page response remains alive until that page has been completely consumed. This creates backpressure naturally: the next page is not fetched until the consumer advances far enough to require it.

```csharp
public async IAsyncEnumerable<Widget> EnumerateWidgetsByPageAsync(
    string bearerToken,
    [EnumeratorCancellation] CancellationToken cancellationToken = default)
{
    string? next = "widgets?pageSize=100";

    while (next is not null)
    {
        using var request = new HttpRequestMessage(HttpMethod.Get, next);
        request.Headers.Authorization =
            new AuthenticationHeaderValue("Bearer", bearerToken);

        using var response = await httpClient.SendAsync(
            request,
            HttpCompletionOption.ResponseHeadersRead,
            cancellationToken);

        response.EnsureSuccessStatusCode();

        await using var stream =
            await response.Content.ReadAsStreamAsync(cancellationToken);

        var page = await JsonSerializer.DeserializeAsync(
            stream,
            PublicApiJsonContext.Default.WidgetPage,
            cancellationToken)
            ?? throw new JsonException("Invalid page response.");

        foreach (var widget in page.Items)
        {
            yield return widget;
        }

        next = page.Next;
    }
}

public sealed record WidgetPage(
    IReadOnlyList<Widget> Items,
    string? Next);
```

Validate `page.Next` before following it. An absolute URL returned by a provider would otherwise receive the bearer token even if it points at a different host.

Add the corresponding source-generation metadata:

```csharp
[JsonSerializable(typeof(Widget))]
[JsonSerializable(typeof(WidgetPage))]
[JsonSerializable(typeof(CreateWidget))]
internal partial class PublicApiJsonContext : JsonSerializerContext;
```

For bounded fan-out, avoid creating a task for every item and only then awaiting `Task.WhenAll` when the collection may be large. `Parallel.ForEachAsync` provides an explicit concurrency boundary. Its degree should reflect the provider contract and workload measurement, not CPU count.[^foreachasync]

```csharp
using System.Collections.Concurrent;

public async Task<IReadOnlyDictionary<string, Widget>> GetManyAsync(
    IEnumerable<string> widgetIds,
    string bearerToken,
    int maxConcurrency,
    CancellationToken cancellationToken)
{
    ArgumentOutOfRangeException.ThrowIfLessThan(maxConcurrency, 1);

    var results = new ConcurrentDictionary<string, Widget>();

    await Parallel.ForEachAsync(
        widgetIds,
        new ParallelOptions
        {
            MaxDegreeOfParallelism = maxConcurrency,
            CancellationToken = cancellationToken
        },
        async (id, token) =>
        {
            var widget =
                await GetWidgetAsync(id, bearerToken, token);

            results[id] = widget;
        });

    return results;
}
```

A concurrency bound does not enforce a requests-per-second quota. Where the public API specifies explicit quotas, add a rate-limiter/admission layer and ensure the retry strategy consumes the same quota budget rather than bypassing it. Microsoft's client-side rate-limiting guidance uses `System.Threading.RateLimiting` precisely for this class of control.[^rate-limiter]

The same patterns apply to .NET 10. A targeted .NET 11 addition is HTTP/2 startup concurrency control. The conditional is needed only when a project also targets .NET 10:

```csharp
var handler = new SocketsHttpHandler
{
    PooledConnectionLifetime = TimeSpan.FromMinutes(5),
    MaxConnectionsPerServer = 32,

#if NET11_0_OR_GREATER
    // Use only when the provider's known HTTP/2 limit justifies it.
    InitialHttp2MaxConcurrentStreams = 20
#endif
};
```

`InitialHttp2MaxConcurrentStreams` controls the period before the peer's SETTINGS frame establishes its actual stream limit; it should not be used as a generic application throttle.[^net11-libraries]

If an API accepts compressed request bodies, .NET 11 can wrap outgoing content directly:

```csharp
#if NET11_0_OR_GREATER
HttpContent json = JsonContent.Create(
    command,
    PublicApiJsonContext.Default.CreateWidget);

request.Content = new GZipCompressedContent(json);
#endif
```

That is only appropriate when the provider documents `Content-Encoding: gzip` request support; transparent **response** decompression and request-body compression are separate capabilities.[^net11-libraries]

Runtime Async is different: it should be treated as a deployment experiment, not a source-level migration.

```xml
<PropertyGroup>
  <TargetFramework>net11.0</TargetFramework>

  <!-- Preview feature as of December 12, 2026.
       Enable only after compatibility/performance validation. -->
  <Features>runtime-async=on</Features>
</PropertyGroup>
```

Microsoft says Runtime Async aims for behavioral compatibility with ordinary C# `async`/`await`; therefore application teams should benchmark and test it without rewriting business code to "take advantage" of it.[^runtime-async]

## Legacy-to-modern migration guidance

The most useful distinction is not "old versus new" but **obsolete/harmful**, **superseded**, **context-dependent**, and **still valid**.

| Earlier guidance or common pattern | 2026 assessment | Modern position and rationale |
|---|---|---|
| `using var client = new HttpClient()` for every API call | **Obsolete/harmful for sustained workloads** | Reuse a long-lived client/handler or use `IHttpClientFactory`; connection pools are tied to handlers and unnecessary recreation can cause connection overhead and port exhaustion.[^httpclient] |
| "A static `HttpClient` is always wrong because DNS changes." | **Outdated overstatement** | A long-lived client with `SocketsHttpHandler.PooledConnectionLifetime` is explicitly recommended by Microsoft and handles DNS refresh through connection recycling.[^httpclient] |
| "Always use `IHttpClientFactory`; static/shared clients are obsolete." | **Incorrect/context-dependent** | Microsoft supports both lifetime models. Factory is valuable for DI/configuration/resilience; shared clients remain simpler and valid for limited configurations.[^httpclient][^factory] |
| Long-lived static client with no connection-lifetime policy | **Potentially suboptimal** | It can retain connections across DNS changes. Add `PooledConnectionLifetime` when DNS/routing can change.[^httpclient] |
| Factory-created typed client stored in a singleton | **Suboptimal/risky** | Typed clients are intended to be short-lived; capture can frustrate handler/DNS lifecycle. Use the factory from the singleton or configure a deliberately long-lived handler strategy.[^default-handler][^factory] |
| Rely on factory handler DI scope for current ASP.NET request state | **Incorrect** | Handler scopes are separate and can outlive request scopes. Pass per-request data on `HttpRequestMessage` or use a scope-aware transient wrapper.[^factory][^httpclient-api] |
| `Microsoft.Extensions.Http.Polly`, `AddPolicyHandler`, `HttpPolicyExtensions.HandleTransientHttpError()` as the default new-code approach | **Superseded/deprecated** | Adopt `Microsoft.Extensions.Http.Resilience` / Polly v8 resilience pipelines. Legacy Polly v7-style APIs do not instantly stop working, but Microsoft's integration package is deprecated.[^resilience][^http-polly][^polly-migration] |
| Retry 3× on every failure and every HTTP method | **Unsafe** | Limit retries to transient conditions and replay-safe operations; standard resilience currently retries all methods unless unsafe methods are disabled.[^http-resilience][^polly-retry] |
| Fixed retry delays | **Suboptimal** | Prefer exponential backoff + jitter and honor `Retry-After` when the provider supplies it.[^retry-after][^transient] |
| Retry a failed `POST` because "it threw before we got a response" | **Unsafe without idempotency** | The server may already have committed the change. Require provider-supported idempotency/reconciliation semantics.[^polly-retry] |
| Use `Task.Run(() => httpClient.GetAsync(...))` | **Anti-pattern for I/O** | `HttpClient` is already asynchronous; ASP.NET Core specifically warns that `Task.Run` only adds ThreadPool scheduling for this scenario.[^aspnet-practices] |
| `.Result`, `.Wait()`, or sync wrapper over async HTTP | **Anti-pattern** | Blocks threads, can deadlock in context-sensitive environments, and harms throughput.[^fowler] |
| Return `ValueTask<T>` from every high-performance async API | **Incorrect** | `Task<T>` remains the default. Use `ValueTask<T>` where synchronous completion/allocation characteristics justify its complexity.[^valuetask][^runtime-async] |
| Put `ConfigureAwait(false)` on every application await | **Outdated blanket rule** | App-level code normally uses ordinary `await`; context-independent reusable libraries may still use `ConfigureAwait(false)`.[^configureawait] |
| Never use `ConfigureAwait(false)` because ASP.NET Core has no classic synchronization context | **Also too broad** | Library code can still benefit from explicitly avoiding consumer context dependency; the correct rule is architectural, not runtime-major-version based.[^configureawait] |
| Fire thousands of I/O operations and await `Task.WhenAll` | **Context-dependent; risky at scale** | Fine for a small bounded input. For large sets, impose explicit concurrency/rate admission.[^foreachasync][^rate-limiter] |
| Use `Parallel.ForEachAsync` default concurrency because it is "optimized for async" | **Suboptimal for external APIs** | Its default is not a provider quota. Set `MaxDegreeOfParallelism` explicitly from workload/provider constraints.[^foreachasync] |
| `HttpClient.Timeout` is sufficient even with `ResponseHeadersRead` | **Incorrect** | With `ResponseHeadersRead`, that timeout stops governing after headers are read; body processing needs cancellation/time budgeting.[^completion] |
| Always buffer JSON into a string before deserializing | **Context-dependent/suboptimal for large bodies** | Stream large responses and use async JSON deserialization; small payloads may not justify added lifecycle complexity.[^httpclient-api][^json-sourcegen] |
| Use `ResponseHeadersRead` for every request | **Not universally optimal** | It can reduce buffering/allocation but transfers body lifetime/timeout responsibility to the caller. Apply where payload size or streaming matters.[^completion][^gordon] |
| Mutate shared `DefaultRequestHeaders.Authorization` for each user/request | **Unsafe** | Default headers must not be modified while requests are outstanding. Set dynamic headers on `HttpRequestMessage`.[^default-headers] |
| Factory clients are ideal for cookie-based sessions | **Risky/context-dependent** | Pooled handlers share `CookieContainer`, and recycling can lose cookie state. Use explicit cookie ownership or disable automatic cookies.[^factory] |
| Manually add OpenTelemetry HTTP instrumentation because the runtime has no useful client telemetry | **Increasingly outdated** | Modern .NET exposes built-in HTTP metrics/tracing; instrumentation packages remain useful for enrichment/export scenarios, but baseline runtime observability is substantially stronger than older versions.[^metrics] |
| Log complete HTTP headers/body during production troubleshooting | **Unsafe as a default** | Preserve redaction and selectively classify/enrich fields; modern factory logging redacts header values by default.[^redact-headers][^metrics] |
| Validate a user-supplied URL once before calling `HttpClient` | **Insufficient for SSRF** | Redirects and DNS rebinding can change the effective destination; validate/control the actual connection target and each redirect.[^owasp-ssrf] |
| Rewrite async methods for .NET 11 Runtime Async | **Not recommended** | Runtime Async is designed to preserve async semantics and remains preview for app opt-in; benchmark the feature rather than contorting source.[^runtime-async] |

A practical migration program should therefore prioritize **behavioral risk before syntactic modernization**. First remove per-request `HttpClient` construction, sync-over-async, unsafe write retries, and unbounded fan-out. Next [migrate legacy Polly policies](#replacing-legacy-polly-policies) and establish cancellation/timeout boundaries. Then address DNS lifetime, request-local authentication, streaming large responses, redaction/telemetry, and SSRF. Only after those controls are stable should teams spend effort on .NET 11-specific transport tuning or Runtime Async experimentation. That sequencing follows the severity and operational impact of the documented behaviors rather than the novelty of the APIs.[^httpclient][^aspnet-practices][^resilience][^polly-retry]

## Deployment profiles, testing, and code-review controls

For **ASP.NET Core**, propagate `HttpContext.RequestAborted` or an application-derived linked token through every outbound operation. Do not use `Task.Run` to offload outbound HTTP. Keep typed clients within normal request/service lifetimes, and make request-specific identity explicit rather than storing it in pooled handlers. ASP.NET Core's current performance guidance continues to emphasize asynchronous call chains and avoiding blocking.[^aspnet-practices][^factory]

For **worker services**, cancellation starts with the `stoppingToken`. A singleton worker should normally obtain named clients from `IHttpClientFactory` as work is processed or use an intentionally long-lived `HttpClient`. Put queue/channel admission ahead of API calls so that provider slowdown produces bounded local backlog rather than exploding concurrent HTTP requests. The lifetime considerations are the same documented factory/client rules, but worker longevity makes accidental client capture more consequential.[^factory][^httpclient]

For **reusable libraries**, avoid imposing host-level policy where possible. Accept injected transport, expose cancellable async APIs, use `Task<T>` by default, and consider `ConfigureAwait(false)` internally. Do not silently add generic retries around state-changing operations because the library often lacks enough domain knowledge to establish idempotency. This aligns with Microsoft's async-library guidance and Polly's operation-safety guidance.[^configureawait][^polly-retry]

Testing should separate three layers. Unit tests can substitute `HttpMessageHandler` and assert request URI, method, headers, serialization, cancellation, and response mapping without mocking `HttpClient` itself. Integration tests should use a controllable HTTP server/proxy to exercise redirects, chunked/streamed bodies, truncated responses, slow headers, slow bodies, 429/`Retry-After`, 5xx, connection resets, DNS changes where feasible, and idempotency behavior. Load tests should then validate concurrency, connection counts, retry amplification, rate-limit waits, allocation pressure, tail latency, and provider quota behavior with the actual resilience pipeline enabled. Microsoft's System.Net metrics expose the connection/request signals needed to validate these behaviors.[^metrics][^http-resilience]

Performance tests should also distinguish framework microbenchmarks from integration SLOs. A lower allocation count in `SocketsHttpHandler` or a faster local TLS round trip is evidence that runtime overhead improved; an application's relevant benchmark should include realistic payloads, TLS/session reuse, serialization, resilience, provider latency distributions, authentication, logging, and its actual concurrency pattern. Microsoft's own .NET 11 performance article repeatedly cautions that workload results depend on scenario and publishing configuration.[^runtime-async][^perf11]

A code review for external API access should verify the following controls:

- **Lifetime and transport:** no per-operation handler-owning `HttpClient`; connection lifetime has an explicit rationale where DNS changes matter; `MaxConnectionsPerServer` and HTTP/2 settings are deliberate rather than arbitrary.[^httpclient][^httpclient-api]
- **Async:** no `.Result`, `.Wait()`, `Task.Run` around network I/O, or accidental `async void`; cancellation tokens propagate into network and body operations.[^aspnet-practices][^fowler]
- **DI:** typed clients are not captive dependencies in singletons; pooled handlers do not retain request-scoped identity/state.[^factory][^httpclient-api]
- **Authentication/state:** rotating credentials and correlation headers are request-local; cookies have an intentional container/session strategy; secrets are not logged.[^default-headers][^factory][^redact-headers]
- **Resilience:** `Microsoft.Extensions.Http.Resilience` is used for new code; exactly one layer retries each call; retries target transient failures; unsafe-method retries are disabled unless idempotency is proven; `Retry-After` and jitter are respected.[^resilience][^http-resilience][^retry-after]
- **Timeouts:** caller, total, attempt, connect, and streamed-body budgets form a coherent hierarchy; `ResponseHeadersRead` consumers do not assume `HttpClient.Timeout` governs body reads.[^completion][^http-resilience]
- **Resource ownership:** responses/streams are disposed correctly, especially when using `ResponseHeadersRead`; large bodies are not unnecessarily buffered.[^httpclient-api][^gordon]
- **Concurrency:** fan-out has an explicit maximum; application concurrency and provider request-rate quotas are treated as separate controls; retry traffic is included in capacity calculations.[^foreachasync][^rate-limiter]
- **Serialization:** streaming/source-generation decisions match payload size, AOT/trimming requirements, and profiling results rather than fashion.[^json-sourcegen][^json-stream]
- **Observability/security:** traces and metrics identify the logical provider operation without leaking credentials or sensitive payloads; dynamic URLs have SSRF controls including redirect and DNS-rebinding defenses.[^metrics][^owasp-ssrf]
- **Provider contract:** rate limits, pagination rules, maximum payloads, authentication-token lifetime, retryable statuses, idempotency guarantees, HTTP-version support, compression, and terms/cost implications are captured as configuration or integration documentation rather than embedded assumptions.

For public API providers specifically, the strongest architecture is usually one where **provider policy is first-class configuration**: concurrency ceiling, requests/period, retryable statuses, `Retry-After` behavior, timeout budget, pagination size, maximum response size, authentication refresh policy, idempotency support, and endpoint allowlist. That makes provider limits reviewable and testable and prevents generic infrastructure defaults from silently becoming business behavior.

## Evidence assessment and recommended position

This revision was checked on December 12, 2026. Release and support dates came from Microsoft's release metadata. Package versions and deprecation status came from the NuGet API. Resilience defaults, migration mappings, Runtime Async status, .NET 11 networking changes, and the quoted .NET 11 benchmark figures were compared with the linked pages. The original citation markers could not be resolved, so each was replaced with a relevant source; claims outside the areas listed here were not all independently re-verified. Code samples in this report are illustrative and were not compiled for this update. AsyncSpark's own implementation is compiled and tested.

The evidence is strongest where Microsoft documents stable runtime behavior and lifecycle policy. The December 8, 2026 support policy and download pages establish the current release state; Microsoft Learn's `HttpClient` and `IHttpClientFactory` guidance establishes the two supported lifetime models; Microsoft resilience documentation establishes the preferred Polly v8-based stack and its defaults; and current .NET 10/11 networking notes establish which features actually belong to each runtime. These sources should carry **high evidence weight** for production standards.[^support][^httpclient][^http-resilience][^net11-libraries]

The Polly maintainers' migration and retry documentation also deserves **high evidence weight** for resilience semantics because it documents the library's own execution model, including the duplicate-effect risk of replaying non-idempotent operations and the migration from v7 policies to v8 pipelines.[^polly-retry][^polly-migration]

Stephen Toub's .NET engineering articles on `ConfigureAwait`, `ValueTask`, Runtime Async, and runtime performance carry **high technical authority but scenario-sensitive benchmark weight**. They are particularly useful for preventing false modernization claims: neither Runtime Async nor newer runtime optimizations invalidate normal `Task`-based API design, ordinary `await`, or established library-level `ConfigureAwait(false)` reasoning.[^configureawait][^valuetask][^runtime-async]

David Fowler's async guidance and Steve Gordon's `ResponseHeadersRead` work are **credible independent/practitioner evidence**. Fowler's guidance reinforces Microsoft's server scalability rules; Gordon's benchmark is useful evidence that streaming can reduce allocations but should be classified as a local benchmark rather than a universal production-performance guarantee.[^fowler][^gordon]

OWASP's SSRF guidance should be treated as **high-strength security guidance** for systems that fetch user-influenced destinations. It is particularly important because many otherwise sound `HttpClient` examples discuss URI validation but omit redirects and DNS rebinding—the two mechanisms that can invalidate a simple preflight check.[^owasp-ssrf]

The resulting architecture position is therefore conservative: **upgrade to .NET 10 or 11 for support, runtime efficiency, diagnostics, and targeted networking improvements, but do not manufacture a new async programming model around the version number.** Keep the mature principles—connection reuse, asynchronous call chains, cancellation propagation, request-local mutable state, bounded concurrency, streaming where valuable—and modernize the parts for which the ecosystem has genuinely changed: Polly v8 resilience integration, safer method-aware retries, stronger telemetry/redaction, provider-aware throttling, AOT-conscious JSON, and, in .NET 11, carefully selected transport controls. Runtime Async should remain an opt-in validation exercise until Microsoft removes its preview designation.[^runtime-async][^resilience][^httpclient]

## Sources

[^support]: [.NET support policy](https://dotnet.microsoft.com/en-us/platform/support/policy/dotnet-core)
[^releases]: [.NET release metadata index](https://builds.dotnet.microsoft.com/dotnet/release-metadata/releases-index.json)
[^httpclient]: [HttpClient guidelines for .NET](https://learn.microsoft.com/en-us/dotnet/fundamentals/networking/http/httpclient-guidelines)
[^factory]: [IHttpClientFactory with .NET](https://learn.microsoft.com/en-us/dotnet/core/extensions/httpclient-factory)
[^resilience]: [Introduction to resilient app development](https://learn.microsoft.com/en-us/dotnet/core/resilience/)
[^http-polly]: [Microsoft.Extensions.Http.Polly, with deprecation notice in the readme](https://www.nuget.org/packages/Microsoft.Extensions.Http.Polly)
[^polly-migration]: [Polly: migration guide from v7 to v8](https://www.pollydocs.org/migration-v8.html)
[^http-resilience]: [Build resilient HTTP apps](https://learn.microsoft.com/en-us/dotnet/core/resilience/http-resilience)
[^polly-retry]: [Polly: retry resilience strategy](https://www.pollydocs.org/strategies/retry.html)
[^aspnet-practices]: [ASP.NET Core best practices](https://learn.microsoft.com/en-us/aspnet/core/fundamentals/best-practices)
[^fowler]: [ASP.NET Core async guidance, David Fowler](https://github.com/davidfowl/AspNetCoreDiagnosticScenarios/blob/master/AsyncGuidance.md)
[^valuetask]: [Understanding the whys, whats, and whens of ValueTask, Stephen Toub](https://devblogs.microsoft.com/dotnet/understanding-the-whys-whats-and-whens-of-valuetask/)
[^runtime-async]: [Runtime Async documentation](https://learn.microsoft.com/en-us/dotnet/csharp/asynchronous-programming/runtime-async)
[^announce11]: [Announcing .NET 11](https://devblogs.microsoft.com/dotnet/announcing-dotnet-11/)
[^retry-after]: [HttpRetryStrategyOptions.ShouldRetryAfterHeader](https://learn.microsoft.com/en-us/dotnet/api/microsoft.extensions.http.resilience.httpretrystrategyoptions.shouldretryafterheader)
[^completion]: [HttpCompletionOption, including timeout scope](https://learn.microsoft.com/en-us/dotnet/api/system.net.http.httpcompletionoption)
[^httpclient-api]: [HttpClient class remarks](https://learn.microsoft.com/en-us/dotnet/api/system.net.http.httpclient)
[^foreachasync]: [Parallel.ForEachAsync](https://learn.microsoft.com/en-us/dotnet/api/system.threading.tasks.parallel.foreachasync)
[^rate-limiter]: [Rate limit an HTTP handler in .NET](https://learn.microsoft.com/en-us/dotnet/core/extensions/http-ratelimiter)
[^json-sourcegen]: [System.Text.Json source generation](https://learn.microsoft.com/en-us/dotnet/standard/serialization/system-text-json/source-generation)
[^metrics]: [System.Net metrics](https://learn.microsoft.com/en-us/dotnet/core/diagnostics/built-in-metrics-system-net)
[^redact-headers]: [.NET 9 breaking change: factory logging redacts header values](https://learn.microsoft.com/en-us/dotnet/core/compatibility/networking/9.0/redact-headers)
[^owasp-ssrf]: [OWASP SSRF prevention cheat sheet](https://cheatsheetseries.owasp.org/cheatsheets/Server_Side_Request_Forgery_Prevention_Cheat_Sheet.html)
[^default-handler]: [.NET 9 breaking change: HttpClientFactory uses SocketsHttpHandler](https://learn.microsoft.com/en-us/dotnet/core/compatibility/networking/9.0/default-handler)
[^browser-streaming]: [.NET 10 breaking change: browser HTTP streaming](https://learn.microsoft.com/en-us/dotnet/core/compatibility/networking/10.0/default-http-streaming)
[^perf10]: [Performance improvements in .NET 10](https://devblogs.microsoft.com/dotnet/performance-improvements-in-net-10/)
[^http3-trim]: [.NET 10 breaking change: HTTP/3 and trimming](https://learn.microsoft.com/en-us/dotnet/core/compatibility/networking/10.0/http3-disabled-with-publishtrimmed)
[^net11-libraries]: [What's new in .NET libraries for .NET 11](https://learn.microsoft.com/en-us/dotnet/core/whats-new/dotnet-11/libraries)
[^perf11]: [Performance improvements in .NET 11](https://devblogs.microsoft.com/dotnet/performance-improvements-in-net-11/)
[^ext-release]: [dotnet/extensions v11.0.0 release notes](https://github.com/dotnet/extensions/releases/tag/v11.0.0)
[^net11-breaking]: [Breaking changes in .NET 11](https://learn.microsoft.com/en-us/dotnet/core/compatibility/11)
[^gordon]: [ResponseHeadersRead benchmarks, Steve Gordon](https://www.stevejgordon.co.uk/using-httpcompletionoption-responseheadersread-to-improve-httpclient-performance-dotnet)
[^default-headers]: [HttpClient.DefaultRequestHeaders](https://learn.microsoft.com/en-us/dotnet/api/system.net.http.httpclient.defaultrequestheaders)
[^configureawait]: [ConfigureAwait FAQ, Stephen Toub](https://devblogs.microsoft.com/dotnet/configureawait-faq/)
[^transient]: [Azure Architecture Center: transient fault handling](https://learn.microsoft.com/en-us/azure/architecture/best-practices/transient-faults)
[^polly-hedging]: [Polly: hedging resilience strategy](https://www.pollydocs.org/strategies/hedging.html)
[^json-stream]: [JsonSerializer.DeserializeAsyncEnumerable](https://learn.microsoft.com/en-us/dotnet/api/system.text.json.jsonserializer.deserializeasyncenumerable)
[^rfc9110]: [RFC 9110: HTTP Semantics, sections 9.2 and 10.2.3](https://www.rfc-editor.org/rfc/rfc9110.html)
[^package]: [Microsoft.Extensions.Http.Resilience 11.1.0](https://www.nuget.org/packages/Microsoft.Extensions.Http.Resilience/11.1.0)
[^retry-storm]: [Azure Architecture Center: Retry Storm antipattern](https://learn.microsoft.com/en-us/azure/architecture/antipatterns/retry-storm/)
