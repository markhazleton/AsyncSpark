
namespace AsyncSpark.Tests;

[TestClass]
public class AsyncMockServiceTests
{
    [TestMethod]
    public async Task LongRunningCancellableOperation_StateUnderTest_ExpectedBehavior()
    {
        // Arrange
        var asyncMock = new AsyncMockService();
        int loop = 10;
        CancellationToken cancellationToken = default(global::System.Threading.CancellationToken);

        // Act
        var result = await AsyncMockService.LongRunningCancellableOperation(
            loop,
            cancellationToken);

        // Assert
        Assert.AreEqual(45, result);
    }

    [TestMethod]
    public async Task LongRunningOperation_StateUnderTest_ExpectedBehavior()
    {
        // Arrange
        var asyncMock = new AsyncMockService();
        int loop = 10;

        // Act
        var result = await asyncMock.LongRunningOperation(loop);

        // Assert
        Assert.AreEqual(45, result);
    }

    [TestMethod]
    public async Task LongRunningOperationWithCancellationTokenAsync_StateUnderTest_ExpectedBehavior()
    {
        // Arrange
        var asyncMock = new AsyncMockService();
        int loop = 10;
        CancellationToken cancellationToken = default(global::System.Threading.CancellationToken);

        // Act
        var result = await asyncMock.LongRunningOperationWithCancellationTokenAsync(
            loop,
            cancellationToken);

        // Assert
        Assert.AreEqual(45, result);
    }

    [TestMethod]
    public async Task Cancellation_StopsActiveDelayAndSchedulesNoFurtherWork()
    {
        var clock = new Support.ManualTimeProvider();
        using var cts = new CancellationTokenSource();
        var service = new AsyncMockService(clock);
        var operation = service.LongRunningOperationWithCancellationTokenAsync(50, cts.Token);
        await clock.WaitForDelayAsync(TimeSpan.FromMilliseconds(10));

        cts.Cancel();
        await Assert.ThrowsAsync<OperationCanceledException>(() => operation);
        Assert.AreEqual(0, clock.ActiveTimers);
        var scheduled = clock.TimersCreated;
        clock.Advance(TimeSpan.FromHours(1));
        Assert.AreEqual(scheduled, clock.TimersCreated, "Cancelled work must not schedule another iteration.");
    }

    [TestMethod]
    public async Task ControlledWork_CompletesWithTheSameCalculationResult()
    {
        var clock = new Support.ManualTimeProvider();
        var operation = new AsyncMockService(clock).LongRunningOperationWithCancellationTokenAsync(3, CancellationToken.None);
        for (var iteration = 0; iteration < 3; iteration++)
        {
            await clock.WaitForDelayAsync(TimeSpan.FromMilliseconds(10));
            clock.Advance(TimeSpan.FromMilliseconds(10));
        }
        Assert.AreEqual(3m, await operation.WaitAsync(TimeSpan.FromSeconds(5)));
        Assert.AreEqual(0, clock.ActiveTimers);
    }

    [TestMethod]
    public async Task NonCancellableContrast_StillRunsItsOwnWork()
    {
        var clock = new Support.ManualTimeProvider();
        var operation = new AsyncMockService(clock).LongRunningOperation(1);
        await clock.WaitForDelayAsync(TimeSpan.FromMilliseconds(10));
        Assert.IsFalse(operation.IsCompleted);
        clock.Advance(TimeSpan.FromMilliseconds(10));
        Assert.AreEqual(0m, await operation);
    }
}
