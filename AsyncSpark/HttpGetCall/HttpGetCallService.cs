using Microsoft.Extensions.Logging;
using System.Text.Json;

namespace AsyncSpark.HttpGetCall;

/// <summary>
/// Core implementation of HTTP GET call service with JSON deserialization.
/// Uses IHttpClientFactory for efficient HTTP client management and ILogger for structured logging.
/// </summary>
public class HttpGetCallService : IHttpGetCallService
{
    /// <summary>Name of the HTTP client to configure for this service.</summary>
    public const string ClientName = "HttpGetCall";

    private readonly IHttpClientFactory _clientFactory;
    private readonly ILogger<HttpGetCallService> _logger;

    public HttpGetCallService(ILogger<HttpGetCallService> logger, IHttpClientFactory httpClientFactory)
    {
        ArgumentNullException.ThrowIfNull(logger);
        ArgumentNullException.ThrowIfNull(httpClientFactory);
        _clientFactory = httpClientFactory;
        _logger = logger;
    }
    public async Task<HttpGetCallResults> GetAsync<T>(HttpGetCallResults statusCall, CancellationToken ct)
    {
        try
        {
            ct.ThrowIfCancellationRequested();
            using var httpClient = _clientFactory.CreateClient(ClientName);
            using var response = await httpClient.GetAsync(statusCall.StatusPath, HttpCompletionOption.ResponseHeadersRead, ct).ConfigureAwait(false);
            statusCall.StatusCode = (int)response.StatusCode;
            if (!response.IsSuccessStatusCode)
            {
                _logger.LogWarning("GET {Url} returned {StatusCode}", statusCall.StatusPath, statusCall.StatusCode);
                return statusCall;
            }

            // A web page has no status payload to parse, so there is no reason to download it.
            if (response.Content.Headers.ContentType?.MediaType == "text/html")
            {
                return statusCall;
            }

            var StatusResults = await response.Content.ReadAsStringAsync(ct).ConfigureAwait(false);
            ct.ThrowIfCancellationRequested();
            try
            {
                statusCall.StatusResults = JsonSerializer.Deserialize<T>(StatusResults);
            }
            catch (Exception ex)
            {
                _logger.LogCritical("HttpGetCallService:GetAsync:DeserializeException: {ErrorMessage}", ex.Message);
                statusCall.StatusResults = JsonSerializer.Deserialize<dynamic>(StatusResults);
            }
            ct.ThrowIfCancellationRequested();
        }
        catch (OperationCanceledException)
        {
            _logger.LogInformation("HTTP GET operation cancelled");
            throw;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "GET {Url} failed", statusCall.StatusPath);
        }
        return statusCall;
    }
}
