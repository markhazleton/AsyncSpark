namespace AsyncSpark.Services;

/// <summary>Simulates asynchronous work for the cancellation and concurrency demonstrations.</summary>
public interface IAsyncMockService
{
    /// <summary>Runs the explicitly non-cancellable teaching example.</summary>
    /// <param name="loop">Number of simulated work iterations.</param>
    /// <returns>The sum of the iteration indexes.</returns>
    Task<decimal> LongRunningOperation(int loop);

    /// <summary>Runs work whose delays and progress observe cancellation.</summary>
    /// <param name="loop">Number of simulated work iterations.</param>
    /// <param name="cancellationToken">Stops the actual simulated work.</param>
    /// <returns>The sum of the iteration indexes when all work completes.</returns>
    Task<decimal> LongRunningOperationWithCancellationTokenAsync(int loop, CancellationToken cancellationToken);
}
