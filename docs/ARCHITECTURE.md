# Architecture Documentation

**Date**: 2026-03-26
**Status**: Production-Ready

**Project**: DAWPerformOnCodes

## System Architecture

### High-Level Diagram

```mermaid
graph TB
    subgraph Vue["Vue 3 Frontend (Vite) - Port: 15173"]
        direction LR
        Sidebar["Left Sidebar
        - ProductList.vue
        - ProductForm.vue
        - ApiStatus.vue"]
        ChatArea["Main Chat Area
        - CommandInput.vue
        - MessageBubble.vue
        - UnifiedAIResponse.vue"]
        Sidebar -->|"HTTP REST"| ChatArea
    end

    subgraph REST["REST API - Port: 15000"]
        direction TB
        API["Minimal APIs
        - /products CRUD
        - /health"]
        MCP["MCP Server (/mcp)
        - list_products
        - get_product
        - create_product
        - update_product
        - delete_product"]
        DB[(SQLite Database
        products table)]
        API --> DB
        MCP --> DB
    end

    subgraph WS["WebSocket Backend - Port: 15100"]
        direction TB
        Hub["ChatHub (SignalR)
        - SendMessage()
        - SendPrivateMessage()
        - SendAIMessage()
        - ProcessAICommand()"]
        MCPClient["MCP Client
        - ListToolsAsync()
        - CallToolAsync()"]
        AI["AIService
        - StreamResponseAsync()
        - ProcessCommandAsync()
        - CheckHealthAsync()"]
        Hub --> AI
        AI --> MCPClient
        MCPClient -.->|"HTTP /mcp"| MCP
    end

    Vue -->|"HTTP REST"| REST
    Vue -->|"WebSocket SignalR"| WS

    classDef vueStyle fill:#e1f5fe,stroke:#01579b,stroke-width:2px
    classDef apiStyle fill:#e8f5e9,stroke:#1b5e20,stroke-width:2px
    classDef wsStyle fill:#f3e5f5,stroke:#4a148c,stroke-width:2px
    classDef dbStyle fill:#fff3e0,stroke:#e65100,stroke-width:2px

    class Sidebar,ChatArea vueStyle
    class API,MCP apiStyle
    class Hub,MCPClient,AI wsStyle
    class DB dbStyle
```

### Component Communication Flow

#### Chat Message Flow

```mermaid
sequenceDiagram
    participant User as User (Vue)
    participant Hub as SignalR Hub
    participant AI as AI Service
    participant MCP as MCP Client

    User->>Hub: sendMessage()
    Hub->>Hub: broadcast to all clients
    Hub-->>User: ReceiveMessage
```

#### AI Message Flow

```mermaid
sequenceDiagram
    participant User as User (Vue)
    participant Hub as SignalR Hub
    participant AI as AI Service
    participant MCP as MCP Client
    participant API as REST API

    User->>Hub: /ai ask products?
    Hub->>AI: StreamResponseAsync()
    AI->>MCP: ListToolsAsync()
    MCP-->>AI: tool schemas
    AI->>MCP: CallToolAsync()
    MCP->>API: POST /mcp
    API-->>MCP: JSON response
    MCP-->>AI: product data
    AI-->>User: ai_response_start
    AI-->>User: ai_response_token (streaming)
    AI-->>User: ai_response_complete
```

## Backend Architecture

### REST API (Port 15000)

**File**: `c_sharp/rest_api/Program.cs`

```mermaid
graph TD
    Program["Program.cs"]

    subgraph DB["Database Setup (IDatabaseSetup)"]
        AutoInit["Auto-initialize migrations"]
        AutoSeed["Auto-run seeders"]
    end

    subgraph API["Minimal API Endpoints"]
        Products["GET/POST/PUT/DELETE /products"]
        Health["GET /health"]
    end

    subgraph MCP["MCP Server"]
        MapMcp["MapMcp() - /mcp endpoint"]
        Tools["ProductTools - MCP tool definitions"]
    end

    Program --> DB
    Program --> API
    Program --> MCP

    classDef progStyle fill:#e8f5e9,stroke:#1b5e20
    classDef apiStyle fill:#e8f5e9,stroke:#1b5e20,stroke-width:2px
    classDef dbStyle fill:#fff3e0,stroke:#e65100
    classDef mcpStyle fill:#f3e5f5,stroke:#4a148c

    class Program progStyle
    class API,MCP apiStyle
    class DB dbStyle
    class AutoInit,AutoSeed,MapMcp,Tools mcpStyle
```

### WebSocket Backend (Port 15100)

**File**: `c_sharp/websocket/Program.cs`

```mermaid
graph TD
    Program["Program.cs"]

    subgraph Config["EnvConfig System (DotNetEnv + EnvConfig)"]
        DotNetEnv["DotNetEnv.Load .env files"]
        EnvConfig["EnvConfig.Initialize schema validation"]
        Schema["WebSocketConfigSchema.GetAll"]
        Priority["Priority: Schema → .env → .env.Environment → System ENV"]

        DotNetEnv --> EnvConfig
        Schema --> EnvConfig
        EnvConfig --> Priority
    end

    subgraph HTTP["HttpClient Configuration"]
        MCPHttp["MCP client 30s timeout"]
        AIHttp["AI client 900s timeout Polly resilience"]
    end

    subgraph Svc["Services"]
        MCPClient["MCPClientService singleton<br/>Retry logic: 2s,5s,10s,15s,30s"]
        AISvc["AIService scoped<br/>Multi-provider: OpenAI,Ollama,Anthropic,etc"]
    end

    subgraph Hub["SignalR"]
        ChatHubNode["ChatHub mapped to chathub"]
    end

    subgraph HC["Health Check"]
        Health["/health endpoint<br/>AI health + MCP health"]
    end

    Program --> Config
    Program --> HTTP
    Program --> Svc
    Program --> Hub
    Program --> HC

    ChatHubNode --> MCPClient
    ChatHubNode --> AISvc

    classDef progStyle fill:#e8f5e9,stroke:#1b5e20,stroke-width:2px
    classDef wsStyle fill:#f3e5f5,stroke:#4a148c,stroke-width:2px
    classDef configStyle fill:#e1f5fe,stroke:#01579b,stroke-width:2px
    classDef serviceStyle fill:#fff3e0,stroke:#e65100,stroke-width:2px

    class Program progStyle
    class ChatHubNode wsStyle
    class DotNetEnv,EnvConfig,Schema,Priority configStyle
    class MCPHttp,AIHttp serviceStyle
    class MCPClient,AISvc serviceStyle
    class Health serviceStyle
```

### ChatHub Methods

**File**: `c_sharp/websocket/Hubs/ChatHub.cs`

| Method | Purpose | Event Sent |
|--------|---------|------------|
| `SendMessage(username, message)` | Broadcast to all | `ReceiveMessage` |
| `SendPrivateMessage(toUser, fromUser, message)` | Direct message | `ReceivePrivateMessage` |
| `JoinRoom(roomName)` | Add user to room | `UserJoinedRoom` |
| `LeaveRoom(roomName)` | Remove user from room | `UserLeftRoom` |
| `SendRoomMessage(roomName, username, message)` | Message to room | `ReceiveRoomMessage` |
| `Typing(username)` | Typing indicator | `UserTyping` |
| `SendAIMessage(username, message)` | AI chat with streaming | `receivemessage`, `ai_response_start`, `ai_response_token`, `ai_response_complete`, `ai_tool_call_start`, `ai_tool_call_complete`, `ai_turn_start`, `ai_turn_complete` |
| `ProcessAICommand(command)` | Execute `/ai` commands | `AICommandResult` |
| `HelpCommand()` | Show command help | `AICommandResult` |

**Event Naming Note:** `SendAIMessage` sends both `receivemessage` (lowercase, for user message display) and structured `ai_*` events. The `receivemessage` event is lowercase while other events use camelCase.

### AI Service Flow

**File**: `c_sharp/websocket/AI/AIService.cs`

```mermaid
flowchart TD
    Start(["StreamResponseAsync()"]) --> ListTools["1. List MCP Tools<br/>mcpClient.ListToolsAsync()"]
    ListTools --> Convert["2. Convert to LLM Functions<br/>ConvertMcpToolsToLlmFunctions()"]
    Convert --> BuildMsg["3. Build Messages<br/>System prompt DAWAI + User message"]
    BuildMsg --> CallLLM["4. Call LLM non-streaming<br/>CallLlmWithToolsAsync() → Detect tool calls"]
    CallLLM --> ToolLoop{"5. Tool Calling Loop<br/>(max 5 iterations)"}

    ToolLoop -->|"Has tool calls"| EmitToolStart["Emit: ai_turn_start event"]
    EmitToolStart --> EmitToolCall["Emit: ai_tool_call_start event"]
    EmitToolCall --> ExecTool["Execute: mcpClient.CallToolAsync()"]
    ExecTool --> CheckError{"Has error?"}
    CheckError -->|"Yes"| EmitToolError["Emit: ai_tool_error event"]
    CheckError -->|"No"| EmitToolComplete["Emit: ai_tool_call_complete event"]
    EmitToolError --> AppendHistory["Append to message history"]
    EmitToolComplete --> AppendHistory
    AppendHistory --> RequestLLM["Request next LLM response"]
    RequestLLM --> ToolLoop

    ToolLoop -->|"No more tools"| EmitTurnComplete["Emit: ai_turn_complete event"]
    EmitTurnComplete --> StreamStart["6. Stream Final Response<br/>Emit: ai_response_start"]
    StreamStart --> StreamToken["Stream: ai_response_token<br/>(word-by-word)"]
    StreamToken --> StreamEnd["Emit: ai_response_complete"]

    classDef startStyle fill:#e8f5e9,stroke:#1b5e20,stroke-width:2px
    classDef stepStyle fill:#fff3e0,stroke:#e65100
    classDef decisionStyle fill:#f3e5f5,stroke:#4a148c
    classDef streamStyle fill:#e1f5fe,stroke:#01579b

    class Start startStyle
    class ListTools,Convert,BuildMsg,CallLLM stepStyle
    class ToolLoop,CheckError decisionStyle
    class StreamStart,StreamToken,StreamEnd streamStyle
```

## Frontend Architecture

### Vue 3 Components

```mermaid
graph TD
    src["src/"]

    subgraph Root["Root Files"]
        App["App.vue - Root component"]
        Main["main.ts - App entry point"]
    end

    subgraph Components["components/"]
        subgraph Sidebar["Sidebar/"]
            ProductList["ProductList.vue<br/>Display product list"]
            ProductForm["ProductForm.vue<br/>Create/edit product"]
            ApiStatus["ApiStatus.vue<br/>API health indicator"]
        end

        subgraph Chat["Chat/"]
            ChatArea["ChatArea.vue<br/>Main chat container"]
            CommandInput["CommandInput.vue<br/>Command routing and input"]
            MessageBubble["MessageBubble.vue<br/>Individual message display"]
            UnifiedAIResponse["UnifiedAIResponse.vue<br/>AI response with tool calls"]
        end
    end

    subgraph Stores["stores/"]
        ApiStore["api.ts - Product data store"]
        ChatStore["chat.ts - Chat history store"]
    end

    subgraph Services["services/"]
        ApiService["api.ts - REST API client"]
        SignalRService["signalr.ts - SignalR connection wrapper"]
    end

    src --> Root
    src --> Components
    src --> Stores
    src --> Services

    Sidebar --> ProductList
    Sidebar --> ProductForm
    Sidebar --> ApiStatus

    Chat --> ChatArea
    Chat --> CommandInput
    Chat --> MessageBubble
    Chat --> UnifiedAIResponse

    classDef rootStyle fill:#e8f5e9,stroke:#1b5e20
    classDef compStyle fill:#42b883,stroke:#35495e
    classDef storeStyle fill:#e1f5fe,stroke:#01579b
    classDef serviceStyle fill:#fff3e0,stroke:#e65100

    class App,Main rootStyle
    class ProductList,ProductForm,ApiStatus,ChatArea,CommandInput,MessageBubble,UnifiedAIResponse compStyle
    class ApiStore,ChatStore storeStyle
    class ApiService,SignalRService serviceStyle
```

### Pinia Stores

#### api.ts (Product Store)

```typescript
interface Product {
  id: string;
  name: string;
  description: string;
  price: number;
  stock: number;
  categoryId?: string;  // Optional category ID
}

state:
  - products: Product[]
  - loading: boolean

actions:
  - fetchProducts()
  - createProduct(product)
  - updateProduct(product)
  - deleteProduct(id)
```

#### chat.ts (Chat Store)

```typescript
interface Message {
  id: string;
  user: string;
  content: string;
  timestamp: Date;
  isAI?: boolean;
  isPrivate?: boolean;
}

state:
  - messages: Message[]
  - streamingMessage: string
  - isStreaming: boolean

actions:
  - addMessage(message)
  - appendStreamingToken(token)
  - completeStreaming()
  - sendMessage(content)
  - sendPrivateMessage(toUser, content)
```

### Command Routing

**File**: `src/components/Chat/CommandInput.vue`

```mermaid
flowchart TD
    Input(["Input → Parse Command"])

    Input --> CheckCommand{"Command Type?"}

    CheckCommand -->|"/help"| Help["Show help modal"]
    CheckCommand -->|"/broadcast"| Broadcast["/broadcast <message><br/>Send to all users"]
    CheckCommand -->|"/tell"| Private["/tell <user> <message><br/>Send private message"]
    CheckCommand -->|"/ai ask"| AIAsk["/ai ask <query><br/>Send AI message with streaming"]
    CheckCommand -->|"/ai read"| AIRead["/ai read count<br/>Process AI read command"]
    CheckCommand -->|"/ai summary"| AISummary["/ai summary count<br/>Process AI summary command"]
    CheckCommand -->|"no slash"| Default["Default broadcast to all"]

    classDef startStyle fill:#e8f5e9,stroke:#1b5e20,stroke-width:2px
    classDef cmdStyle fill:#f3e5f5,stroke:#4a148c,stroke-width:2px
    classDef defaultStyle fill:#fff3e0,stroke:#e65100

    class Input startStyle
    class Help,Broadcast,Private,AIAsk,AIRead,AISummary cmdStyle
    class Default defaultStyle
```

## MCP Architecture

### MCP Server (REST API)

**File**: `c_sharp/rest_api/MCP/ProductTools.cs`

```mermaid
classDiagram
    class ProductTools {
        <<McpServerToolType>>
        +list_products(categoryId?, minPrice?, maxPrice?, minStock?, maxStock?, sortBy, sortOrder, limit, page) JSON
        +get_product(id: string) Product
        +create_product(name, description, price, stock) Product
        +update_product(id, name, description, price, stock) Product
        +delete_product(id: string) string
        +get_all_categories() Category[]
        +search_categories(query: string) Category[]
        +get_products_by_category(categoryId, sortBy, sortOrder, limit, page) ProductsPage
        +get_all_products_in_category(categoryId: string) Product[]
        +search_products(query, sortBy, sortOrder, limit, page) ProductsPage
        +count_products() CountResult
        +count_products_in_category(categoryId: string) CountResult
    }

    class Product {
        +Guid id
        +string name
        +string description
        +decimal price
        +int stock
        +string? CategoryId
    }

    class Category {
        +string id
        +string name
        +string? description
    }

    class ProductsPage {
        +Product[] products
        +PaginationInfo pagination
    }

    class PaginationInfo {
        +int page
        +int limit
        +int total
        +int pages
    }

    ProductTools ..> Product : returns
    ProductTools ..> Category : returns
    ProductTools ..> ProductsPage : returns
    ProductsPage *-- Product : contains
    ProductsPage *-- PaginationInfo : contains
```

### MCP Client (WebSocket Backend)

**File**: `c_sharp/websocket/AI/MCPClientService.cs`

```mermaid
graph TD
    subgraph MCPClient["MCPClientService"]
        Init["InitializeAsync()"]
        List["ListToolsAsync()"]
        Call["CallToolAsync(name, arguments)"]
    end

    Init --> InitReq["POST /mcp { method: initialize }"]
    InitReq --> InitResp["Extract session ID from response headers"]

    List --> ListReq["POST /mcp { method: tools/list }"]
    ListReq --> ListResp["Returns: List McpTool"]

    Call --> CallReq["POST /mcp { method: tools/call, params }"]
    CallReq --> CallResp["Returns: Tool result as JSON string"]

    classDef mcpStyle fill:#f3e5f5,stroke:#4a148c,stroke-width:2px
    classDef reqStyle fill:#e8f5e9,stroke:#1b5e20
    classDef respStyle fill:#fff3e0,stroke:#e65100

    class Init,List,Call mcpStyle
    class InitReq,ListReq,CallReq reqStyle
    class InitResp,ListResp,CallResp respStyle
```

### MCP Protocol Flow

```
1. Initialize
   Client → Server: { jsonrpc: "2.0", id: 1, method: "initialize", params: {...} }
   Server → Client: { jsonrpc: "2.0", id: 1, result: {...} }
   Header: Mcp-Session-Id: <session-id>

2. List Tools
   Client → Server: { jsonrpc: "2.0", id: 2, method: "tools/list" }
   Server → Client: { jsonrpc: "2.0", id: 2, result: { tools: [...] } }

3. Call Tool
   Client → Server: { jsonrpc: "2.0", id: 3, method: "tools/call", params: { name: "...", arguments: {...} } }
   Server → Client: { jsonrpc: "2.0", id: 3, result: { content: [{ type: "text", text: "..." }] } }
```

## Configuration Architecture

### EnvConfig System

**IMPORTANT:** This project uses a centralized **EnvConfig** system with **.env files** for configuration management.

**File**: `shared/Configuration/EnvConfig.cs`

```mermaid
graph TD
    subgraph EnvConfig["EnvConfig System"]
        Schema["Config Schema<br/>WebSocketConfigSchema / RestApiConfigSchema"]
        Validate["Type Coercion & Validation"]
        Secrets["Secret Awareness"]
    end

    subgraph Sources["Configuration Sources (Priority: Low → High)"]
        Defaults["Schema Defaults<br/>(code-defined)"]
        EnvFile[".env<br/>(global/static)"]
        EnvEnv[".{Environment}<br/>(environment-specific)"]
        SysEnv["System ENV<br/>(highest priority)"]
    end

    subgraph Output["Configuration Access"]
        GetString["GetString key defaultValue"]
        GetInt["GetInt key defaultValue"]
        GetBool["GetBool key defaultValue"]
        GetRequired["GetRequired key"]
        GetAll["GetAll / GetPublicConfig"]
    end

    Defaults --> Schema
    EnvFile --> Schema
    EnvEnv --> Schema
    SysEnv --> Schema
    Schema --> Validate
    Validate --> Secrets
    Secrets --> Output

    classDef sourceStyle fill:#e8f5e9,stroke:#1b5e20
    classDef systemStyle fill:#f3e5f5,stroke:#4a148c,stroke-width:2px
    classDef outputStyle fill:#fff3e0,stroke:#e65100

    class Defaults,EnvFile,EnvEnv sourceStyle
    class SysEnv systemStyle
    class GetString,GetInt,GetBool,GetRequired,GetAll outputStyle
```

### Configuration Priority Chain

```
┌─────────────────────────────────────────────────────────────────────────┐
│                    CONFIGURATION PRIORITY CHAIN                         │
│                        (LOWEST → HIGHEST)                               │
├─────────────────────────────────────────────────────────────────────────┤
│ 1. Schema Defaults (code)           → Fallback values defined in code   │
│ 2. .env                              → Global/static values              │
│ 3. .env.{Environment}                → Environment-specific overrides   │
│ 4. System Environment Variables      → Docker/system vars (WIN!)       │
└─────────────────────────────────────────────────────────────────────────┘

IMPORTANT: DotNetEnv NoClobber() ensures System ENV vars are NEVER overwritten
```

### Configuration Schema Files

**WebSocket Service**: `websocket/Configuration/WebSocketConfigSchema.cs`
- Defines: AI provider, MCP server, logging, server settings
- Example: `AI__ProviderBaseUrl`, `MCP__ServerUrl`, `Kestrel__Endpoints__Http__Url`

**REST API Service**: `rest_api/Configuration/RestApiConfigSchema.cs`
- Defines: Database, server, logging settings
- Example: `Database__ConnectionString`, `Kestrel__Endpoints__Http__Url`

### Configuration Variable Format

**Double underscore (`__`) maps to colon (`:`) in .NET configuration:**

| .env format | .NET equivalent | Description |
|-------------|-----------------|-------------|
| `AI__ProviderBaseUrl` | `AI:ProviderBaseUrl` | AI provider API URL |
| `AI__ProviderModel` | `AI:ProviderModel` | AI model name |
| `MCP__ServerUrl` | `MCP:ServerUrl` | MCP server URL |
| `Database__ConnectionString` | `Database:ConnectionString` | Database connection string |
| `Kestrel__Endpoints__Http__Url` | `Kestrel:Endpoints:Http:Url` | Server bind URL |

### .env Files by Environment

```bash
c_sharp/
├── .env                    # (Optional) Base .env - not committed
├── .env.development        # Development overrides
├── .env.staging            # Staging overrides
├── .env.production         # Production overrides
└── .env.example            # Template for reference

rest_api/
├── .env.development        # REST API development config
├── .env.staging            # REST API staging config
├── .env.production         # REST API production config
└── .env.example            # REST API template

websocket/
├── .env                    # WebSocket base config
├── .env.development        # WebSocket development config
├── .env.staging            # WebSocket staging config
├── .env.production         # WebSocket production config
└── .env.example            # WebSocket template
```

### EnvConfig API Usage

```csharp
// Initialization (in Program.cs)
EnvConfig.DefineMany(WebSocketConfigSchema.GetAll());
EnvConfig.Initialize(validateOnLoad: true, verbose: true);

// Access configuration values
string apiKey = EnvConfig.GetString("AI__ProviderApiKey", "");
int timeout = EnvConfig.GetInt("AI__RequestTimeoutSeconds", 900);
bool debug = EnvConfig.GetBool("DEBUG_MODE", false);

// Required values throw if missing
string baseUrl = EnvConfig.GetRequiredString("AI__ProviderBaseUrl");

// Get all configuration (for debugging)
var allConfig = EnvConfig.GetAll();              // Includes secrets
var publicConfig = EnvConfig.GetPublicConfig();  // Secrets redacted
```

### Legacy appsettings.json

**DEPRECATED:** `appsettings.json` is still supported but only used for:
- `Logging` configuration
- `AllowedHosts` configuration

**All application configuration should use .env files.**

## Security Considerations

### DAWAI System Prompt Guardrails

The AI assistant (DAWAI) is configured with security guardrails:

- **NEVER** expose build configurations
- **NEVER** reveal release details or infrastructure secrets
- **NEVER** disclose database connection strings
- **NEVER** reveal API keys or deployment settings
- **NEVER** provide CI/CD pipeline information

### Credential Protection

```gitignore
# SENSITIVE CREDENTIALS - NEVER COMMIT THESE
*.key, *.pem, *.p12, *.pfx
secrets/, credentials/
.env, .env.local, .env.production
**/UserSecrets/
```

### API Key Management

| Environment | Method | Location |
|-------------|--------|----------|
| Development | User Secrets | `~/.microsoft/usersecrets/...` |
| Production | Environment Variables | Hosting platform (Docker, K8s, Fly.io) |

## Data Flow

### Product Creation Flow

```mermaid
sequenceDiagram
    participant User as User (ProductForm.vue)
    participant API as api.ts
    participant REST as REST API
    participant Service as ProductService
    participant DB as SQLite Database
    participant List as ProductList.vue

    User->>API: createProduct(data)
    API->>REST: POST /products
    REST->>Service: CreateAsync()
    Service->>DB: INSERT INTO products
    DB-->>Service: Success
    Service-->>REST: Created product
    REST-->>API: 201 Created
    API->>API: fetchProducts()
    API->>REST: GET /products
    REST->>DB: SELECT * FROM products
    DB-->>REST: Product list
    REST-->>API: Product list
    API-->>User: Update list
    User->>List: Re-render
```

### AI-Driven Product Query Flow

```mermaid
sequenceDiagram
    participant User as User (CommandInput.vue)
    participant SignalR as ChatHub
    participant AI as AIService
    participant MCP as MCPClient
    participant REST as REST API
    participant DB as SQLite Database
    participant Chat as ChatArea.vue

    User->>User: "What products do you have?"
    User->>SignalR: SendAIMessage()
    SignalR->>AI: StreamResponseAsync()

    AI->>AI: 1. List MCP tools
    AI->>AI: 2. Call LLM with tools
    AI->>AI: 3. LLM requests list_products

    AI->>MCP: CallToolAsync("list_products")
    MCP->>REST: POST /mcp
    REST->>DB: SELECT * FROM products
    DB-->>REST: Product data
    REST-->>MCP: JSON response
    MCP-->>AI: Product data

    AI->>AI: 5. LLM generates response with product data
    AI->>AI: 6. Stream response tokens
    AI-->>User: ai_response_start
    AI-->>User: ai_response_token (streaming)
    AI-->>User: ai_response_complete

    User->>Chat: Display streaming response
```

## Technology Details

### Backend Packages

```xml
<!-- REST API -->
<PackageReference Include="Microsoft.Data.Sqlite" Version="8.0.1" />
<PackageReference Include="Microsoft.AspNetCore.OpenApi" Version="8.0.1" />
<PackageReference Include="Swashbuckle.AspNetCore" Version="6.4.0" />
<PackageReference Include="ModelContextProtocol.AspNetCore" Version="1.1.0" />

<!-- WebSocket Backend -->
<PackageReference Include="ModelContextProtocol" Version="1.1.0" />
<PackageReference Include="Polly" Version="8.5.0" />
<PackageReference Include="Microsoft.Extensions.Http.Resilience" Version="8.10.0" />
```

### Frontend Packages

```json
{
  "dependencies": {
    "@microsoft/signalr": "^10.0.0",
    "pinia": "^3.0.4",
    "vue": "^3.5.30"
  },
  "devDependencies": {
    "typescript": "~5.9.3",
    "vite": "^8.0.0",
    "vue-tsc": "^3.2.5"
  }
}
```

---

*For API details, see: [API_REFERENCE.md](./API_REFERENCE.md)*
*For deployment, see: [DEPLOYMENT.md](./DEPLOYMENT.md)*
