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
    [DataRow("/api-test-spark/")]
    [DataRow("/api-test-spark/host-api")]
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
    public async Task ApiTester_ReadsTheOpenApiDocumentWithoutExposingRemoteFeatures()
    {
        var config = await _client.GetFromJsonAsync<JsonElement>("/api-test-spark/config");
        Assert.AreEqual("/openapi/v1.json", config.GetProperty("openApiUrl").GetString());
        Assert.IsFalse(config.GetProperty("enableDemoIntegrations").GetBoolean());
        Assert.AreEqual(0, config.GetProperty("remoteApiProfiles").GetArrayLength());
        Assert.AreEqual(0, config.GetProperty("defaultHeaders").EnumerateObject().Count());

        using var proxy = await _client.GetAsync("/api-test-spark/remote-call?profileId=any");
        Assert.AreEqual(HttpStatusCode.Forbidden, proxy.StatusCode);
    }

    [TestMethod]
    [DataRow("/scalar")]
    [DataRow("/scalar/v1")]
    public async Task PreviousApiDocumentationLinks_RedirectToTheTester(string path)
    {
        using var response = await _client.GetAsync(path);
        Assert.AreEqual(HttpStatusCode.MovedPermanently, response.StatusCode);
        Assert.AreEqual("/api-test-spark/host-api", response.Headers.Location.OriginalString);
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
    [DataRow("/api/weather/with-retry", 200)]
    [DataRow("/api/weather/with-retry?location=missing", 400)]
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
        var clock = new Support.ManualTimeProvider();
        using var timedFactory = _factory.WithWebHostBuilder(builder =>
            builder.ConfigureServices(services => services.AddSingleton<TimeProvider>(clock)));
        using var client = timedFactory.CreateClient(new WebApplicationFactoryClientOptions { BaseAddress = new Uri("https://localhost") });
        var pending = client.PostAsJsonAsync("/api/remote/Results", new { LoopCount = 50, MaxTimeMS = 1000 });
        await clock.WaitForDelayAsync(TimeSpan.FromMilliseconds(10));
        clock.Advance(TimeSpan.FromSeconds(1));
        using var timeout = await pending.WaitAsync(TimeSpan.FromSeconds(5));
        Assert.AreEqual(HttpStatusCode.RequestTimeout, timeout.StatusCode);
        Assert.IsTrue((await timeout.Content.ReadAsStringAsync()).Contains("Time Out Occurred"));
        Assert.AreEqual(0, clock.ActiveTimers, "The host must finish cancelling worker/deadline timers before responding.");
    }

    [TestMethod]
    [DataRow(false)]
    [DataRow(true)]
    public async Task BulkInterruption_StopsRealTransportAndDoesNotStartAnotherBatch(bool callerCancelled)
    {
        var clock = new Support.ManualTimeProvider();
        using var handler = new InterruptibleBulkHandler();
        using var bulkFactory = _factory.WithWebHostBuilder(builder => builder.ConfigureServices(services =>
        {
            services.AddSingleton<TimeProvider>(clock);
            services.ConfigureAll<HttpClientFactoryOptions>(options =>
                options.HttpMessageHandlerBuilderActions.Add(b => b.PrimaryHandler = handler));
        }));
        using var client = bulkFactory.CreateClient(new WebApplicationFactoryClientOptions
        {
            BaseAddress = new Uri("https://localhost"), AllowAutoRedirect = false
        });
        using var cts = new CancellationTokenSource();
        var operation = client.GetAsync("/BulkCalls", cts.Token);
        await handler.Started.Task.WaitAsync(TimeSpan.FromSeconds(5));

        if (callerCancelled)
        {
            cts.Cancel();
            await Assert.ThrowsAsync<OperationCanceledException>(async () => await operation);
            await handler.Stopped.Task.WaitAsync(TimeSpan.FromSeconds(5));
        }
        else
        {
            clock.Advance(TimeSpan.FromSeconds(2));
            using var response = await operation.WaitAsync(TimeSpan.FromSeconds(5));
            var body = await response.Content.ReadAsStringAsync();
            Assert.AreEqual(HttpStatusCode.RequestTimeout, response.StatusCode, body);
            StringAssert.Contains(body, "The batch timed out. No partial results are shown.");
            StringAssert.Contains(body, "role=\"alert\"");
            Assert.IsNull(response.Headers.Location, "A timeout must not redirect into a new batch.");
            Assert.IsTrue(handler.Stopped.Task.IsCompletedSuccessfully);
            Assert.AreEqual(0, clock.ActiveTimers);
        }

        Assert.AreEqual(2, handler.Calls, "The real GET/decorator chain must stop before admitting another call.");
    }

    private sealed class InterruptibleBulkHandler : HttpMessageHandler
    {
        private int _calls;
        public int Calls => Volatile.Read(ref _calls);
        public TaskCompletionSource Started { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);
        public TaskCompletionSource Stopped { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);

        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            if (request.RequestUri.Host == AsyncSpark.Web.Models.BulkCallTargets.DefaultSite && Interlocked.Increment(ref _calls) > 1)
            {
                Started.TrySetResult();
                try { await Task.Delay(Timeout.Infinite, cancellationToken); }
                finally { Stopped.TrySetResult(); }
            }

            return new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = new StringContent(request.RequestUri.Host.Contains("bootswatch")
                    ? """{"version":"5.3.8","themes":[]}""" : "{}", System.Text.Encoding.UTF8, "application/json")
            };
        }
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
