namespace AsyncSpark.Web.Controllers
{
    /// <summary>
    /// Controller for demonstrating the use of Polly for handling retries in HTTP requests.
    /// </summary>
    public class PollyController : Controller
    {
        private readonly ILogger<PollyController> _logger;
        private readonly AsyncRetryPolicy<HttpResponseMessage> _httpIndexPolicy;
        private const string RetryCountKey = "retrycount";
        private readonly HttpClient _httpClient;
        private static readonly Stopwatch StopWatch = new();
        private static readonly Random Jitter = new();
        private readonly CancellationTokenSource Cts;
        private readonly string _remoteApiBaseUrl;

        /// <summary>
        /// Initializes a new instance of the <see cref="PollyController"/> class.
        /// </summary>
        /// <param name="logger">The logger instance for logging information.</param>
        /// <param name="clientFactory">The HTTP client factory for creating HTTP clients.</param>
        /// <param name="configuration">The application configuration.</param>
        public PollyController(ILogger<PollyController> logger, IHttpClientFactory clientFactory, IConfiguration configuration)
        {
            _logger = logger;
            Cts = new CancellationTokenSource();
            _remoteApiBaseUrl = configuration["PollyDemo:RemoteApiBaseUrl"] ?? string.Empty;

            // Initialize HttpClient and set default request headers
            _httpClient = clientFactory.CreateClient();
            _httpClient.DefaultRequestHeaders.Accept.Clear();
            _httpClient.DefaultRequestHeaders.Accept.Add(new MediaTypeWithQualityHeaderValue("application/json"));

            // Initialize Polly retry policy with exponential backoff and jitter
            _httpIndexPolicy = Policy.HandleResult<HttpResponseMessage>(r => !r.IsSuccessStatusCode)
                .WaitAndRetryAsync(
                    3,
                    retryAttempt => TimeSpan.FromSeconds(Math.Pow(1, retryAttempt) / 2)
                                    + TimeSpan.FromSeconds(Jitter.Next(0, 1)),
                    onRetry: async (response, timespan, retryCount, context) =>
                    {
                        context[RetryCountKey] = retryCount;
                        var message = "Request failed without response.";
                        if (response.Result != null)
                        {
                            var statusCode = await response.Result.Content.ReadAsStringAsync();
                            message = response.Result.StatusCode.ToString();
                        }
                        if (response.Exception != null)
                        {
                            message += $" Exception: {response.Exception.Message}";
                        }

                        if (context.TryGetValue("ResultsList", out var resultsList))
                        {
                            var results = resultsList as List<string>;
                            results?.Add($"Retry {retryCount}: {message}");
                        }

                        _logger.LogWarning("Request failed with status. Waiting {Timespan} before next retry. Retry attempt {RetryCount}", timespan, retryCount);
                        await Task.CompletedTask;
                    });
        }

        /// <summary>
        /// Handles the GET request to the home page. Executes an HTTP POST request with retry logic.
        /// </summary>
        /// <param name="loopCount">The number of iterations to perform in the mock operation.</param>
        /// <param name="maxTimeMs">The maximum time allowed for the operation, in milliseconds.</param>
        /// <returns>Returns the result of the operation.</returns>
        [HttpGet]
        public async Task<IActionResult> Index(int loopCount = 1, int maxTimeMs = 1000)
        {
            // Start timing the operation
            StopWatch.Reset();
            StopWatch.Start();

            var context = new Context { { RetryCountKey, 0 }, { "ResultsList", new List<string>() } };
            var mockResults = new MockResults { LoopCount = loopCount, MaxTimeMS = maxTimeMs };
            HttpResponseMessage response = new(HttpStatusCode.InternalServerError);
            var isSuccess = false;

            // Use a configured loopback base URL to avoid routing through external proxies (e.g. Cloudflare).
            // In production this is "http://localhost"; in Development it falls back to the request's own host.
            var baseUrl = string.IsNullOrEmpty(_remoteApiBaseUrl)
                ? $"{Request.Scheme}://{Request.Host}{Request.PathBase}"
                : _remoteApiBaseUrl;
            var requestUrl = $"{baseUrl}/api/remote/Results";
            var apiCallLog = new List<string>();
            apiCallLog.Add($"<strong>POST</strong> <code>{requestUrl}</code>");

            try
            {
                // Execute the HTTP request with retry logic
                response = await _httpIndexPolicy.ExecuteAsync(async ctx =>
                {
                    var json = JsonSerializer.Serialize(mockResults);
                    var content = new StringContent(json, Encoding.UTF8, "application/json");

                    _logger.LogWarning("[POLLY-DIAG] → POST {Url} | Content-Type: {CT} | Body: {Body}",
                        requestUrl, content.Headers.ContentType, json);

                    apiCallLog.Add($"→ <code>{System.Web.HttpUtility.HtmlEncode(json)}</code>");

                    var httpResponse = await _httpClient.PostAsync(requestUrl, content, Cts.Token);

                    var responseBody = await httpResponse.Content.ReadAsStringAsync();
                    _logger.LogWarning("[POLLY-DIAG] ← {Status} {Reason} | Response-CT: {CT} | Body: {Body}",
                        (int)httpResponse.StatusCode, httpResponse.ReasonPhrase,
                        httpResponse.Content.Headers.ContentType, responseBody);

                    var statusClass = httpResponse.IsSuccessStatusCode ? "polly-log-success" : "polly-log-failure";
                    apiCallLog.Add($"← <span class='{statusClass}'><strong>{(int)httpResponse.StatusCode} {System.Web.HttpUtility.HtmlEncode(httpResponse.ReasonPhrase)}</strong></span> <code>{System.Web.HttpUtility.HtmlEncode(responseBody[..Math.Min(responseBody.Length, 500)])}</code>");

                    // Re-wrap so downstream ReadFromJsonAsync still works
                    httpResponse.Content = new StringContent(responseBody,
                        Encoding.UTF8,
                        httpResponse.Content.Headers.ContentType?.MediaType ?? "application/json");

                    return httpResponse;
                }, context);

                if (response.IsSuccessStatusCode)
                {
                    mockResults = await response.Content.ReadFromJsonAsync<MockResults>() ?? mockResults;
                    // The remote API reports handled work failures as 200 with a "-1" result.
                    isSuccess = mockResults.ResultValue != "-1";
                }
                else
                {
                    // wrap in try/catch to handle exceptions when reading the response content
                    try
                    {
                        var responseData = await response.Content.ReadFromJsonAsync<MockResults>();
                        if (responseData != null)
                        {
                            mockResults = responseData;
                        }
                    }
                    catch (Exception ex)
                    {
                        _logger.LogError(ex, "An error occurred while reading the response content.");
                        mockResults.Message = $"Error: {ex.Message}";
                    }

                    mockResults.ResultValue = response.StatusCode.ToString();
                }
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "An error occurred while executing the HTTP request.");
                mockResults.Message = $"Error: {ex.Message}";
            }

            // Stop timing the operation
            StopWatch.Stop();
            mockResults.RunTimeMS = StopWatch.ElapsedMilliseconds;

            // Append Polly retry events to the message
            if (context.TryGetValue("ResultsList", out var resultsList) && resultsList is List<string> results && results.Count > 0)
            {
                mockResults.Message = (mockResults.Message ?? "") + (string.IsNullOrEmpty(mockResults.Message) ? "" : "<hr/>") + string.Join(";<br/>", results);
            }

            ViewData["ApiCallLog"] = apiCallLog;
            ViewData["IsSuccess"] = isSuccess;

            return View("Index", mockResults);
        }
    }
}
