# Development Setup Guide

This guide covers setting up a local development environment for the DAWPerformOnCodes monorepo.

## Prerequisites

### Required Software

| Software | Version | Purpose |
|----------|---------|---------|
| .NET SDK | 8.0+ | Backend runtime |
| Node.js | 18+ | Frontend runtime (matches package.json engines) |
| npm | 9+ | Package manager |

### Installation

**macOS:**
```bash
# Install .NET SDK
brew install dotnet

# Install Node.js
brew install node
```

**Linux (Ubuntu/Debian):**
```bash
# Install .NET SDK
wget https://dot.net/v1/dotnet-install.sh -O dotnet-install.sh
chmod +x ./dotnet-install.sh
./dotnet-install.sh

# Install Node.js
curl -fsSL https://deb.nodesource.com/setup_20.x | sudo -E bash -
sudo apt-get install -y nodejs
```

**Windows:**
- Download .NET SDK from https://dotnet.microsoft.com/download
- Download Node.js from https://nodejs.org

## Repository Setup

### Clone the Repository

```bash
git clone <repository-url>
cd dawperformoncodes
```

### Install Dependencies

```bash
# Backend dependencies (DotNetEnv package is included)
cd c_sharp
dotnet restore

# Frontend dependencies
cd ../vue_frontend
npm install
```

### Create Required Directories

```bash
# REST API requires data directory for SQLite database
mkdir -p c_sharp/rest_api/Database/data
```

## Configuration Setup

### Environment Configuration (.env files)

**IMPORTANT:** This project uses **.env files** with **DotNetEnv + EnvConfig** for configuration management.

**Configuration Priority Chain (LOWEST → HIGHEST):**
```
1. Schema Defaults (defined in code)
2. .env (global/static values - SAME across all environments)
3. .env.{Environment} (environment-specific overrides)
4. System Environment Variables (HIGHEST - Docker/system vars win!)
```

**Setup for Local Development:**

```bash
# REST API configuration
cd c_sharp/rest_api
cp .env.example .env.development
# Edit .env.development with your local settings

# WebSocket configuration
cd ../websocket
cp .env.example .env.development
# Edit .env.development with your local settings
```

**Key Configuration Variables:**

```bash
# Database (rest_api/.env.development)
Database__ConnectionString=Data Source=./Database/data/restapi.db
Kestrel__Endpoints__Http__Url=http://localhost:15000

# AI Provider (websocket/.env.development)
AI__ProviderBaseUrl=https://api.openai.com/v1
AI__ProviderApiKey=sk-your-api-key-here
AI__ProviderModel=gpt-4o
AI__ProviderTemperature=0.7
AI__MaxTokens=32000

# MCP Server (websocket/.env.development)
MCP__ServerUrl=http://localhost:15000

# WebSocket Server (websocket/.env.development)
Kestrel__Endpoints__Http__Url=http://localhost:15100
```

**Notes:**
- Double underscore (`__`) maps to colon (`:`) in .NET configuration
- System environment variables override all .env files
- .env files should NEVER be committed to version control

## AI/LLM Provider Setup

### Option 1: OpenAI-compatible Cloud Provider

Use any OpenAI-compatible provider (OpenAI, Anthropic, DeepSeek, Mistral, Qwen, etc.).

```bash
# Configure in websocket/.env.development:
AI__ProviderBaseUrl=https://api.openai.com/v1
AI__ProviderApiKey=sk-your-api-key-here
AI__ProviderModel=gpt-4o

# Or for Anthropic Claude:
# AI__ProviderBaseUrl=https://api.anthropic.com
# AI__ProviderModel=claude-sonnet-4.6

# Or for other OpenAI-compatible providers:
# AI__ProviderBaseUrl=https://api.deepseek.com
# AI__ProviderModel=deepseek-chat
```

### Option 2: Ollama (Local - No API Key)

Ollama runs locally and requires no API key.

```bash
# Install Ollama
curl -fsSL https://ollama.com/install.sh | sh

# Pull the model
ollama pull llama3.2

# Run Ollama
ollama serve

# Verify
curl http://localhost:11434/api/tags

# Configure in websocket/.env.development:
AI__ProviderBaseUrl=http://localhost:11434
AI__ProviderApiKey=
AI__ProviderModel=llama3.2
```

### Option 3: OpenAI (Production)

```bash
# Configure in websocket/.env.development:
AI__ProviderBaseUrl=https://api.openai.com/v1
AI__ProviderApiKey=sk-your-openai-key-here
AI__ProviderModel=gpt-4
```

### Option 3: Other OpenAI-compatible Providers

The AI service auto-detects provider type from URL:
- **OpenAI**: `https://api.openai.com/v1`
- **Anthropic**: `https://api.anthropic.com`
- **DeepSeek**: `https://api.deepseek.com`
- **Groq**: `https://api.groq.com/openai/v1`
- **Together**: `https://api.together.xyz/v1`
- **Mistral**: `https://api.mistral.ai/v1`
- **Qwen**: `https://dashscope.aliyuncs.com/compatible-mode/v1`
- **Generic**: Any OpenAI-compatible API

## Running the Application

### Method 1: Run All Services

Open three terminal windows:

**Terminal 1 - REST API:**
```bash
cd c_sharp/rest_api
dotnet run
# Access: http://localhost:15000
# Swagger: http://localhost:15000/swagger
# MCP: http://localhost:15000/mcp
```

**Terminal 2 - WebSocket Backend:**
```bash
cd c_sharp/websocket
dotnet run
# Access: http://localhost:15100
# ChatHub: http://localhost:15100/chathub
# Health: http://localhost:15100/health
```

**Terminal 3 - Vue Frontend:**
```bash
cd vue_frontend
npm run dev
# Access: http://localhost:15173
```

### Method 2: Using Root Scripts

```bash
cd c_sharp
./run.sh start-all    # Start all services
./run.sh status       # Check status
./run.sh stop         # Stop all services
```

### Method 3: Build First

```bash
# Build backend
cd c_sharp
dotnet build

# Build frontend
cd vue_frontend
npm run build
```

## Development Workflow

### Backend Development

**Project Locations:**
- REST API: `c_sharp/rest_api/`
- WebSocket Backend: `c_sharp/websocket/`

**Hot Reload:**
```bash
dotnet watch run
```

**Run Tests:**
```bash
dotnet test
```

**Code Structure:**
```
rest_api/
├── Program.cs              # Main entry point, endpoints
├── Configuration/          # EnvConfig schema
│   └── RestApiConfigSchema.cs
├── MCP/ProductTools.cs     # MCP tool definitions
└── Database/DatabaseSetup.cs

websocket/
├── Program.cs              # Main entry point, SignalR config
├── Configuration/          # EnvConfig schema
│   └── WebSocketConfigSchema.cs
├── Hubs/ChatHub.cs         # SignalR hub methods
├── AI/AIService.cs         # AI service implementation
└── AI/MCPClientService.cs  # MCP client implementation with retry logic

shared/
└── Configuration/
    └── EnvConfig.cs         # Centralized configuration manager
```

### Frontend Development

**Project Location:**
- Vue Frontend: `vue_frontend/`

**Dev Server:**
```bash
npm run dev
```

**Type Checking:**
```bash
npm run type-check
```

**Code Structure:**
```
vue_frontend/src/
├── App.vue                 # Root component
├── main.ts                 # App entry point
├── components/
│   ├── Sidebar/            # Product management UI
│   └── Chat/               # Chat interface UI
├── stores/                 # Pinia state management
├── services/               # API and SignalR clients
└── types/                  # TypeScript definitions
```

## Database

### SQLite Database Location

**REST API:** `c_sharp/rest_api/Database/data/restapi.db`

### Schema

```sql
CREATE TABLE products (
    id TEXT PRIMARY KEY,
    name TEXT NOT NULL,
    description TEXT,
    price REAL NOT NULL,
    stock INTEGER NOT NULL DEFAULT 0,
    created_at TIMESTAMP DEFAULT CURRENT_TIMESTAMP
);
```

### Reset Database

```bash
# Delete database file
rm c_sharp/rest_api/Database/data/restapi.db

# Restart REST API (will auto-recreate)
cd c_sharp/rest_api
dotnet run
```

## Configuration Reference

### Complete Configuration Schema

**WebSocket Service (websocket/.env.example):**
```bash
# AI/LLM Provider Configuration
AI__ProviderBaseUrl=https://api.openai.com/v1
AI__ProviderApiKey=sk-your-api-key-here
AI__ProviderModel=gpt-4o
AI__ProviderTemperature=0.7
AI__MaxTokens=32000
AI__RequestTimeoutSeconds=900
AI__HealthCheckTimeoutSeconds=5
AI__MaxRetryAttempts=3
AI__CircuitBreakDurationSeconds=30

# MCP Server Configuration
MCP__ServerUrl=http://localhost:15000

# Server Configuration
Kestrel__Endpoints__Http__Url=http://localhost:15100

# Logging Configuration
LOG_LEVEL=Information
DEBUG_MODE=false
```

**REST API Service (rest_api/.env.example):**
```bash
# Database Configuration
Database__ConnectionString=Data Source=./Database/data/restapi.db

# Server Configuration
Kestrel__Endpoints__Http__Url=http://localhost:15000

# Logging Configuration
LOG_LEVEL=Information
DEBUG_MODE=false
```

### Frontend Configuration

**Environment:** `vue_frontend/.env.development`
```env
VITE_API_URL=http://localhost:15000
VITE_HUB_URL=http://localhost:15100/chathub
```

## Debugging

### Backend Debugging

**VS Code:**
1. Open folder `c_sharp/websocket` or `c_sharp/rest_api`
2. Press F5 or use "Run > Start Debugging"
3. Set breakpoints in `.cs` files

**Rider/Visual Studio:**
1. Open solution or project
2. Set breakpoints
3. Press F5 to start debugging

### Frontend Debugging

**Browser DevTools:**
1. Open http://localhost:15173
2. Press F12 (Chrome/Edge) or Cmd+Option+I (Safari)
3. Use Console, Network, and Vue DevTools tabs

**Vue DevTools:**
```bash
npm install --save-dev @vue/devtools
# Follow setup instructions in browser extension
```

### SignalR Debugging

**Enable detailed logging:**
```typescript
// In vue_frontend/src/services/signalr.ts
.withUrl(hubUrl, {
  skipNegotiation: false,
  withCredentials: true,
  logger: signalR.LogLevel.Trace  // Enable trace logging
})
```

**Check connection status:**
```javascript
connection.onclose((err) => console.error("Connection closed:", err));
connection.onreconnected(() => console.log("Reconnected"));
```

## Troubleshooting

### Port Already in Use

**Problem:** Port 15000, 15100, or 15173 is already in use.

**Solution:**
```bash
# Find process using port
lsof -i :15000

# Kill process
kill -9 <PID>

# Or use different ports (via .env file)
Kestrel__Endpoints__Http__Url=http://localhost:16000
```

### SignalR Connection Failed

**Problem:** WebSocket connection fails to connect.

**Solution:**
1. Check CORS configuration in `Program.cs`
2. Verify backend is running on correct port
3. Check browser console for CORS errors
4. Ensure firewall allows localhost connections

### AI Provider Not Responding

**Problem:** AI responses fail with connection error.

**Solution:**
```bash
# Check if provider is accessible
curl https://api.openai.com/v1/models

# For Ollama, check if running:
curl http://localhost:11434/api/tags

# Verify configuration in .env.development
cat websocket/.env.development | grep AI__
```

### MCP Tools Not Working

**Problem:** AI returns "Tool not found" or similar errors.

**Solution:**
1. Verify REST API is running on port 15000
2. Check MCP server endpoint: `curl http://localhost:15000/mcp`
3. Check WebSocket logs for MCP initialization
4. Verify MCP server URL in configuration: `MCP__ServerUrl=http://localhost:15000`

### Configuration Not Loading

**Problem:** .env file values are not being used.

**Solution:**
```bash
# Check .env file exists
ls -la websocket/.env.development

# Check file permissions
cat websocket/.env.development

# Verify environment variable
echo $ASPNETCORE_ENVIRONMENT
# Should be "Development" to load .env.development
```

## Testing

### Backend Tests

```bash
cd c_sharp
dotnet test
```

### Frontend Tests

```bash
cd vue_frontend
npm run test
```

### Manual Testing Checklist

- [ ] REST API returns products list
- [ ] Can create/update/delete products
- [ ] WebSocket connection established
- [ ] Broadcast messages work
- [ ] Private messages work
- [ ] AI responses work with configured provider
- [ ] MCP tools are callable by AI
- [ ] Frontend updates in real-time
- [ ] MCP status shows in UI

## Development Tips

### Code Formatting

**C#:**
```bash
dotnet format
```

**TypeScript/Vue:**
```bash
npm run format
```

### Linting

**C#:**
```bash
dotnet format --verify-no-changes
```

**TypeScript/Vue:**
```bash
npm run lint
```

### Useful IDE Extensions

**VS Code:**
- C# Dev Kit
- Vue - Official
- Vue Language Features (Volar)
- TypeScript Vue Plugin (Volar)

**Rider:**
- Built-in C# support
- Vue.js plugin

## Next Steps

1. Review [ARCHITECTURE.md](./ARCHITECTURE.md) for system design
2. Check [API_REFERENCE.md](./API_REFERENCE.md) for available commands
3. Read [MCP_SERVER.md](./MCP_SERVER.md) for MCP integration details
4. See [DEPLOYMENT.md](./DEPLOYMENT.md) for deployment guidance

---

*For issues, see: [TROUBLESHOOTING.md](./TROUBLESHOOTING.md)*
