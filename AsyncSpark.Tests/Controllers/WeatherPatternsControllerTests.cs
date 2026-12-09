using System.Diagnostics;
using AsyncSpark.Weather.Interfaces;
using AsyncSpark.Weather.Models;
using Microsoft.Extensions.Logging.Abstractions;

namespace AsyncSpark.Tests.Controllers;

[TestClass]
public class WeatherPatternsControllerTests
{
    private static WeatherPatternsController Create(IWeatherService weather) =>
        new(NullLogger<WeatherPatternsController>.Instance, weather, Mock.Of<IHttpClientFactory>());

    [TestMethod]
    [DataRow("slow")]
    [DataRow("timeout")]
    [DataRow("retry")]
    [DataRow("multiple")]
    public async Task CallerCancellation_StopsProviderWorkAndReturns499(string mode)
    {
        using var cts = new CancellationTokenSource();
        var started = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var stopped = false;
        var service = new Mock<IWeatherService>();
        service.Setup(x => x.GetCurrentWeatherAsync(It.IsAny<string>(), It.IsAny<CancellationToken>()))
            .Returns(async (string location, CancellationToken token) =>
            {
                Assert.IsTrue(token.CanBeCanceled);
                started.TrySetResult();
                try { await Task.Delay(Timeout.Infinite, token); }
                finally { stopped = true; }
                return new CurrentWeather { Success = true };
            });
        var controller = Create(service.Object);
        var operation = mode switch
        {
            "slow" => controller.GetWeatherSlow(cancellationToken: cts.Token),
            "timeout" => controller.GetWeatherWithTimeout(cancellationToken: cts.Token),
            "retry" => controller.GetWeatherWithRetry(cancellationToken: cts.Token),
            _ => controller.GetMultipleCitiesWeather("Dallas", cts.Token)
        };
        await started.Task.WaitAsync(TimeSpan.FromSeconds(2));
        cts.Cancel();
        var result = await operation.WaitAsync(TimeSpan.FromSeconds(2));
        Assert.AreEqual(499, ((ObjectResult)result).StatusCode);
        Assert.IsTrue(stopped, "The provider operation must finish cancellation before the endpoint returns.");
        service.Verify(x => x.GetCurrentWeatherAsync(It.IsAny<string>(), It.IsAny<CancellationToken>()), Times.Once);
    }

    [TestMethod]
    public async Task Deadline_CancelsActiveProviderAndReturns408()
    {
        var stopped = false;
        var service = new Mock<IWeatherService>();
        service.Setup(x => x.GetCurrentWeatherAsync(It.IsAny<string>(), It.IsAny<CancellationToken>()))
            .Returns(async (string location, CancellationToken token) =>
            {
                try { await Task.Delay(Timeout.Infinite, token); }
                finally { stopped = true; }
                return new CurrentWeather { Success = true };
            });
        var watch = Stopwatch.StartNew();
        var result = await Create(service.Object).GetWeatherWithTimeout(timeoutSeconds: 1).WaitAsync(TimeSpan.FromSeconds(4));
        Assert.AreEqual(408, ((ObjectResult)result).StatusCode);
        Assert.IsTrue(stopped);
        Assert.IsTrue(watch.Elapsed < TimeSpan.FromSeconds(4));
    }

    [TestMethod]
    public async Task RetryBackoff_IsCancelledWithoutAnotherProviderCall()
    {
        using var cts = new CancellationTokenSource();
        var failed = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var service = new Mock<IWeatherService>();
        service.Setup(x => x.GetCurrentWeatherAsync(It.IsAny<string>(), It.IsAny<CancellationToken>()))
            .Returns((string location, CancellationToken token) =>
            {
                failed.TrySetResult();
                return Task.FromException<CurrentWeather>(new HttpRequestException("Transient failure"));
            });
        var operation = Create(service.Object).GetWeatherWithRetry(cancellationToken: cts.Token);
        await failed.Task.WaitAsync(TimeSpan.FromSeconds(2));
        cts.Cancel();
        var result = await operation.WaitAsync(TimeSpan.FromSeconds(2));
        Assert.AreEqual(499, ((ObjectResult)result).StatusCode);
        service.Verify(x => x.GetCurrentWeatherAsync(It.IsAny<string>(), It.IsAny<CancellationToken>()), Times.Once);
    }

    [TestMethod]
    public async Task ProviderExceptions_Return500AcrossWeatherPatterns()
    {
        var service = new Mock<IWeatherService>();
        service.Setup(x => x.GetCurrentWeatherAsync(It.IsAny<string>(), It.IsAny<CancellationToken>()))
            .ThrowsAsync(new HttpRequestException("Provider unavailable"));
        var controller = Create(service.Object);
        var results = new[]
        {
            await controller.GetWeatherSlow(),
            await controller.GetWeatherWithTimeout(),
            await controller.GetWeatherWithRetry(maxRetries: 0),
            await controller.GetMultipleCitiesWeather("Dallas")
        };
        foreach (var result in results)
            Assert.AreEqual(500, ((ObjectResult)result).StatusCode);
    }
}
