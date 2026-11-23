# syntax=docker/dockerfile:1
# CoinBucket API image. Build context must be the backend/ directory:
#   docker build -t coinbucket-api -f backend/Dockerfile backend
# Runs the modular-monolith API host (all modules in-process) on port 8080.

FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
WORKDIR /src

# Restore the whole solution so module projects are available.
COPY CoinBucket.slnx Directory.Build.props Directory.Packages.props ./
COPY src/ ./src/
RUN dotnet restore src/Api/CoinBucket.Api/CoinBucket.Api.csproj

WORKDIR /src/src/Api/CoinBucket.Api
RUN dotnet publish -c Release -o /app --no-restore

FROM mcr.microsoft.com/dotnet/aspnet:10.0 AS final
WORKDIR /app
COPY --from=build /app ./
ENV ASPNETCORE_URLS=http://+:8080
EXPOSE 8080
ENTRYPOINT ["dotnet", "CoinBucket.Api.dll"]
