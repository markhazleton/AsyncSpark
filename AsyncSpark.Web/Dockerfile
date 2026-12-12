# Build from the repository root: docker build -f AsyncSpark.Web/Dockerfile -t asyncspark .
# See https://aka.ms/containerfastmode for how Visual Studio uses the "base" stage.

FROM mcr.microsoft.com/dotnet/aspnet:11.0 AS base
# Run without root. .NET images listen on 8080; put HTTPS in front of the container.
USER $APP_UID
WORKDIR /app
EXPOSE 8080

# The .NET SDK image has no Node.js, so the site's CSS and JavaScript are bundled here.
FROM node:24-slim AS assets
WORKDIR /src/AsyncSpark.Web
COPY AsyncSpark.Web/package.json AsyncSpark.Web/package-lock.json ./
RUN npm ci
COPY AsyncSpark.Web/build.js AsyncSpark.Web/webpack.config.js ./
COPY AsyncSpark.Web/src ./src
RUN npm run build

FROM mcr.microsoft.com/dotnet/sdk:11.0 AS build
WORKDIR /src
COPY NuGet.Config Directory.Build.props ./
COPY AsyncSpark.Web/AsyncSpark.Web.csproj AsyncSpark.Web/
COPY AsyncSpark.Weather/AsyncSpark.Weather.csproj AsyncSpark.Weather/
COPY AsyncSpark/AsyncSpark.csproj AsyncSpark/
RUN dotnet restore AsyncSpark.Web/AsyncSpark.Web.csproj
COPY . .
COPY --from=assets /src/AsyncSpark.Web/wwwroot ./AsyncSpark.Web/wwwroot

FROM build AS publish
RUN dotnet publish AsyncSpark.Web/AsyncSpark.Web.csproj -c Release -o /app/publish --no-restore -p:UseAppHost=false -p:SkipNpmBuild=true

FROM base AS final
WORKDIR /app
COPY --from=publish /app/publish .
ENTRYPOINT ["dotnet", "AsyncSpark.Web.dll"]
