# DAWPerformOnCodes WebSocket/SignalR

Real-time chat application using SignalR with AI/LLM integration and MCP client support.

## Overview

WebSocket/SignalR application providing real-time messaging with AI assistant capabilities. Supports public/room messaging, private messages, AI chat with streaming responses, and tool calling via MCP.

## Features

| Feature | Description |
|---------|-------------|
| SignalR Hub | Real-time bidirectional messaging |
| Broadcast | Send messages to all connected clients |
| Private Messages | Direct messaging between users |
| Rooms/Groups | Join/leave chat rooms |
| Typing Indicators | Show when users are typing |
| AI Chat | Streaming AI responses (DAWAI) |
| MCP Client | Tool calling for product data access |
| Commands | `/help`, `/ai ask`, `/ai read`, `/ai summary` |

## Architecture

```mermaid
graph TB
    subgraph Clients["Clients (Vue, Browser, etc.)"]
        VueClient["Vue Client"]
        BrowserClient["Browser Client"]
    end

    subgraph SignalR["SignalR Hub (Port 15100)"]
        ChatHub["ChatHub"]
    end

    subgraph Services["Services"]
        AIService["AI Service<br/>Ollama/OpenAI<br/>Streaming"]
        MCPClient["MCP Client<br/>Tool Calling"]
    end

    subgraph MCP["MCP Server (Port 15000)"]
        MCPEndpoint["/mcp Endpoint<br/>ProductTools"]
    end

    VueClient -->|"WebSocket<br/>SignalR"| ChatHub
    BrowserClient -->|"WebSocket<br/>SignalR"| ChatHub
    ChatHub -->|"Messages"| AIService
    ChatHub -->|"Tool Requests"| MCPClient
    MCPClient -->|"HTTP"| MCPEndpoint

    classDef client fill:#e1f5fe,stroke:#01579b,stroke-width:2px
    classDef hub fill:#f3e5f5,stroke:#4a148c,stroke-width:2px
    classDef service fill:#e8f5e9,stroke:#1b5e20,stroke-width:2px
    classDef mcp fill:#fff3e0,stroke:#e65100,stroke-width:2px

    class VueClient,BrowserClient client
    class ChatHub hub
    class AIService,MCPClient service
    class MCPEndpoint mcp
```

## Project Structure

```
websocket/
├── Program.cs              # Entry point with SignalR + AI + EnvConfig
├── websocket.csproj        # Project configuration
├── .env                    # Environment configuration (base)
├── .env.development        # Development environment overrides
├── .env.production         # Production environment overrides
├── .env.example            # Configuration template
├── Configuration/
│   └── WebSocketConfigSchema.cs  # EnvConfig schema definitions
├── Hubs/
│   └── ChatHub.cs          # SignalR hub implementation
├── AI/
│   ├── AIOptions.cs        # AI provider configuration options
│   ├── AIService.cs        # AI chat service with streaming
│   └── MCPClientService.cs # MCP client with retry logic
├── Models/
│   └── MessagePill.cs      # Command pill/badge model
├── wwwroot/                # Static HTML client
│   ├── index.html          # Chat UI
│   ├── chat.js             # SignalR client code
│   └── chat.css            # Styles
├── Dockerfile              # Docker build
└── fly.toml                # Fly.io configuration
```

## Hub Methods

### Server Methods (Client → Server)

| Method | Parameters | Description |
|--------|------------|-------------|
| `SendMessage` | username, message | Broadcast to all clients |
| `SendPrivateMessage` | toUser, fromUser, message | Private message |
| `JoinRoom` | roomName | Join a group/room |
| `LeaveRoom` | roomName | Leave a group/room |
| `SendRoomMessage` | roomName, username, message | Send to room |
| `Typing` | username | Broadcast typing indicator |
| `SendAIMessage` | username, message | Send to AI with streaming response |
| `HelpCommand` | | Show available commands |
| `ProcessAICommand` | command | Process AI commands |

### Client Events (Server → Client)

| Event | Parameters | Description |
|-------|------------|-------------|
| `ReceiveMessage` | username, message | Message received |
| `ReceivePrivateMessage` | fromUser, message | Private message received |
| `ReceiveRoomMessage` | roomName, username, message | Room message received |
| `UserJoined` | username | User joined the chat |
| `UserLeft` | username | User left the chat |
| `UserJoinedRoom` | username, roomName | User joined room |
| `UserLeftRoom` | username, roomName | User left room |
| `ConnectedUsers` | usernames[] | Current connected users |
| `UserTyping` | username | User is typing |
| `ai_response_start` | username, messageId | AI response starting |
| `ai_response_token` | username, messageId, token | AI streaming token |
| `ai_response_complete` | username, messageId | AI response finished |
| `ai_tool_call_start` | username, messageId, toolName, structuredData | Tool execution starting with metadata |
| `ai_tool_call_complete` | username, messageId, toolName, structuredData | Tool execution completed with result |
| `ai_turn_start` | username, messageId, structuredData | Turn starting (for grouping tools) |
| `ai_turn_complete` | username, messageId, structuredData | Turn completed |
| `ai_tool_call` | username, messageId, toolName, args | ~~AI calling tool~~ (DEPRECATED - use ai_tool_call_start/ai_tool_call_complete) |
| `ai_tool_error` | username, messageId, error | Tool call failed |
| `AICommandResult` | result | Command result |

## Commands

| Command | Description |
|---------|-------------|
| `/help` | Show available commands |
| `/ai ask <query>` | Ask AI a question (supports tool calling) |
| `/ai read [count]` | Read recent messages (default: 10) |
| `/ai summary [count]` | Get conversation summary (default: 20) |
| `/broadcast <message>` | Broadcast message to all users |
| `/tell <user> <message>` | Send private message |

## Configuration

### Environment Configuration (.env files)

**IMPORTANT:** This service uses **.env files** with **DotNetEnv + EnvConfig** for configuration management.

**Configuration Priority Chain (LOWEST → HIGHEST):**
```
1. Schema Defaults (code) → 2. .env → 3. .env.{Environment} → 4. System ENV
```

**Setup for Local Development:**
```bash
cd websocket
cp .env.example .env.development
# Edit .env.development with your local settings
```

**Key Configuration Variables:**

| Variable | Description | Default |
|----------|-------------|---------|
| `AI__ProviderBaseUrl` | AI provider API URL (OpenAI-compatible) | `https://api.openai.com/v1` |
| `AI__ProviderApiKey` | AI provider API key | *(empty)* |
| `AI__ProviderModel` | AI model name (any tool-calling compatible model) | `gpt-4o` |
| `AI__ProviderTemperature` | AI temperature (0.0-2.0) | `0.7` |
| `AI__MaxTokens` | Max response tokens | `32000` |
| `AI__RequestTimeoutSeconds` | Request timeout | `900` |
| `MCP__ServerUrl` | MCP server URL | `http://localhost:15000` |
| `Kestrel__Endpoints__Http__Url` | Server bind URL | `http://localhost:15100` |

**.env.development Example:**
```bash
# For development with Ollama (local, no API key)
AI__ProviderBaseUrl=http://localhost:11434
AI__ProviderApiKey=
AI__ProviderModel=llama3.2

# For development with OpenAI-compatible cloud provider (requires API key)
# AI__ProviderBaseUrl=https://api.openai.com/v1
# AI__ProviderApiKey=sk-your-key-here
# AI__ProviderModel=gpt-4o

# MCP Server
MCP__ServerUrl=http://localhost:15000

# Server
Kestrel__Endpoints__Http__Url=http://localhost:15100
```

**Double underscore (`__`) maps to colon (`:`) in .NET configuration.**

## AI Service (DAWAI)

### Multi-Provider Support

The AI service auto-detects provider type from URL for optimized compatibility:

```mermaid
graph TD
    Input["Provider Base URL"] --> Detect["DetectProviderType URL Pattern Matching"]

    Detect --> OpenAI["OpenAI<br/>api.openai.com"]
    Detect --> Anthropic["Anthropic Claude<br/>anthropic, api.anthropic"]
    Detect --> DeepSeek["DeepSeek<br/>deepseek, api.deepseek"]
    Detect --> Ollama["Ollama Local<br/>ollama, localhost:1143"]
    Detect --> Groq["Groq<br/>groq"]
    Detect --> Together["Together<br/>together"]
    Detect --> Mistral["Mistral AI<br/>mistral, api.mistral"]
    Detect --> Qwen["Qwen<br/>dashscope"]
    Detect --> Generic["OpenAI-Compatible<br/>/v1/, chat/completions"]

    OpenAI --> Cap1["Standard OpenAI Capabilities"]
    Anthropic --> Cap2["Anthropic-specific Format"]
    DeepSeek --> Cap3["Specialized Format<br/>XML function calls"]
    Ollama --> Cap5["Local Server<br/>More lenient"]
    Groq --> Generic
    Together --> Generic
    Mistral --> Generic
    Qwen --> Generic

    classDef provider fill:#e8f5e9,stroke:#1b5e20
    classDef cap fill:#fff3e0,stroke:#e65100

    class OpenAI,Anthropic,DeepSeek,Ollama,Groq,Together,Mistral,Qwen,Generic provider
    class Cap1,Cap2,Cap3,Cap5,Generic cap
```

### Provider Detection & Capabilities

| Provider | URL Pattern | API Key | Chat Endpoint | Tool Support | Special Notes |
|----------|------------|---------|---------------|--------------|---------------|
| **OpenAI** | `api.openai.com`, `openai.com/v1` | Required | `/v1/chat/completions` | Full | Standard compliance, requires empty content with tools |
| **Anthropic** | `anthropic`, `api.anthropic` | Required | `/v1/messages` | Full | Different API format, 20K max tool result |
| **DeepSeek** | `deepseek`, `api.deepseek` | Required | `/v1/chat/completions` | Custom | Uses `functions` param, XML-style calls, results as user messages |
| **Ollama** | `ollama`, `localhost:1143` | No | `/api/chat` | Full | More lenient, accepts content with tools |
| **Groq** | `groq` | Required | `/v1/chat/completions` | Standard | OpenAI-compatible |
| **Together** | `together` | Required | `/chat/completions` | Standard | OpenAI-compatible |
| **Mistral** | `mistral`, `api.mistral` | Required | `/v1/chat/completions` | Standard | OpenAI-compatible |
| **Qwen** | `dashscope` | Required | `/compatible-mode/v1` | Standard | OpenAI-compatible |
| **Generic** | `/v1/`, `chat/completions` | Varies | `/v1/chat/completions` | Standard | Fallback for other OpenAI-compatible APIs |

### Configuration Examples

**Ollama (Local - No API Key):**
```bash
# .env.development
AI__ProviderBaseUrl=http://localhost:11434
AI__ProviderApiKey=
AI__ProviderModel=llama3.2
```

**OpenAI (Standard):**
```bash
# .env.development or .env.production
AI__ProviderBaseUrl=https://api.openai.com/v1
AI__ProviderApiKey=sk-your-openai-key-here
AI__ProviderModel=gpt-4o
```

**Anthropic Claude:**
```bash
# .env.development or .env.production
AI__ProviderBaseUrl=https://api.anthropic.com
AI__ProviderApiKey=sk-ant-your-key-here
AI__ProviderModel=claude-sonnet-4.6
```

**Mistral:**
```bash
# .env.development or .env.production
AI__ProviderBaseUrl=https://api.mistral.ai/v1
AI__ProviderApiKey=sk-your-mistral-key-here
AI__ProviderModel=mistral-large
```

**DeepSeek:**
```bash
# .env.development or .env.production
AI__ProviderBaseUrl=https://api.deepseek.com
AI__ProviderApiKey=sk-your-deepseek-key
AI__ProviderModel=deepseek-chat
```

### Provider-Specific Behaviors

**OpenAI:** Requires empty `content` array when using tools. Supports `tool_choice: "auto"`.

**Anthropic:** Uses `/v1/messages` endpoint. Different message format but full tool support.

**DeepSeek:** Does NOT support standard `tools` parameter. Uses legacy `functions` parameter with XML-style function calls in response content. Results must be passed as `user` messages, not `tool` role.

**Ollama:** More lenient validation. Accepts content alongside tools. May not support `tool_choice: "auto"`.

**Groq/Together/Mistral/Qwen:** Standard OpenAI-compatible providers with full tool calling support.

### DAWAI System Prompt

DAWAI (Data AI Assistant) is configured with:
- Clear communication style
- Access to product data through MCP tools
- Security guardrails to protect system internals
- Tool usage for product operations

## MCP Client

The WebSocket backend connects to the MCP server to enable AI tool calling.

### MCP Configuration (.env format)

```bash
# In .env.development or .env.production
MCP__ServerUrl=http://localhost:15000
```

### Retry Logic with Exponential Backoff

The MCP client automatically retries connection with exponential backoff:

| Attempt | Delay | Total Wait |
|---------|-------|------------|
| 1 | Immediate | 0s |
| 2 | 2 seconds | 2s |
| 3 | 5 seconds | 7s |
| 4 | 10 seconds | 17s |
| 5 | 15 seconds | 32s |
| 6 | 30 seconds | 62s |

**After all retries exhausted:** Enters graceful degradation mode

### Graceful Degradation

When MCP is unavailable:
- ✅ Regular chat continues to work
- ✅ AI responses without tools work
- ❌ Tool calling (list_products, etc.) returns error

**Status Tracking:** `Connecting` → `Connected` / `Disconnected` / `Failed`

### Available Tools

The AI can call these MCP tools:

**Core CRUD Operations:**
- `list_products` - Get all products with filtering, sorting, pagination
- `get_product` - Get product by ID
- `create_product` - Create new product
- `update_product` - Update product
- `delete_product` - Delete product

**Category Operations:**
- `get_all_categories` - Get all categories
- `search_categories` - Search categories by name
- `get_category_statistics` - Get aggregated statistics (total stock, count, min/max/avg price)

**Search & Filter:**
- `search_products` - Search products by name
- `get_products_by_category` - Get products in category (paginated)
- `get_all_products_in_category` - Get all products in category (no pagination)

**Count Operations:**
- `count_products` - Count total products
- `count_products_in_category` - Count products in a specific category

**Alias Tools (snake_case parameters):**
- `get_products_by_category_snake_case` - Alias for get_products_by_category
- `list_products_snake_sort` - List with snake case sort parameters
- `search_products_snake_sort` - Search with snake case parameters
- `count_products_in_category_alias` - Alias for count_products_in_category
- `get_all_products_in_category_alias` - Alias for get_all_products_in_category

**Total Tools:** 18 MCP tools (13 core + 5 aliases)

### MCP Status Events

The frontend receives MCP status updates via SignalR:

| Event | Description |
|-------|-------------|
| `ai_mcp_connecting` | MCP is connecting (retry in progress) |
| `ai_mcp_connected` | MCP connected successfully |
| `ai_mcp_disconnected` | MCP disconnected (graceful degradation) |
| `ai_mcp_status` | General MCP health status |

## JavaScript Client Example

### Basic Connection
```javascript
const connection = new signalR.HubConnectionBuilder()
    .withUrl("/chathub?username=MyUser")
    .configureLogging(signalR.LogLevel.Information)
    .build();

// Handle incoming messages
connection.on("ReceiveMessage", (user, message) => {
    console.log(`${user}: ${message}`);
});

// Handle AI streaming
connection.on("ai_response_token", (user, token) => {
    console.log(`AI token: ${token}`);
});

// Start connection
await connection.start();
```

### Send Messages
```javascript
// Broadcast to all
await connection.invoke("SendMessage", "MyUser", "Hello everyone!");

// Send to AI
await connection.invoke("SendAIMessage", "MyUser", "What products do you have?");

// Private message
await connection.invoke("SendPrivateMessage", "TargetUser", "MyUser", "Private message");

// Join room
await connection.invoke("JoinRoom", "General");
```

## Configuration Files

### appsettings.json

**DEPRECATED:** Only used for `Logging` and `AllowedHosts` configuration.

```json
{
  "Logging": {
    "LogLevel": {
      "Default": "Information",
      "Microsoft.AspNetCore": "Warning"
    }
  },
  "AllowedHosts": "*"
}
```

**All application configuration should use .env files.** See [Environment Configuration](#environment-configuration-env-files) above.

### CORS Configuration (Program.cs)
```csharp
builder.Services.AddCors(options =>
{
    options.AddPolicy("SignalRCors", policy =>
    {
        policy.AllowAnyHeader()
              .AllowAnyMethod()
              .SetIsOriginAllowed((host) => true)
              .AllowCredentials();
    });
});
```

## Development

### Installation
```bash
cd websocket
dotnet restore
```

### Run Development Server
```bash
dotnet run
# ChatHub: http://localhost:15100/chathub
# HTML Client: http://localhost:15100
```

### Build for Production
```bash
dotnet build -c Release
```

## Deployment

### Fly.io

**Configuration** (`fly.toml`):
```toml
app = "dawperformoncodes-csharp-websocket"
primary_region = "sin"

[env]
  ASPNETCORE_URLS = "http://+:15100"
  ASPNETCORE_ENVIRONMENT = "Production"

[http_service]
  internal_port = 15100
  force_https = true

[checks]
  [checks.status]
    type = "tcp"
```

**Deploy**:
```bash
fly deploy
```

### Docker

```bash
docker build -t dawperformoncodes-csharp-websocket .
docker run -p 15100:15100 dawperformoncodes-csharp-websocket
```

## Troubleshooting

### Issue: SignalR connection fails
1. Check CORS configuration allows your origin
2. Verify `/chathub` endpoint is mapped
3. Check browser console for errors

### Issue: AI responses not streaming
1. Verify AI provider is configured
2. Check `AIService` is registered in DI
3. Ensure MCP client is initialized

### Issue: Port 15100 already in use
```bash
lsof -i :15100
kill -9 <PID>
```

### Issue: MCP tools not working
1. Verify MCP server is running on port 15000
2. Check `MCP:ServerUrl` in appsettings.json
3. Ensure MCP client initialized successfully

## Management Scripts

From the parent `c_sharp/` directory:

```bash
# Start WebSocket
./bin/start-websocket.sh

# Start with build
./bin/start-websocket.sh --build

# Show logs in foreground
./bin/start-websocket.sh --logs

# Check status
./bin/status.sh
```

## Technology Stack

| Component | Technology |
|-----------|-----------|
| Framework | ASP.NET Core 8.0 |
| Real-time | SignalR |
| AI/LLM | OpenAI-compatible (Ollama, OpenAI) |
| MCP | ModelContextProtocol.Client |
| Transport | WebSocket (with SSE fallback) |
| Resilience | Polly (retry, circuit breaker) |

## License

MIT
