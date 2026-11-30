# Production image for the .NET API (multi-arch: builds natively on x64 and ARM64 servers).
#   runtime  (default): the API, non-root, on the ASP.NET runtime image
#   migrator          : applies EF Core migrations once and exits (docker compose run --rm migrator)
FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
WORKDIR /src
ENV DOTNET_CLI_TELEMETRY_OPTOUT=1 DOTNET_NOLOGO=1

# Restore first so package downloads are cached across source changes.
COPY TravelApp.Domain/TravelApp.Domain.csproj TravelApp.Domain/
COPY TravelApp.Application/TravelApp.Application.csproj TravelApp.Application/
COPY TravelApp.Infrastructure/TravelApp.Infrastructure.csproj TravelApp.Infrastructure/
COPY TravelApp.Api/TravelApp.Api.csproj TravelApp.Api/
RUN dotnet restore TravelApp.Api/TravelApp.Api.csproj

COPY TravelApp.Domain/ TravelApp.Domain/
COPY TravelApp.Application/ TravelApp.Application/
COPY TravelApp.Infrastructure/ TravelApp.Infrastructure/
COPY TravelApp.Api/ TravelApp.Api/
RUN dotnet publish TravelApp.Api/TravelApp.Api.csproj -c Release -o /out/api --no-restore /p:UseAppHost=false

# A self-contained migration bundle: applies pending migrations to ConnectionStrings__Default.
RUN dotnet tool install --global dotnet-ef --version "10.*"
ENV PATH="${PATH}:/root/.dotnet/tools"
# Building it starts the app's configuration, which needs some connection string; the real one is
# passed when the bundle runs (--connection).
RUN ConnectionStrings__Default="Host=build;Database=build" \
    dotnet ef migrations bundle --project TravelApp.Infrastructure --startup-project TravelApp.Api \
      --configuration Release --output /out/efbundle --force

FROM mcr.microsoft.com/dotnet/aspnet:10.0 AS runtime-base
# curl: health check. tzdata/ICU ship with the Debian image (agency time zones, culture formatting).
RUN apt-get update && apt-get install -y --no-install-recommends curl && rm -rf /var/lib/apt/lists/*
ENV ASPNETCORE_HTTP_PORTS=5000 DOTNET_RUNNING_IN_CONTAINER=true

FROM runtime-base AS migrator
WORKDIR /app
COPY --from=build /out/api/appsettings*.json ./
COPY --from=build /out/efbundle ./efbundle
USER app
ENTRYPOINT ["./efbundle"]

FROM runtime-base AS runtime
WORKDIR /app
# Media files and the encryption keys live in volumes owned by the non-root user.
RUN mkdir -p /data/media /var/dataprotection-keys && chown -R app:app /data /var/dataprotection-keys
COPY --from=build /out/api ./
USER app
EXPOSE 5000
HEALTHCHECK --interval=15s --timeout=5s --start-period=40s --retries=8 CMD curl -fsS http://127.0.0.1:5000/health > /dev/null || exit 1
ENTRYPOINT ["dotnet", "TravelApp.Api.dll"]
