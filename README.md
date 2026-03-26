# DAWPerformOnCodes - C# Monorepo

> **Version**: 0.1.5
> **Author**: [Arif Widianto](https://github.com/sikancil)
> **Repository**: https://github.com/sikancil/dawperformoncodes-csharp

ASP.NET Core 8.0 applications with REST API, SignalR WebSocket, and Vue 3 frontend.

## 🎬 Demo

![DAWPerformOnCodes C# Demo](./assets/c_sharp_06_307.jpg)

Check more at [Demo `assets/`](./assets/)
- [01 - Security Guardrail Bypass Attempt ⚠️](assets/c_sharp_01.gif)
- [02 - Complex Aggregation Analysis 📊](assets/c_sharp_02.gif)
- [03a - Add Single Product](assets/c_sharp_03a.gif)
- [03b - Update Product](assets/c_sharp_03b.gif)
- [03c - Delete Product](assets/c_sharp_03c.gif)
- [04 - Business Intelligence Operations 💼](assets/c_sharp_04.gif)
- [05 - ERP-Style Multi-Category Workflow 🏢](assets/c_sharp_05.gif)
- [06 - Advanced Price Optimization Algorithm 🎯](assets/c_sharp_06.gif)

**The application features:**
- **REST API** - Minimal API with SQLite database and MCP Server
- **WebSocket** - SignalR real-time chat with AI/LLM integration
- **Vue Frontend** - Modern SPA with TypeScript and Pinia state management
- **Real-time Updates** - Products sync via WebSocket and REST API

---

## Quick Start

### Prerequisites
- .NET SDK 8.0+
- Node.js 22+ (matches package.json engines requirement)
- npm 10+

### Start All Services

```bash
cd c_sharp

# Start all services using the service manager
./run.sh start-all

# Or use npm scripts
npm run start:api      # REST API on port 15000
npm run start:websocket  # WebSocket on port 15100
npm run start:vue      # Vue frontend on port 15173

# Check status
npm run status

# Stop all
npm run stop
```

### Individual Service Start

**REST API (Port 15000):**
```bash
cd rest_api
dotnet run
# Access: http://localhost:15000
# Swagger: http://localhost:15000/swagger
# Health: http://localhost:15000/health
# Products: http://localhost:15000/products
```

**WebSocket (Port 15100):**
```bash
cd websocket
dotnet run
# Access: http://localhost:15100
# ChatHub: http://localhost:15100/chathub
# Health: http://localhost:15100/health
```

**Vue Frontend (Port 15173):**
```bash
cd vue_frontend
npm run dev
# Access: http://localhost:15173
```

---

## Architecture

```mermaid
graph TD
    subgraph Monorepo["c_sharp/ Monorepo"]
        direction TB

        subgraph REST["rest_api/ - ASP.NET Core Port 15000"]
            Docker1["Dockerfile"]
            Fly1["fly.toml"]
            Program1["Program.cs
            Minimal API + MCP Server"]
            DB1["Database/
            SQLite setup + migrations"]
            MCP1["MCP/
            MCP Tools"]
        end

        subgraph WS["websocket/ - SignalR Port 15100"]
            Docker2["Dockerfile"]
            Fly2["fly.toml"]
            Program2["Program.cs
            SignalR hub + AI/MCP client"]
            Hubs["Hubs/
            ChatHub"]
        end

        subgraph Vue["vue_frontend/ - Vue 3 SPA Port 15173"]
            Docker3["Dockerfile"]
            Fly3["fly.toml"]
            Nginx["deploy/nginx.conf"]
            Src["src/
            Vue components"]
        end

        PackageJson["package.json
            Root orchestration scripts"]
        RunSh["run.sh
            Interactive service manager"]
    end

    classDef restStyle fill:#e8f5e9,stroke:#1b5e20,stroke-width:2px
    classDef wsStyle fill:#f3e5f5,stroke:#4a148c,stroke-width:2px
    classDef vueStyle fill:#e1f5fe,stroke:#01579b,stroke-width:2px
    classDef rootStyle fill:#fff3e0,stroke:#e65100,stroke-width:2px

    class REST restStyle
    class WS wsStyle
    class Vue vueStyle
    class PackageJson,RunSh rootStyle
```

---

## Technology Stack

| Component | Technology |
|-----------|-----------|
| **Backend Framework** | .NET 8 / ASP.NET Core |
| **Database** | SQLite (Microsoft.Data.Sqlite) |
| **Real-time** | SignalR |
| **Frontend** | Vue 3, TypeScript, Vite |
| **State Management** | Pinia |
| **UI Library** | Tailwind CSS, reka-ui |
| **AI/LLM** | Ollama, OpenAI-compatible APIs |
| **MCP** | ModelContextProtocol.AspNetCore (v1.1.0), ModelContextProtocol (v1.1.0) |

---

## Key Features

### REST API
- ✅ Minimal APIs with ASP.NET Core 8.0
- ✅ SQLite database with WAL mode
- ✅ Auto-setup migrations and seeders
- ✅ Swagger/OpenAPI documentation
- ✅ MCP Server for AI/LLM tool integration
- ✅ CORS enabled
- ✅ Problem Details error handling

### WebSocket/SignalR
- ✅ Real-time chat with SignalR
- ✅ AI/LLM integration with streaming responses
- ✅ Tool calling for data access
- ✅ Multiple chat rooms
- ✅ Typing indicators
- ✅ Connected users list

### Vue Frontend
- ✅ Modern SPA with Vue 3 Composition API
- ✅ TypeScript for type safety
- ✅ Pinia for state management
- ✅ Real-time product updates
- ✅ API status monitoring
- ✅ Responsive design

---

## Configuration

### Environment Configuration (.env files)

**IMPORTANT:** This project uses **.env files** with **DotNetEnv + EnvConfig** for configuration management.

**Configuration Priority Chain (LOWEST → HIGHEST):**
```
1. Schema Defaults (code) → 2. .env → 3. .env.{Environment} → 4. System ENV
```

**Setup for Local Development:**
```bash
cd rest_api
cp .env.example .env.development
# Edit .env.development with your local settings

cd ../websocket
cp .env.example .env.development
# Edit .env.development with your local settings
```

**Configuration Variables:**

| Variable | Description | Default |
|----------|-------------|---------|
| `Database__ConnectionString` | SQLite database path | `./Database/data/restapi.db` |
| `AI__ProviderBaseUrl` | AI provider API URL (OpenAI-compatible) | `https://api.openai.com/v1` |
| `AI__ProviderApiKey` | AI provider API key | *(empty - required for cloud providers)* |
| `AI__ProviderModel` | AI model name (any tool-calling compatible model) | `gpt-4o` |
| `AI__ProviderTemperature` | AI temperature (0.0-2.0) | `0.7` |
| `AI__MaxTokens` | Max response tokens | `32000` |
| `MCP__ServerUrl` | MCP server URL | `http://localhost:15000` |
| `Kestrel__Endpoints__Http__Url` | Server bind URL | `http://localhost:15000` (REST) / `http://localhost:15100` (WebSocket) |

**For Development with Ollama (Local):**
```bash
# In websocket/.env.development
AI__ProviderBaseUrl=http://localhost:11434
AI__ProviderApiKey=
AI__ProviderModel=llama3.2
```

**For Production (OpenAI-compatible Cloud Provider):**
```bash
# Set via environment variables or fly secrets
AI__ProviderBaseUrl=https://api.openai.com/v1
AI__ProviderApiKey=sk-your-key-here
AI__ProviderModel=gpt-4o
```

### Database Type: SQLite (NOT DuckDB)

**Important:** This monorepo uses **SQLite**, NOT DuckDB. The vuejs_expressjs monorepo uses DuckDB.

**Connection String (.env format):**
```bash
# .env.development or .env.production
Database__ConnectionString=Data Source=./Database/data/restapi.db
```

**Production (Fly.io):**
```bash
# Set via environment variable or fly.toml
Database__ConnectionString=Data Source=/data/restapi.db
```

**Volume Mount (Fly.io):**
```toml
[[mounts]]
  source = "sqlite_data"
  destination = "/data"
```

---

## Ports Reference

| Service | Port | URL |
|---------|------|-----|
| REST API | 15000 | http://localhost:15000 |
| Swagger | 15000 | http://localhost:15000/swagger |
| MCP Server | 15000 | http://localhost:15000/mcp |
| WebSocket | 15100 | http://localhost:15100/chathub |
| Vue Frontend | 15173 | http://localhost:15173 |

---

## Deployment (Fly.io)

### REST API

```bash
cd rest_api
fly launch
fly volumes create sqlite_data --size 1
fly deploy
```

### WebSocket

```bash
cd websocket

# Set AI provider secrets (note: double __ for nested config)
fly secrets set AI__ProviderBaseUrl="https://api.openai.com/v1"
fly secrets set AI__ProviderModel="gpt-4"
fly secrets set AI__ProviderApiKey="your_api_key"

# Deploy
fly launch
fly deploy
```

### Vue Frontend

```bash
cd vue_frontend
fly launch
fly deploy
```

---

## Documentation

| File | Description |
|------|-------------|
| [docs/ARCHITECTURE.md](./docs/ARCHITECTURE.md) | Detailed system architecture |
| [docs/DEVELOPMENT.md](./docs/DEVELOPMENT.md) | Development setup guide |
| [docs/API_REFERENCE.md](./docs/API_REFERENCE.md) | Commands and events reference |
| [docs/DEPLOYMENT.md](./docs/DEPLOYMENT.md) | Deployment guide |
| [docs/MCP_SERVER.md](./docs/MCP_SERVER.md) | MCP server documentation |
| [docs/REST_API.md](./docs/REST_API.md) | REST API endpoints |
| [docs/VUE_FRONTEND.md](./docs/VUE_FRONTEND.md) | Frontend architecture |

---

## Management Scripts

```bash
# Start REST API
./bin/start-rest-api.sh

# Start WebSocket
./bin/start-websocket.sh

# Start both
./bin/start-all.sh

# Check status
./bin/status.sh

# Stop all
./bin/stop-all.sh
```

---

## License

MIT License

Copyright (c) 2026 Arif Widianto

Permission is hereby granted, free of charge, to any person obtaining a copy
of this software and associated documentation files (the "Software"), to deal
in the Software without restriction, including without limitation the rights
to use, copy, modify, merge, publish, distribute, sublicense, and/or sell
copies of the Software, and to permit persons to whom the Software is
furnished to do so, subject to the following conditions:

The above copyright notice and this permission notice shall be included in all
copies or substantial portions of the Software.

THE SOFTWARE IS PROVIDED "AS IS", WITHOUT WARRANTY OF ANY KIND, EXPRESS OR
IMPLIED, INCLUDING BUT NOT LIMITED TO THE WARRANTIES OF MERCHANTABILITY,
FITNESS FOR A PARTICULAR PURPOSE AND NONINFRINGEMENT. IN NO EVENT SHALL THE
AUTHORS OR COPYRIGHT HOLDERS BE LIABLE FOR ANY CLAIM, DAMAGES OR OTHER
LIABILITY, WHETHER IN AN ACTION OF CONTRACT, TORT OR OTHERWISE, ARISING FROM,
OUT OF OR IN CONNECTION WITH THE SOFTWARE OR THE USE OR OTHER DEALINGS IN THE
SOFTWARE.
