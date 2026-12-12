using Microsoft.Extensions.Http.Resilience;
using Polly;
using Polly.Retry;
using Polly.Timeout;

namespace AsyncSpark.Web.Extensions;

/// <summary>
/// Registers the two resilience approaches this site teaches: the standard HTTP handler for real
/// providers, and an explicit Polly v8 pipeline for the interactive demo.
/// </summary>
public static class ResilienceExtensions
{
    /// <summary>Key used to resolve the demo pipeline from <c>ResiliencePipelineProvider</c>.</summary>
    public const string DemoPipelineKey = "polly-demo";

    /// <summary>Carries the per-request retry log through the shared demo pipeline.</summary>
    public static readonly ResiliencePropertyKey<List<string>> RetryLogKey = new("AsyncSpark.RetryLog");

    /// <summary>
    /// Adds Microsoft's standard pipeline: rate limiter, total timeout, retry, circuit breaker, attempt timeout.
    /// </summary>
    /// <param name="builder">The HTTP client that calls external providers.</param>
    /// <returns>The same builder for chaining.</returns>
    public static IHttpClientBuilder AddProviderResilience(this IHttpClientBuilder builder)
    {
        ArgumentNullException.ThrowIfNull(builder);

        builder.AddStandardResilienceHandler(options =>
            {
                // The handler retries every method by default. Replaying a write can duplicate its effect.
                options.Retry.DisableForUnsafeHttpMethods();
            })
            // Weather and theme requests share one client. Separate pipelines per host stop an outage
            // at one provider from opening the circuit for the other.
            .SelectPipelineByAuthority();

        return builder;
    }

    /// <summary>
    /// Adds the explicit Polly v8 pipeline used by the Polly demo page.
    /// </summary>
    /// <param name="services">The application services.</param>
    /// <returns>The same collection for chaining.</returns>
    public static IServiceCollection AddPollyDemoPipeline(this IServiceCollection services)
    {
        ArgumentNullException.ThrowIfNull(services);

        // Built once and shared. Strategies run in the order added, outermost first.
        return services.AddResiliencePipeline<string, HttpResponseMessage>(DemoPipelineKey, builder => builder
            .AddTimeout(TimeSpan.FromSeconds(30))
            .AddRetry(new RetryStrategyOptions<HttpResponseMessage>
            {
                MaxRetryAttempts = 3,
                BackoffType = DelayBackoffType.Exponential,
                Delay = TimeSpan.FromMilliseconds(500),
                MaxDelay = TimeSpan.FromSeconds(3),
                UseJitter = true,
                ShouldHandle = new PredicateBuilder<HttpResponseMessage>()
                    .Handle<HttpRequestException>()
                    .Handle<TimeoutRejectedException>()
                    .HandleResult(response => IsTransient(response.StatusCode)),
                OnRetry = args =>
                {
                    if (args.Context.Properties.TryGetValue(RetryLogKey, out var log))
                    {
                        var reason = args.Outcome.Result?.StatusCode.ToString()
                            ?? args.Outcome.Exception?.GetType().Name;
                        // AttemptNumber is zero-based: 0 is the original call that just failed.
                        log.Add($"Retry {args.AttemptNumber + 1} after {args.RetryDelay.TotalMilliseconds:F0} ms: {reason}");
                    }

                    return default;
                }
            })
            .AddTimeout(TimeSpan.FromSeconds(10)));
    }

    private static bool IsTransient(HttpStatusCode status) =>
        status is HttpStatusCode.RequestTimeout or HttpStatusCode.TooManyRequests
        || status >= HttpStatusCode.InternalServerError;
}
