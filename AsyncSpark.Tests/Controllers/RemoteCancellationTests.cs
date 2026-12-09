using AsyncSpark.Web.Models;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.Logging.Abstractions;

namespace AsyncSpark.Tests.Controllers;

[TestClass]
public class RemoteCancellationTests
{
    [TestMethod]
    public async Task Deadline_StopsActualWorkerBeforeReturning408()
    {
        var clock = new Support.ManualTimeProvider();
        using var cache = new MemoryCache(new MemoryCacheOptions());
        var controller = new RemoteController(NullLogger<RemoteController>.Instance, cache, new AsyncMockService(clock), clock)
        {
            ControllerContext = new ControllerContext { HttpContext = new DefaultHttpContext() }
        };
        var operation = controller.GetResults(new MockResults(50, 1000));
        await clock.WaitForDelayAsync(TimeSpan.FromMilliseconds(10));
        clock.Advance(TimeSpan.FromSeconds(1));
        var result = await operation.WaitAsync(TimeSpan.FromSeconds(5));
        Assert.AreEqual(408, ((ObjectResult)result).StatusCode);
        Assert.AreEqual(0, clock.ActiveTimers);
    }

    [TestMethod]
    public async Task CallerCancellation_TakesPrecedenceOverDeadline()
    {
        var clock = new Support.ManualTimeProvider();
        using var cts = new CancellationTokenSource();
        using var cache = new MemoryCache(new MemoryCacheOptions());
        var controller = new RemoteController(NullLogger<RemoteController>.Instance, cache, new AsyncMockService(clock), clock)
        {
            ControllerContext = new ControllerContext { HttpContext = new DefaultHttpContext { RequestAborted = cts.Token } }
        };
        var operation = controller.GetResults(new MockResults(50, 1000));
        await clock.WaitForDelayAsync(TimeSpan.FromMilliseconds(10));
        cts.Cancel();
        clock.Advance(TimeSpan.FromSeconds(1));
        Assert.AreEqual(499, ((ObjectResult)await operation.WaitAsync(TimeSpan.FromSeconds(5))).StatusCode);
        Assert.AreEqual(0, clock.ActiveTimers);
    }

    [TestMethod]
    public async Task RequestAborted_PreventsRemoteWorkAndReturnsCallerCancellation()
    {
        using var cts = new CancellationTokenSource();
        cts.Cancel();
        using var cache = new MemoryCache(new MemoryCacheOptions());
        var controller = new RemoteController(NullLogger<RemoteController>.Instance, cache)
        {
            ControllerContext = new ControllerContext
            {
                HttpContext = new DefaultHttpContext { RequestAborted = cts.Token }
            }
        };

        var result = await controller.GetResults(new MockResults(1, 1000));

        Assert.AreEqual(499, ((ObjectResult)result).StatusCode);
    }
}
