using System.Net;
using AsyncSpark.HttpGetCall;
using AsyncSpark.Web.Controllers;
using AsyncSpark.Web.Models;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;

namespace AsyncSpark.Tests.Controllers;

[TestClass]
public class BulkCallSafetyTests
{
    [TestMethod]
    [DataRow(null)]
    [DataRow("")]
    [DataRow("example.com")]
    [DataRow("https://makeboldspark.com")]
    [DataRow("makeboldspark.com@169.254.169.254")]
    [DataRow("makeboldspark.com/../x")]
    [DataRow("evil.makeboldspark.com")]
    [DataRow("localhost")]
    public async Task UnapprovedSite_IsRejectedWithoutAnyCall(string site) =>
        await AssertRejected(1, 1, site);

    [TestMethod]
    [DataRow(0, 1)]
    [DataRow(-1, 1)]
    [DataRow(21, 1)]
    [DataRow(1, 0)]
    [DataRow(1, 101)]
    [DataRow(int.MaxValue, int.MaxValue)]
    public async Task OutOfRangeWork_IsRejectedWithoutAnyCall(int threads, int calls) =>
        await AssertRejected(threads, calls, BulkCallTargets.DefaultSite);

    [TestMethod]
    [DataRow("makeboldspark.com")]
    [DataRow("markhazleton.com")]
    [DataRow("ui.makeboldspark.com")]
    public async Task ApprovedSite_CallsThatSiteAndShowsItsResults(string site)
    {
        var service = new Mock<IHttpGetCallService>();
        service.Setup(x => x.GetAsync<ApplicationStatus>(It.IsAny<HttpGetCallResults>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync((HttpGetCallResults request, CancellationToken _) => request);

        var view = (ViewResult)await Controller(service.Object).Create(2, 4, site);

        Assert.AreEqual("Index", view.ViewName);
        var results = ((IEnumerable<HttpGetCallResults>)view.Model).ToList();
        Assert.AreEqual(4, results.Count);
        Assert.IsTrue(results.All(r => r.StatusPath == $"https://{site}/"));
    }

    [TestMethod]
    public void RealClient_DoesNotFollowRedirects()
    {
        using var factory = new WebApplicationFactory<Program>();
        HttpMessageHandler handler = factory.Services.GetRequiredService<IHttpMessageHandlerFactory>()
            .CreateHandler(HttpGetCallService.ClientName);
        while (handler is DelegatingHandler outer) handler = outer.InnerHandler;

        Assert.IsFalse(((SocketsHttpHandler)handler).AllowAutoRedirect);
    }

    [TestMethod]
    [DataRow(HttpStatusCode.OK)]
    [DataRow(HttpStatusCode.Redirect)]
    [DataRow(HttpStatusCode.InternalServerError)]
    public async Task Service_ReportsWebPageStatusWithoutParsingIt(HttpStatusCode status)
    {
        using var handler = new HtmlHandler(status);
        var factory = new Mock<IHttpClientFactory>();
        factory.Setup(x => x.CreateClient(HttpGetCallService.ClientName)).Returns(() => new HttpClient(handler, false));
        var service = new HttpGetCallService(NullLogger<HttpGetCallService>.Instance, factory.Object);

        var result = await service.GetAsync<ApplicationStatus>(new HttpGetCallResults(1, "https://example.invalid/"), default);

        Assert.AreEqual((int)status, result.StatusCode);
        Assert.IsNull(result.StatusResults);
    }

    private static async Task AssertRejected(int threads, int calls, string site)
    {
        var service = new Mock<IHttpGetCallService>(MockBehavior.Strict);
        var view = (ViewResult)await Controller(service.Object).Create(threads, calls, site);

        Assert.AreEqual(400, view.StatusCode);
        Assert.AreEqual("Create", view.ViewName);
        service.VerifyNoOtherCalls();
    }

    private static BulkCallsController Controller(IHttpGetCallService service) =>
        new(NullLogger<BulkCallsController>.Instance, service, Mock.Of<IHttpClientFactory>())
        {
            ControllerContext = new ControllerContext { HttpContext = new DefaultHttpContext() }
        };

    private sealed class HtmlHandler(HttpStatusCode status) : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken token) =>
            Task.FromResult(new HttpResponseMessage(status)
            {
                Content = new StringContent("<html></html>", System.Text.Encoding.UTF8, "text/html")
            });
    }
}
