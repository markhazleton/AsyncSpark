namespace AsyncSpark.Web.Controllers.Api;

/// <summary>
/// Remote Server MOCK - Demonstrates timeout and cancellation patterns
/// </summary>
[ApiController]
[Route("api/remote")]
[Consumes("application/json")]
[Tags("4. Resilience & Timeouts: Remote")]
public class RemoteController : BaseApiController
{
    private readonly ILogger<RemoteController> _logger;
    private readonly IAsyncMockService _asyncMock;
    private readonly TimeProvider _timeProvider;

    /// <summary>Creates the remote simulation using the system clock.</summary>
    /// <param name="logger">Structured diagnostic logger.</param>
    /// <param name="memoryCache">Application status cache.</param>
    public RemoteController(ILogger<RemoteController> logger, IMemoryCache memoryCache)
        : this(logger, memoryCache, new AsyncMockService(), TimeProvider.System) { }

    /// <summary>Creates the remote simulation with injectable work and time.</summary>
    /// <param name="logger">Structured diagnostic logger.</param>
    /// <param name="memoryCache">Application status cache.</param>
    /// <param name="mockService">Simulation service.</param>
    /// <param name="timeProvider">Clock used for operation deadlines.</param>
    [Microsoft.Extensions.DependencyInjection.ActivatorUtilitiesConstructor]
    public RemoteController(ILogger<RemoteController> logger, IMemoryCache memoryCache,
        IAsyncMockService mockService, TimeProvider timeProvider)
        : base(memoryCache ?? throw new ArgumentNullException(nameof(memoryCache)))
    {
        _logger = logger ?? throw new ArgumentNullException(nameof(logger));
        _asyncMock = mockService ?? throw new ArgumentNullException(nameof(mockService));
        _timeProvider = timeProvider ?? throw new ArgumentNullException(nameof(timeProvider));
    }

    /// <summary>
    /// Asynchronously performs the long-running operation and returns the mock results.
    /// </summary>
    /// <param name="loopCount">The loop count.</param>
    /// <param name="cancellationToken">A cancellation token that can be used to cancel the operation.</param>
    /// <returns>The mock results.</returns>
    private async Task<MockResults> MockResultsAsync(int loopCount, CancellationToken cancellationToken)
    {
        var returnMock = new MockResults(loopCount, 0);

        try
        {
            // Running the long-running task with the cancellation token
            var result = await _asyncMock.LongRunningOperationWithCancellationTokenAsync(loopCount, cancellationToken)
                .ConfigureAwait(false);
            returnMock.Message = "Task Complete";
            returnMock.ResultValue = result.ToString();
        }
        catch (OperationCanceledException)
        {
            _logger.LogWarning("Task was canceled for LoopCount {LoopCount}", loopCount);
            throw; // Rethrow the exception to be caught at a higher level
        }
        catch (Exception ex)
        {
            returnMock.Message = $"Error: {ex.Message}";
            returnMock.ResultValue = "-1";
            _logger.LogError(ex, "Error occurred in MockResultsAsync");
        }
        return returnMock;
    }


    /// <summary>
    /// Mock long-running operation with timeout handling
    /// </summary>
    /// <param name="model">Request model with LoopCount and MaxTimeMS</param>
    /// <param name="cancellationToken">Cancellation token for the HTTP request.</param>
    /// <returns>Results or timeout response</returns>
    /// <remarks>
    /// **Pattern**: Timeout with CancellationTokenSource
    ///
    /// **What this shows**: How to set operation-specific timeouts using `CancellationTokenSource(TimeSpan)`.
    ///
    /// **Key technique**: Pass `MaxTimeMS` to create a timeout-based cancellation token,
    /// then wire it through the async operation.
    ///
    /// **Returns**:
    /// - 200: Operation completed within timeout
    /// - 400: LoopCount is outside 0-1000, or MaxTimeMS is outside 1-5000
    /// - 408: Operation exceeded timeout (Request Timeout)
    /// - 500: Other errors
    ///
    /// **Try it**: Set MaxTimeMS lower than LoopCount to trigger timeout.
    /// </remarks>
    /// <response code="200">Request processed successfully.</response>
    /// <response code="408">Request Timeout.</response>
    [ProducesResponseType(typeof(MockResults), 200)]
    [ProducesResponseType(typeof(ValidationProblemDetails), 400)]
    [ProducesResponseType(typeof(MockResults), 408)]
    [ProducesResponseType(typeof(MockResults), 499)]
    [Consumes("application/json")]
    [HttpPost]
    [Route("Results")]
    public async Task<IActionResult> GetResults([FromBody] MockResults model, CancellationToken cancellationToken = default)
    {
        _logger.LogWarning("[REMOTE-DIAG] ← {Method} {Path} | Content-Type: {CT} | LoopCount: {LC} | MaxTimeMS: {MT}",
            Request.Method, Request.Path, Request.ContentType, model.LoopCount, model.MaxTimeMS);

        using var timeoutCts = new CancellationTokenSource(TimeSpan.FromMilliseconds(model.MaxTimeMS), _timeProvider);
        var requestAborted = HttpContext?.RequestAborted ?? default;
        using var linkedCts = CancellationTokenSource.CreateLinkedTokenSource(
            cancellationToken, requestAborted, timeoutCts.Token);
        var watch = Stopwatch.StartNew();
        MockResults? result;
        try
        {
            // Pass the cancellation token to MockResultsAsync to allow it to respond to the cancellation
            linkedCts.Token.ThrowIfCancellationRequested();
            result = await MockResultsAsync(model.LoopCount, linkedCts.Token);
            linkedCts.Token.ThrowIfCancellationRequested();
            result.MaxTimeMS = model.MaxTimeMS;
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested || requestAborted.IsCancellationRequested)
        {
            watch.Stop();
            _logger.LogInformation("Remote request cancelled by caller after {ElapsedMs}ms", watch.ElapsedMilliseconds);
            return StatusCode(499, new MockResults(model.LoopCount, model.MaxTimeMS)
            {
                RunTimeMS = watch.ElapsedMilliseconds,
                Message = "Request cancelled by client",
                ResultValue = "-1"
            });
        }
        catch (OperationCanceledException)
        {
            watch.Stop();
            result = new MockResults(model.LoopCount, model.MaxTimeMS)
            {
                RunTimeMS = watch.ElapsedMilliseconds,
                Message = "Time Out Occurred",
                ResultValue = "-1"
            };

            _logger.LogWarning("GetResults: Request timeout for LoopCount {LoopCount} with MaxTimeMS {MaxTimeMS}", model.LoopCount, model.MaxTimeMS);
            return StatusCode((int)HttpStatusCode.RequestTimeout, result);
        }
        catch (Exception ex)
        {
            watch.Stop();
            result = new MockResults(model.LoopCount, model.MaxTimeMS)
            {
                RunTimeMS = watch.ElapsedMilliseconds,
                Message = $"Error: {ex.Message}",
                ResultValue = "-1"
            };

            _logger.LogError(ex, "GetResults: An error occurred for LoopCount {LoopCount} with MaxTimeMS {MaxTimeMS}", model.LoopCount, model.MaxTimeMS);
            return StatusCode((int)HttpStatusCode.InternalServerError, result);
        }

        watch.Stop();
        result.RunTimeMS = watch.ElapsedMilliseconds;

        _logger.LogInformation("GetResults: OK for LoopCount {LoopCount} with MaxTimeMS {MaxTimeMS}", model.LoopCount, model.MaxTimeMS);
        return Ok(result);
    }

}
