# AsyncSpark.Web

Modern .NET 11 web application demonstrating async programming patterns with interactive API documentation.

Part of [Make Bold Spark](https://makeboldspark.com) — built by [Mark Hazleton](https://markhazleton.com), [Make Bold Solutions](https://makeboldsolutions.com).

**Live Site**: [https://async.makeboldspark.com](https://async.makeboldspark.com)

## Features

- **Interactive API Tester** - Powered by [ApiTestSpark](https://www.nuget.org/packages/ApiTestSpark)
- **Async/Await Patterns** - Real-world examples of asynchronous programming
- **Polly Resilience** - Retries, timeouts, and circuit breakers with Polly 8
- **Weather API Integration** - Live OpenWeatherMap data
- **Clean Architecture** - Decorator pattern and dependency injection

## API Documentation with ApiTestSpark

Explore and test the API at:

- **API Tester**: `/api-test-spark/`
- **OpenAPI Spec**: `/openapi/v1.json`
- **Live Demo**: [https://async.makeboldspark.com/api-test-spark/](https://async.makeboldspark.com/api-test-spark/)

### Why ApiTestSpark?

- Lightweight: one package, embedded in the app, with no extra dependencies
- A ready-to-send test form for every endpoint
- Response schemas and curl commands
- A debug panel with request history and timings
- A doc builder that exports markdown

## Technologies

- **.NET 11** - Latest framework
- **ASP.NET Core** - Web framework
- **[ApiTestSpark](https://www.nuget.org/packages/ApiTestSpark)** - Embedded API tester by Mark Hazleton
- **Microsoft.AspNetCore.OpenApi** - OpenAPI generation
- **Polly** - Resilience patterns
- **Bootstrap 5** - UI framework
- **[WebSpark.Bootswatch](https://www.nuget.org/packages/WebSpark.Bootswatch)** - 25+ Bootstrap themes by Mark Hazleton
- **[WebSpark.HttpClientUtility](https://www.nuget.org/packages/WebSpark.HttpClientUtility)** - Structured HTTP client by Mark Hazleton

## Learning Resources

### Async Programming — articles by [Mark Hazleton](https://markhazleton.com)

- [CancellationToken for Async Programming](https://markhazleton.com/blog/cancellation-token)
- [Decorator Pattern — Adding Telemetry to HttpClient](https://markhazleton.com/blog/decorator-pattern-http-client)
- [Concurrent Processing in C# — SemaphoreSlim & Task Parallelism](https://markhazleton.com/blog/concurrent-processing)
- [Fire and Forget for Enhanced Performance](https://markhazleton.com/blog/fire-and-forget-for-enhanced-performance)
- [RESTRunner — Building a DIY API Load Testing Tool](https://markhazleton.com/blog/rest-runner-building-your-own-api-load-tester)
- [TaskListProcessor — Enterprise Async Orchestration for .NET](https://markhazleton.com/blog/task-list-processor)
- [Cancel Asynchronous Operations in C#](https://johnthiriet.com/cancel-asynchronous-operation-in-csharp/)
- [Await, UI, and Deadlocks](https://devblogs.microsoft.com/pfxteam/await-and-ui-and-deadlocks-oh-my/)
- [Stop Calling .Result](https://montemagno.com/c-sharp-developers-stop-calling-dot-result/)

### Polly Resilience

- [Polly documentation](https://www.pollydocs.org/) - .NET resilience library
- [Retry Count Diagnostics](https://www.stevejgordon.co.uk/polly-using-context-to-obtain-retry-count-diagnostics)
- [Retry & Circuit Breaker Patterns](https://medium.com/@therealjordanlee/retry-circuit-breaker-patterns-in-c-with-polly-9aa24c5fe23a)

---

**AsyncSpark** — Part of [Make Bold Spark](https://makeboldspark.com) | Built by [Mark Hazleton](https://markhazleton.com), [Make Bold Solutions](https://makeboldsolutions.com) | API Documentation powered by Scalar
