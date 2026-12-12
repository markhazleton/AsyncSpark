using Polly;
using Polly.Registry;

namespace AsyncSpark.Web.Controllers
{
    /// <summary>
    /// Demonstrates an explicit Polly v8 resilience pipeline around an HTTP request.
    /// </summary>
    public class PollyController : Controller
    {
        private readonly ILogger<PollyController> _logger;
        private readonly ResiliencePipeline<HttpResponseMessage> _pipeline;
        private readonly HttpClient _httpClient;
        private readonly string _remoteApiBaseUrl;

        /// <summary>
        /// Initializes a new instance of the <see cref="PollyController"/> class.
        /// </summary>
        /// <param name="logger">The logger instance for logging information.</param>
        /// <param name="clientFactory">The HTTP client factory for creating HTTP clients.</param>
        /// <param name="configuration">The application configuration.</param>
        /// <param name="pipelineProvider">Provides the shared pipeline registered at startup.</param>
        public PollyController(ILogger<PollyController> logger, IHttpClientFactory clientFactory,
            IConfiguration configuration, ResiliencePipelineProvider<string> pipelineProvider)
        {
            _logger = logger;
            _pipeline = pipelineProvider.GetPipeline<HttpResponseMessage>(ResilienceExtensions.DemoPipelineKey);
            _remoteApiBaseUrl = configuration["PollyDemo:RemoteApiBaseUrl"] ?? string.Empty;

            _httpClient = clientFactory.CreateClient();
            _httpClient.DefaultRequestHeaders.Accept.Add(new MediaTypeWithQualityHeaderValue("application/json"));
        }

        /// <summary>
        /// Posts to the remote simulation through the resilience pipeline and shows every attempt.
        /// </summary>
        /// <remarks>
        /// This POST is safe to retry only because the simulation changes nothing. Real writes need an
        /// idempotency guarantee from the provider before they are retried.
        /// </remarks>
        /// <param name="loopCount">The number of iterations to perform in the mock operation.</param>
        /// <param name="maxTimeMs">The maximum time allowed for the operation, in milliseconds.</param>
        /// <param name="cancellationToken">Stops attempts and backoff when the browser disconnects.</param>
        /// <returns>Returns the result of the operation.</returns>
        [HttpGet]
        public async Task<IActionResult> Index(int loopCount = 1, int maxTimeMs = 1000,
            CancellationToken cancellationToken = default)
        {
            var stopwatch = Stopwatch.StartNew();
            var mockResults = new MockResults { LoopCount = loopCount, MaxTimeMS = maxTimeMs };
            var isSuccess = false;
            var retryLog = new List<string>();

            // Use a configured loopback base URL to avoid routing through external proxies (e.g. Cloudflare).
            // In production this is "http://localhost"; in Development it falls back to the request's own host.
            var baseUrl = string.IsNullOrEmpty(_remoteApiBaseUrl)
                ? $"{Request.Scheme}://{Request.Host}{Request.PathBase}"
                : _remoteApiBaseUrl;
            var requestUrl = $"{baseUrl}/api/remote/Results";
            var json = JsonSerializer.Serialize(mockResults);
            var apiCallLog = new List<string> { $"<strong>POST</strong> <code>{Encode(requestUrl)}</code>" };

            // The pipeline is shared by all requests, so per-request state travels in the context.
            var context = ResilienceContextPool.Shared.Get(cancellationToken);
            context.Properties.Set(ResilienceExtensions.RetryLogKey, retryLog);

            try
            {
                using var response = await _pipeline.ExecuteAsync(async ctx =>
                {
                    apiCallLog.Add($"→ <code>{Encode(json)}</code>");

                    // Content is created inside the callback because each attempt needs a fresh request.
                    using var content = new StringContent(json, Encoding.UTF8, "application/json");
                    var attempt = await _httpClient.PostAsync(requestUrl, content, ctx.CancellationToken);
                    var body = await attempt.Content.ReadAsStringAsync(ctx.CancellationToken);

                    var statusClass = attempt.IsSuccessStatusCode ? "polly-log-success" : "polly-log-failure";
                    apiCallLog.Add($"← <span class='{statusClass}'><strong>{(int)attempt.StatusCode} {Encode(attempt.ReasonPhrase)}</strong></span> <code>{Encode(body[..Math.Min(body.Length, 500)])}</code>");
                    return attempt;
                }, context);

                mockResults = await response.Content.ReadFromJsonAsync<MockResults>(cancellationToken) ?? mockResults;

                if (response.IsSuccessStatusCode)
                {
                    // The remote API reports handled work failures as 200 with a "-1" result.
                    isSuccess = mockResults.ResultValue != "-1";
                }
                else
                {
                    mockResults.ResultValue = response.StatusCode.ToString();
                }
            }
            catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
            {
                return StatusCode(499);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "The Polly demo request failed after {RetryCount} retries", retryLog.Count);
                mockResults.Message = $"Error: {Encode(ex.Message)}";
            }
            finally
            {
                ResilienceContextPool.Shared.Return(context);
            }

            mockResults.RunTimeMS = stopwatch.ElapsedMilliseconds;

            if (retryLog.Count > 0)
            {
                mockResults.Message = $"{mockResults.Message}<hr/>{string.Join(";<br/>", retryLog)}";
            }

            ViewData["ApiCallLog"] = apiCallLog;
            ViewData["IsSuccess"] = isSuccess;

            return View("Index", mockResults);
        }

        private static string Encode(string? value) => WebUtility.HtmlEncode(value ?? string.Empty);
    }
}
