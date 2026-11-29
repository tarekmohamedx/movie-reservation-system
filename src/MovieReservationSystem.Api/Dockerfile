# syntax=docker/dockerfile:1

# ---- build ----
FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
WORKDIR /src

# Restore against the csproj files first so code changes do not bust the NuGet layer.
COPY src/MovieReservationSystem.Api/MovieReservationSystem.Api.csproj src/MovieReservationSystem.Api/
COPY src/MovieReservationSystem.Core/MovieReservationSystem.Core.csproj src/MovieReservationSystem.Core/
COPY src/MovieReservationSystem.Infrastructure/MovieReservationSystem.Infrastructure.csproj src/MovieReservationSystem.Infrastructure/
RUN dotnet restore src/MovieReservationSystem.Api/MovieReservationSystem.Api.csproj

COPY src/ src/
RUN dotnet publish src/MovieReservationSystem.Api/MovieReservationSystem.Api.csproj \
    -c Release -o /app/publish /p:UseAppHost=false

# ---- runtime ----
FROM mcr.microsoft.com/dotnet/aspnet:10.0 AS runtime
WORKDIR /app

# curl is only needed by the compose healthcheck.
RUN apt-get update \
    && apt-get install -y --no-install-recommends curl \
    && rm -rf /var/lib/apt/lists/*

ENV ASPNETCORE_URLS=http://+:8080 \
    ASPNETCORE_ENVIRONMENT=Production \
    DOTNET_RUNNING_IN_CONTAINER=true

COPY --from=build /app/publish .
EXPOSE 8080
USER app
ENTRYPOINT ["dotnet", "MovieReservationSystem.Api.dll"]
