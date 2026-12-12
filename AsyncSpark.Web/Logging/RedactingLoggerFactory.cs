using System.Collections;

namespace AsyncSpark.Web.Logging;

/// <summary>
/// Masks credentials in every log entry before any provider sees it. Wrapping the factory covers
/// third-party libraries as well as this application's own code.
/// </summary>
/// <param name="inner">The factory that owns the configured providers and filters.</param>
/// <param name="redactor">Finds and masks credentials.</param>
public sealed class RedactingLoggerFactory(ILoggerFactory inner, SecretRedactor redactor) : ILoggerFactory
{
    /// <inheritdoc />
    public ILogger CreateLogger(string categoryName) => new RedactingLogger(inner.CreateLogger(categoryName), redactor);

    /// <inheritdoc />
    public void AddProvider(ILoggerProvider provider) => inner.AddProvider(provider);

    /// <inheritdoc />
    public void Dispose() => inner.Dispose();

    private sealed class RedactingLogger(ILogger inner, SecretRedactor redactor) : ILogger
    {
        public bool IsEnabled(LogLevel logLevel) => inner.IsEnabled(logLevel);

        public IDisposable? BeginScope<TState>(TState state) where TState : notnull
        {
            var text = state.ToString() ?? string.Empty;
            var safe = RedactedState.TryCreate(state, text, redactor);
            return safe is null ? inner.BeginScope(state) : inner.BeginScope(safe);
        }

        public void Log<TState>(LogLevel logLevel, EventId eventId, TState state, Exception? exception,
            Func<TState, Exception?, string> formatter)
        {
            if (!inner.IsEnabled(logLevel)) return;

            var safeException = RedactedException.Wrap(exception, redactor);
            var safeState = RedactedState.TryCreate(state, formatter(state, exception), redactor);

            // Ordinary entries pass through unchanged so providers keep the original structured state.
            if (safeState is null)
            {
                inner.Log(logLevel, eventId, state, safeException, formatter);
            }
            else
            {
                inner.Log(logLevel, eventId, safeState, safeException, static (s, _) => s.ToString());
            }
        }
    }

    /// <summary>Structured log values with credentials masked in both the message and the properties.</summary>
    private sealed class RedactedState(string message, KeyValuePair<string, object?>[] values)
        : IReadOnlyList<KeyValuePair<string, object?>>
    {
        public int Count => values.Length;
        public KeyValuePair<string, object?> this[int index] => values[index];

        public static RedactedState? TryCreate(object? state, string message, SecretRedactor redactor)
        {
            var safeMessage = redactor.Redact(message);
            var changed = !string.Equals(message, safeMessage, StringComparison.Ordinal);
            var values = state is IEnumerable<KeyValuePair<string, object?>> pairs ? pairs.ToArray() : [];

            for (var i = 0; i < values.Length; i++)
            {
                // Providers render properties with ToString, so a Uri can leak just like a string.
                var text = values[i].Value?.ToString();
                if (text is null) continue;

                var safe = redactor.Redact(text);
                if (string.Equals(text, safe, StringComparison.Ordinal)) continue;

                values[i] = new(values[i].Key, safe);
                changed = true;
            }

            return changed ? new RedactedState(safeMessage, values) : null;
        }

        public IEnumerator<KeyValuePair<string, object?>> GetEnumerator() => values.AsEnumerable().GetEnumerator();
        IEnumerator IEnumerable.GetEnumerator() => GetEnumerator();
        public override string ToString() => message;
    }

    /// <summary>Stands in for an exception whose text contains a credential.</summary>
    private sealed class RedactedException(string message, string details, string? stackTrace) : Exception(message)
    {
        public override string? StackTrace => stackTrace;
        public override string ToString() => details;

        public static Exception? Wrap(Exception? exception, SecretRedactor redactor)
        {
            if (exception is null) return null;

            // ToString includes inner exceptions and the original type name.
            var details = exception.ToString();
            var safe = redactor.Redact(details);
            return string.Equals(details, safe, StringComparison.Ordinal)
                ? exception
                : new RedactedException(redactor.Redact(exception.Message), safe, exception.StackTrace);
        }
    }
}

/// <summary>Registers credential redaction for application logging.</summary>
public static class RedactingLoggingExtensions
{
    /// <summary>Wraps the logger factory so that credentials are masked for every provider.</summary>
    /// <param name="services">The application services, after logging has been registered.</param>
    /// <param name="secretKeys">Configuration keys whose values must never be logged.</param>
    /// <returns>The same collection for chaining.</returns>
    public static IServiceCollection AddLogRedaction(this IServiceCollection services, params string[] secretKeys)
    {
        ArgumentNullException.ThrowIfNull(services);
        ArgumentNullException.ThrowIfNull(secretKeys);

        services.AddSingleton(sp =>
        {
            var configuration = sp.GetRequiredService<IConfiguration>();
            return new SecretRedactor(secretKeys.Select(key => configuration[key]));
        });
        services.AddSingleton<LoggerFactory>();
        services.Replace(ServiceDescriptor.Singleton<ILoggerFactory>(sp =>
            new RedactingLoggerFactory(sp.GetRequiredService<LoggerFactory>(), sp.GetRequiredService<SecretRedactor>())));
        return services;
    }
}
