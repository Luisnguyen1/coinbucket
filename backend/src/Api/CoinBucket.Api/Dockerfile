# syntax=docker/dockerfile:1
# CoinBucket API image (FND-008).
#
# Build (from the backend/ directory, which is the Docker context):
#   docker build -f src/Api/CoinBucket.Api/Dockerfile -t coinbucket-api .
# Run (all secrets via environment variables; see the required env list below):
#   docker run --rm -p 8080:8080 \
#     -e ConnectionStrings__Database='<host=...;database=...;username=...;password=...>' \
#     -e ConnectionStrings__Redis='<host:port>' \
#     -e Jwt__SigningKey='<secret>' \
#     -e Database__MigrateOnStartup=true \
#     coinbucket-api
#
# Migrations: EF Core migrations for every module are applied at startup when
# Database:MigrateOnStartup=true (see Program.cs). The staging deploy workflow runs migrations as a separate
# gated step before the app rolls out by starting this image once with Database__MigrateOnStartup=true.

FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
ARG TARGETARCH
WORKDIR /src

# Restore layer: copy build metadata + sources. Central package management (Directory.Packages.props)
# and shared props must be present for restore.
COPY Directory.Build.props Directory.Packages.props ./
COPY src/ ./src/
RUN dotnet restore src/Api/CoinBucket.Api/CoinBucket.Api.csproj -a $TARGETARCH

# Publish Release bits.
RUN dotnet publish src/Api/CoinBucket.Api/CoinBucket.Api.csproj -c Release --no-restore -o /app -a $TARGETARCH

FROM mcr.microsoft.com/dotnet/aspnet:10.0 AS final
WORKDIR /app

# curl for the container HEALTHCHECK (aspnet images ship without it).
RUN apt-get update \
    && apt-get install -y --no-install-recommends curl \
    && rm -rf /var/lib/apt/lists/*

COPY --from=build /app ./

# Non-root (user 1654 'app' defined by the base image) and the standard ASP.NET_CORE port.
ENV ASPNETCORE_ENVIRONMENT=Production \
    ASPNETCORE_HTTP_PORTS=8080
USER $APP_UID
EXPOSE 8080

# Liveness probe only: readiness (Postgres+Redis) is exposed at /health/ready for the orchestrator.
HEALTHCHECK --interval=30s --timeout=5s --start-period=15s --retries=3 \
    CMD curl -fsS http://localhost:8080/health || exit 1
