namespace AsyncSpark.Tests.Resilience;

/// <summary>
/// Tests demonstrating Polly v8 resilience pipelines with simulated transient failures
/// </summary>
[TestClass]
public class PollyResilienceTests
{
    private int _callCount = 0;

    /// <summary>
    /// Simulates a service that fails the first 2 times, then succeeds
    /// </summary>
    private async Task<string> TransientFailureService(CancellationToken ct = default)
    {
        _callCount++;
        await Task.Delay(5, ct); // Simulate network call

        if (_callCount < 3)
        {
            throw new HttpRequestException($"Transient failure #{_callCount}");
        }

        return "Success";
    }

    /// <summary>
    /// Simulates a service that always fails
    /// </summary>
    private async Task<string> PermanentFailureService(CancellationToken ct = default)
    {
        await Task.Delay(5, ct);
        throw new HttpRequestException("Permanent failure - service is down");
    }

    [TestInitialize]
    public void Setup()
    {
        _callCount = 0;
    }

    /// <summary>
    /// Tests that a retry strategy succeeds after transient failures
    /// </summary>
    /// <remarks>
    /// **Pattern**: Polly retry with exponential backoff
    ///
    /// **What this shows**: How retries can overcome transient failures (network blips, temporary 500 errors)
    ///
    /// **Real-world scenario**: API temporarily returns 503, retrying succeeds
    /// </remarks>
    [TestMethod]
    public async Task RetryStrategy_SucceedsAfterTransientFailures()
    {
        // Arrange
        var pipeline = new ResiliencePipelineBuilder()
            .AddRetry(new RetryStrategyOptions
            {
                ShouldHandle = new PredicateBuilder().Handle<HttpRequestException>(),
                MaxRetryAttempts = 3,
                Delay = TimeSpan.FromMilliseconds(20),
                BackoffType = DelayBackoffType.Exponential
            })
            .Build();

        // Act
        var result = await pipeline.ExecuteAsync(async token => await TransientFailureService(token));

        // Assert
        Assert.AreEqual("Success", result);
        Assert.AreEqual(3, _callCount, "Should have tried 3 times (2 failures + 1 success)");
    }

    /// <summary>
    /// Tests that a retry strategy eventually gives up on permanent failures
    /// </summary>
    /// <remarks>
    /// **Pattern**: Retry exhaustion
    ///
    /// **What this shows**: Retries should eventually give up to avoid wasting resources
    ///
    /// **Real-world scenario**: Service is completely down, retrying won't help
    /// </remarks>
    [TestMethod]
    public async Task RetryStrategy_GivesUpOnPermanentFailure()
    {
        // Arrange
        var retries = 0;
        var pipeline = new ResiliencePipelineBuilder()
            .AddRetry(new RetryStrategyOptions
            {
                ShouldHandle = new PredicateBuilder().Handle<HttpRequestException>(),
                MaxRetryAttempts = 3,
                Delay = TimeSpan.FromMilliseconds(20),
                OnRetry = _ =>
                {
                    retries++;
                    return default;
                }
            })
            .Build();

        // Act & Assert
        await Assert.ThrowsExactlyAsync<HttpRequestException>(async () =>
            await pipeline.ExecuteAsync(async token => await PermanentFailureService(token)));
        Assert.AreEqual(3, retries, "Should have retried 3 times before giving up");
    }

    /// <summary>
    /// Tests retry with cancellation - operation should stop when cancelled
    /// </summary>
    /// <remarks>
    /// **Pattern**: Retry with cancellation
    ///
    /// **What this shows**: Even with retries, cancellation should immediately stop the operation
    ///
    /// **Important**: Always pass cancellation tokens through the pipeline
    /// </remarks>
    [TestMethod]
    public async Task RetryStrategy_RespectsCancellation()
    {
        // Arrange
        using var cts = new CancellationTokenSource();
        var attempts = 0;
        var pipeline = new ResiliencePipelineBuilder()
            .AddRetry(new RetryStrategyOptions
            {
                ShouldHandle = new PredicateBuilder().Handle<HttpRequestException>(),
                MaxRetryAttempts = 5,
                Delay = TimeSpan.FromMinutes(1),
                OnRetry = _ =>
                {
                    cts.Cancel(); // Cancel as the first backoff begins
                    return default;
                }
            })
            .Build();

        // Act & Assert
        await Assert.ThrowsAsync<OperationCanceledException>(async () =>
            await pipeline.ExecuteAsync(_ =>
            {
                attempts++;
                return ValueTask.FromException(new HttpRequestException("Simulated failure"));
            }, cts.Token));
        Assert.AreEqual(1, attempts, "Cancellation during backoff must prevent another attempt");
    }

    /// <summary>
    /// Tests a timeout strategy - operation should fail if it takes too long
    /// </summary>
    /// <remarks>
    /// **Pattern**: Polly timeout strategy
    ///
    /// **What this shows**: How to protect against slow operations with timeouts
    ///
    /// **Real-world scenario**: API is responding but very slowly, timeout prevents tying up resources
    /// </remarks>
    [TestMethod]
    public async Task TimeoutStrategy_FailsSlowOperations()
    {
        // Arrange
        var pipeline = new ResiliencePipelineBuilder()
            .AddTimeout(TimeSpan.FromMilliseconds(50))
            .Build();

        // Act & Assert - The callback must observe the pipeline's token for the timeout to stop it
        await Assert.ThrowsExactlyAsync<TimeoutRejectedException>(async () =>
            await pipeline.ExecuteAsync(async token => await Task.Delay(Timeout.Infinite, token)));
    }

    /// <summary>
    /// Tests combining retry and timeout strategies
    /// </summary>
    /// <remarks>
    /// **Pattern**: Resilience pipeline (replaces the v7 policy wrap)
    ///
    /// **What this shows**: How to combine retry and timeout for robust error handling
    ///
    /// **Real-world scenario**: Retry transient failures, but timeout each attempt
    /// </remarks>
    [TestMethod]
    public async Task Pipeline_RetryWithTimeout()
    {
        // Arrange - Strategies run in the order added, so the timeout applies to each attempt
        var attempts = 0;
        var pipeline = new ResiliencePipelineBuilder()
            .AddRetry(new RetryStrategyOptions
            {
                ShouldHandle = new PredicateBuilder().Handle<TimeoutRejectedException>(),
                MaxRetryAttempts = 2,
                Delay = TimeSpan.FromMilliseconds(10)
            })
            .AddTimeout(TimeSpan.FromMilliseconds(100))
            .Build();

        // Act - The first attempt hangs, the second completes
        var result = await pipeline.ExecuteAsync(async token =>
        {
            if (++attempts == 1)
            {
                await Task.Delay(Timeout.Infinite, token);
            }

            return "Success after retry";
        });

        // Assert
        Assert.AreEqual("Success after retry", result);
        Assert.AreEqual(2, attempts);
    }

    /// <summary>
    /// Tests jitter in retry delays to prevent thundering herd
    /// </summary>
    /// <remarks>
    /// **Pattern**: Retry with jitter
    ///
    /// **What this shows**: Adding randomness to retry delays prevents many clients from retrying simultaneously
    ///
    /// **Real-world scenario**: Service comes back online, want to avoid retry storm
    /// </remarks>
    [TestMethod]
    public async Task RetryStrategy_UsesJitterToAvoidThunderingHerd()
    {
        // Arrange - UseJitter replaces hand-written Random code
        var firstDelays = new List<TimeSpan>();
        var pipeline = new ResiliencePipelineBuilder()
            .AddRetry(new RetryStrategyOptions
            {
                ShouldHandle = new PredicateBuilder().Handle<HttpRequestException>(),
                MaxRetryAttempts = 1,
                Delay = TimeSpan.FromMilliseconds(10),
                BackoffType = DelayBackoffType.Exponential,
                UseJitter = true,
                OnRetry = args =>
                {
                    firstDelays.Add(args.RetryDelay);
                    return default;
                }
            })
            .Build();

        // Act - Simulate 10 clients that all fail at the same moment
        for (var client = 0; client < 10; client++)
        {
            await Assert.ThrowsExactlyAsync<HttpRequestException>(async () =>
                await pipeline.ExecuteAsync(_ => ValueTask.FromException(new HttpRequestException("Keep failing"))));
        }

        // Assert - Without jitter all 10 delays would be identical
        Assert.HasCount(10, firstDelays);
        Assert.IsGreaterThan(1, firstDelays.Distinct().Count());
    }

    /// <summary>
    /// Tests selective retry - only retry on specific exceptions
    /// </summary>
    /// <remarks>
    /// **Pattern**: Selective retry
    ///
    /// **What this shows**: Not all errors should be retried (e.g., don't retry validation errors)
    ///
    /// **Real-world scenario**: Retry 500 errors but not 400 errors
    /// </remarks>
    [TestMethod]
    public async Task RetryStrategy_OnlyRetriesSpecificExceptions()
    {
        // Arrange
        var attempts = 0;
        var pipeline = new ResiliencePipelineBuilder()
            .AddRetry(new RetryStrategyOptions
            {
                ShouldHandle = new PredicateBuilder().Handle<HttpRequestException>(),
                MaxRetryAttempts = 3,
                Delay = TimeSpan.FromMilliseconds(10)
            })
            .Build();

        // Act & Assert - ArgumentException is not transient
        await Assert.ThrowsExactlyAsync<ArgumentException>(async () =>
            await pipeline.ExecuteAsync(_ =>
            {
                attempts++;
                return ValueTask.FromException(new ArgumentException("Validation error - should not retry"));
            }));
        Assert.AreEqual(1, attempts, "Should not retry ArgumentException, only tried once");
    }
}
