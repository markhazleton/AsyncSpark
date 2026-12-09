
using System.Diagnostics;

namespace AsyncSpark.Services;

/// <summary>
/// Samples for Async Methods
/// Supporting Video: https://channel9.msdn.com/Series/Three-Essential-Tips-for-Async/Three-Essential-Tips-For-Async-Introduction
/// Supporting Blog: https://johnthiriet.com/configure-await/
/// https://docs.microsoft.com/en-us/shows/three-essential-tips-for-async/
/// </summary>
public class AsyncMockService : IAsyncMockService
{
    private readonly TimeProvider _timeProvider;

    /// <summary>Creates a simulation using the system clock.</summary>
    public AsyncMockService() : this(TimeProvider.System) { }

    /// <summary>Creates a simulation with an injectable clock for controlled demonstrations.</summary>
    /// <param name="timeProvider">Clock used by simulated work delays.</param>
    public AsyncMockService(TimeProvider timeProvider)
    {
        _timeProvider = timeProvider ?? throw new ArgumentNullException(nameof(timeProvider));
    }
    public static async Task ExampleMethodAsync(CancellationToken ct)
    {
        while (true)
        {
            ct.ThrowIfCancellationRequested();
            // Simulate work
            await Task.Delay(1000, ct).ConfigureAwait(false);
        }
    }
    /// <summary>
    /// Compute a value for a long time.
    /// </summary>
    /// <returns>The value computed.</returns>
    /// <param name="loop">Number of iterations to do.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    public static async Task<decimal> LongRunningCancellableOperation(int loop, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        decimal result = 0;
        for (int i = 0; i < loop; i++)
        {
            await Task.Delay(i, cancellationToken).ConfigureAwait(false);
            cancellationToken.ThrowIfCancellationRequested();
            result += i;
        }
        return result;
    }

    /// <summary>
    /// Compute a value for a long time.
    /// </summary>
    /// <returns>The value computed.</returns>
    /// <param name="loop">Number of iterations to do.</param>
    public Task<decimal> LongRunningOperation(int loop)
    {
        // This contrast deliberately ignores request cancellation, while still using asynchronous I/O-style waits.
        return RunIterationsAsync(loop, CancellationToken.None);
    }

    /// <inheritdoc />
    public Task<decimal> LongRunningOperationWithCancellationTokenAsync(int loop, CancellationToken cancellationToken)
        => RunIterationsAsync(loop, cancellationToken);

    private async Task<decimal> RunIterationsAsync(int loop, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        decimal result = 0;
        for (int i = 0; i < loop; i++)
        {
            await Task.Delay(TimeSpan.FromMilliseconds(10), _timeProvider, cancellationToken).ConfigureAwait(false);
            cancellationToken.ThrowIfCancellationRequested();
            result += i;
        }
        return result;
    }
    public static async Task LongRunningTask(
        string name,
        int delay,
        int iterations,
        bool throwEx,
        ICommonLogger logger,
        CancellationToken ct)
    {
        Stopwatch sw = new();
        sw.Start();

        while (true)
        {
            for (int i = 0; i < iterations; i++)
            {
                try
                {
                    ct.ThrowIfCancellationRequested();
                    await PerformTaskAsync(name, delay, throwEx, ct).ConfigureAwait(false);
                }
                catch (TaskCanceledException ex)
                {
                    sw.Stop();
                    logger.TrackEvent($"{name} TaskCanceledException. {i} of {iterations} completed. Time:{sw.ElapsedMilliseconds}  Exception:{ex.Message}");
                    throw;
                }
                catch (Exception ex)
                {
                    sw.Stop();
                    logger.TrackException(ex, $"{name} Exception. {i} of {iterations} completed. Time:{sw.ElapsedMilliseconds} Exception:{ex.Message}");
                    throw;
                }
                // Check for cancellation after the delay
                if (ct.IsCancellationRequested)
                {
                    sw.Stop();
                    logger.TrackEvent($"{name} ct.IsCancellationRequested. {i} of {iterations} completed. Time:{sw.ElapsedMilliseconds}");
                    throw new TimeoutException($"{name} Long running task was cancelled.");
                }
            }
            sw.Stop();
            logger.TrackEvent($"{name} completed. Time:{sw.ElapsedMilliseconds}");
            return;
        }
    }
    public static async Task PerformTaskAsync(string name, int delay, bool throwEx, CancellationToken ct = default)
    {
        await Task.Delay(delay, ct).ConfigureAwait(false);
        ct.ThrowIfCancellationRequested();

        if (throwEx)
        {
            throw new Exception($"{name} PerformTaskAsync Exception.");
        }
    }
}
