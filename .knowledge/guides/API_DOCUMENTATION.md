---
id: asyncspark-api-documentation
type: authoritative-reference
title: API Documentation with ApiTestSpark
source_of_truth:
  - AsyncSpark.Web/Extensions/ApiDocumentationExtensions.cs
  - AsyncSpark.Web/AsyncSpark.Web.csproj
---

# API Documentation with ApiTestSpark

AsyncSpark.Web generates its OpenAPI document with `Microsoft.AspNetCore.OpenApi` and serves
[ApiTestSpark](https://www.nuget.org/packages/ApiTestSpark), a lightweight API tester that reads it.

| Address | Purpose |
|---|---|
| `/api-test-spark/` | ApiTestSpark home |
| `/api-test-spark/host-api` | Browse and test AsyncSpark endpoints |
| `/api-test-spark/api-docs` | Capture live responses and export markdown |
| `/openapi/v1.json` | OpenAPI document |
| `/scalar/...` | Permanent redirect that keeps older links working |

Live site: [async.makeboldspark.com/api-test-spark/](https://async.makeboldspark.com/api-test-spark/)

## Test an endpoint

1. Open `/api-test-spark/host-api`.
2. Type part of the path, such as `with-timeout`, in the filter box, or expand a group.
3. Select the endpoint, adjust its parameters, and send the request.
4. Use the debug panel to see the status, duration, and curl command.

ApiTestSpark 3.0.0 has no links to individual endpoints. Pages that point to a specific example link to
the tester and name the endpoint.

## Configuration

The setup is in `AsyncSpark.Web/Extensions/ApiDocumentationExtensions.cs`:

```csharp
app.MapApiTestSpark(options =>
{
    options.OpenApiUrl = "/openapi/v1.json";
    options.EnableDemoIntegrations = false;
    options.AllowAllEnvironments = true;
});
```

### Production exposure

ApiTestSpark runs only in Development by default, and its documentation advises against exposing it to
the public internet. AsyncSpark enables it everywhere because it is a public demo whose visitors are
meant to call these endpoints. ApiTestSpark logs a warning at startup in Production; that is expected.

While the tester is public:

- Do not enable `EnableRemoteCallProxy` or add `RemoteApiProfiles`. They let visitors send requests through this server.
- Do not put credentials in `DefaultHeaders`. The configuration endpoint returns them to every visitor.
- An integration test checks that no profiles or default headers are exposed and that the proxy is off.

Apps that are not public demos should keep the Development-only default or set `RequireAuthenticatedUser`.

## Describe endpoints

- **Comments:** XML `<summary>`, `<param>`, and `<response>` comments appear in the tester.
- **Groups:** use `"Group: Label"` tags, for example `[Tags("1. Async Basics: Weather")]`. Without the colon,
  ApiTestSpark treats the last word of the tag as a separate label and shortens the group name.
- **API description:** `document.Info.Description` supports basic markdown. HTML and links appear as plain text.

## Troubleshooting

- **No endpoints:** confirm that `/openapi/v1.json` returns JSON and that `OpenApiUrl` matches it.
- **404 at `/api-test-spark/`:** check `AllowAllEnvironments` or `Environments`.
- **Missing descriptions:** confirm `GenerateDocumentationFile` is `True` and rebuild.

See the [API learning guide](API_LEARNING_GUIDE.md) for endpoint walkthroughs.
