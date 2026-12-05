FROM mcr.microsoft.com/dotnet/sdk:8.0 AS source
WORKDIR /source
COPY global.json Directory.Build.props Directory.Packages.props NuGet.Config ./
COPY src/ src/

FROM source AS api-build
RUN dotnet publish src/Bookings.Api/Bookings.Api.csproj -c Release -o /app

FROM source AS worker-build
RUN dotnet publish src/Bookings.Notifications.Worker/Bookings.Notifications.Worker.csproj -c Release -o /app

FROM mcr.microsoft.com/dotnet/aspnet:8.0 AS runtime
RUN apt-get update && apt-get install -y --no-install-recommends curl \
    && rm -rf /var/lib/apt/lists/*
WORKDIR /app

FROM runtime AS api
COPY --from=api-build /app .
USER $APP_UID
ENTRYPOINT ["dotnet", "Bookings.Api.dll"]

FROM runtime AS worker
COPY --from=worker-build /app .
USER $APP_UID
ENTRYPOINT ["dotnet", "Bookings.Notifications.Worker.dll"]
