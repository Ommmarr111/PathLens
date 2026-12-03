# PathLens back-end image (Guidelines §13).
# Build context: /backend
# Base images are pinned to exact tags. Alpine is used for the runtime image
# because its BusyBox provides `wget` for the HEALTHCHECK (see /docs/decisions.md D-008).

FROM mcr.microsoft.com/dotnet/sdk:10.0.404-alpine3.24 AS build
WORKDIR /src

# Restore first, using only the files that affect restore, so this layer is cached.
COPY global.json Directory.Build.props ./
COPY src/PathLens.Domain/PathLens.Domain.csproj src/PathLens.Domain/
COPY src/PathLens.Application/PathLens.Application.csproj src/PathLens.Application/
COPY src/PathLens.Infrastructure/PathLens.Infrastructure.csproj src/PathLens.Infrastructure/
COPY src/PathLens.Api/PathLens.Api.csproj src/PathLens.Api/
RUN dotnet restore src/PathLens.Api/PathLens.Api.csproj

COPY src/ src/
COPY config/ config/
RUN dotnet publish src/PathLens.Api/PathLens.Api.csproj -c Release -o /app/publish --no-restore

FROM mcr.microsoft.com/dotnet/aspnet:10.0.15-alpine3.24 AS runtime
WORKDIR /app

COPY --from=build /app/publish ./
# Metric catalogue: baked in, can be replaced with a volume at /app/config.
COPY config/ ./config/

# Non-root user provided by the official .NET images.
USER $APP_UID

# The official .NET images listen on 8080 by default.
EXPOSE 8080

HEALTHCHECK --interval=30s --timeout=3s --start-period=10s --retries=3 \
  CMD wget -q -O /dev/null http://localhost:8080/healthz || exit 1

ENTRYPOINT ["dotnet", "PathLens.Api.dll"]
