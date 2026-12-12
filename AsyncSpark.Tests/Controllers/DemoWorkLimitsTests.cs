using System.Net;
using System.Net.Http.Json;
using Microsoft.AspNetCore.Mvc.Testing;

namespace AsyncSpark.Tests.Controllers;

[TestClass]
public class DemoWorkLimitsTests
{
    private static WebApplicationFactory<Program> _factory;
    private static HttpClient _client;

    [ClassInitialize]
    public static void Start(TestContext _)
    {
        _factory = new WebApplicationFactory<Program>();
        _client = _factory.CreateClient(new WebApplicationFactoryClientOptions { BaseAddress = new Uri("https://localhost") });
    }

    [ClassCleanup]
    public static void Stop()
    {
        _client.Dispose();
        _factory.Dispose();
    }

    [TestMethod]
    [DataRow("sequential?operationCount=0")]
    [DataRow("sequential?operationCount=21")]
    [DataRow("sequential?iterationsPerOperation=101")]
    [DataRow("parallel?operationCount=2147483647")]
    [DataRow("parallel?iterationsPerOperation=0")]
    [DataRow("throttled?maxConcurrency=0")]
    [DataRow("throttled?maxConcurrency=-1")]
    [DataRow("throttled?operationCount=21")]
    [DataRow("comparison?maxConcurrency=21")]
    [DataRow("comparison?operationCount=-1")]
    public async Task Concurrency_RejectsWorkOutsideTheLimits(string query)
    {
        using var response = await _client.GetAsync("/api/concurrency/" + query);
        Assert.AreEqual(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [TestMethod]
    [DataRow("sequential?operationCount=1&iterationsPerOperation=1")]
    [DataRow("parallel?operationCount=20&iterationsPerOperation=1")]
    [DataRow("throttled?operationCount=20&maxConcurrency=20&iterationsPerOperation=1")]
    [DataRow("comparison?operationCount=1&maxConcurrency=1&iterationsPerOperation=1")]
    public async Task Concurrency_AcceptsWorkAtTheLimits(string query)
    {
        using var response = await _client.GetAsync("/api/concurrency/" + query);
        Assert.AreEqual(HttpStatusCode.OK, response.StatusCode);
    }

    [TestMethod]
    [DataRow(-1, 100)]
    [DataRow(1001, 100)]
    [DataRow(1, 0)]
    [DataRow(1, -5)]
    [DataRow(1, 5001)]
    public async Task Remote_RejectsWorkOutsideTheLimits(int loops, int maxTime)
    {
        using var response = await _client.PostAsJsonAsync("/api/remote/Results", new { LoopCount = loops, MaxTimeMS = maxTime });
        Assert.AreEqual(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [TestMethod]
    [DataRow("sequential")]
    [DataRow("parallel")]
    [DataRow("throttled")]
    [DataRow("comparison")]
    public async Task Concurrency_StopsWhenTheCallerCancels(string mode)
    {
        var controller = new ConcurrencyPatternsController(Mock.Of<ILogger<ConcurrencyPatternsController>>());
        using var cts = new CancellationTokenSource();
        // An uncancelled run would return 200, so the 499 below proves that the work stopped.
        var operation = mode switch
        {
            "sequential" => controller.Sequential(20, 100, cts.Token),
            "parallel" => controller.Parallel(20, 100, cts.Token),
            "throttled" => controller.Throttled(20, 1, 100, cts.Token),
            _ => controller.Comparison(20, 1, 100, cts.Token)
        };
        Assert.IsFalse(operation.IsCompleted);

        cts.Cancel();
        var result = (ObjectResult)await operation.WaitAsync(TimeSpan.FromSeconds(5));

        Assert.AreEqual(499, result.StatusCode);
    }
}
