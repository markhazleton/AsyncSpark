# Running AsyncSpark on Replit

This repository targets .NET 11 and includes an ASP.NET Core web app in
`AsyncSpark.Web`.

## Run the web app

The Replit workflow starts the web app on port 5000:

```bash
ASPNETCORE_URLS=http://0.0.0.0:5000 ASPNETCORE_ENVIRONMENT=Development dotnet run --project AsyncSpark.Web --no-launch-profile
```

The project also uses Node.js 20 to build its web assets. Install the locked
dependencies from the web project before building:

```bash
cd AsyncSpark.Web
npm ci
cd ..
dotnet build AsyncSpark.sln --configuration Release
```

Open the app preview at `/`. The health endpoint is `/health`, and the interactive
API tester is available at `/api-test-spark/`.

`OpenWeatherMapApiKey` is optional for startup. Weather API calls need a valid
key supplied through the Replit Secrets tool under that exact name.
