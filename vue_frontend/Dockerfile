# =============================================================================
# DAWPerformOnCodes C# Vue Frontend - Dockerfile for Fly.io Deployment
# =============================================================================
# Vue 3 SPA with Vite build + Nginx server
# INTERNAL_PORT: 15173 (configurable via VUE_FRONTEND_PORT env var)
# =============================================================================

# =============================================================================
# STAGE 1: Build
# =============================================================================
FROM node:22-alpine AS build

# Set working directory
WORKDIR /app

# Copy package files
COPY package.json package-lock.json ./

# Install dependencies
RUN npm ci

# Copy source code
COPY . .

# Build production assets
RUN npm run build

# =============================================================================
# STAGE 2: Production
# =============================================================================
# Use Nginx to serve static files efficiently
FROM nginx:alpine AS production

# Install envsubst for runtime port configuration
RUN apk add --no-cache gettext

# Copy built assets from build stage
COPY --from=build /app/dist /usr/share/nginx/html

# Copy custom nginx configuration (with port placeholder)
COPY deploy/nginx.conf /tmp/nginx.conf.template

# Substitute environment variables in nginx config at runtime
# VUE_FRONTEND_PORT defaults to 15173 if not set
RUN envsubst '$VUE_FRONTEND_PORT' < /tmp/nginx.conf.template > /etc/nginx/conf.d/default.conf

# Expose the internal port (Fly.io will handle routing)
# Default port: 15173 (configurable via VUE_FRONTEND_PORT env var)
EXPOSE 15173

# Create startup script that allows runtime port configuration
RUN echo '#!/bin/sh' > /entrypoint.sh && \
    echo 'export VUE_FRONTEND_PORT=${VUE_FRONTEND_PORT:-15173}' >> /entrypoint.sh && \
    echo 'envsubst "$$VUE_FRONTEND_PORT" < /tmp/nginx.conf.template > /etc/nginx/conf.d/default.conf' >> /entrypoint.sh && \
    echo 'exec nginx -g "daemon off;"' >> /entrypoint.sh && \
    chmod +x /entrypoint.sh

ENTRYPOINT ["/bin/sh", "/entrypoint.sh"]

# =============================================================================
# DEPLOYMENT NOTES
# =============================================================================
# 1. This Dockerfile builds Vue 3 SPA with Vite
# 2. Default internal port is 15173 (configurable via VUE_FRONTEND_PORT env var)
# 3. Environment variables VITE_API_URL and VITE_HUB_URL should be set in fly.toml
# 4. Nginx serves static files and handles SPA routing
# 5. Port can be customized by setting VUE_FRONTEND_PORT environment variable:
#    - Fly.io secrets: flyctl secrets set VUE_FRONTEND_PORT=<new_port>
#    - Docker run: docker run -e VUE_FRONTEND_PORT=<new_port> ...
# =============================================================================
