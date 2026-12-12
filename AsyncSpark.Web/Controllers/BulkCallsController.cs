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
    private async Task<List<HttpGetCallResults>> CallEndpointMultipleTimes(string endpoint, int maxThreads,
        int iterationCount, CancellationToken cancellationToken)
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
            BulkCallTargets.TryGetUrl(BulkCallTargets.DefaultSite, out var url);
            var results = await CallEndpointMultipleTimes(url, maxThreads: 1, iterationCount: 10, cancellationToken);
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
    /// <summary>Shows the form for a new batch.</summary>
    public ActionResult Create() => CreateForm(BulkCallTargets.DefaultSite, 5, 10);

    /// <summary>Runs one batch against an approved site and shows that batch's results.</summary>
    /// <param name="maxThreads">Calls allowed in flight at once.</param>
    /// <param name="iterationCount">Total calls to make.</param>
    /// <param name="site">A site name from <see cref="BulkCallTargets.Sites"/>.</param>
    /// <param name="cancellationToken">Cancels the batch.</param>
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<ActionResult> Create(int maxThreads, int iterationCount, string? site, CancellationToken cancellationToken = default)
    {
        // The form's own limits are only hints. Anyone can post other values, so check them here.
        if (!BulkCallTargets.TryGetUrl(site, out var url))
        {
            ModelState.AddModelError(nameof(site), "Choose a site from the list.");
        }
        if (maxThreads is < 1 or > BulkCallTargets.MaxThreads)
        {
            ModelState.AddModelError(nameof(maxThreads), $"Concurrent calls must be between 1 and {BulkCallTargets.MaxThreads}.");
        }
        if (iterationCount is < 1 or > BulkCallTargets.MaxIterations)
        {
            ModelState.AddModelError(nameof(iterationCount), $"Total calls must be between 1 and {BulkCallTargets.MaxIterations}.");
        }
        if (!ModelState.IsValid)
        {
            var form = CreateForm(BulkCallTargets.DefaultSite, 5, 10);
            form.StatusCode = StatusCodes.Status400BadRequest;
            return form;
        }

        try
        {
            var results = await CallEndpointMultipleTimes(url, maxThreads, iterationCount, cancellationToken);
            // Render directly: redirecting to Index would discard these results and start another batch.
            return View(nameof(Index), results);
        }
        catch (OperationCanceledException)
        {
            return InterruptedBatch(cancellationToken);
        }
    }

    private ViewResult CreateForm(string site, int maxThreads, int iterationCount)
    {
        ViewBag.Site = site;
        ViewBag.MaxThreads = maxThreads;
        ViewBag.IterationCount = iterationCount;
        return View(nameof(Create));
    }
}
