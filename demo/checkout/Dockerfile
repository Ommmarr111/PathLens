# Checkout demo app image (Guidelines §13, §14).
# Build context: /demo/checkout
# Same pinned base images as the back-end (decisions.md D-008).

FROM mcr.microsoft.com/dotnet/sdk:10.0.404-alpine3.24 AS build
WORKDIR /src

# Restore first, using only the files that affect restore, so this layer is cached.
COPY global.json Directory.Build.props ./
COPY src/Checkout/Checkout.csproj src/Checkout/
RUN dotnet restore src/Checkout/Checkout.csproj

COPY src/ src/
RUN dotnet publish src/Checkout/Checkout.csproj -c Release -o /app/publish --no-restore

FROM mcr.microsoft.com/dotnet/aspnet:10.0.15-alpine3.24 AS runtime
WORKDIR /app

COPY --from=build /app/publish ./

# Non-root user provided by the official .NET images.
USER $APP_UID

# The official .NET images listen on 8080 by default.
EXPOSE 8080

HEALTHCHECK --interval=30s --timeout=3s --start-period=10s --retries=3 \
  CMD wget -q -O /dev/null http://localhost:8080/health || exit 1

ENTRYPOINT ["dotnet", "Checkout.dll"]
