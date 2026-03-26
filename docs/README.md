# DAWPerformOnCodes C# Applications

C# REST API and WebSocket/SignalR applications with AI/LLM integration and MCP support.

## Overview

This directory contains two C# applications:

1. **rest_api** - Minimal API with SQLite database, MCP Server, CRUD operations, and auto-setup migrations
2. **websocket** - SignalR real-time chat with AI service, MCP client, and streaming responses

Both applications use .NET 8.0 and support cross-platform deployment.

## Quick Start

### Prerequisites
- .NET SDK 8.0+
- macOS or Linux

### Installation
```bash
cd c_sharp
dotnet restore
```

### Run Services

**Using scripts:**
```bash
# Start all services
./bin/start-all.sh

# Check status
./bin/status.sh

# Stop all
./bin/stop-all.sh
```

**Start individually:**

```bash
# REST API (Port 15000)
cd rest_api
dotnet run
# Access: http://localhost:15000
# Swagger: http://localhost:15000/swagger
# MCP: http://localhost:15000/mcp
```

```bash
# WebSocket (Port 15100)
cd websocket
dotnet run
# Access: http://localhost:15100
# ChatHub: http://localhost:15100/chathub
```

## Architecture

```mermaid
graph TB
    subgraph REST["REST API (Port 15000)"]
        API["/products Endpoints"]
        MCP["MCP Server /mcp"]
        DB[(SQLite)]
    end

    subgraph WS["WebSocket (Port 15100)"]
        Hub["ChatHub"]
        AI["AI Service"]
        MCPClient["MCP Client"]
    end

    subgraph Vue["Vue Frontend (Port 5173)"]
        UI["User Interface"]
    end

    UI -->|"HTTP"| API
    UI -->|"WebSocket"| Hub
    Hub --> AI
    AI --> MCPClient
    MCPClient -->|"HTTP"| MCP
    API --> DB
    MCP --> DB

    classDef ui fill:#e1f5fe,stroke:#01579b
    classDef ws fill:#f3e5f5,stroke:#4a148c
    classDef api fill:#e8f5e9,stroke:#1b5e20
    classDef db fill:#fff3e0,stroke:#e65100

    class UI ui
    class Hub,AI,MCPClient ws
    class API,MCP api
    class DB db
```

## REST API Details

### API Endpoints

| Method | Endpoint | Description |
|--------|----------|-------------|
| GET | `/products` | Get all products |
| GET | `/products/{id}` | Get product by ID |
| POST | `/products` | Create new product |
| PUT | `/products/{id}` | Update product |
| DELETE | `/products/{id}` | Delete product |
| GET | `/health` | Health check |
| GET | `/swagger` | API documentation |
| HTTP SSE | `/mcp` | MCP Server endpoint |

### MCP Tools

| Tool | Description |
|------|-------------|
| `list_products` | List all products |
| `get_product` | Get product by ID |
| `create_product` | Create new product |
| `update_product` | Update product |
| `delete_product` | Delete product |

## WebSocket/SignalR Details

### Hub Methods

| Method | Parameters | Description |
|--------|------------|-------------|
| `SendMessage` | username, message | Broadcast to all |
| `SendPrivateMessage` | toUser, fromUser, message | Private message |
| `JoinRoom` | roomName | Join a room |
| `LeaveRoom` | roomName | Leave a room |
| `SendRoomMessage` | roomName, username, message | Send to room |
| `Typing` | username | Typing indicator |
| `SendAIMessage` | username, message | AI chat with streaming |
| `HelpCommand` | | Show commands |
| `ProcessAICommand` | command | Process AI command |

### Commands

| Command | Description |
|---------|-------------|
| `/help` | Show available commands |
| `/ai ask <query>` | Ask AI (with tool calling) |
| `/ai read [count]` | Read recent messages |
| `/ai summary` | Get conversation summary |

### AI Events

| Event | Description |
|-------|-------------|
| `ai_response_start` | AI response starting |
| `ai_response_token` | Streaming token |
| `ai_response_complete` | AI response finished |
| `ai_tool_call` | AI calling tool |
| `ai_tool_error` | Tool call failed |

## Configuration

### REST AI Provider (Default: Ollama)

```json
{
  "AI": {
    "ProviderBaseUrl": "http://localhost:11434",
    "ProviderApiKey": "",
    "ProviderModel": "llama3.2"
  }
}
```

### Cloud Provider (OpenAI-compatible)

```bash
export AI__ProviderBaseUrl="https://api.openai.com/v1"
export AI__ProviderModel="gpt-5.4-compatible"
export AI__ProviderApiKey="your_api_key"
```

## Deployment (Fly.io)

### REST API

```bash
cd rest_api
fly deploy
```

**Configuration:**
- Port: 15000
- Volume: `/data` for SQLite persistence

### WebSocket

```bash
cd websocket
fly deploy
```

**Configuration:**
- Port: 15100
- WebSocket support enabled

## Management Scripts

| Script | Description |
|--------|-------------|
| `bin/start-all.sh` | Start all services |
| `bin/start-rest-api.sh` | Start REST API |
| `bin/start-websocket.sh` | Start WebSocket |
| `bin/stop-all.sh` | Stop all services |
| `bin/status.sh` | Show service status |

## Technology Stack

| Component | Technology |
|-----------|-----------|
| Framework | .NET 8 / ASP.NET Core |
| Database | SQLite |
| Real-time | SignalR |
| AI/LLM | Ollama, OpenAI-compatible |
| MCP | ModelContextProtocol.Server |

## License

MIT
