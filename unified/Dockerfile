# =============================================================================
# DAW Perform On-Codes C# Unified - Dockerfile for Single Container Deployment
# =============================================================================
# Multi-stage build that creates a single container running:
# - Nginx web server (port 13080, external)
# - .NET REST API (port 15000, internal only)
# - .NET WebSocket AI Service (port 15100, internal only)
# - s6-overlay for process management
# =============================================================================
# Based on vuejs_expressjs unified deployment architecture
# Adapted for .NET 8 with s6-overlay instead of PM2
# =============================================================================

# =============================================================================
# STAGE 1: Build Vue Frontend
# =============================================================================
FROM node:22-alpine AS frontend-builder

LABEL stage="frontend-builder"
LABEL build_timestamp="2026-03-26-v6-fixed-health-check"

# Install build dependencies
RUN apk add --no-cache python3 py3-setuptools make g++

WORKDIR /app

# Copy frontend source code
COPY vue_frontend/package*.json ./

# Install dependencies
RUN npm ci

# Copy all frontend source code
COPY vue_frontend/ ./

# Create unified environment configuration for production build
# Cache buster: v4 - fixed trailing slash and AI validation
RUN rm -f .env .env.production && \
    echo "VITE_API_URL=/api" > .env.production && \
    echo "VITE_HUB_URL=/chathub" >> .env.production && \
    echo "VITE_WITH_CREDENTIALS=same-origin" >> .env.production && \
    echo "VITE_IDLE_TIMEOUT_SECONDS=300" >> .env.production && \
    echo "Environment configured for unified same-origin deployment v4" && \
    echo "# Cache buster: $(date +%s)"

# Build the Vue application for production
RUN npm run build

# =============================================================================
# STAGE 2: Build .NET REST API
# =============================================================================
FROM mcr.microsoft.com/dotnet/sdk:8.0 AS rest-api-builder

LABEL stage="rest-api-builder"

WORKDIR /src

# Copy shared project first (referenced by REST API)
COPY shared/shared.csproj ./shared/shared.csproj

# Copy project file and restore dependencies
COPY rest_api/rest_api.csproj .
RUN dotnet restore "rest_api.csproj"

# Copy all source files including shared
COPY shared/ ./shared/
COPY rest_api/ ./rest_api/

# Build project
WORKDIR "/src/rest_api"
RUN dotnet build "rest_api.csproj" -c Release -o /app/build

# Publish project
RUN dotnet publish "rest_api.csproj" -c Release -o /app/publish /p:UseAppHost=false

# =============================================================================
# STAGE 3: Build .NET WebSocket Service
# =============================================================================
FROM mcr.microsoft.com/dotnet/sdk:8.0 AS websocket-builder

LABEL stage="websocket-builder"
LABEL build_timestamp="2026-03-26-v2-fixed-validation"

WORKDIR /src

# Copy shared project first (referenced by WebSocket)
COPY shared/shared.csproj ./shared/shared.csproj

# Copy project file and restore dependencies
COPY websocket/websocket.csproj .
RUN dotnet restore "websocket.csproj"

# Copy all source files including shared
COPY shared/ ./shared/
COPY websocket/ ./websocket/

# Build project
WORKDIR "/src/websocket"
RUN dotnet build "websocket.csproj" -c Release -o /app/build

# Publish project
RUN dotnet publish "websocket.csproj" -c Release -o /app/publish /p:UseAppHost=false

# =============================================================================
# STAGE 4: Production Image - Unified Container with s6-overlay
# =============================================================================
FROM debian:bookworm-slim AS production

LABEL stage="production"
LABEL maintainer="DAW Perform On-Codes Team"
LABEL description="Unified container with Vue.js frontend + .NET REST API + .NET WebSocket + s6-overlay"

# =============================================================================
# INSTALL SYSTEM DEPENDENCIES
# =============================================================================
# Install nginx, .NET runtime, curl, xz-utils, and s6-overlay
RUN apt-get update && apt-get install -y \
    nginx \
    curl \
    wget \
    ca-certificates \
    xz-utils \
    && rm -rf /var/lib/apt/lists/*

# Install .NET 8 runtime for Debian
# Use the official Microsoft Debian packages
RUN wget https://packages.microsoft.com/config/debian/12/packages-microsoft-prod.deb -O /tmp/packages-microsoft-prod.deb && \
    dpkg -i /tmp/packages-microsoft-prod.deb && \
    rm /tmp/packages-microsoft-prod.deb && \
    apt-get update && \
    apt-get install -y -qq \
    aspnetcore-runtime-8.0 \
    dotnet-runtime-8.0 \
    && rm -rf /var/lib/apt/lists/*

# Install s6-overlay for process management
# Extract BOTH noarch and arch-specific tarballs in correct order
RUN S6_OVERLAY_VERSION=v3.2.2.0 && \
    wget -q https://github.com/just-containers/s6-overlay/releases/download/${S6_OVERLAY_VERSION}/s6-overlay-noarch.tar.xz -O /tmp/s6-overlay-noarch.tar.xz && \
    wget -q https://github.com/just-containers/s6-overlay/releases/download/${S6_OVERLAY_VERSION}/s6-overlay-x86_64.tar.xz -O /tmp/s6-overlay-x86_64.tar.xz && \
    tar -C / -Jxpf /tmp/s6-overlay-noarch.tar.xz && \
    tar -C / -Jxpf /tmp/s6-overlay-x86_64.tar.xz && \
    rm /tmp/s6-overlay-noarch.tar.xz /tmp/s6-overlay-x86_64.tar.xz

# =============================================================================
# CREATE DIRECTORY STRUCTURE
# =============================================================================
RUN mkdir -p \
    /app/rest-api \
    /app/websocket \
    /usr/share/nginx/html \
    /etc/s6/sv \
    /etc/nginx/conf.d \
    /var/log/s6 \
    /var/log/nginx \
    /run/nginx \
    /data

WORKDIR /app

# =============================================================================
# COPY .NET APPLICATIONS
# =============================================================================
# Copy published REST API
COPY --from=rest-api-builder /app/publish /app/rest-api/

# Copy published WebSocket service
COPY --from=websocket-builder /app/publish /app/websocket/

# Copy .env files for development (production uses System ENV)
COPY rest_api/.env.example /app/rest-api/.env.example
COPY rest_api/.env.development /app/rest-api/.env.development
COPY websocket/.env.example /app/websocket/.env.example
COPY websocket/.env.development /app/websocket/.env.development

# =============================================================================
# COPY FRONTEND BUILD ARTIFACTS
# =============================================================================
COPY --from=frontend-builder /app/dist /usr/share/nginx/html

# =============================================================================
# COPY CONFIGURATION FILES
# =============================================================================
# Copy s6 service scripts (not used with custom startup script, but keeping for reference)
COPY unified/csharp/s6/services /etc/s6/sv

# Copy nginx configuration
COPY unified/csharp/nginx-dawperformoncodes.conf /etc/nginx/conf.d/default.conf

# =============================================================================
# CREATE LOG DIRECTORIES
# =============================================================================
RUN mkdir -p /var/log/nginx /var/log/s6 /run/nginx /data && \
    touch /var/log/nginx/access.log /var/log/nginx/error.log && \
    chmod 644 /var/log/nginx/*.log

# =============================================================================
# ENVIRONMENT VARIABLES
# =============================================================================
ENV NODE_ENV=production \
    ASPNETCORE_ENVIRONMENT=production \
    API_PORT=15000 \
    WS_PORT=15100 \
    VUE_FRONTEND_PORT=15173 \
    AI__ProviderBaseUrl=http://localhost:11434 \
    AI__ProviderModel=llama3.2:3b \
    AI__ProviderApiKey=

# =============================================================================
# EXPOSE PORTS
# =============================================================================
EXPOSE 15173

# =============================================================================
# HEALTH CHECK
# =============================================================================
HEALTHCHECK --interval=30s --timeout=10s --start-period=40s --retries=3 \
    CMD curl -f http://127.0.0.1:15173/health || exit 1

# =============================================================================
# CUSTOM STARTUP SCRIPT
# =============================================================================
# Startup script with per-service environment variable configuration
# .NET apps use ASPNETCORE_URLS to override Kestrel configuration
# This allows multiple .NET apps to run in the same container with different ports
# Note: We explicitly unset Kestrel__Endpoints__Http__Url to prevent override
RUN echo '#!/bin/sh' > /start.sh && \
    echo '# Startup script - services start independently' >> /start.sh && \
    echo '' >> /start.sh && \
    echo '# Start .NET REST API on port 15000' >> /start.sh && \
    echo 'cd /app/rest-api && unset Kestrel__Endpoints__Http__Url && ASPNETCORE_URLS=http://127.0.0.1:15000 dotnet rest_api.dll &' >> /start.sh && \
    echo 'API_PID=$!' >> /start.sh && \
    echo '' >> /start.sh && \
    echo '# Start .NET WebSocket service on port 15100 (may fail if AI config missing)' >> /start.sh && \
    echo 'cd /app/websocket && unset Kestrel__Endpoints__Http__Url && ASPNETCORE_URLS=http://127.0.0.1:15100 dotnet websocket.dll &' >> /start.sh && \
    echo 'WS_PID=$! || true' >> /start.sh && \
    echo '' >> /start.sh && \
    echo '# Start nginx (critical - must start for frontend to work)' >> /start.sh && \
    echo 'nginx -g "daemon off;" &' >> /start.sh && \
    echo 'NGINX_PID=$!' >> /start.sh && \
    echo '' >> /start.sh && \
    echo '# Wait for nginx (critical service)' >> /start.sh && \
    echo 'wait $NGINX_PID' >> /start.sh && \
    chmod +x /start.sh

CMD ["/start.sh"]

# =============================================================================
# DEPLOYMENT NOTES
# =============================================================================
# 1. This Dockerfile creates a unified container with:
#    - Nginx serving Vue.js static files on port 13080
#    - .NET REST API running internally on port 15000
#    - .NET WebSocket service running internally on port 15100
#    - s6-overlay managing all processes
#
# 2. Services are managed by s6-overlay:
#    - /etc/s6/sv/nginx - Nginx web server
#    - /etc/s6/sv/rest-api - .NET REST API
#    - /etc/s6/sv/websocket - .NET WebSocket service
#
# 3. Configuration priority (LOWEST → HIGHEST):
#    - appsettings.json (base defaults)
#    - appsettings.{Environment}.json
#    - .env (global/static values)
#    - .env.{Environment} (environment-specific)
#    - System Environment Variables (HIGHEST priority)
#
# 4. For Fly.io deployment:
#    - Set non-secret values in fly.toml [env] section
#    - Set secret values via: flyctl secrets set VARIABLE_NAME=value
#    - System Environment Variables override all .env files
#
# 5. Port mappings:
#    - 13080: External (Nginx + Vue.js SPA)
#    - 15000: Internal (.NET REST API)
#    - 15100: Internal (.NET WebSocket)
# =============================================================================
