using System.Collections.Concurrent;
using System.IO;
using System.Net;
using AsyncSpark.Weather.Interfaces;
using AsyncSpark.Web.Logging;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Http;

namespace AsyncSpark.Tests.Logging;

[TestClass]
public class LogRedactionTests
{
    private const string Key = "fake+key/0123456789";

    [TestMethod]
    [DataRow("GET https://x.test/w?q=Dallas&appid=abc123&units=imperial", "GET https://x.test/w?q=Dallas&appid=[redacted]&units=imperial")]
    [DataRow("curl \"https://x.test/?API_KEY=abc\" -X GET", "curl \"https://x.test/?API_KEY=[redacted]\" -X GET")]
    [DataRow("-H \"Authorization: Bearer abc.def\"", "-H \"Authorization: Bearer [redacted]\"")]
    [DataRow("-H \"X-Api-Key: abc\"", "-H \"X-Api-Key: [redacted]\"")]
    [DataRow("raw fake+key/0123456789 end", "raw [redacted] end")]
    [DataRow("escaped fake%2Bkey%2F0123456789 end", "escaped [redacted] end")]
    [DataRow("Retrieved weather for Dallas in 12ms", "Retrieved weather for Dallas in 12ms")]
    public void Redact_MasksOnlyCredentials(string text, string expected) =>
        Assert.AreEqual(expected, new SecretRedactor([Key]).Redact(text));

    [TestMethod]
    public void Redact_IgnoresMissingAndPlaceholderSecrets() =>
        Assert.AreEqual("a test entry", new SecretRedactor([null, "", "test"]).Redact("a test entry"));

    [TestMethod]
    public void Logger_MasksMessagePropertiesExceptionAndScope()
    {
        using var provider = new CapturingProvider();
        using var factory = new RedactingLoggerFactory(
            LoggerFactory.Create(b => b.AddProvider(provider)), new SecretRedactor([Key]));
        var logger = factory.CreateLogger("test");
        var url = new Uri("https://x.test/?appid=abc123");

        using (logger.BeginScope("scope {Url}", url))
        {
            logger.LogError(new InvalidOperationException("outer", new Exception($"inner {Key}")), "Failed {Url} for {City}", url, "Dallas");
        }

        var all = string.Join("\n", provider.Entries);
        Assert.IsFalse(all.Contains("abc123") || all.Contains(Key), all);
        StringAssert.Contains(all, "City=Dallas");
        StringAssert.Contains(all, "{OriginalFormat}=Failed {Url} for {City}");
        StringAssert.Contains(all, "InvalidOperationException");
    }

    [TestMethod]
    public async Task RealWeatherCall_DoesNotLogOrSaveTheApiKey()
    {
        var folder = Path.Combine(Path.GetTempPath(), "asyncspark-" + Guid.NewGuid().ToString("N"));
        using var provider = new CapturingProvider();
        using var handler = new WeatherHandler();
        // Same route a server's environment variable takes.
        Environment.SetEnvironmentVariable("CsvOutputFolder", folder);
        try
        {
            using (var app = new WebApplicationFactory<Program>().WithWebHostBuilder(builder =>
            {
                builder.UseSetting("OpenWeatherMapApiKey", Key);
                // Turn every category fully on, including the one that logs complete URLs.
                builder.UseSetting("Logging:LogLevel:WebSpark.HttpClientUtility.CurlService", "Trace");
                builder.ConfigureAppConfiguration((_, config) => config.AddInMemoryCollection(new Dictionary<string, string>
                {
                    ["OpenWeatherMapApiKey"] = Key,
                    ["Logging:LogLevel:Default"] = "Trace",
                    ["Logging:LogLevel:WebSpark.HttpClientUtility.CurlService"] = "Trace"
                }));
                builder.ConfigureLogging(logging => logging.ClearProviders().AddProvider(provider));
                builder.ConfigureServices(services => services.ConfigureAll<HttpClientFactoryOptions>(options =>
                    options.HttpMessageHandlerBuilderActions.Add(b => b.PrimaryHandler = handler)));
            }))
            {
                using var scope = app.Services.CreateScope();
                await scope.ServiceProvider.GetRequiredService<IWeatherService>().GetCurrentWeatherAsync("Dallas");
            }

            var all = string.Join("\n", provider.Entries);
            StringAssert.Contains(handler.WeatherUrl, Uri.EscapeDataString(Key), "The provider must still receive the real key.");
            StringAssert.Contains(all, "appid=[redacted]", "The library's URL entry must be captured for this test to mean anything.");
            Assert.IsFalse(all.Contains(Key) || all.Contains(Uri.EscapeDataString(Key)), "The key reached a log provider.");
            Assert.IsFalse(Directory.Exists(folder), "The library must not save requests to disk.");
        }
        finally
        {
            Environment.SetEnvironmentVariable("CsvOutputFolder", null);
            if (Directory.Exists(folder)) Directory.Delete(folder, true);
        }
    }

    private sealed class WeatherHandler : HttpMessageHandler
    {
        public string WeatherUrl { get; private set; } = "";

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken token)
        {
            if (request.RequestUri.Host == "api.openweathermap.org") WeatherUrl = request.RequestUri.AbsoluteUri;
            return Task.FromResult(new HttpResponseMessage(HttpStatusCode.NotFound)
            {
                Content = new StringContent("{}", System.Text.Encoding.UTF8, "application/json")
            });
        }
    }

    private sealed class CapturingProvider : ILoggerProvider, ILogger
    {
        public ConcurrentQueue<string> Entries { get; } = new();
        public ILogger CreateLogger(string categoryName) => this;
        public bool IsEnabled(LogLevel logLevel) => true;
        public IDisposable BeginScope<TState>(TState state) { Add(state); return null; }
        public void Dispose() { }

        public void Log<TState>(LogLevel level, EventId id, TState state, Exception exception, Func<TState, Exception, string> formatter)
        {
            Entries.Enqueue(formatter(state, exception));
            Add(state);
            if (exception is not null) Entries.Enqueue($"{exception.Message} {exception}");
        }

        private void Add(object state)
        {
            Entries.Enqueue(state?.ToString() ?? "");
            if (state is IEnumerable<KeyValuePair<string, object>> values)
                foreach (var pair in values) Entries.Enqueue($"{pair.Key}={pair.Value}");
        }
    }
}
