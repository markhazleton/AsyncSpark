using ApiTestSpark;

namespace AsyncSpark.Web.Extensions;

/// <summary>
/// Generates the OpenAPI document and serves ApiTestSpark, the interactive API tester that reads it.
/// </summary>
public static class ApiDocumentationExtensions
{
    private const string OpenApiDocumentPath = "/openapi/v1.json";
    private const string ApiTesterPath = "/api-test-spark/host-api";

    /// <summary>
    /// Adds OpenAPI document generation.
    /// </summary>
    /// <param name="services">The application services.</param>
    /// <returns>The same collection for chaining.</returns>
    public static IServiceCollection AddApiDocumentation(this IServiceCollection services)
    {
        ArgumentNullException.ThrowIfNull(services);

        return services.AddOpenApi(options =>
            options.AddDocumentTransformer((document, context, cancellationToken) =>
            {
                document.Info.Title = "AsyncSpark.Web API";
                document.Info.Version = "v1";
                // ApiTestSpark renders this as markdown.
                document.Info.Description = """
                    Explore asynchronous programming techniques, resilience patterns with Polly, and real-world API integrations.

                    Select an endpoint, adjust its parameters, and send the request. The groups are numbered in learning order.
                    """;

                document.Info.Contact = new()
                {
                    Name = "Mark Hazleton",
                    Email = "mark@markhazleton.com",
                    Url = new Uri("https://markhazleton.com/")
                };

                document.Info.License = new() { Name = "MIT" };

                return Task.CompletedTask;
            }));
    }

    /// <summary>
    /// Maps the OpenAPI document and the ApiTestSpark UI at <c>/api-test-spark/</c>.
    /// </summary>
    /// <param name="app">The web application.</param>
    /// <returns>The same application for chaining.</returns>
    public static WebApplication UseApiDocumentation(this WebApplication app)
    {
        ArgumentNullException.ThrowIfNull(app);

        app.MapOpenApi();

        app.MapApiTestSpark(options =>
        {
            options.OpenApiUrl = OpenApiDocumentPath;
            options.EnableDemoIntegrations = false;

            // ApiTestSpark is Development-only by default. This public demo site offers the tester to
            // every visitor. Keep the remote proxy, remote profiles, and credentials out of these options.
            options.AllowAllEnvironments = true;
        });

        // Keeps existing links to the previous API documentation page working.
        app.MapGet("/scalar/{**path}", () => Results.Redirect(ApiTesterPath, permanent: true))
            .ExcludeFromDescription();

        return app;
    }
}
