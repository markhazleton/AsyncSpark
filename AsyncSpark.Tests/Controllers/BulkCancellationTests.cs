using AsyncSpark.HttpGetCall;
using AsyncSpark.Web.Controllers;
using AsyncSpark.Web.Models;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc.ViewFeatures;
using Microsoft.Extensions.Logging.Abstractions;

namespace AsyncSpark.Tests.Controllers;

[TestClass]
public class BulkCancellationTests
{
    [TestMethod]
    [DataRow("deadline", false, 408)]
    [DataRow("caller", false, 499)]
    [DataRow("request", false, 499)]
    [DataRow("both", false, 499)]
    [DataRow("deadline", true, 408)]
    [DataRow("caller", true, 499)]
    [DataRow("request", true, 499)]
    [DataRow("both", true, 499)]
    public async Task InterruptedBatch_ReportsOutcomeWithoutPartialResultsOrRestart(
        string interruption, bool submitForm, int expectedStatus)
    {
        var clock = new Support.ManualTimeProvider();
        using var cts = new CancellationTokenSource();
        var started = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var stopped = false;
        var calls = 0;
        var service = new Mock<IHttpGetCallService>();
        service.Setup(x => x.GetAsync<ApplicationStatus>(It.IsAny<HttpGetCallResults>(), It.IsAny<CancellationToken>()))
            .Returns(async (HttpGetCallResults request, CancellationToken token) =>
            {
                calls++;
                if (calls == 1) return request;
                started.TrySetResult();
                try { await Task.Delay(Timeout.Infinite, token); }
                finally { stopped = true; }
                return request;
            });
        var controller = new BulkCallsController(NullLogger<BulkCallsController>.Instance,
            service.Object, Mock.Of<IHttpClientFactory>(), clock)
        {
            ControllerContext = new ControllerContext
            {
                HttpContext = new DefaultHttpContext
                {
                    RequestAborted = interruption is "request" or "both" ? cts.Token : default
                }
            }
        };
        controller.TempData = new TempDataDictionary(controller.HttpContext, Mock.Of<ITempDataProvider>());
        var actionToken = interruption == "caller" ? cts.Token : default;
        var operation = submitForm
            ? controller.Create(1, 10, "https://example.test/status", actionToken)
            : controller.Index(actionToken);
        await started.Task.WaitAsync(TimeSpan.FromSeconds(5));

        if (interruption != "deadline") cts.Cancel();
        if (interruption is "deadline" or "both") clock.Advance(TimeSpan.FromSeconds(2));
        var result = await operation.WaitAsync(TimeSpan.FromSeconds(5));

        Assert.IsInstanceOfType<ViewResult>(result, "Interruption must render the outcome instead of redirecting to a new batch.");
        var view = (ViewResult)result;
        Assert.AreEqual(expectedStatus, view.StatusCode);
        Assert.AreEqual("Index", view.ViewName);
        Assert.AreEqual(0, ((IEnumerable<HttpGetCallResults>)view.Model).Count(), "Completed partial results must be withheld.");
        StringAssert.Contains((string)view.ViewData["BulkCallError"], expectedStatus == 408 ? "timed out" : "cancelled");
        Assert.IsTrue(stopped, "An action must drain in-flight work before it completes cancellation.");
        Assert.AreEqual(2, calls, "Cancellation must prevent a waiting batch item from starting.");
        Assert.AreEqual(0, clock.ActiveTimers, "The batch's deadline timer must be disposed.");
    }

    [TestMethod]
    [DataRow(false)]
    [DataRow(true)]
    public async Task CancelledRequest_DoesNotStartAnyCall(bool submitForm)
    {
        var clock = new Support.ManualTimeProvider();
        using var cts = new CancellationTokenSource();
        cts.Cancel();
        var service = new Mock<IHttpGetCallService>(MockBehavior.Strict);
        var controller = new BulkCallsController(NullLogger<BulkCallsController>.Instance,
            service.Object, Mock.Of<IHttpClientFactory>(), clock)
        {
            ControllerContext = new ControllerContext { HttpContext = new DefaultHttpContext { RequestAborted = cts.Token } }
        };
        controller.TempData = new TempDataDictionary(controller.HttpContext, Mock.Of<ITempDataProvider>());

        var result = submitForm
            ? await controller.Create(1, 10, "https://example.test/status")
            : await controller.Index();

        Assert.AreEqual(499, ((ViewResult)result).StatusCode);
        service.VerifyNoOtherCalls();
        Assert.AreEqual(0, clock.ActiveTimers);
    }
}
