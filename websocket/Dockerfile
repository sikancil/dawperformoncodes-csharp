# =============================================================================
# DAWPerformOnCodes C# WebSocket - Dockerfile for Fly.io Deployment
# =============================================================================
# ASP.NET Core 8.0 SignalR WebSocket Server
# INTERNAL_PORT: 15100
# =============================================================================

# =============================================================================
# BASE IMAGE
# =============================================================================
FROM mcr.microsoft.com/dotnet/aspnet:8.0 AS base
WORKDIR /app
EXPOSE 15100

# =============================================================================
# BUILD IMAGE
# =============================================================================
FROM mcr.microsoft.com/dotnet/sdk:8.0 AS build
WORKDIR /src

# Copy project file and restore dependencies
COPY "websocket/websocket.csproj" .
RUN dotnet restore "websocket/websocket.csproj"

# Copy all source files
COPY . .

# Build project
WORKDIR "/src/websocket"
RUN dotnet build "websocket.csproj" -c Release -o /app/build

# =============================================================================
# PUBLISH IMAGE
# =============================================================================
FROM build AS publish
RUN dotnet publish "websocket.csproj" -c Release -o /app/publish /p:UseAppHost=false

# =============================================================================
# FINAL IMAGE
# =============================================================================
FROM base AS final
WORKDIR /app

# Copy published application
COPY --from=publish /app/publish .

# Start the application
ENTRYPOINT ["dotnet", "websocket.dll"]

# =============================================================================
# DEPLOYMENT NOTES
# =============================================================================
# 1. This Dockerfile uses SignalR for WebSocket communication
# 2. Internal port is 15100 (configured in fly.toml)
# 3. WebSocket endpoint: /chathub
# 4. For production, consider adding authentication middleware
# =============================================================================
