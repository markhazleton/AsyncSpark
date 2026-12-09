using System.Net;
using AsyncSpark.HttpGetCall;
using Microsoft.Extensions.Logging.Abstractions;

namespace AsyncSpark.Tests.HttpGetCall;

[TestClass]
public class HttpGetCancellationTests
{
    [TestMethod]
    public async Task Cancellation_DuringBodyRead_StopsContentAndDisposesResponse()
    {
        using var cts = new CancellationTokenSource();
        var started = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var content = new CancellableContent(started);
        using var handler = new BodyHandler(content);
        var factory = new Mock<IHttpClientFactory>();
        factory.Setup(x => x.CreateClient(It.IsAny<string>())).Returns(() => new HttpClient(handler, false));
        var inner = new HttpGetCallService(NullLogger<HttpGetCallService>.Instance, factory.Object);
        var service = new HttpGetCallServiceTelemetry(NullLogger<HttpGetCallServiceTelemetry>.Instance, inner);
        var operation = service.GetAsync<object>(new HttpGetCallResults(1, "https://example.invalid/slow-body"), cts.Token);
        await started.Task.WaitAsync(TimeSpan.FromSeconds(5));

        cts.Cancel();
        await Assert.ThrowsAsync<OperationCanceledException>(() => operation.WaitAsync(TimeSpan.FromSeconds(5)));

        Assert.IsTrue(content.Stopped);
        Assert.IsTrue(content.Disposed, "The response must be disposed when body consumption is cancelled.");
    }

    [TestMethod]
    public async Task GetAsync_PropagatesCallerCancellation()
    {
        using var cts = new CancellationTokenSource();
        cts.Cancel();
        using var handler = new ResponseHandler();
        var factory = new Mock<IHttpClientFactory>();
        factory.Setup(x => x.CreateClient(It.IsAny<string>())).Returns(() => new HttpClient(handler, false));
        var service = new HttpGetCallService(NullLogger<HttpGetCallService>.Instance, factory.Object);

        await Assert.ThrowsAsync<OperationCanceledException>(() =>
            service.GetAsync<object>(new HttpGetCallResults(1, "https://example.invalid/status"), cts.Token));
        Assert.AreEqual(0, handler.Calls);
    }

    [TestMethod]
    public async Task Telemetry_PropagatesCancellationFromWrappedService()
    {
        using var cts = new CancellationTokenSource();
        cts.Cancel();
        var inner = new Mock<IHttpGetCallService>();
        inner.Setup(x => x.GetAsync<object>(It.IsAny<HttpGetCallResults>(), cts.Token))
            .Returns(Task.FromCanceled<HttpGetCallResults>(cts.Token));
        var service = new HttpGetCallServiceTelemetry(NullLogger<HttpGetCallServiceTelemetry>.Instance, inner.Object);

        await Assert.ThrowsAsync<OperationCanceledException>(() =>
            service.GetAsync<object>(new HttpGetCallResults(1, "https://example.invalid/status"), cts.Token));
    }

    [TestMethod]
    public async Task GetAsync_DisposesResponseAfterReadingPayload()
    {
        using var handler = new ResponseHandler();
        var factory = new Mock<IHttpClientFactory>();
        factory.Setup(x => x.CreateClient(It.IsAny<string>())).Returns(() => new HttpClient(handler, false));
        var service = new HttpGetCallService(NullLogger<HttpGetCallService>.Instance, factory.Object);

        var result = await service.GetAsync<Dictionary<string, int>>(
            new HttpGetCallResults(1, "https://example.invalid/status"), CancellationToken.None);

        Assert.AreEqual(42, ((Dictionary<string, int>)result.StatusResults)["value"]);
        Assert.IsTrue(handler.ContentDisposed, "The response content must be disposed before returning.");
    }

    private sealed class ResponseHandler : HttpMessageHandler
    {
        public int Calls { get; private set; }
        public bool ContentDisposed { get; private set; }
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken token)
        {
            Calls++;
            return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = new TrackedContent(() => ContentDisposed = true)
            });
        }
    }

    private sealed class TrackedContent(Action disposed) : StringContent("{\"value\":42}")
    {
        protected override void Dispose(bool disposing)
        {
            if (disposing) disposed();
            base.Dispose(disposing);
        }
    }

    private sealed class BodyHandler(HttpContent content) : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken token) =>
            Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK) { Content = content });
    }

    private sealed class CancellableContent(TaskCompletionSource started) : HttpContent
    {
        public bool Stopped { get; private set; }
        public bool Disposed { get; private set; }
        protected override bool TryComputeLength(out long length) { length = 0; return false; }
        protected override Task SerializeToStreamAsync(System.IO.Stream stream, TransportContext context) =>
            SerializeToStreamAsync(stream, context, CancellationToken.None);
        protected override async Task SerializeToStreamAsync(System.IO.Stream stream, TransportContext context, CancellationToken token)
        {
            started.TrySetResult();
            try { await Task.Delay(Timeout.Infinite, token); }
            finally { Stopped = true; }
        }
        protected override void Dispose(bool disposing)
        {
            if (disposing) Disposed = true;
            base.Dispose(disposing);
        }
    }
}
