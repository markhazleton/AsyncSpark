# AsyncSpark Copilot Instructions

## Constitution Compliance (MANDATORY)

**BEFORE making ANY code changes**, you MUST review and comply with the AsyncSpark Constitution located at `/.knowledge/governance/constitution.md`.

All code generation, modifications, and refactoring MUST adhere to the following principles:

### I. Modern .NET Standards
- Target .NET 10+ with nullable reference types and implicit usings enabled
- Use modern C# features (primary constructors, file-scoped namespaces)

### II. Async/Await Best Practices
- Use `.ConfigureAwait(false)` in all library code
- Always accept and thread `CancellationToken` through async operations
- NEVER use `.Result`, `.Wait()`, or `.GetAwaiter().GetResult()`

### III. Testing Standards
- Include unit tests using MSTest framework and Moq for all new features
- Maintain minimum 80% code coverage
- Follow Arrange-Act-Assert (AAA) pattern

### IV. Dependency Injection & Architecture
- All services MUST implement interfaces
- Use constructor injection with null validation
- Apply decorator pattern for cross-cutting concerns (logging, caching, telemetry)

### V. Resilience, Documentation & Logging
- Use Polly for all external HTTP calls with retry and timeout policies
- Include XML documentation (`/// <summary>`) for all public APIs
- Use structured logging with `ILogger<T>`

### Security & Observability
- Use User Secrets for local development, never commit secrets
- Validate and sanitize all user input
- Include health check endpoints
- Generate OpenAPI specs and serve them through ApiTestSpark

## Code Review Checklist

When generating or modifying code, verify:
- [ ] Constitution principles I-V are followed
- [ ] Nullable reference types are properly handled
- [ ] Async methods use ConfigureAwait(false) and CancellationToken
- [ ] Services implement interfaces and use constructor injection
- [ ] XML documentation is included for public APIs
- [ ] Appropriate logging is added with structured parameters
- [ ] Unit tests are included or updated
- [ ] No secrets or sensitive data are hardcoded

## Documentation Organization

All generated documentation MUST follow this structure:
- **Current governance and knowledge**: `/.knowledge/` (constitution in `governance/`)
- **Published guides**: `/.knowledge/guides/`
- **Active research, session notes, plans, audits, and reviews**: `/.devspark.work/`
- **Team and personal customizations**: `/.devspark.work/`; stock framework files remain in `/.devspark/`
- **Completed or superseded artifacts**: `/.archive/{YYYY-MM-DD}/`
- **Project overview**: Root `README.md`

Use `/devspark-<command>` workflows. Existing `/speckit.<command>` agent entry points resolve the matching DevSpark prompt through personal overrides, team overrides, then stock defaults.

## Azure Development

- @azure Rule - Use Azure Best Practices: When generating code for Azure, running terminal commands for Azure, or performing operations related to Azure, invoke your `azure_development-get_best_practices` tool if available.

## Reference Links

- Constitution: `/.knowledge/governance/constitution.md`
- Spec Template: `/.devspark/templates/spec-template.md`
- Plan Template: `/.devspark/templates/plan-template.md`
- Tasks Template: `/.devspark/templates/tasks-template.md`
