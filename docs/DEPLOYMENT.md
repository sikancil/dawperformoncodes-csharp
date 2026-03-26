# Deployment Guide

This guide covers deploying the DAWPerformOnCodes application to production environments.

## Table of Contents

- [Deployment Overview](#deployment-overview)
- [Environment Configuration](#environment-configuration)
- [Docker Deployment](#docker-deployment)
- [Kubernetes Deployment](#kubernetes-deployment)
- [Fly.io Deployment](#flyio-deployment)
- [Production Checklist](#production-checklist)

---

## Deployment Overview

### Architecture

```mermaid
graph TB
    Internet["Internet"]

    subgraph LB["Load Balancer / CDN"]
    end

    subgraph Frontend["Vue Frontend"]
        Vue["Vue Frontend :15173"]
    end

    subgraph Backend["Backend Services"]
        REST["REST API :15000"]
        WS["WebSocket Backend :15100"]
    end

    subgraph Database["Database"]
        SQLite[(SQLite DB persistent)]
    end

    Internet --> LB
    LB --> Frontend
    LB --> Backend

    Frontend --> REST
    Frontend --> WS
    REST --> SQLite
    WS --> SQLite

    classDef internetStyle fill:#e8f5e9,stroke:#1b5e20,stroke-width:3px
    classDef lbStyle fill:#f3e5f5,stroke:#4a148c,stroke-width:2px
    classDef frontendStyle fill:#e1f5fe,stroke:#01579b,stroke-width:2px
    classDef backendStyle fill:#fff3e0,stroke:#e65100,stroke-width:2px
    classDef dbStyle fill:#ffecb3,stroke:#ff6f00,stroke-width:2px

    class Internet internetStyle
    class LB lbStyle
    class Vue frontendStyle
    class REST,WS backendStyle
    class SQLite dbStyle
```

### Deployment Options

| Platform | Complexity | Cost | Recommended For |
|----------|-----------|------|-----------------|
| Docker Compose | Low | $ | Development, small deployments |
| Kubernetes | High | $$ | Large-scale, production |
| Fly.io | Medium | $ | Quick production deployment |

---

## Environment Configuration

### Configuration Priority

**IMPORTANT:** This project uses **EnvConfig + DotNetEnv** for configuration management (NOT appsettings.json for application configuration).

**Configuration Priority Chain (LOWEST → HIGHEST):**

```
1. Schema Defaults (defined in RestApiConfigSchema.cs / WebSocketConfigSchema.cs)
2. .env (global/static values - same across all environments)
3. .env.{Environment} (environment-specific overrides)
   - Examples: .env.development, .env.production, .env.staging
4. System Environment Variables (HIGHEST - Docker/system vars win!)
```

**Notes:**
- appsettings.json is ONLY used for Logging configuration in this project
- Double underscore (`__`) maps to colon (`:`) in .NET configuration
- System environment variables override ALL .env files
- .env files should NEVER be committed to version control

### Production Environment Variables

**IMPORTANT:** This project uses **EnvConfig + DotNetEnv** for configuration. Set these environment variables in your production environment (Docker, Kubernetes, Fly.io, etc.).

**For local development, create `.env.production` files:**
- `c_sharp/rest_api/.env.production`
- `c_sharp/websocket/.env.production`

#### WebSocket Backend (Port 15100)

```bash
# AI/LLM Provider Configuration
AI__ProviderBaseUrl=https://api.openai.com/v1
AI__ProviderModel=gpt-4
AI__ProviderApiKey=your_production_api_key_here
AI__ProviderTemperature=0.7
AI__MaxTokens=4096
AI__RequestTimeoutSeconds=900

# MCP Server URL
MCP__ServerUrl=https://your-rest-api-domain.com

# ASP.NET Core
ASPNETCORE_ENVIRONMENT=Production
ASPNETCORE_URLS=http://+:15100
```

#### REST API (Port 15000)

```bash
# Database
Database__ConnectionString=Data Source=/data/restapi.db

# ASP.NET Core
ASPNETCORE_ENVIRONMENT=Production
ASPNETCORE_URLS=http://+:15000
```

#### Vue Frontend

```bash
# Build-time variables (set during build)
VITE_API_URL=https://your-rest-api-domain.com
VITE_HUB_URL=https://your-websocket-domain.com
```

---

## Docker Deployment

### Dockerfile - REST API

Create `c_sharp/rest_api/Dockerfile`:

```dockerfile
FROM mcr.microsoft.com/dotnet/aspnet:8.0 AS runtime
WORKDIR /app

# Build application
FROM mcr.microsoft.com/dotnet/sdk:8.0 AS build
WORKDIR /src
COPY ["rest_api.csproj", "./"]
RUN dotnet restore "rest_api.csproj"
COPY . .
RUN dotnet publish "rest_api.csproj" -c Release -o /app/publish

# Copy published files
FROM runtime
COPY --from=build /app/publish .
EXPOSE 15000
ENTRYPOINT ["dotnet", "rest_api.dll"]
```

### Dockerfile - WebSocket Backend

Create `c_sharp/websocket/Dockerfile`:

```dockerfile
FROM mcr.microsoft.com/dotnet/aspnet:8.0 AS runtime
WORKDIR /app

# Build application
FROM mcr.microsoft.com/dotnet/sdk:8.0 AS build
WORKDIR /src
COPY ["websocket.csproj", "./"]
RUN dotnet restore "websocket.csproj"
COPY . .
RUN dotnet publish "websocket.csproj" -c Release -o /app/publish

# Copy published files
FROM runtime
COPY --from=build /app/publish .
EXPOSE 15100
ENTRYPOINT ["dotnet", "websocket.dll"]
```

### Dockerfile - Vue Frontend

**File:** `vue_frontend/Dockerfile` (exists)

```dockerfile
# Build stage
FROM node:22-alpine AS build
WORKDIR /app
COPY package.json package-lock.json ./
RUN npm ci
COPY . .
RUN npm run build

# Production stage
FROM nginx:alpine AS production
RUN apk add --no-cache gettext
COPY --from=build /app/dist /usr/share/nginx/html
COPY deploy/nginx.conf /tmp/nginx.conf.template
RUN envsubst '$VUE_FRONTEND_PORT' < /tmp/nginx.conf.template > /etc/nginx/conf.d/default.conf
EXPOSE 15173
ENTRYPOINT ["/bin/sh", "/entrypoint.sh"]
```

**Nginx Configuration:** `vue_frontend/deploy/nginx.conf`
- Port: 15173 (configurable via `VUE_FRONTEND_PORT` env var)
- SPA routing with fallback to index.html
- Static asset caching (1 year)
- Health check at `/health`

### docker-compose.yml

Create `docker-compose.yml` at root:

```yaml
version: '3.8'

services:
  rest-api:
    build:
      context: ./c_sharp/rest_api
      dockerfile: Dockerfile
    ports:
      - "15000:15000"
    environment:
      - ASPNETCORE_ENVIRONMENT=Production
      - Database__ConnectionString=Data Source=/data/restapi.db
    volumes:
      - restapi-data:/data
    restart: unless-stopped

  websocket:
    build:
      context: ./c_sharp/websocket
      dockerfile: Dockerfile
    ports:
      - "15100:15100"
    environment:
      - ASPNETCORE_ENVIRONMENT=Production
      - AI__ProviderBaseUrl=${AI_PROVIDER_URL}
      - AI__ProviderModel=${AI_PROVIDER_MODEL}
      - AI__ProviderApiKey=${AI_PROVIDER_API_KEY}
      - MCP__ServerUrl=http://rest-api:15000
    depends_on:
      - rest-api
    restart: unless-stopped

  frontend:
    build:
      context: ./vue_frontend
      dockerfile: Dockerfile
    ports:
      - "80:15173"   # External port 80 → Internal port 15173
    environment:
      - VUE_FRONTEND_PORT=15173
      - VITE_API_URL=${VITE_API_URL}
      - VITE_HUB_URL=${VITE_HUB_URL}
    restart: unless-stopped

volumes:
  restapi-data:
```

### Deploy with Docker Compose

```bash
# Create .env file with your configuration
cat > .env << EOF
AI_PROVIDER_URL=https://api.openai.com/v1
AI_PROVIDER_MODEL=gpt-4
AI_PROVIDER_API_KEY=your_api_key_here
VITE_API_URL=https://your-api-domain.com
VITE_HUB_URL=https://your-websocket-domain.com
EOF

# Build and start all services
docker-compose up -d --build

# View logs
docker-compose logs -f

# Stop all services
docker-compose down
```

---

## Kubernetes Deployment

### Namespace

```yaml
# namespace.yaml
apiVersion: v1
kind: Namespace
metadata:
  name: dawperformoncodes
```

### ConfigMap

```yaml
# configmap.yaml
apiVersion: v1
kind: ConfigMap
metadata:
  name: dawperformoncodes-config
  namespace: dawperformoncodes
data:
  mcp-server-url: "http://rest-api-service:15000"
```

### Secret

```yaml
# secret.yaml
apiVersion: v1
kind: Secret
metadata:
  name: dawperformoncodes-secrets
  namespace: dawperformoncodes
type: Opaque
stringData:
  ai-provider-api-key: "your_production_api_key_here"
```

### REST API Deployment

```yaml
# rest-api-deployment.yaml
apiVersion: apps/v1
kind: Deployment
metadata:
  name: rest-api
  namespace: dawperformoncodes
spec:
  replicas: 2
  selector:
    matchLabels:
      app: rest-api
  template:
    metadata:
      labels:
        app: rest-api
    spec:
      containers:
      - name: rest-api
        image: your-registry/dawperformoncodes-rest-api:latest
        ports:
        - containerPort: 15000
        env:
        - name: ASPNETCORE_ENVIRONMENT
          value: "Production"
        - name: Database__ConnectionString
          value: "Data Source=/data/restapi.db"
        volumeMounts:
        - name: data
          mountPath: /data
      volumes:
      - name: data
        persistentVolumeClaim:
          claimName: restapi-pvc
---
apiVersion: v1
kind: Service
metadata:
  name: rest-api-service
  namespace: dawperformoncodes
spec:
  selector:
    app: rest-api
  ports:
  - port: 15000
    targetPort: 15000
  type: ClusterIP
---
apiVersion: v1
kind: PersistentVolumeClaim
metadata:
  name: restapi-pvc
  namespace: dawperformoncodes
spec:
  accessModes:
    - ReadWriteOnce
  resources:
    requests:
      storage: 1Gi
```

### WebSocket Backend Deployment

```yaml
# websocket-deployment.yaml
apiVersion: apps/v1
kind: Deployment
metadata:
  name: websocket
  namespace: dawperformoncodes
spec:
  replicas: 2
  selector:
    matchLabels:
      app: websocket
  template:
    metadata:
      labels:
        app: websocket
    spec:
      containers:
      - name: websocket
        image: your-registry/dawperformoncodes-websocket:latest
        ports:
        - containerPort: 15100
        env:
        - name: ASPNETCORE_ENVIRONMENT
          value: "Production"
        - name: AI__ProviderBaseUrl
          value: "https://api.openai.com/v1"
        - name: AI__ProviderModel
          value: "gpt-4"
        - name: AI__ProviderApiKey
          valueFrom:
            secretKeyRef:
              name: dawperformoncodes-secrets
              key: ai-provider-api-key
        - name: MCP__ServerUrl
          valueFrom:
            configMapKeyRef:
              name: dawperformoncodes-config
              key: mcp-server-url
---
apiVersion: v1
kind: Service
metadata:
  name: websocket-service
  namespace: dawperformoncodes
spec:
  selector:
    app: websocket
  ports:
  - port: 15100
    targetPort: 15100
  type: LoadBalancer
```

### Deploy to Kubernetes

```bash
# Apply all manifests
kubectl apply -f namespace.yaml
kubectl apply -f configmap.yaml
kubectl apply -f secret.yaml
kubectl apply -f rest-api-deployment.yaml
kubectl apply -f websocket-deployment.yaml

# Check status
kubectl get pods -n dawperformoncodes
kubectl get services -n dawperformoncodes

# View logs
kubectl logs -f deployment/websocket -n dawperformoncodes
```

---

## Fly.io Deployment

### REST API

```bash
cd c_sharp/rest_api

# Login to Fly.io
flyctl auth login

# Launch app
flyctl launch

# Set secrets
flyctl secrets set DATABASE__ConnectionString="Data Source=/data/restapi.db"

# Create volume for database
flyctl volumes create restapi_data --size 1

# Deploy
flyctl deploy
```

### WebSocket Backend

```bash
cd c_sharp/websocket

# Launch app
flyctl launch

# Set secrets
flyctl secrets set AI__ProviderBaseUrl="https://api.openai.com/v1"
flyctl secrets set AI__ProviderModel="gpt-4"
flyctl secrets set AI__ProviderApiKey="your_api_key_here"
flyctl secrets set MCP__ServerUrl="https://your-rest-api-app.fly.dev"

# Deploy
flyctl deploy
```

### Vue Frontend

The Vue frontend uses **Nginx (Alpine)** with Fly.io deployment. Configuration is in `vue_frontend/fly.toml`.

**fly.toml Configuration:**

```toml
app = "dawperformoncodes-csharp-vue"
primary_region = "sin"

[build]
  dockerfile = "Dockerfile"

[env]
  VUE_FRONTEND_PORT = "15173"
  PORT = "15173"
  VITE_API_URL = "https://dawperformoncodes-csharp-api.fly.dev"
  VITE_HUB_URL = "https://dawperformoncodes-csharp-websocket.fly.dev/chathub"

[http_service]
  internal_port = 15173
  force_https = true

  # Auto-scaling (cost optimization)
  auto_start_machines = true
  auto_stop_machines = "stop"
  min_machines_running = 0

  # Health checks
  [[http_service.checks]]
    interval = 15000
    timeout = 10000
    grace_period = "5s"
    method = "GET"
    path = "/health"

[[vm]]
  cpu_kind = "shared"
  cpus = 1
  memory_mb = 256
```

**VM Sizing:** `shared-1x-256MB` (minimalist, cost-effective)

**Deploy to Fly.io:**

```bash
cd vue_frontend

# Login to Fly.io
flyctl auth login

# Launch (first time setup)
flyctl launch

# Update environment variables in fly.toml or set via secrets:
flyctl secrets set VITE_API_URL="https://your-api-domain.com"
flyctl secrets set VITE_HUB_URL="https://your-websocket-domain.com/chathub"

# Deploy
flyctl deploy

# Scale (optional)
flyctl scale count 2

# View logs
flyctl logs
```

**Nginx Configuration:** See `vue_frontend/deploy/nginx.conf` for details.
- Listens on port 15173 (configurable via `VUE_FRONTEND_PORT` env var)
- SPA routing with `try_files $uri $uri/ /index.html`
- Static asset caching (1 year for js/css/images)
- Health check endpoint at `/health`
- Gzip compression enabled

---

## Production Checklist

### Security

- [ ] API keys stored in environment variables/secrets
- [ ] HTTPS enabled in production
- [ ] CORS configured for production domains
- [ ] Database connection strings secured
- [ ] .gitignore protects sensitive files
- [ ] No hardcoded credentials in code

### Performance

- [ ] Static files cached (CDN)
- [ ] Response compression enabled
- [ ] Database connection pooling configured
- [ ] HTTP client timeouts set appropriately
- [ ] Circuit breaker configured for external APIs
- [ ] Logging set to Warning/Information in production

### Monitoring

- [ ] Health check endpoints configured
- [ ] Logging enabled for errors and warnings
- [ ] Application Performance Monitoring (APM) configured
- [ ] Error tracking configured (e.g., Sentry)
- [ ] Uptime monitoring configured

### Backup

- [ ] Database backup strategy in place
- [ ] Backup automation scheduled
- [ ] Restore procedures tested
- [ ] Backup retention policy defined

### Deployment

- [ ] Deployment pipeline automated (CI/CD)
- [ ] Rollback procedure documented
- [ ] Zero-downtime deployment configured
- [ ] Blue-green or canary deployment considered
- [ ] Deployment smoke tests defined

---

## Post-Deployment Verification

### REST API

```bash
# Health check
curl https://your-api-domain.com/health

# List products
curl https://your-api-domain.com/products

# Check MCP endpoint
curl -X POST https://your-api-domain.com/mcp \
  -H "Content-Type: application/json" \
  -d '{"jsonrpc":"2.0","id":1,"method":"tools/list"}'
```

### WebSocket Backend

```bash
# Health check
curl https://your-websocket-domain.com/health

# Verify SignalR
wscat -c https://your-websocket-domain.com/chathub?username=test
```

### Frontend

```bash
# Check homepage
curl https://your-frontend-domain.com/

# Verify API calls in browser DevTools
# Check Network tab for API requests
```

---

*For development setup, see: [DEVELOPMENT.md](./DEVELOPMENT.md)*
*For architecture details, see: [ARCHITECTURE.md](./ARCHITECTURE.md)*
