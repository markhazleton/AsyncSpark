using AsyncSpark.HttpGetCall;

namespace AsyncSpark.Web.Controllers;

/// <summary>
/// Controller for handling bulk HTTP GET calls.
/// </summary>
public class BulkCallsController : BaseController
{
    private readonly IHttpGetCallService _getCallService;
    private readonly TimeProvider _timeProvider;

    /// <summary>Creates the bulk demonstration with the system clock.</summary>
    /// <param name="logger">Structured diagnostic logger.</param>
    /// <param name="getCallService">HTTP GET service.</param>
    /// <param name="httpClientFactory">Factory-managed transport.</param>
    public BulkCallsController(ILogger<BulkCallsController> logger, IHttpGetCallService getCallService,
        IHttpClientFactory httpClientFactory) : this(logger, getCallService, httpClientFactory, TimeProvider.System) { }

    /// <summary>Creates the bulk demonstration with an injectable deadline clock.</summary>
    /// <param name="logger">Structured diagnostic logger.</param>
    /// <param name="getCallService">HTTP GET service.</param>
    /// <param name="httpClientFactory">Factory-managed transport.</param>
    /// <param name="timeProvider">Clock used by the batch deadline.</param>
    [Microsoft.Extensions.DependencyInjection.ActivatorUtilitiesConstructor]
    public BulkCallsController(ILogger<BulkCallsController> logger, IHttpGetCallService getCallService,
        IHttpClientFactory httpClientFactory, TimeProvider timeProvider) : base(logger, httpClientFactory)
    {
        _getCallService = getCallService ?? throw new ArgumentNullException(nameof(getCallService));
        _timeProvider = timeProvider ?? throw new ArgumentNullException(nameof(timeProvider));
    }

    /// <summary>
    /// Calls the specified endpoint multiple times asynchronously.
    /// </summary>
    /// <param name="maxThreads">The maximum number of concurrent threads.</param>
    /// <param name="iterationCount">The number of iterations.</param>
    /// <param name="endpoint">The endpoint URL.</param>
    /// <param name="cancellationToken">Cancellation token for the complete batch.</param>
    /// <returns>A list of HTTP GET call results.</returns>
    private async Task<List<HttpGetCallResults>> CallEndpointMultipleTimes(int maxThreads = 1, int iterationCount = 10,
        string endpoint = "https://async.makeboldspark.com/status", CancellationToken cancellationToken = default)
    {
        using var semaphore = new SemaphoreSlim(maxThreads);
        using var timeoutCts = new CancellationTokenSource(TimeSpan.FromSeconds(2), _timeProvider);
        using var linkedCts = CancellationTokenSource.CreateLinkedTokenSource(
            cancellationToken, HttpContext?.RequestAborted ?? default, timeoutCts.Token);
        var token = linkedCts.Token;
        var tasks = new List<Task<HttpGetCallResults>>();
        HttpGetCallResults[] results;

        async Task<HttpGetCallResults> RunAsync(int iteration)
        {
            try
            {
                token.ThrowIfCancellationRequested();
                return await _getCallService.GetAsync<ApplicationStatus>(
                    new HttpGetCallResults(iteration, endpoint), token);
            }
            finally
            {
                semaphore.Release();
            }
        }

        try
        {
            for (var iteration = 1; iteration <= iterationCount; iteration++)
            {
                await semaphore.WaitAsync(token);
                tasks.Add(RunAsync(iteration));
            }
        }
        finally
        {
            // Admission may be cancelled while other calls still own permits. Drain them before disposing resources.
            results = await Task.WhenAll(tasks);
        }

        token.ThrowIfCancellationRequested();
        _logger.LogInformation("All calls complete");
        return results.ToList();
    }

    // GET: BulkCallsController
    /// <summary>
    /// Action method for the index page.
    /// </summary>
    /// <param name="cancellationToken">Stops waiting and in-flight work for the HTTP request.</param>
    /// <returns>The completed results, or an empty results view with status 408/499 for an interrupted batch.</returns>
    public async Task<ActionResult> Index(CancellationToken cancellationToken = default)
    {
        try
        {
            var results = await CallEndpointMultipleTimes(cancellationToken: cancellationToken);
            return View(results);
        }
        catch (OperationCanceledException)
        {
            return InterruptedBatch(cancellationToken);
        }
    }

    private ViewResult InterruptedBatch(CancellationToken cancellationToken)
    {
        var callerCancelled = cancellationToken.IsCancellationRequested ||
            HttpContext?.RequestAborted.IsCancellationRequested == true;
        var outcome = callerCancelled ? "cancelled" : "timed out";
        _logger.LogInformation("Bulk API batch {Outcome}", outcome);
        ViewData["BulkCallError"] = $"The batch {outcome}. No partial results are shown. Start a new test to try again.";
        // Render directly: redirecting to Index would start another batch after cancellation.
        var view = View(nameof(Index), Array.Empty<HttpGetCallResults>());
        view.StatusCode = callerCancelled ? StatusCodes.Status499ClientClosedRequest : StatusCodes.Status408RequestTimeout;
        return view;
    }

    // GET: BulkCallsController/Create
    /// <summary>
    /// Action method for creating a new bulk call test.
    /// </summary>
    /// <returns>The create view.</returns>
    public ActionResult Create()
    {
        ViewBag.MaxThreads = 5;
        ViewBag.IterationCount = 10;
        ViewBag.Endpoint = "https://async.makeboldspark.com/status";
        return View();
    }

    // POST: BulkCallsController/Create
    /// <summary>
    /// Action method for handling the form submission to create a new bulk call test.
    /// </summary>
    /// <param name="maxThreads">The maximum number of concurrent threads.</param>
    /// <param name="iterationCount">The number of iterations.</param>
    /// <param name="endpoint">The endpoint URL.</param>
    /// <param name="cancellationToken">Stops waiting and in-flight work for the HTTP request.</param>
    /// <returns>Redirects after success, or renders an interrupted batch without partial results using status 408/499.</returns>
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<ActionResult> Create(int maxThreads, int iterationCount, string endpoint, CancellationToken cancellationToken = default)
    {
        try
        {
            if (string.IsNullOrEmpty(endpoint))
            {
                endpoint = "https://async.makeboldspark.com/status";
            }

            var results = await CallEndpointMultipleTimes(maxThreads, iterationCount, endpoint, cancellationToken);
            TempData["BulkCallSuccess"] = $"Successfully completed {results.Count} API calls out of {iterationCount} requested";
            return RedirectToAction(nameof(Index));
        }
        catch (OperationCanceledException)
        {
            return InterruptedBatch(cancellationToken);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error performing bulk calls");
            TempData["BulkCallError"] = $"Error: {ex.Message}";
            return RedirectToAction(nameof(Index));
        }
    }
}
