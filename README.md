# AsyncSpark

Production-ready reference implementation for async/await patterns in .NET 11 with constitution-driven development practices.

[![Build, test, and package AsyncSpark](https://github.com/markhazleton/AsyncSpark/actions/workflows/main_asyncspark.yml/badge.svg)](https://github.com/markhazleton/AsyncSpark/actions/workflows/main_asyncspark.yml)

## Overview

AsyncSpark demonstrates enterprise-grade async programming patterns with enforced quality standards, automated compliance auditing, and interactive API documentation. Built on .NET 11 with 80% code coverage enforcement in CI/CD.

**Live Site**: [https://async.makeboldspark.com](https://async.makeboldspark.com) | **API Docs**: [/api-test-spark/](https://async.makeboldspark.com/api-test-spark/)

## About

> Built by [Mark Hazleton](https://markhazleton.com) — Solutions Architect, [Make Bold Solutions](https://makeboldsolutions.com)
> AsyncSpark is part of the [Make Bold Spark](https://makeboldspark.com) portfolio of technical demonstrations.

## Key Features

- **Constitution-Driven Development**: Formalized coding standards enforced through automated audits
- **80% Code Coverage Enforcement**: CI/CD fails if coverage drops below threshold
- **Modern .NET 11**: Nullable reference types, implicit usings, file-scoped namespaces, primary constructors
- **Async Best Practices**: ConfigureAwait(false) in all library code, proper CancellationToken usage, no blocking calls
- **Resilience Patterns**: Microsoft's standard HTTP resilience handler (built on Polly 8) with retry, timeouts, and circuit breakers
- **Clean Architecture**: Dependency injection, decorator pattern, interface-based design
- **Interactive API Documentation**: API tester powered by [ApiTestSpark](https://www.nuget.org/packages/ApiTestSpark)
- **DevSpark Development Workflow**: Constitution validation, automated audits, PR reviews, feature planning

## Project Structure

```text
AsyncSpark/                    # Core library - async utilities and services
AsyncSpark.Web/               # ASP.NET Core web application with API endpoints
AsyncSpark.Weather/           # Weather service integration demonstrating external API patterns
AsyncSpark.Tests/             # MSTest + Moq unit tests
AsyncSpark.Console/           # Console application demos
.knowledge/                   # Current constitution and published guides
.devspark.work/               # Active research, plans, audits, and customizations
.archive/                     # Dated historical reports and superseded tooling
.devspark/                    # Installed DevSpark commands, templates, and scripts
.github/                      # CI/CD workflows, compatibility agents, Copilot instructions
.editorconfig                 # C# code style enforcement
```

## Learning Objectives

Each pattern links to specific code implementing the technique:

### 1. ConfigureAwait(false) in Library Code

**Implementation**: [HttpGetCallService.cs:24](AsyncSpark/HttpGetCall/HttpGetCallService.cs#L24), [OpenWeatherMapWeatherService.cs:31](AsyncSpark.Weather/Services/OpenWeatherMapWeatherService.cs#L31)

**Pattern**: All library async methods use `.ConfigureAwait(false)` to prevent deadlocks when consumed by UI threads.

**Related tests**: [HttpGetCallResultsTests.cs](AsyncSpark.Tests/HttpGetCall/HttpGetCallResultsTests.cs)

### 2. CancellationToken Threading

**Implementation**: [RemoteController.cs:26](AsyncSpark.Web/Controllers/Api/RemoteController.cs#L26), [AsyncMockService.cs:112](AsyncSpark/Services/AsyncMockService.cs#L112)

**Pattern**: CancellationToken passed from HTTP request through entire call chain for graceful cancellation.

**Test**: [CancellationPatternsControllerTests.cs](AsyncSpark.Tests/Controllers/CancellationPatternsControllerTests.cs)

### 3. Task.WhenAll for Parallel Execution

**Implementation**: [BulkCallsController.cs:62](AsyncSpark.Web/Controllers/BulkCallsController.cs#L62), [ConcurrencyPatternsController.cs:149](AsyncSpark.Web/Controllers/Api/ConcurrencyPatternsController.cs#L149)

**Pattern**: Execute multiple async operations concurrently and wait for all completions.

**Test**: [ConcurrencyPatternsControllerTests.cs](AsyncSpark.Tests/Controllers/ConcurrencyPatternsControllerTests.cs)

### 4. SemaphoreSlim for Throttling

**Implementation**: [BulkCallsController.cs:28](AsyncSpark.Web/Controllers/BulkCallsController.cs#L28)

**Pattern**: Limit concurrent operations with SemaphoreSlim to prevent resource exhaustion.

**Test**: Demonstrated in concurrency controller tests

### 5. HTTP Resilience with Polly 8

**Implementation**: [ResilienceExtensions.cs](AsyncSpark.Web/Extensions/ResilienceExtensions.cs)

**Pattern**: `AddStandardResilienceHandler` protects external HTTP calls, with retries disabled for writes and a separate circuit per host. The Polly demo page uses an explicit `ResiliencePipeline`.

**Test**: [RegisteredPipelineTests.cs](AsyncSpark.Tests/Resilience/RegisteredPipelineTests.cs) checks the configured behavior; [PollyResilienceTests.cs](AsyncSpark.Tests/Resilience/PollyResilienceTests.cs) demonstrates individual strategies

### 6. Decorator Pattern for Cross-Cutting Concerns

**Implementation**: [HttpGetCallServiceTelemetry.cs](AsyncSpark/HttpGetCall/HttpGetCallServiceTelemetry.cs), [Program.cs:74](AsyncSpark.Web/Program.cs#L74)

**Pattern**: Wrap services with decorators for logging, telemetry, caching without modifying business logic.

**Constitution**: Principle IV mandates decorator pattern for cross-cutting concerns

### 7. Fire-and-Forget with Safety

**Implementation**: [FireAndForgetUtility.cs](AsyncSpark/FireAndForget/FireAndForgetUtility.cs)

**Pattern**: Safely execute fire-and-forget tasks with exception handling and logging.

### 8. No Blocking Calls

**All Controllers**: Never use `.Result`, `.Wait()`, or `.GetAwaiter().GetResult()` - always `await`.

**Enforcement**: .editorconfig rule CA2007 treats missing async patterns as errors.

## Constitution-Driven Development

AsyncSpark uses a formalized constitution to enforce coding standards and architectural patterns.

**Constitution**: [.knowledge/governance/constitution.md](.knowledge/governance/constitution.md)

**Version**: 1.0.1 | **Ratified**: 2026-02-09

### Five Core Principles

1. **Modern .NET Standards**: .NET 10+, nullable reference types, implicit usings, file-scoped namespaces
2. **Async/Await Best Practices**: ConfigureAwait(false) in libraries, CancellationToken threading, no blocking calls
3. **Testing Standards**: MSTest + Moq, 80% code coverage enforced in CI/CD, AAA pattern
4. **Dependency Injection & Architecture**: Interface-based design, constructor injection with null validation, decorator pattern
5. **Resilience, Documentation & Logging**: Polly policies, XML documentation, structured logging with ILogger

### Automated Compliance

- **Site Audit**: `/devspark-site-audit` - Comprehensive codebase audit against constitution
- **PR Review**: `/devspark-pr-review` - Constitution-aware pull request reviews
- **CI/CD Enforcement**: GitHub Actions fails builds on coverage < 80% or async violations
- **Audit Reports**: New reports belong in `.devspark.work/audit/`.

**Verification**: See the [verification guide](.knowledge/guides/VERIFICATION_GUIDE.md) for the current build, dependency audit, test, and coverage requirements.

## API Documentation with ApiTestSpark

[ApiTestSpark](https://www.nuget.org/packages/ApiTestSpark) 3.0.0 reads the OpenAPI 3.2 document and provides a test form for every endpoint.

**Endpoints**:

- API Tester: `/api-test-spark/`
- OpenAPI Spec: `/openapi/v1.json`
- Live Demo: [async.makeboldspark.com/api-test-spark/](https://async.makeboldspark.com/api-test-spark/)

**Features**: Grouped and searchable endpoints, live request testing, response schemas, curl commands, request debug panel, markdown API doc builder

### API Endpoint Categories

- **Cancellation Patterns** (`/api/cancellation/*`) - Timeout, cancellation, linked tokens, cleanup patterns
- **Concurrency Patterns** (`/api/concurrency/*`) - Sequential vs parallel vs throttled execution comparisons
- **Remote Operations** (`/api/remote/*`) - Timeout and retry pattern demonstrations
- **Weather Patterns** (`/api/weather/*`) - Real OpenWeatherMap API integration with caching, retry, parallel calls
- **Health & Status** (`/health`, `/status`, `/api/status`) - Health checks, application status, build version

**Detailed Documentation**: [API_LEARNING_GUIDE.md](.knowledge/guides/API_LEARNING_GUIDE.md)

## Technology Stack

**Framework**: .NET 11.0

**Web**: ASP.NET Core MVC + Web API

**Testing**: MSTest 4.5.3, Moq 4.21.0, coverlet.collector 10.1.1 (80% coverage enforced)

**Resilience**: Microsoft.Extensions.Http.Resilience 11.1.0 (built on Polly 8)

**API Documentation**: ApiTestSpark 3.0.0, Microsoft.AspNetCore.OpenApi 11.0.1

**Azure**: Azure.Identity 1.17.1 (Key Vault integration)

**Markdown**: Westwind.AspNetCore.Markdown 3.41.0

**External API**: OpenWeatherMap

**Development Tools**: User Secrets, Docker support (Linux), npm integration for frontend assets, .editorconfig

### WebSpark NuGet Packages by Mark Hazleton

AsyncSpark is powered by open-source NuGet packages authored by [Mark Hazleton](https://markhazleton.com), [Make Bold Solutions](https://makeboldsolutions.com):

| Package | Version | Purpose |
| ------- | ------- | ------- |
| [WebSpark.HttpClientUtility](https://www.nuget.org/packages/WebSpark.HttpClientUtility) | 3.0.0 | Structured HTTP client with telemetry, caching, and resilience built on `IHttpClientFactory` |
| [WebSpark.Bootswatch](https://www.nuget.org/packages/WebSpark.Bootswatch) | 2.5.1 | 25+ Bootswatch Bootstrap themes with tag helper, cookie persistence, and light/dark mode |
| [WebSpark.HttpClientUtility.Crawler](https://www.nuget.org/packages/WebSpark.HttpClientUtility.Crawler) | latest | Async-first website crawler built on HttpClientUtility with CancellationToken support |

## Getting Started

### Prerequisites

- .NET 11 SDK
- Node.js 20+ (for npm build)
- (Optional) OpenWeatherMap API key for weather endpoints

### Quick Start

```bash
# Clone repository
git clone https://github.com/markhazleton/AsyncSpark.git
cd AsyncSpark

# Install npm dependencies
cd AsyncSpark.Web
npm ci

# Configure OpenWeatherMap API key (optional)
dotnet user-secrets set "OpenWeatherMapApiKey" "your-api-key-here"
cd ..

# Build solution
dotnet build --configuration Release

# Run tests with coverage
dotnet test --configuration Release --collect:"XPlat Code Coverage"

# Run web application
dotnet run --project AsyncSpark.Web
```

### Explore the Application

1. **API Tester**: Navigate to `https://localhost:5001/api-test-spark/`
2. **Test Endpoints**: Open **Host API Explorer**, select an endpoint, and send a request
3. **Health Check**: Visit `/health` for application health status
4. **Status Page**: Visit `/status` for build version and configuration

### Run Constitution Audit

```bash
# In Codex
/devspark-site-audit
```

Generates comprehensive audit report in `.devspark.work/audit/` validating:

- Async/await best practices compliance
- ConfigureAwait(false) usage in library code
- Code coverage percentages
- XML documentation coverage
- Dependency vulnerabilities
- Constitution principle adherence

## CI/CD Pipeline

**GitHub Actions**: [.github/workflows/main_asyncspark.yml](.github/workflows/main_asyncspark.yml)

**Build Steps**:

1. Checkout code
2. Setup .NET 11
3. Setup Node.js 24
4. Install npm dependencies (`npm ci`)
5. Build solution (`dotnet build`)
6. **Run tests with coverage collection**
7. **Validate 80% coverage threshold** (build fails if < 80%)
8. Create `artifacts/AsyncSpark.Web.zip` and its SHA-256 checksum
9. Upload the `AsyncSpark.Web-publish` artifact for manual deployment to an Azure VM

PRs run verification; successful non-PR runs also create the publish ZIP. No Azure login or automatic
deployment runs in GitHub Actions. To generate the ZIP locally:

```powershell
pwsh -NoProfile -File .github/scripts/publish-zip.ps1
```

See the [publish and manual VM deployment guide](.knowledge/guides/VERIFICATION_GUIDE.md#publish-zip-and-manual-azure-vm-deployment)
for runtime requirements, artifact download, deployment, and rollback.

**Enforcement**: The build fails below 80% coverage. Branch protection must require the build check before merging.

## DevSpark Development Workflow

DevSpark commands provide constitution-aware development assistance:

- `/devspark-constitution` - Create or update coding standards
- `/devspark-site-audit` - Comprehensive codebase audit
- `/devspark-pr-review` - Constitution-aware PR reviews
- `/devspark-specify` - Create feature specifications
- `/devspark-plan` - Generate implementation plans
- `/devspark-tasks` - Break down work into actionable tasks
- `/devspark-implement` - Execute tasks with validation
- `/devspark-quickfix` - Rapid fixes with constitution validation

**Entry points**: [.codex/prompts/](.codex/prompts/). Existing [SpecKit agents](.github/agents/) remain compatibility entry points for the matching DevSpark workflows.

Current guidance lives in `.knowledge/`, including the [API learning guide](.knowledge/guides/API_LEARNING_GUIDE.md). Active research lives in `.devspark.work/`. Completed reports and superseded tooling are retained under dated `.archive/` folders.

## Additional Resources

**WebSpark NuGet Packages** (by [Mark Hazleton](https://markhazleton.com), [Make Bold Solutions](https://makeboldsolutions.com)):

- [WebSpark.HttpClientUtility](https://www.nuget.org/packages/WebSpark.HttpClientUtility) - Structured HTTP client with telemetry and resilience
- [WebSpark.Bootswatch](https://www.nuget.org/packages/WebSpark.Bootswatch) - Bootswatch Bootstrap theme switcher for ASP.NET Core
- [WebSpark.HttpClientUtility.Crawler](https://www.nuget.org/packages/WebSpark.HttpClientUtility.Crawler) - Async website crawler utility

**Async Programming** — articles by [Mark Hazleton](https://markhazleton.com):

- [CancellationToken for Async Programming](https://markhazleton.com/blog/cancellation-token)
- [Decorator Pattern — Adding Telemetry to HttpClient](https://markhazleton.com/blog/decorator-pattern-http-client)
- [Concurrent Processing in C# — SemaphoreSlim & Task Parallelism](https://markhazleton.com/blog/concurrent-processing)
- [Fire and Forget for Enhanced Performance](https://markhazleton.com/blog/fire-and-forget-for-enhanced-performance)
- [RESTRunner — Building a DIY API Load Testing Tool](https://markhazleton.com/blog/rest-runner-building-your-own-api-load-tester)
- [TaskListProcessor — Enterprise Async Orchestration for .NET](https://markhazleton.com/blog/task-list-processor)
- [Await and UI Deadlocks](https://devblogs.microsoft.com/pfxteam/await-and-ui-and-deadlocks-oh-my/) - Microsoft
- [Stop Calling .Result](https://montemagno.com/c-sharp-developers-stop-calling-dot-result/) - James Montemagno

**Polly Resilience**:

- [Build resilient HTTP apps](https://learn.microsoft.com/en-us/dotnet/core/resilience/http-resilience) - Microsoft
- [Polly documentation](https://www.pollydocs.org/) - Including the v7 to v8 migration guide
- [Retry and Circuit Breaker Patterns](https://medium.com/@therealjordanlee/retry-circuit-breaker-patterns-in-c-with-polly-9aa24c5fe23a)

**API Documentation**:

- [ApiTestSpark](https://github.com/MarkHazleton/ApiTestSpark) - Embedded API testing workbench
- [Microsoft OpenAPI Docs](https://learn.microsoft.com/aspnet/core/fundamentals/openapi)

## License

MIT License - See [LICENSE.txt](LICENSE.txt) for details

## Author

**[Mark Hazleton](https://markhazleton.com)** — Solutions Architect, [Make Bold Solutions](https://makeboldsolutions.com)

GitHub: [@markhazleton](https://github.com/markhazleton)

Portfolio: [Make Bold Spark](https://makeboldspark.com)

---

**AsyncSpark** — Production-ready async patterns for .NET 11 | Part of [Make Bold Spark](https://makeboldspark.com) | Built by [Mark Hazleton](https://markhazleton.com), [Make Bold Solutions](https://makeboldsolutions.com)
