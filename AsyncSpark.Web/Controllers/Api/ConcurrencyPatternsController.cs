using System.ComponentModel.DataAnnotations;

namespace AsyncSpark.Web.Controllers.Api;

/// <summary>
/// API Controller demonstrating concurrency patterns and parallel execution
/// </summary>
[ApiController]
[Route("api/concurrency")]
[Tags("3. Concurrency & Parallelism: Concurrency")]
public class ConcurrencyPatternsController : ControllerBase
{
    /// <summary>Most operations, or concurrent operations, one request may ask for.</summary>
    public const int MaxOperations = 20;

    /// <summary>Most iterations per operation. Each one waits about 10 ms.</summary>
    public const int MaxIterations = 100;

    private readonly ILogger<ConcurrencyPatternsController> _logger;
    private readonly AsyncMockService _mockService;

    /// <summary>
    /// Initializes a new instance of the ConcurrencyPatternsController
    /// </summary>
    /// <param name="logger">Logger for diagnostic output</param>
    public ConcurrencyPatternsController(ILogger<ConcurrencyPatternsController> logger)
    {
        _logger = logger;
        _mockService = new AsyncMockService();
    }

    /// <summary>
    /// Sequential execution - operations run one after another (SLOW)
    /// </summary>
    /// <param name="operationCount">Number of operations to perform (1-20)</param>
    /// <param name="iterationsPerOperation">Iterations for each operation (1-100)</param>
    /// <param name="cancellationToken">Stops all remaining work when the caller disconnects</param>
    /// <returns>Results showing sequential execution time</returns>
    /// <remarks>
    /// **Pattern**: Sequential async (anti-pattern for independent operations)
    ///
    /// **What this shows**: Using `await` in a loop makes operations run sequentially.
    ///
    /// **Performance**: For 5 operations taking 1 second each = ~5 seconds total
    ///
    /// **When this is OK**: When operations MUST run in order (each depends on previous result)
    ///
    /// **When this is BAD**: When operations are independent (like fetching data for different users)
    ///
    /// **Compare with**: `/api/concurrency/parallel` to see the performance difference.
    ///
    /// **Try it**: Call with operationCount=5 and watch the elapsed time.
    /// </remarks>
    [HttpGet("sequential")]
    [ProducesResponseType(typeof(object), 200)]
    [ProducesResponseType(typeof(ValidationProblemDetails), 400)]
    [ProducesResponseType(499)]
    public async Task<IActionResult> Sequential(
        [FromQuery, Range(1, MaxOperations)] int operationCount = 5,
        [FromQuery, Range(1, MaxIterations)] int iterationsPerOperation = 50,
        CancellationToken cancellationToken = default)
    {
        _logger.LogInformation("Starting {Count} operations SEQUENTIALLY", operationCount);

        try
        {
            var stopwatch = Stopwatch.StartNew();
            var results = await RunSequentialAsync(operationCount, iterationsPerOperation, cancellationToken);
            stopwatch.Stop();

            return Ok(new
            {
                executionMode = "Sequential",
                totalOperations = operationCount,
                iterationsPerOperation,
                totalElapsedMilliseconds = stopwatch.ElapsedMilliseconds,
                averageMillisecondsPerOperation = stopwatch.ElapsedMilliseconds / operationCount,
                results,
                explanation = "Each operation waited for the previous one to complete. This is SLOW for independent operations."
            });
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            return ClientCancelled();
        }
    }

    /// <summary>
    /// Parallel execution using Task.WhenAll - operations run concurrently (FAST)
    /// </summary>
    /// <param name="operationCount">Number of operations to perform (1-20)</param>
    /// <param name="iterationsPerOperation">Iterations for each operation (1-100)</param>
    /// <param name="cancellationToken">Stops all remaining work when the caller disconnects</param>
    /// <returns>Results showing parallel execution time</returns>
    /// <remarks>
    /// **Pattern**: Task.WhenAll for parallel execution
    ///
    /// **What this shows**: How to run independent operations concurrently.
    ///
    /// **Performance**: For 5 operations taking 1 second each = ~1 second total (5x faster!)
    ///
    /// **Key technique**:
    /// 1. Create tasks WITHOUT awaiting them
    /// 2. Collect tasks in a list
    /// 3. Use `Task.WhenAll()` to await all at once
    ///
    /// **Real-world use cases**:
    /// - Fetching data for multiple users
    /// - Calling multiple microservices
    /// - Processing multiple files
    /// - Sending notifications to multiple recipients
    ///
    /// **Compare with**: `/api/concurrency/sequential` to see the speedup.
    /// </remarks>
    [HttpGet("parallel")]
    [ProducesResponseType(typeof(object), 200)]
    [ProducesResponseType(typeof(ValidationProblemDetails), 400)]
    [ProducesResponseType(499)]
    public async Task<IActionResult> Parallel(
        [FromQuery, Range(1, MaxOperations)] int operationCount = 5,
        [FromQuery, Range(1, MaxIterations)] int iterationsPerOperation = 50,
        CancellationToken cancellationToken = default)
    {
        _logger.LogInformation("Starting {Count} operations in PARALLEL", operationCount);

        try
        {
            var stopwatch = Stopwatch.StartNew();
            var results = await RunParallelAsync(operationCount, iterationsPerOperation, cancellationToken);
            stopwatch.Stop();

            _logger.LogInformation("All {Count} parallel operations completed in {ElapsedMs}ms", operationCount, stopwatch.ElapsedMilliseconds);

            return Ok(new
            {
                executionMode = "Parallel (Task.WhenAll)",
                totalOperations = operationCount,
                iterationsPerOperation,
                totalElapsedMilliseconds = stopwatch.ElapsedMilliseconds,
                speedupVsSequential = $"~{operationCount}x faster than sequential",
                results,
                explanation = "All operations ran concurrently. Total time ≈ slowest operation, not sum of all operations."
            });
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            return ClientCancelled();
        }
    }

    /// <summary>
    /// Throttled parallel execution using SemaphoreSlim - controlled concurrency
    /// </summary>
    /// <param name="operationCount">Number of operations to perform (1-20)</param>
    /// <param name="maxConcurrency">Maximum concurrent operations (1-20)</param>
    /// <param name="iterationsPerOperation">Iterations for each operation (1-100)</param>
    /// <param name="cancellationToken">Stops all remaining work when the caller disconnects</param>
    /// <returns>Results showing throttled execution</returns>
    /// <remarks>
    /// **Pattern**: SemaphoreSlim for throttling
    ///
    /// **What this shows**: How to limit concurrent operations to avoid overwhelming resources.
    ///
    /// **Why you need this**:
    /// - Database connection pools have limits (e.g., 100 connections)
    /// - External APIs have rate limits (e.g., 10 requests/second)
    /// - Don't want to exhaust memory/CPU with too many parallel operations
    ///
    /// **How it works**:
    /// - `SemaphoreSlim(maxConcurrency)` acts like a bouncer at a club
    /// - Only `maxConcurrency` operations run at once
    /// - When one finishes, the next one starts
    ///
    /// **Try it**:
    /// - Set operationCount=10, maxConcurrency=2
    /// - You'll see operations complete in waves of 2
    ///
    /// **Real-world example**: Preventing connection pool exhaustion when processing large batches.
    /// </remarks>
    [HttpGet("throttled")]
    [ProducesResponseType(typeof(object), 200)]
    [ProducesResponseType(typeof(ValidationProblemDetails), 400)]
    [ProducesResponseType(499)]
    public async Task<IActionResult> Throttled(
        [FromQuery, Range(1, MaxOperations)] int operationCount = 10,
        [FromQuery, Range(1, MaxOperations)] int maxConcurrency = 3,
        [FromQuery, Range(1, MaxIterations)] int iterationsPerOperation = 50,
        CancellationToken cancellationToken = default)
    {
        _logger.LogInformation(
            "Starting {TotalOps} operations with max {MaxConcurrency} concurrent",
            operationCount, maxConcurrency);

        try
        {
            var stopwatch = Stopwatch.StartNew();
            var results = await RunThrottledAsync(operationCount, maxConcurrency, iterationsPerOperation, cancellationToken);
            stopwatch.Stop();

            return Ok(new
            {
                executionMode = "Throttled (SemaphoreSlim)",
                totalOperations = operationCount,
                maxConcurrency,
                iterationsPerOperation,
                totalElapsedMilliseconds = stopwatch.ElapsedMilliseconds,
                results,
                explanation = $"Only {maxConcurrency} operations ran concurrently at any time. Prevents resource exhaustion."
            });
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            return ClientCancelled();
        }
    }

    /// <summary>
    /// Compare sequential vs parallel vs throttled execution side-by-side
    /// </summary>
    /// <param name="operationCount">Number of operations (1-20)</param>
    /// <param name="maxConcurrency">Max concurrent for throttled mode (1-20)</param>
    /// <param name="iterationsPerOperation">Iterations for each operation (1-100)</param>
    /// <param name="cancellationToken">Stops all remaining work when the caller disconnects</param>
    /// <returns>Comparison of all three approaches</returns>
    /// <remarks>
    /// **Pattern**: Performance comparison
    ///
    /// **What this shows**: Side-by-side comparison of three approaches to running multiple async operations.
    ///
    /// **Expected results** (for 5 operations @ 1s each):
    /// - Sequential: ~5 seconds (1+1+1+1+1)
    /// - Parallel: ~1 second (max of all)
    /// - Throttled (max=2): ~3 seconds (1+1+1 in waves)
    ///
    /// **Choosing the right approach**:
    /// - Sequential: Operations MUST run in order
    /// - Parallel: Operations are independent AND no resource limits
    /// - Throttled: Operations are independent BUT must respect resource limits
    ///
    /// **Try it**: Experiment with different values to see the tradeoffs.
    /// </remarks>
    [HttpGet("comparison")]
    [ProducesResponseType(typeof(object), 200)]
    [ProducesResponseType(typeof(ValidationProblemDetails), 400)]
    [ProducesResponseType(499)]
    public async Task<IActionResult> Comparison(
        [FromQuery, Range(1, MaxOperations)] int operationCount = 5,
        [FromQuery, Range(1, MaxOperations)] int maxConcurrency = 2,
        [FromQuery, Range(1, MaxIterations)] int iterationsPerOperation = 50,
        CancellationToken cancellationToken = default)
    {
        try
        {
            var totalStopwatch = Stopwatch.StartNew();

            var seqStopwatch = Stopwatch.StartNew();
            await RunSequentialAsync(operationCount, iterationsPerOperation, cancellationToken);
            seqStopwatch.Stop();

            var parStopwatch = Stopwatch.StartNew();
            await RunParallelAsync(operationCount, iterationsPerOperation, cancellationToken);
            parStopwatch.Stop();

            var thrStopwatch = Stopwatch.StartNew();
            await RunThrottledAsync(operationCount, maxConcurrency, iterationsPerOperation, cancellationToken);
            thrStopwatch.Stop();

            totalStopwatch.Stop();

            return Ok(new
            {
                parameters = new
                {
                    operationCount,
                    maxConcurrency,
                    iterationsPerOperation
                },
                results = new
                {
                    sequential = new
                    {
                        milliseconds = seqStopwatch.ElapsedMilliseconds,
                        description = "Each operation waited for previous to complete"
                    },
                    parallel = new
                    {
                        milliseconds = parStopwatch.ElapsedMilliseconds,
                        speedup = $"{seqStopwatch.ElapsedMilliseconds / (double)parStopwatch.ElapsedMilliseconds:F1}x",
                        description = "All operations ran concurrently"
                    },
                    throttled = new
                    {
                        milliseconds = thrStopwatch.ElapsedMilliseconds,
                        speedup = $"{seqStopwatch.ElapsedMilliseconds / (double)thrStopwatch.ElapsedMilliseconds:F1}x",
                        description = $"Max {maxConcurrency} operations ran concurrently"
                    }
                },
                totalElapsedMilliseconds = totalStopwatch.ElapsedMilliseconds,
                recommendation = operationCount <= maxConcurrency
                    ? "For this count, parallel and throttled have similar performance"
                    : $"Throttled is slower than parallel but safer for resource limits"
            });
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            return ClientCancelled();
        }
    }

    private async Task<List<OperationResult>> RunSequentialAsync(int count, int iterations, CancellationToken cancellationToken)
    {
        var results = new List<OperationResult>(count);
        for (var number = 1; number <= count; number++)
        {
            // The next operation does not start until this one finishes.
            results.Add(await RunOperationAsync(number, iterations, cancellationToken));
        }

        return results;
    }

    private Task<OperationResult[]> RunParallelAsync(int count, int iterations, CancellationToken cancellationToken)
    {
        // ToList starts every operation now. WhenAll then waits for all of them.
        var tasks = Enumerable.Range(1, count)
            .Select(number => RunOperationAsync(number, iterations, cancellationToken))
            .ToList();

        return Task.WhenAll(tasks);
    }

    private async Task<OperationResult[]> RunThrottledAsync(int count, int maxConcurrency, int iterations, CancellationToken cancellationToken)
    {
        using var semaphore = new SemaphoreSlim(maxConcurrency);

        async Task<OperationResult> RunWhenAdmittedAsync(int number)
        {
            // Pass the token here too, or queued work would keep waiting after the caller leaves.
            await semaphore.WaitAsync(cancellationToken);
            try
            {
                return await RunOperationAsync(number, iterations, cancellationToken);
            }
            finally
            {
                // Release even when the operation fails or is cancelled.
                semaphore.Release();
            }
        }

        // WhenAll finishes only after every task does, so the semaphore is never disposed while in use.
        return await Task.WhenAll(Enumerable.Range(1, count).Select(RunWhenAdmittedAsync).ToList());
    }

    private async Task<OperationResult> RunOperationAsync(int number, int iterations, CancellationToken cancellationToken)
    {
        var stopwatch = Stopwatch.StartNew();
        var result = await _mockService.LongRunningOperationWithCancellationTokenAsync(iterations, cancellationToken);
        stopwatch.Stop();

        _logger.LogInformation("Operation {Number} completed in {ElapsedMs}ms", number, stopwatch.ElapsedMilliseconds);
        return new OperationResult(number, result, stopwatch.ElapsedMilliseconds);
    }

    private ObjectResult ClientCancelled()
    {
        _logger.LogInformation("Concurrency demo cancelled by the caller");
        return StatusCode(499, new { error = "Request cancelled by client" });
    }

    private sealed record OperationResult(int OperationNumber, decimal Result, long ElapsedMilliseconds);
}
