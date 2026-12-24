# Build stage
FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
WORKDIR /src

# Copy project files first for Docker layer caching
COPY src/NtuAsset.Domain/NtuAsset.Domain.csproj src/NtuAsset.Domain/
COPY src/NtuAsset.Application/NtuAsset.Application.csproj src/NtuAsset.Application/
COPY src/NtuAsset.Infrastructure/NtuAsset.Infrastructure.csproj src/NtuAsset.Infrastructure/
COPY src/NtuAsset.Api/NtuAsset.Api.csproj src/NtuAsset.Api/

RUN dotnet restore src/NtuAsset.Api/NtuAsset.Api.csproj

# Copy full backend source and publish
COPY src/ src/
RUN dotnet publish src/NtuAsset.Api/NtuAsset.Api.csproj -c Release -o /app/publish --no-restore

# Runtime stage
FROM mcr.microsoft.com/dotnet/aspnet:10.0 AS runtime
WORKDIR /app

# Fonts & curl for QuestPDF Vietnamese rendering and Docker healthcheck
RUN apt-get update && apt-get install -y --no-install-recommends \
    curl \
    fontconfig \
    fonts-dejavu-core \
    && rm -rf /var/lib/apt/lists/*

ENV ASPNETCORE_URLS=http://+:8080
ENV TZ=Asia/Ho_Chi_Minh

COPY --from=build /app/publish .
RUN mkdir -p /app/App_Data/minutes && chown -R $APP_UID:$APP_UID /app/App_Data

USER $APP_UID

EXPOSE 8080

HEALTHCHECK --interval=10s --timeout=5s --start-period=20s --retries=6 \
    CMD curl -fsS http://localhost:8080/api/health || exit 1

ENTRYPOINT ["dotnet", "NtuAsset.Api.dll"]
