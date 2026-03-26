# =============================================================================
# DAWPerformOnCodes C# REST API - Dockerfile for Fly.io Deployment
# =============================================================================
# ASP.NET Core 8.0 Web API
# Minimal APIs with SQLite database
# INTERNAL_PORT: 15000
# =============================================================================

# =============================================================================
# BASE IMAGE
# =============================================================================
FROM mcr.microsoft.com/dotnet/aspnet:8.0 AS base
WORKDIR /app
EXPOSE 15000

# =============================================================================
# BUILD IMAGE
# =============================================================================
FROM mcr.microsoft.com/dotnet/sdk:8.0 AS build
WORKDIR /src

# Copy project file and restore dependencies
COPY "rest_api/rest_api.csproj" .
RUN dotnet restore "rest_api/rest_api.csproj"

# Copy all source files
COPY . .

# Build project
WORKDIR "/src/rest_api"
RUN dotnet build "rest_api.csproj" -c Release -o /app/build

# =============================================================================
# PUBLISH IMAGE
# =============================================================================
FROM build AS publish
RUN dotnet publish "rest_api.csproj" -c Release -o /app/publish /p:UseAppHost=false

# =============================================================================
# FINAL IMAGE
# =============================================================================
FROM base AS final
WORKDIR /app

# Copy published application
COPY --from=publish /app/publish .

# Copy Database migrations and seeders (SQLite)
# These will be in the output directory due to .csproj configuration
# Database data will be stored in /data directory (mounted volume)

# Create data directory for database
RUN mkdir -p /data

# Set environment variable for database connection string
# NOTE: This can be overridden by fly.toml Database__ConnectionString
ENV Database__ConnectionString="Data Source=/data/restapi.db"

# Start the application
ENTRYPOINT ["dotnet", "rest_api.dll"]

# =============================================================================
# DEPLOYMENT NOTES
# =============================================================================
# 1. This Dockerfile uses SQLite (Microsoft.Data.Sqlite package)
# 2. Database file will be stored in /data (mount a volume for persistence)
# 3. Migrations and seeders run automatically on startup (see DatabaseSetup.cs)
# 4. Internal port is 15000 (configured in fly.toml and appsettings.json)
# =============================================================================
