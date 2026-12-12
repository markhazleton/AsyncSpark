---
id: asyncspark-api-learning-guide
type: authoritative-reference
title: AsyncSpark API Learning Guide
source_of_truth:
  - AsyncSpark.Web/Controllers/Api
  - AsyncSpark.Weather/Interfaces/IWeatherService.cs
  - AsyncSpark.Weather/Services/OpenWeatherMapWeatherService.cs
  - AsyncSpark.Tests
---

# AsyncSpark API Learning Guide

This guide helps you navigate the AsyncSpark API documentation to learn async/await patterns systematically.

## 📚 API Organization by Learning Concept

The API endpoints are organized into **tags** in ApiTestSpark that represent progressive async/await concepts. Work through them in order for the best learning experience.

### 1️⃣ Async Basics (`/api/weather/*`)

**Start here** to understand fundamental async patterns with real-world weather API calls.

| Endpoint | What It Teaches | Try This |
|----------|----------------|----------|
| `GET /api/weather/slow` | Basic async with request cancellation and no explicit operation deadline | Compare with the deadline endpoint |
| `GET /api/weather/with-timeout` | Async WITH timeout and cancellation | Set `timeoutSeconds=2`, then cancel request |
| `GET /api/weather/with-retry` | The shared HTTP client's standard resilience handler | Compare the endpoint code with `ResilienceExtensions.cs` |
| `GET /api/weather/multiple` | `Task.WhenAll` for concurrent operations | Request 5+ cities, note speed |

**Key Takeaways:**
- Always protect external calls with timeouts
- Wire cancellation tokens through the call chain
- Use `Task.WhenAll` for parallel independent operations
- The HTTP client owns retries, so endpoints do not add their own
- Retry reads by default; retry writes only when repeating them is known to be safe

Weather requests use HTTPS, with the city and API key encoded as separate query values.
`IWeatherService` accepts an optional `CancellationToken` for current conditions and forecasts.
Callers pass the HTTP request token or a linked deadline token through the adapter into
`IHttpRequestResultService`. The adapter propagates cancellation even if the request library
returns an error result after cancellation.

The timeout endpoint requires positive `timeoutSeconds` and returns 408 when its deadline expires,
or 499 when the caller cancels. Retry and multiple-city endpoints also distinguish caller
cancellation (499) from their operation deadline (408); retry delays observe the linked token.
The retry endpoint retries thrown non-cancellation exceptions, while provider failure results
are returned as 400. The slow endpoint has no explicit operation deadline, and still observes
request cancellation and the underlying HTTP client's timeout.

---

### 2️⃣ Cancellation Patterns (`/api/cancellation/*`)

Learn how to properly implement and handle cancellation in async operations.

| Endpoint | What It Teaches | Try This |
|----------|----------------|----------|
| `GET /api/cancellation/no-cancellation` | Anti-pattern: operation CAN'T be cancelled | Cancel request, check logs - keeps running |
| `GET /api/cancellation/with-token` | Proper cancellation token usage | Cancel request, see immediate stop |
| `GET /api/cancellation/with-timeout` | Combining timeout + HTTP cancellation | Trigger timeout vs user cancellation |
| `GET /api/cancellation/with-cleanup` | Resource cleanup despite cancellation | Verify cleanup executes in logs |

**Key Takeaways:**
- Accept `CancellationToken` parameters (ASP.NET auto-wires from HTTP)
- Use `CreateLinkedTokenSource()` to combine cancellation sources
- Distinguish timeout (408) from user cancellation (499)

The reusable mock service uses asynchronous, cancellable delays with an injectable clock.
Cancelling its token stops the current delay and prevents another iteration. The explicitly
non-cancellable example still ignores the request token, while its waits remain asynchronous.
Cleanup responses are constructed after cleanup completes, so their metadata reports the actual outcome.

The GET service and its telemetry decorator propagate cancellation, including during response-body
reads, and dispose the response before returning. The remote simulation links request cancellation
with its operation deadline: deadline expiry returns 408; caller cancellation takes precedence and
uses the existing 499 demonstration convention. A disconnected client may no longer receive that response.
- Always cleanup resources in `finally` blocks

---

### 3️⃣ Concurrency & Parallelism (`/api/concurrency/*`)

Understand the performance implications of sequential vs parallel execution.

| Endpoint | What It Teaches | Try This |
|----------|----------------|----------|
| `GET /api/concurrency/sequential` | Sequential async (anti-pattern for independent ops) | 5 operations = ~5x longer |
| `GET /api/concurrency/parallel` | `Task.WhenAll` parallel execution | 5 operations = ~1x time (5x faster!) |
| `GET /api/concurrency/throttled` | `SemaphoreSlim` for controlled concurrency | Set `maxConcurrency=2` for 10 ops |
| `GET /api/concurrency/comparison` | Side-by-side performance comparison | See all three approaches compared |

**Key Takeaways:**
- Sequential: `await` in loop = operations run one at a time
- Parallel: `Task.WhenAll` = operations run concurrently
- Throttled: `SemaphoreSlim` = controlled concurrency for resource limits
- Choose based on: Are operations independent? Are there resource limits?
- Bound the input: these endpoints accept 1-20 operations and 1-100 iterations, and return 400 otherwise
- Pass the cancellation token to the work and to `SemaphoreSlim.WaitAsync`, so a disconnect stops everything

The `/BulkCalls` demo calls only the sites listed in
[BulkCallTargets.cs](../../AsyncSpark.Web/Models/BulkCallTargets.cs). The form sends a site name, not a
URL; the server checks it and the call limits, and redirects are not followed. The demo passes request cancellation and its two-second batch deadline through
semaphore admission, HTTP calls, and response-body reads. It awaits all started calls before
disposing the semaphore and cancellation sources. An interrupted batch renders an empty results
view with a clear message: 408 for the deadline, or 499 for caller cancellation (which takes
precedence). Completed partial results are withheld, and cancellation never redirects to start
another batch. A disconnected client may not receive the response.

---

### 4️⃣ Resilience & Timeouts (`/api/remote/*`)

Real-world patterns for handling failures and timeouts in distributed systems.

| Endpoint | What It Teaches | Try This |
|----------|----------------|----------|
| `POST /api/remote/Results` | Timeout-based cancellation | Set `MaxTimeMS` < `LoopCount` processing time |

**Key Takeaways:**
- Use `CancellationTokenSource(TimeSpan)` for operation timeouts
- Return 408 (Request Timeout) for timeout scenarios
- Pass cancellation tokens through entire call chain

---

### 5️⃣ Monitoring & Health (`/status`)

Check application health and status.

| Endpoint | What It Teaches |
|----------|----------------|
| `GET /status` | Application status endpoint |
| `GET /health` | Health check endpoint |

---

## 🎯 Learning Paths

### Path 1: Complete Beginner
1. Start with `/api/weather/slow` to see basic async
2. Compare with `/api/weather/with-timeout` to learn protection
3. Try `/api/cancellation/with-token` to understand cancellation
4. Experiment with `/api/concurrency/comparison` for performance

### Path 2: Intermediate Developer
1. Study `/api/weather/with-retry` for Polly resilience
2. Understand `/api/cancellation/with-timeout` for linked tokens
3. Master `/api/concurrency/throttled` for resource management
4. Review `/api/remote/Results` for production patterns

### Path 3: Advanced Patterns
1. Examine source code of decorator pattern in the `IHttpGetCallService` registration in `Program.cs`
2. Study `AsyncMockService.cs:80-109` for `TaskCompletionSource` pattern
3. Analyze `BulkCallsController.cs:28-58` for `SemaphoreSlim` usage
4. Review both resilience approaches in `ResilienceExtensions.cs`

---

## 🧪 Testing Guide

### Running Tests

```bash
# Run all tests
dotnet test

# Run specific test category
dotnet test --filter Category=Cancellation
dotnet test --filter Category=Concurrency
dotnet test --filter Category=Resilience
```

### Key Test Files

| Test File | What It Demonstrates |
|-----------|---------------------|
| `CancellationPatternsControllerTests.cs` | Cancellation, timeouts, cleanup |
| `ConcurrencyPatternsControllerTests.cs` | Sequential vs parallel performance |
| `PollyResilienceTests.cs` | Individual Polly 8 strategies: retry, timeout, jitter |
| `RegisteredPipelineTests.cs` | The configured pipelines: attempt counts, safe writes, circuit isolation, cancellation |

### Simulating Failures

The tests in `PollyResilienceTests.cs` show how to:
- ✅ Simulate transient failures (fail 2x, then succeed)
- ✅ Test permanent failures (always fail)
- ✅ Verify retry exhaustion
- ✅ Test cancellation during retries
- ✅ Combine timeout + retry strategies
- ✅ Use jitter to prevent thundering herd

**Example: Testing Transient Failures**

```csharp
[TestMethod]
public async Task RetryStrategy_SucceedsAfterTransientFailures()
{
    var pipeline = new ResiliencePipelineBuilder()
        .AddRetry(new RetryStrategyOptions
        {
            ShouldHandle = new PredicateBuilder().Handle<HttpRequestException>(),
            MaxRetryAttempts = 3,
            BackoffType = DelayBackoffType.Exponential,
            Delay = TimeSpan.FromMilliseconds(100),
            UseJitter = true
        })
        .Build();

    var result = await pipeline.ExecuteAsync(
        async token => await TransientFailureService(token), CancellationToken.None);

    Assert.AreEqual("Success", result);
}
```

---

## 📖 Additional Resources

### Code References
- **Avoiding Deadlocks**: [AsyncMockService.cs:96](../../AsyncSpark/Services/AsyncMockService.cs#L96)
- **Cancellation Tokens**: [RemoteController.cs:58-78](../../AsyncSpark.Web/Controllers/Api/RemoteController.cs#L58-L78)
- **Task.WhenAll**: [BulkCallsController.cs:62](../../AsyncSpark.Web/Controllers/BulkCallsController.cs#L62)
- **HTTP Resilience**: [ResilienceExtensions.cs](../../AsyncSpark.Web/Extensions/ResilienceExtensions.cs)
- **Semaphore Throttling**: [BulkCallsController.cs:28-58](../../AsyncSpark.Web/Controllers/BulkCallsController.cs#L28-L58)
- **Decorator Pattern**: [Program.cs](../../AsyncSpark.Web/Program.cs)

### Articles
See the [main README](../../README.md#articles--resources) for curated articles on:
- Async/await best practices
- Cancellation tokens
- Polly resilience patterns
- Avoiding deadlocks
- Performance optimization

---

## 🚀 Quick Start

1. **Run the application:**
   ```bash
   dotnet run --project AsyncSpark.Web
   ```

2. **Open the API tester:**
   - Navigate to `https://localhost:5001/api-test-spark/host-api`
   - Browse endpoints organized by learning concept tags

3. **Try an endpoint:**
   - Click on `/api/weather/with-timeout`
   - Set `location=London` and `timeoutSeconds=5`
   - Click "Send" and observe the response

4. **Experiment:**
   - Try different timeout values
   - Cancel requests mid-flight
   - Compare sequential vs parallel performance
   - Trigger retries by simulating failures

5. **Read the code:**
   - Click the code reference links in endpoint descriptions
   - See the pattern implementation
   - Understand the tradeoffs

---

## ❓ Common Questions

### Q: When should I use Task.WhenAll vs sequential await?
**A:** Use `Task.WhenAll` when operations are **independent** and can run in parallel. Use sequential await when operations **depend on each other**.

### Q: How do I choose between parallel and throttled execution?
**A:** Use **throttled** when you have resource limits (connection pools, API rate limits). Use **parallel** when resources are unlimited.

### Q: Should I always use cancellation tokens?
**A:** Yes! At minimum, wire the HTTP cancellation token through. Add timeout tokens for operations that could hang.

### Q: When should I retry vs fail fast?
**A:** Retry **transient** failures (network blips, 503 errors). Fail fast on **permanent** failures (validation errors, 404s, 401s).

### Q: What's the difference between 408 and 499 status codes?
**A:**
- **408 Request Timeout**: Server-side timeout expired
- **499 Client Closed Request**: Client cancelled the request

---

## 📝 Next Steps

1. Work through the endpoints in order (1 → 5)
2. Read the code references for patterns you use
3. Run the tests to see patterns in action
4. Try the "Try This" suggestions for each endpoint
5. Apply the patterns in your own projects

**Remember:** The best way to learn async/await is to experiment, observe the behavior, and understand the tradeoffs.

Happy learning! 🎓
