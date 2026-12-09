using System.Net;
using System.Text.Json;
using AsyncSpark.Weather.Models;
using AsyncSpark.Weather.Services;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Http;
using WebSpark.HttpClientUtility;
using WebSpark.HttpClientUtility.RequestResult;

namespace AsyncSpark.Tests.Weather;

[TestClass]
public class WeatherServiceTests
{
    internal const string CurrentJson = """
        {"id":1,"name":"Dallas","coord":{"lat":32.8,"lon":-96.8},"dt":1700000000,
         "weather":[{"id":500,"main":"Rain","description":"light rain","icon":"10d"}],
         "visibility":16090,"clouds":{"all":40},"rain":{"1h":2},"main":{"temp":72,"pressure":1000,"humidity":60,"temp_min":70,"temp_max":75},
         "wind":{"speed":12,"deg":90},"sys":{"country":"US","sunrise":1699990000,"sunset":1700030000},"timezone":-21600}
        """;
    internal const string ForecastJson = """
        {"cod":"200","message":0,"list":[{"dt":1700000000,"main":{"temp":72,"temp_min":70,"temp_max":75,
         "pressure":1000,"sea_level":1001,"grnd_level":900,"humidity":60},
         "weather":[{"id":500,"main":"Rain","description":"light rain","icon":"10d"}],"clouds":{"all":40},
         "wind":{"speed":12,"deg":90},"dt_txt":"2023-11-14 22:13:20","rain":{"3h":25.4},"snow":{"3h":2.54}}],
         "city":{"id":1,"name":"Dallas","coord":{"lat":32.8,"lon":-96.8},"country":"US","timezone":-21600}}
        """;

    private static OpenWeatherMapWeatherService Create(Mock<IHttpRequestResultService> requests, string key = "secret&key") =>
        new(key, requests.Object, NullLogger<OpenWeatherMapWeatherService>.Instance);

    [TestMethod]
    public async Task CurrentWeather_UsesHttpsEscapedQueryTokenAndMapsProviderUnits()
    {
        using var cts = new CancellationTokenSource();
        var requests = new Mock<IHttpRequestResultService>(MockBehavior.Strict);
        requests.Setup(x => x.HttpSendRequestResultAsync(
            It.IsAny<HttpRequestResult<CurrentConditionsResponse>>(), It.IsAny<string>(), It.IsAny<string>(), It.IsAny<int>(), cts.Token))
            .ReturnsAsync((HttpRequestResult<CurrentConditionsResponse> request, string member, string file, int line, CancellationToken token) =>
            {
                Assert.AreEqual("https://api.openweathermap.org/data/2.5/weather?q=New%20York%26appid%3Dattack&units=imperial&appid=secret%26key", request.RequestPath);
                Assert.AreEqual(90, request.CacheDurationMinutes);
                request.StatusCode = HttpStatusCode.OK;
                request.ResponseResults = JsonSerializer.Deserialize<CurrentConditionsResponse>(CurrentJson);
                return request;
            });
        var weather = await Create(requests).GetCurrentWeatherAsync("New York&appid=attack", cts.Token);
        Assert.IsTrue(weather.Success);
        Assert.AreEqual("Dallas", weather.Location.Name);
        Assert.AreEqual(72, weather.CurrentConditions.Temperature);
        Assert.AreEqual(10, weather.CurrentConditions.Visibility, 0.001);
        Assert.AreEqual(29.5301, weather.CurrentConditions.Pressure, 0.0001);
        Assert.AreEqual(CompassDirection.EAST, weather.CurrentConditions.WindDirection);
        Assert.AreEqual(2, weather.CurrentConditions.RainfallOneHour);
        Assert.AreEqual(TimeSpan.FromHours(6), weather.ObservationTimeUtc - weather.ObservationTime);
        // Verify that the outward model remains serializable as an API contract.
        Assert.IsTrue(JsonSerializer.Serialize(weather).Contains("light rain"));
        requests.VerifyAll();
    }

    [TestMethod]
    public async Task Forecast_MapsThreeHourPrecipitationAndLocalTime()
    {
        var requests = new Mock<IHttpRequestResultService>();
        requests.Setup(x => x.HttpSendRequestResultAsync(It.IsAny<HttpRequestResult<ForecastResponse>>(),
            It.IsAny<string>(), It.IsAny<string>(), It.IsAny<int>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync((HttpRequestResult<ForecastResponse> request, string member, string file, int line, CancellationToken token) =>
            {
                Assert.IsTrue(request.RequestPath.StartsWith("https://api.openweathermap.org/data/2.5/forecast?q=S%C3%A3o%20Paulo&"));
                Assert.AreEqual(30, request.CacheDurationMinutes);
                request.StatusCode = HttpStatusCode.OK;
                request.ResponseResults = JsonSerializer.Deserialize<ForecastResponse>(ForecastJson);
                return request;
            });
        var forecast = await Create(requests).GetForecastAsync("São Paulo");
        Assert.IsTrue(forecast.Success);
        Assert.AreEqual("Dallas", forecast.Location.Name);
        Assert.AreEqual(1, forecast.Forecasts.Count);
        var point = forecast.Forecasts.Single();
        Assert.AreEqual(1, point.ExpectedRainfall, 0.0001);
        Assert.AreEqual(0.1, point.ExpectedSnowfall, 0.0001);
        Assert.AreEqual(CompassDirection.EAST, point.WindDirection);
        Assert.AreEqual(DateTimeOffset.FromUnixTimeSeconds(1700000000 - 21600).DateTime, point.ForecastTime);
        Assert.IsTrue(JsonSerializer.Serialize(forecast).Contains("light rain"));
    }

    [TestMethod]
    public async Task ProviderErrors_RedactCredentialsAndPreserveFailure()
    {
        var requests = new Mock<IHttpRequestResultService>();
        requests.Setup(x => x.HttpSendRequestResultAsync(It.IsAny<HttpRequestResult<CurrentConditionsResponse>>(),
            It.IsAny<string>(), It.IsAny<string>(), It.IsAny<int>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync((HttpRequestResult<CurrentConditionsResponse> request, string member, string file, int line, CancellationToken token) =>
            {
                request.StatusCode = HttpStatusCode.Unauthorized;
                request.ErrorList.Add("failed appid=secret%26key; secret&key");
                return request;
            });
        requests.Setup(x => x.HttpSendRequestResultAsync(It.IsAny<HttpRequestResult<ForecastResponse>>(),
            It.IsAny<string>(), It.IsAny<string>(), It.IsAny<int>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync((HttpRequestResult<ForecastResponse> request, string member, string file, int line, CancellationToken token) =>
            {
                request.StatusCode = HttpStatusCode.ServiceUnavailable;
                return request;
            });
        var weather = await Create(requests).GetCurrentWeatherAsync("Dallas");
        Assert.IsFalse(weather.Success);
        Assert.IsFalse(weather.ErrorMessage.Contains("secret"));
        Assert.IsTrue(weather.ErrorMessage.Contains("[redacted]"));
        var forecast = await Create(requests).GetForecastAsync("Dallas");
        Assert.IsFalse(forecast.Success);
        Assert.IsTrue(forecast.ErrorMessage.Contains("ServiceUnavailable"));
    }

    [TestMethod]
    public async Task Cancellation_ReachesActiveTransportAndPreventsNewRequests()
    {
        using var cts = new CancellationTokenSource();
        var started = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var stopped = false;
        var requests = new Mock<IHttpRequestResultService>(MockBehavior.Strict);
        requests.Setup(x => x.HttpSendRequestResultAsync(It.IsAny<HttpRequestResult<CurrentConditionsResponse>>(),
            It.IsAny<string>(), It.IsAny<string>(), It.IsAny<int>(), cts.Token))
            .Returns(async (HttpRequestResult<CurrentConditionsResponse> request, string member, string file, int line, CancellationToken token) =>
            {
                started.SetResult();
                try { await Task.Delay(Timeout.Infinite, token); }
                catch (OperationCanceledException) { stopped = true; }
                // A package may convert cancellation to a result. The adapter must still propagate it.
                return request;
            });
        var service = Create(requests);
        var operation = service.GetCurrentWeatherAsync("Dallas", cts.Token);
        await started.Task.WaitAsync(TimeSpan.FromSeconds(2));
        cts.Cancel();
        await Assert.ThrowsExactlyAsync<OperationCanceledException>(() => operation);
        Assert.IsTrue(stopped);
        await Assert.ThrowsExactlyAsync<OperationCanceledException>(() => service.GetForecastAsync("Dallas", cts.Token));
        requests.Verify(x => x.HttpSendRequestResultAsync(It.IsAny<HttpRequestResult<CurrentConditionsResponse>>(),
            It.IsAny<string>(), It.IsAny<string>(), It.IsAny<int>(), cts.Token), Times.Once);
    }

    [TestMethod]
    [DataRow(false)]
    [DataRow(true)]
    public async Task Cancellation_TraversesRealRequestPipelineToHttpHandler(bool forecast)
    {
        using var cts = new CancellationTokenSource();
        var started = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var stopped = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var services = new ServiceCollection();
        services.AddLogging();
        services.AddMemoryCache();
        services.AddHttpClientUtility(options =>
        {
            options.EnableCaching = true;
            options.EnableTelemetry = true;
            options.UseNewtonsoftJson = true;
        });
        services.ConfigureAll<HttpClientFactoryOptions>(options =>
            options.HttpMessageHandlerBuilderActions.Add(builder =>
                builder.PrimaryHandler = new CancellableHandler(started, stopped)));
        using var provider = services.BuildServiceProvider();
        var service = new OpenWeatherMapWeatherService("offline-key",
            provider.GetRequiredService<IHttpRequestResultService>(), NullLogger<OpenWeatherMapWeatherService>.Instance);
        Task operation = forecast ? service.GetForecastAsync("Dallas", cts.Token) : service.GetCurrentWeatherAsync("Dallas", cts.Token);
        await started.Task.WaitAsync(TimeSpan.FromSeconds(3));
        cts.Cancel();
        await stopped.Task.WaitAsync(TimeSpan.FromSeconds(3));
        await Assert.ThrowsAsync<OperationCanceledException>(() => operation.WaitAsync(TimeSpan.FromSeconds(3)));
    }

    private sealed class CancellableHandler(TaskCompletionSource started, TaskCompletionSource stopped) : HttpMessageHandler
    {
        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken token)
        {
            Assert.AreEqual("https", request.RequestUri.Scheme);
            Assert.AreEqual("api.openweathermap.org", request.RequestUri.Host);
            started.TrySetResult();
            try { await Task.Delay(Timeout.Infinite, token); }
            finally { stopped.TrySetResult(); }
            return new HttpResponseMessage(HttpStatusCode.OK);
        }
    }

    [TestMethod]
    public void CompassDirections_RespectCardinalBoundaryPrecedence()
    {
        Assert.AreEqual("N", CompassDirection.GetDirection(0).Abbreviation);
        Assert.AreEqual("N", CompassDirection.GetDirection(360).Abbreviation);
        Assert.AreEqual("N", CompassDirection.GetDirection(11.25).Abbreviation);
        Assert.AreEqual("NNE", CompassDirection.GetDirection(22.5).Abbreviation);
        Assert.AreEqual("North", CompassDirection.NORTH.Name);
        Assert.IsTrue(CompassDirection.NORTH.Equals(CompassDirection.GetDirection(359)));
        Assert.IsFalse(CompassDirection.NORTH.Equals("N"));
        Assert.AreEqual(CompassDirection.NORTH.GetHashCode(), CompassDirection.GetDirection(1).GetHashCode());
        Assert.ThrowsExactly<ArgumentException>(() => CompassDirection.GetDirection(-1));
        Assert.ThrowsExactly<ArgumentException>(() => CompassDirection.NORTH.IsBearingInRange(361));
        foreach (var direction in CompassDirection.COMPASS_POINTS)
        {
            Assert.AreEqual(direction, CompassDirection.GetDirection(direction.MiddleAzimuth));
            Assert.IsTrue(direction.IsBearingInRange(direction.MiddleAzimuth));
        }
    }
}
