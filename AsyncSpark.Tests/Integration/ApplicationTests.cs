using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using AsyncSpark.Weather.Interfaces;
using AsyncSpark.Weather.Models;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Http;
using Microsoft.Extensions.Logging;

namespace AsyncSpark.Tests.Integration;

[TestClass]
public class ApplicationTests
{
    private static WebApplicationFactory<Program> _factory;
    private static HttpClient _client;

    [ClassInitialize]
    public static void Start(TestContext context)
    {
        _factory = new WebApplicationFactory<Program>().WithWebHostBuilder(builder =>
        {
            builder.UseEnvironment("Development");
            builder.ConfigureAppConfiguration((_, config) => config.AddInMemoryCollection(
                new Dictionary<string, string> { ["OpenWeatherMapApiKey"] = "offline-test", ["Async:TestIds"] = "1,2,3" }));
            builder.ConfigureLogging(logging => logging.ClearProviders());
            builder.ConfigureServices(services =>
            {
                var weather = new Mock<IWeatherService>();
                weather.Setup(x => x.GetCurrentWeatherAsync(It.IsAny<string>(), It.IsAny<CancellationToken>()))
                    .ReturnsAsync((string location, CancellationToken token) =>
                    {
                        token.ThrowIfCancellationRequested();
                        return new CurrentWeather
                        {
                            Success = location != "missing", ErrorMessage = location == "missing" ? "Unknown location" : "",
                            Location = new CurrentWeather.LocationData { Name = location },
                            CurrentConditions = new CurrentWeather.WeatherData { Temperature = 72, WindDirection = CompassDirection.EAST }
                        };
                    });
                services.AddSingleton(weather.Object);
                // Every outbound client uses a local handler. Tests never contact provider services.
                services.ConfigureAll<HttpClientFactoryOptions>(options =>
                    options.HttpMessageHandlerBuilderActions.Add(b => b.PrimaryHandler = new OfflineHandler()));
            });
        });
        _client = _factory.CreateClient(new WebApplicationFactoryClientOptions
        {
            BaseAddress = new Uri("https://localhost"), AllowAutoRedirect = false
        });
    }

    [ClassCleanup]
    public static void Stop()
    {
        _client?.Dispose();
        _factory?.Dispose();
    }

    [TestMethod]
    public async Task Root_RedirectsToHome()
    {
        using var response = await _client.GetAsync("/");
        Assert.AreEqual(HttpStatusCode.Redirect, response.StatusCode);
        Assert.AreEqual("/Home/Index", response.Headers.Location.OriginalString);
    }

    [TestMethod]
    [DataRow("/Home/Index")]
    [DataRow("/Home/Learn")]
    [DataRow("/Home/ThemeDemo")]
    [DataRow("/Home/WebSpark")]
    [DataRow("/Home/Error")]
    [DataRow("/OpenWeather?location=Dallas")]
    [DataRow("/OpenWeather")]
    [DataRow("/BulkCalls")]
    [DataRow("/BulkCalls/Create")]
    [DataRow("/Polly?loopCount=1&maxTimeMs=100")]
    [DataRow("/scalar/v1")]
    public async Task Pages_RenderWithSecurityAndTraceHeaders(string path)
    {
        using var response = await _client.GetAsync(path);
        var body = await response.Content.ReadAsStringAsync();
        Assert.AreEqual(HttpStatusCode.OK, response.StatusCode, body);
        Assert.IsTrue(response.Content.Headers.ContentType.MediaType.Contains("html"));
        Assert.IsTrue(body.Length > 100);
        Assert.AreEqual("nosniff", response.Headers.GetValues("X-Content-Type-Options").Single());
        Assert.AreEqual("DENY", response.Headers.GetValues("X-Frame-Options").Single());
        Assert.IsTrue(Guid.TryParse(response.Headers.GetValues("X-Request-ID").Single(), out _));
    }

    [TestMethod]
    public async Task OpenApi_DescribesWeatherCancellationAndRemoteResponseContracts()
    {
        using var response = await _client.GetAsync("/openapi/v1.json");
        var body = await response.Content.ReadAsStringAsync();
        Assert.AreEqual(HttpStatusCode.OK, response.StatusCode, body);
        using var document = JsonDocument.Parse(body);
        Assert.AreEqual("AsyncSpark.Web API", document.RootElement.GetProperty("info").GetProperty("title").GetString());
        var paths = document.RootElement.GetProperty("paths");
        var timeout = paths.GetProperty("/api/weather/with-timeout").GetProperty("get");
        Assert.IsTrue(timeout.GetProperty("responses").TryGetProperty("499", out _));
        foreach (var path in new[] { "/api/weather/slow", "/api/weather/with-retry", "/api/weather/multiple" })
            Assert.IsTrue(paths.GetProperty(path).GetProperty("get").GetProperty("responses").TryGetProperty("499", out _));
        Assert.IsTrue(timeout.GetProperty("summary").GetString().Contains("cancellation"));
        Assert.IsTrue(paths.GetProperty("/api/remote/Results").GetProperty("post").GetProperty("responses").TryGetProperty("408", out _));
        Assert.IsTrue(document.RootElement.GetProperty("components").GetProperty("schemas").EnumerateObject().Any());
    }

    [TestMethod]
    public async Task Monitoring_ReturnsHealthStatusAndConfigurationDefaults()
    {
        using var health = await _client.GetAsync("/health");
        Assert.AreEqual(HttpStatusCode.OK, health.StatusCode);
        Assert.AreEqual("Healthy", await health.Content.ReadAsStringAsync());
        using var status = await _client.GetAsync("/status");
        Assert.AreEqual(HttpStatusCode.OK, status.StatusCode);
        using var statusDocument = JsonDocument.Parse(await status.Content.ReadAsStringAsync());
        Assert.AreEqual(JsonValueKind.Object, statusDocument.RootElement.ValueKind);
        var settings = await _client.GetFromJsonAsync<JsonElement>("/status/appsettings");
        Assert.AreEqual(3, settings.GetProperty("testIdList").GetArrayLength());
        Assert.AreEqual(0, settings.GetProperty("missingIntList").GetArrayLength());
        Assert.AreEqual(1, settings.GetProperty("badDefaultInt")[0].GetInt32());
    }

    [TestMethod]
    [DataRow("/api/weather/slow", 200)]
    [DataRow("/api/weather/slow?location=missing", 400)]
    [DataRow("/api/weather/with-timeout", 200)]
    [DataRow("/api/weather/with-timeout?location=missing", 400)]
    [DataRow("/api/weather/with-timeout?timeoutSeconds=0", 400)]
    [DataRow("/api/weather/with-retry?maxRetries=0", 200)]
    [DataRow("/api/weather/with-retry?location=missing&maxRetries=0", 400)]
    [DataRow("/api/weather/with-retry?maxRetries=-1", 400)]
    [DataRow("/api/weather/multiple?locations=Dallas,missing", 200)]
    [DataRow("/api/weather/multiple?locations=,,,", 400)]
    public async Task WeatherEndpoints_ReturnDocumentedSuccessAndValidation(string path, int expectedStatus)
    {
        using var response = await _client.GetAsync(path);
        var body = await response.Content.ReadAsStringAsync();
        Assert.AreEqual(expectedStatus, (int)response.StatusCode, body);
        using var parsed = JsonDocument.Parse(body);
        Assert.AreEqual(JsonValueKind.Object, parsed.RootElement.ValueKind);
        if (path.Contains("locations=Dallas"))
        {
            Assert.AreEqual(1, parsed.RootElement.GetProperty("summary").GetProperty("successful").GetInt32());
            Assert.AreEqual(1, parsed.RootElement.GetProperty("summary").GetProperty("failed").GetInt32());
        }
    }

    [TestMethod]
    public async Task RemoteOperation_ReturnsSuccessAndTimeout()
    {
        using var success = await _client.PostAsJsonAsync("/api/remote/Results", new { LoopCount = 1, MaxTimeMS = 1000 });
        Assert.AreEqual(HttpStatusCode.OK, success.StatusCode);
        var result = await success.Content.ReadFromJsonAsync<JsonElement>();
        Assert.AreEqual("Task Complete", result.GetProperty("message").GetString());
        using var timeout = await _client.PostAsJsonAsync("/api/remote/Results", new { LoopCount = 50, MaxTimeMS = 1 });
        Assert.AreEqual(HttpStatusCode.RequestTimeout, timeout.StatusCode);
        Assert.IsTrue((await timeout.Content.ReadAsStringAsync()).Contains("Time Out Occurred"));
    }

    private sealed class OfflineHandler : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            var body = request.RequestUri.Host.Contains("bootswatch")
                ? """{"version":"5.3.8","themes":[]}"""
                : """{"loopCount":1,"maxTimeMS":100,"message":"Task Complete","resultValue":"1"}""";
            return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = new StringContent(body, System.Text.Encoding.UTF8, "application/json")
            });
        }
    }
}
