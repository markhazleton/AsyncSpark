using System.Net;
using AsyncSpark.Tests.Weather;
using AsyncSpark.Weather.Services;
using AsyncSpark.Web.Extensions;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Http;
using Microsoft.Extensions.Http.Resilience;
using Microsoft.Extensions.Logging.Abstractions;
using WebSpark.HttpClientUtility;
using WebSpark.HttpClientUtility.RequestResult;
using Registration = WebSpark.HttpClientUtility.ServiceCollectionExtensions;

namespace AsyncSpark.Tests.Resilience;

/// <summary>Exercises the pipelines the application registers, with an offline network.</summary>
[TestClass]
public class RegisteredPipelineTests
{
    private static ServiceProvider CreateProvider(ScriptedHandler network, TimeSpan? retryDelay = null,
        Action<HttpStandardResilienceOptions> configure = null)
    {
        var services = new ServiceCollection();
        services.AddLogging();
        services.AddHttpClientUtility(options => options.EnableTelemetry = true, client => client.AddProviderResilience());
        services.ConfigureAll<HttpStandardResilienceOptions>(options =>
        {
            options.Retry.Delay = retryDelay ?? TimeSpan.FromMilliseconds(1);
            configure?.Invoke(options);
        });
        UseNetwork(services, network);
        return services.BuildServiceProvider();
    }

    private static void UseNetwork(IServiceCollection services, ScriptedHandler network) =>
        services.ConfigureAll<HttpClientFactoryOptions>(options =>
            options.HttpMessageHandlerBuilderActions.Add(builder => builder.PrimaryHandler = network));

    private static HttpClient CreateClient(ServiceProvider provider) =>
        provider.GetRequiredService<IHttpClientFactory>().CreateClient(Registration.HttpClientName);

    [TestMethod]
    public async Task WeatherClient_RecoversFromTransientProviderFailure()
    {
        using var network = new ScriptedHandler(call => call == 1
            ? (HttpStatusCode.ServiceUnavailable, "")
            : (HttpStatusCode.OK, WeatherServiceTests.CurrentJson));
        using var provider = CreateProvider(network);
        using var scope = provider.CreateScope();
        var weather = new OpenWeatherMapWeatherService("offline-key",
            scope.ServiceProvider.GetRequiredService<IHttpRequestResultService>(),
            NullLogger<OpenWeatherMapWeatherService>.Instance);

        var result = await weather.GetCurrentWeatherAsync("Dallas");

        Assert.IsTrue(result.Success, result.ErrorMessage);
        Assert.AreEqual(2, network.Calls);
    }

    [TestMethod]
    [DataRow("GET", 503, 4, DisplayName = "Transient read: original call plus three retries")]
    [DataRow("GET", 429, 4, DisplayName = "Throttled read is retried")]
    [DataRow("GET", 401, 1, DisplayName = "Permanent failure is not retried")]
    [DataRow("POST", 503, 1, DisplayName = "POST is never replayed")]
    [DataRow("PUT", 503, 1, DisplayName = "PUT is never replayed")]
    [DataRow("PATCH", 503, 1, DisplayName = "PATCH is never replayed")]
    [DataRow("DELETE", 503, 1, DisplayName = "DELETE is never replayed")]
    public async Task ProviderClient_RetriesOnlySafeTransientRequests(string method, int status, int expectedCalls)
    {
        using var network = new ScriptedHandler(_ => ((HttpStatusCode)status, ""));
        using var provider = CreateProvider(network);
        using var client = CreateClient(provider);
        using var request = new HttpRequestMessage(new HttpMethod(method), "https://provider.example/item");

        using var response = await client.SendAsync(request);

        Assert.AreEqual(status, (int)response.StatusCode);
        Assert.AreEqual(expectedCalls, network.Calls);
    }

    [TestMethod]
    public async Task ProviderClient_OpenCircuitDoesNotBlockAnotherHost()
    {
        using var network = new ScriptedHandler(_ => (HttpStatusCode.ServiceUnavailable, ""));
        using var provider = CreateProvider(network, configure: options => options.CircuitBreaker.MinimumThroughput = 2);
        using var client = CreateClient(provider);

        await Assert.ThrowsExactlyAsync<Polly.CircuitBreaker.BrokenCircuitException>(
            () => client.GetAsync("https://failing.example/"));
        var callsToFailingHost = network.Calls;
        using var other = await client.PostAsync("https://other.example/", null);

        Assert.AreEqual(HttpStatusCode.ServiceUnavailable, other.StatusCode);
        Assert.AreEqual(callsToFailingHost + 1, network.Calls, "The second host must still be reached.");
    }

    [TestMethod]
    public async Task ProviderClient_CancellationDuringBackoffPreventsAnotherAttempt()
    {
        using var network = new ScriptedHandler(_ => (HttpStatusCode.ServiceUnavailable, ""));
        using var provider = CreateProvider(network, retryDelay: TimeSpan.FromSeconds(20));
        using var client = CreateClient(provider);
        using var cts = new CancellationTokenSource();

        var operation = client.GetAsync("https://provider.example/", cts.Token);
        await network.FirstCall.WaitAsync(TimeSpan.FromSeconds(5));
        cts.Cancel();

        await Assert.ThrowsAsync<OperationCanceledException>(() => operation.WaitAsync(TimeSpan.FromSeconds(5)));
        Assert.AreEqual(1, network.Calls);
    }

    [TestMethod]
    [DataRow(1, 2, "Results: Success", DisplayName = "Recovers on the first retry")]
    [DataRow(int.MaxValue, 4, "Results: Failed", DisplayName = "Gives up after three retries")]
    public async Task DemoPage_ShowsEveryAttemptAndFinalOutcome(int failures, int expectedCalls, string expectedHeading)
    {
        const string success = """{"loopCount":1,"maxTimeMS":100,"message":"Task Complete","resultValue":"45"}""";
        const string timeout = """{"loopCount":1,"maxTimeMS":100,"message":"Time Out Occurred","resultValue":"-1"}""";
        using var network = new ScriptedHandler(
            call => call <= failures ? (HttpStatusCode.RequestTimeout, timeout) : (HttpStatusCode.OK, success),
            path => path.EndsWith("/api/remote/Results", StringComparison.Ordinal));
        using var factory = new WebApplicationFactory<Program>().WithWebHostBuilder(builder =>
        {
            builder.UseEnvironment("Development");
            builder.ConfigureServices(services => UseNetwork(services, network));
        });
        using var client = factory.CreateClient(new WebApplicationFactoryClientOptions { BaseAddress = new Uri("https://localhost") });

        var page = await client.GetStringAsync("/polly?loopCount=1&maxTimeMs=100");

        StringAssert.Contains(page, expectedHeading);
        StringAssert.Contains(page, $"Retry {expectedCalls - 1} after ");
        Assert.DoesNotContain($"Retry {expectedCalls} after ", page);
        Assert.AreEqual(expectedCalls, network.Calls);
    }

    private sealed class ScriptedHandler(Func<int, (HttpStatusCode Status, string Body)> respond,
        Func<string, bool> counts = null) : HttpMessageHandler
    {
        private readonly TaskCompletionSource _firstCall = new(TaskCreationOptions.RunContinuationsAsynchronously);
        private int _calls;

        public int Calls => Volatile.Read(ref _calls);
        public Task FirstCall => _firstCall.Task;

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            // Startup theme requests share this network but are not part of the scenario.
            var (status, body) = counts is null || counts(request.RequestUri.AbsolutePath)
                ? respond(Interlocked.Increment(ref _calls))
                : (HttpStatusCode.OK, """{"version":"5.3.8","themes":[]}""");
            _firstCall.TrySetResult();
            return Task.FromResult(new HttpResponseMessage(status)
            {
                Content = new StringContent(body, System.Text.Encoding.UTF8, "application/json")
            });
        }
    }
}
