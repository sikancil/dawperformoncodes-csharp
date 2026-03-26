# MCP Server Documentation

Complete guide to the Model Context Protocol (MCP) server implementation in the DAWPerformOnCodes application.

## Overview

The MCP server exposes the product catalog as tools that AI/LLM assistants can call. This enables natural language queries like "What products do you have?" to automatically trigger database lookups.

### Architecture

```
┌─────────────────────────────────────────────────────────────────────────────────┐
│                           AI Assistant (LLM)                                   │
│  User asks: "What products cost less than $100?"                               │
└─────────────────────────────────────────────────────────────────────────────────┘
                                    │
                                    ▼
┌─────────────────────────────────────────────────────────────────────────────────┐
│                        WebSocket Backend (AIService)                            │
│  1. Detects tools needed from user query                                       │
│  2. Calls MCP Client to list available tools                                   │
│  3. LLM decides which tools to call                                           │
│  4. Executes tools via MCP Client                                              │
└─────────────────────────────────────────────────────────────────────────────────┘
                                    │
                                    ▼
┌─────────────────────────────────────────────────────────────────────────────────┐
│                             REST API (MCP Server)                              │
│  /mcp endpoint receives tool calls                                             │
│  ProductTools methods execute CRUD operations                                  │
└─────────────────────────────────────────────────────────────────────────────────┘
                                    │
                                    ▼
┌─────────────────────────────────────────────────────────────────────────────────┐
│                            SQLite Database                                      │
│  products table                                                                │
└─────────────────────────────────────────────────────────────────────────────────┘
```

## MCP Server Configuration

### Server Setup

**File:** `c_sharp/rest_api/Program.cs`

```csharp
// Add HttpContextAccessor for MCP
builder.Services.AddHttpContextAccessor();

// Configure MCP Server with HTTP SSE transport
builder.Services.AddMcpServer()
    .WithHttpTransport()
    .WithTools<ProductTools>();

// Map MCP endpoint
app.MapMcp();  // Adds /mcp endpoint
```

### HTTP Transport

The MCP server uses HTTP Server-Sent Events (SSE) transport:

- **Endpoint:** `/mcp`
- **Method:** POST
- **Content-Type:** `application/json`
- **Headers:**
  - `Accept`: `application/json, text/event-stream`
  - `Mcp-Session-Id`: (returned after initialize)

## MCP Tools

### Available Tools

| Tool Name | Description | Parameters |
|-----------|-------------|------------|
| `list_products` | List products with filtering by category/price/stock, sorting, pagination | `categoryId` (exact match), `minPrice` (GTE), `maxPrice` (LTE), `minStock` (GTE), `maxStock` (LTE), `sortBy`, `sortOrder`, `limit`, `page` |
| `get_product` | Get product by ID | `id` (string) |
| `create_product` | Create new product | `name`, `description`, `price`, `stock` |
| `update_product` | Update existing product | `id`, `name`, `description`, `price`, `stock` |
| `delete_product` | Delete product | `id` (string) |
| `get_all_categories` | Get all product categories | None |
| `search_categories` | Search categories by name | `query` (string) |
| `get_category_statistics` | Get aggregated statistics for all categories (total stock, count, min/max/avg price) | None |
| `get_products_by_category` | Get products in category (paginated) | `categoryId`, `sortBy`, `sortOrder`, `limit`, `page` |
| `get_all_products_in_category` | Get all products in category (no pagination) | `categoryId` |
| `search_products` | Search products by name | `query`, `sortBy`, `sortOrder`, `limit`, `page` |
| `count_products` | Count total products | None |
| `count_products_in_category` | Count products in category | `categoryId` |

**Plus 5 alias tools with snake_case parameter names:**
| Tool Name | Original Tool |
|-----------|---------------|
| `get_products_by_category_snake_case` | `get_products_by_category` |
| `list_products_snake_sort` | `list_products` |
| `search_products_snake_sort` | `search_products` |
| `count_products_in_category_alias` | `count_products_in_category` |
| `get_all_products_in_category_alias` | `get_all_products_in_category` |

**Total: 18 MCP tools (13 core + 5 aliases)**

### Tool Definitions

**File:** `c_sharp/rest_api/MCP/ProductTools.cs`

```csharp
[McpServerToolType]
public sealed class ProductTools
{
    [McpServerTool, Description("List products in the catalog with optional filtering by CATEGORY (exact match), PRICE (gte/lte) and STOCK QUANTITY (gte/lte), sorting, and pagination. COMPARISON OPERATORS: categoryId uses EXACT MATCH (case-insensitive), minPrice uses GTE (>=), maxPrice uses LTE (<=), minStock uses GTE (>=), maxStock uses LTE (<=). All comparisons are INCLUSIVE (boundary values are included for price/stock). Supports combined filters: 'electronics under $200', 'office products with stock between 10 and 100'. IMPORTANT: Use parameter names 'categoryId', 'sortBy', and 'sortOrder' (not snake_case).")]
    public async Task<string> ListProducts(
        [Description("Category ID for EXACT MATCH (case-insensitive, optional). Only products with category_id exactly matching this value will be returned. Must use lowercase: 'electronics', 'office', 'accessories', 'furniture', 'software'. Example: categoryId='electronics' returns only products where category_id is exactly 'electronics' (not partial matches). Combines with price/stock filters for combined queries like 'electronics under $200'. Accepts alternative parameter names: 'category' or 'category_id'.")] string categoryId = "",
        [Description("Minimum price filter using GTE operator (price >= minPrice). Boundary values ARE INCLUDED. Example: minPrice=50 returns products with price >= $50 (includes $50). Use for 'products $50 and above', 'products from $50', 'minimum $50'.")] decimal minPrice = 0,
        [Description("Maximum price filter using LTE operator (price <= maxPrice). Boundary values ARE INCLUDED. Example: maxPrice=200 returns products with price <= $200 (includes $200). Use for 'products under $200' (includes $200), 'products up to $200', 'maximum $200'.")] decimal maxPrice = 0,
        [Description("Minimum stock filter using GTE operator (stock >= minStock). Boundary values ARE INCLUDED. Example: minStock=10 returns products with stock >= 10 (includes 10). Use for 'products with 10 or more in stock', 'stock 10+'.")] int minStock = 0,
        [Description("Maximum stock filter using LTE operator (stock <= maxStock). Boundary values ARE INCLUDED. Example: maxStock=20 returns products with stock <= 20 (includes 20). Use for 'low stock items (20 or less)', 'stock up to 20'.")] int maxStock = 0,
        [Description("Sort field: 'name', 'price', or 'stock' (default: 'name'). Parameter name is 'sortBy' not 'sort_by'")] string sortBy = "name",
        [Description("Sort order: 'asc' or 'desc' (default: 'asc'). Also accepts 'ascending'/'descending'. Parameter name is 'sortOrder' not 'sort_order'")] string sortOrder = "asc",
        [Description("Items per page (default: 50, max: 100)")] int limit = 50,
        [Description("Page number (default: 1)")] int page = 1,
        CancellationToken ct)

    [McpServerTool, Description("Get detailed information about a specific product by its GUID ID")]
    public async Task<string> GetProduct(
        [Description("Product GUID")] string id,
        CancellationToken ct)

    [McpServerTool, Description("Create a new product with the provided details")]
    public async Task<string> CreateProduct(
        [Description("Product name")] string name,
        [Description("Product description")] string description,
        [Description("Product price (must be greater than 0)")] decimal price,
        [Description("Stock quantity (must be 0 or greater)")] int stock,
        CancellationToken ct)

    [McpServerTool, Description("Update an existing product's information")]
    public async Task<string> UpdateProduct(
        [Description("Product GUID to update")] string id,
        [Description("New product name")] string name,
        [Description("New product description")] string description,
        [Description("New product price")] decimal price,
        [Description("New stock quantity")] int stock,
        CancellationToken ct)

    [McpServerTool, Description("Delete a product by its GUID ID")]
    public async Task<string> DeleteProduct(
        [Description("Product GUID to delete")] string id,
        CancellationToken ct)

    [McpServerTool, Description("Get all product categories with their details")]
    public async Task<string> GetAllCategories(CancellationToken ct)

    [McpServerTool, Description("Search for categories by name (partial match)")]
    public async Task<string> SearchCategories(
        [Description("Search query for category name")] string query,
        CancellationToken ct)

    [McpServerTool, Description("Get products in a specific category with sorting and pagination")]
    public async Task<string> GetProductsByCategory(
        [Description("Category ID (e.g., 'electronics', 'office')")] string categoryId,
        [Description("Sort field: name, price, stock (default: name)")] string sortBy = "name",
        [Description("Sort order: asc or desc (default: asc)")] string sortOrder = "asc",
        [Description("Items per page (default: 10, max: 100)")] int limit = 10,
        [Description("Page number (default: 1)")] int page = 1,
        CancellationToken ct)

    [McpServerTool, Description("Get all products in a specific category without pagination")]
    public async Task<string> GetAllProductsInCategory(
        [Description("Category ID (e.g., 'electronics', 'office')")] string categoryId,
        CancellationToken ct)

    [McpServerTool, Description("Search products by name with sorting and pagination")]
    public async Task<string> SearchProducts(
        [Description("Search query for product name (partial match)")] string query,
        [Description("Sort field: name, price, stock (default: name)")] string sortBy = "name",
        [Description("Sort order: asc or desc (default: asc)")] string sortOrder = "asc",
        [Description("Items per page (default: 10, max: 100)")] int limit = 10,
        [Description("Page number (default: 1)")] int page = 1,
        CancellationToken ct)

    [McpServerTool, Description("Count the total number of products in the catalog")]
    public async Task<string> CountProducts(CancellationToken ct)

    [McpServerTool, Description("Count the number of products in a specific category")]
    public async Task<string> CountProductsInCategory(
        [Description("Category ID (e.g., 'electronics', 'office')")] string categoryId,
        CancellationToken ct)
}
```

## MCP Protocol

### MCP Protocol Flow

```mermaid
sequenceDiagram
    participant Client as MCP Client<br/>(WebSocket Backend)
    participant Server as MCP Server<br/>(REST API)

    Note over Client,Server: 1. Initialize Session
    Client->>Server: POST /mcp<br/>{jsonrpc: "2.0", method: "initialize", params}
    Server-->>Client: 200 OK<br/>Mcp-Session-Id: abc123<br/>event: message<br/>data: {result: {serverInfo}}

    Note over Client,Server: 2. List Available Tools
    Client->>Server: POST /mcp<br/>Mcp-Session-Id: abc123<br/>{jsonrpc: "2.0", method: "tools/list"}
    Server-->>Client: 200 OK<br/>{result: {tools: [...]}}

    Note over Client,Server: 3. Call Tool
    Client->>Server: POST /mcp<br/>Mcp-Session-Id: abc123<br/>{jsonrpc: "2.0", method: "tools/call",<br/>params: {name: "list_products"}}
    Server-->>Client: 200 OK<br/>{result: {content: [{type: "text", text: "..."}]}}
```

### Initialize (Step 1)

Establish session with MCP server.

**Request:**
```json
POST /mcp
Content-Type: application/json
Accept: application/json, text/event-stream

{
  "jsonrpc": "2.0",
  "id": 1,
  "method": "initialize",
  "params": {
    "protocolVersion": "2024-11-05",
    "capabilities": {},
    "clientInfo": {
      "name": "WebSocketAI",
      "version": "1.0.0"
    }
  }
}
```

**Response:**
```json
HTTP/1.1 200 OK
Content-Type: text/event-stream
Mcp-Session-Id: abc123-def456-ghi789

event: message
data: {
  "jsonrpc": "2.0",
  "id": 1,
  "result": {
    "serverInfo": {
      "name": "DAWPerformOnCodes REST API",
      "version": "1.0.0"
    }
  }
}
```

**Note:** The response contains `serverInfo` from the MCP server (REST API). The client sends `clientInfo` during initialization (e.g., "WebSocketAI" v1.0.0).

### 2. List Tools

Get available tools from server.

**Request:**
```json
POST /mcp
Mcp-Session-Id: abc123-def456-ghi789

{
  "jsonrpc": "2.0",
  "id": 2,
  "method": "tools/list"
}
```

**Response:**
```json
{
  "jsonrpc": "2.0",
  "id": 2,
  "result": {
    "tools": [
      {
        "name": "list_products",
        "description": "List all products in the catalog",
        "inputSchema": {
          "type": "object",
          "properties": {}
        }
      },
      {
        "name": "get_product",
        "description": "Get detailed information about a specific product",
        "inputSchema": {
          "type": "object",
          "properties": {
            "id": {
              "type": "string",
              "description": "Product GUID"
            }
          },
          "required": ["id"]
        }
      }
    ]
  }
}
```

### 3. Call Tool

Execute a specific tool.

**Request:**
```json
POST /mcp
Mcp-Session-Id: abc123-def456-ghi789

{
  "jsonrpc": "2.0",
  "id": 3,
  "method": "tools/call",
  "params": {
    "name": "list_products",
    "arguments": {}
  }
}
```

**Response:**
```json
{
  "jsonrpc": "2.0",
  "id": 3,
  "result": {
    "content": [
      {
        "type": "text",
        "text": "[{\"id\":\"...\",\"name\":\"Product A\",\"description\":\"...\",\"price\":99.99,\"stock\":10}]"
      }
    ]
  }
}
```

## MCP Client

### Client Implementation

**File:** `c_sharp/websocket/AI/MCPClientService.cs`

```csharp
public class MCPClientService
{
    private readonly HttpClient _httpClient;
    private string? _sessionId;
    private MCPStatus _status = MCPStatus.Connecting;

    // Initialize session with retry logic
    public async Task InitializeAsync()

    // List available tools (returns empty list if disconnected)
    public async Task<List<McpTool>> ListToolsAsync(CancellationToken ct)

    // Call a specific tool (returns error message if disconnected)
    public async Task<string?> CallToolAsync(
        string toolName,
        Dictionary<string, object> arguments,
        CancellationToken ct)

    // Check health status
    public async Task<MCPHealthStatus> CheckHealthAsync(CancellationToken ct)
}
```

### Connection States

**Status Enum:** `websocket.AI.MCPStatus`

| State | Description |
|-------|-------------|
| `Connecting` | MCP client is connecting or retrying |
| `Connected` | MCP is connected and ready |
| `Disconnected` | MCP is disconnected (graceful degradation mode) |
| `Failed` | MCP connection failed (will retry) |

### Retry Logic with Exponential Backoff

The MCP client automatically retries connection with exponential backoff:

**Retry Configuration:**
```csharp
private const int MaxRetries = 5;
private readonly TimeSpan[] _retryDelays = new[]
{
    TimeSpan.FromSeconds(2),   // Attempt 1: 2 seconds
    TimeSpan.FromSeconds(5),   // Attempt 2: 5 seconds
    TimeSpan.FromSeconds(10),  // Attempt 3: 10 seconds
    TimeSpan.FromSeconds(15),  // Attempt 4: 15 seconds
    TimeSpan.FromSeconds(30)   // Attempt 5: 30 seconds
};
```

**Retry Flow:**
```
┌─────────────────────────────────────────────────────────────────────────┐
│                    MCP CLIENT CONNECTION FLOW                          │
├─────────────────────────────────────────────────────────────────────────┤
│                                                                         │
│  1. InitializeAsync() Called                                           │
│     │                                                                   │
│     ▼                                                                   │
│  2. Status → Connecting                                                │
│     │                                                                   │
│     ▼                                                                   │
│  3. Attempt Connection (Attempt 1/5)                                   │
│     │                                                                   │
│     ├─ Success → Status → Connected → Ready                             │
│     │                                                                   │
│     └─ Failed → Wait 2 seconds → Retry (Attempt 2/5)                   │
│                  │                                                      │
│                  ├─ Success → Status → Connected                       │
│                  │                                                      │
│                  └─ Failed → Wait 5 seconds → Retry (Attempt 3/5)      │
│                               │                                         │
│                               └─ ... (continues up to 5 attempts)       │
│                                                                         │
│  4. All Attempts Failed                                                │
│     │                                                                   │
│     ▼                                                                   │
│  5. Status → Disconnected (Graceful Degradation Mode)                  │
│     │                                                                   │
│     └─ AI operates WITHOUT tools (continues working)                   │
│                                                                         │
└─────────────────────────────────────────────────────────────────────────┘
```

**Startup Behavior:**
- On application start, MCP client attempts to connect
- Each failure triggers a retry with increasing delay
- Total maximum wait time: 2 + 5 + 10 + 15 + 30 = 62 seconds
- After all retries exhausted, enters graceful degradation mode

### Graceful Degradation

When MCP is unavailable, the system continues to operate with reduced functionality:

**What Still Works:**
- ✅ Regular chat messages (broadcast, private, rooms)
- ✅ AI responses without tool calling
- ✅ User presence (join/leave, typing indicators)
- ✅ Message history and persistence

**What Doesn't Work:**
- ❌ AI tool calling (list_products, get_product, etc.)
- ❌ Product data queries via AI

**Degraded Mode Response:**
```csharp
// When MCP is disconnected, tool calls return error messages
public async Task<string?> CallToolAsync(string toolName, Dictionary<string, object> arguments, CancellationToken ct)
{
    if (!IsConnected)
    {
        return $"Error: MCP Server not connected. Tool '{toolName}' is not available in degraded mode.";
    }
    // ... normal tool execution
}
```

**User Experience in Degraded Mode:**
```
User: /ai ask What products do you have?

AI: I apologize, but I'm currently unable to access the product database
    through the MCP Server. The system is operating in degraded mode.

    You can still:
    • Send regular chat messages
    • Use the product management panel on the left
    • View and manage products directly

    The MCP Server connection will be automatically retried in the background.
```

### Health Status

**Health Status Structure:** `websocket.AI.MCPHealthStatus`

```csharp
public class MCPHealthStatus
{
    public bool IsHealthy { get; set; }
    public string ServerUrl { get; set; }
    public string? Message { get; set; }
    public int ToolCount { get; set; }
    public MCPStatus Status { get; set; }
}
```

**Health Check Response Examples:**

**Connected:**
```json
{
  "isHealthy": true,
  "serverUrl": "http://localhost:15000",
  "message": "MCP Server is connected and ready",
  "toolCount": 18,
  "status": "connected"
}
```

**Connecting:**
```json
{
  "isHealthy": false,
  "serverUrl": "http://localhost:15000",
  "message": "Connecting to MCP Server... (Attempt 2/5)",
  "toolCount": 0,
  "status": "connecting"
}
```

**Disconnected:**
```json
{
  "isHealthy": false,
  "serverUrl": "http://localhost:15000",
  "message": "MCP Server is disconnected - AI operating in degraded mode without tools",
  "toolCount": 0,
  "status": "disconnected"
}
```

### MCP Status Events (Frontend)

The MCP client sends status events to the frontend via SignalR:

| Event | Description | When Fired |
|-------|-------------|-----------|
| `ai_mcp_status` | General MCP health status | After every AI request |
| `ai_mcp_connecting` | MCP is connecting (retrying) | During connection attempts |
| `ai_mcp_connected` | MCP connected successfully | After successful connection |
| `ai_mcp_disconnected` | MCP disconnected (degraded mode) | After all retries failed |

**Frontend Integration Example:**
```typescript
// In Pinia store (chat.ts)
connection.on("ai_mcp_connecting", (username, messageId, statusJson) => {
  const status = JSON.parse(statusJson);
  mcpHealthStatus.value = {
    isHealthy: false,
    serverUrl: status.serverUrl,
    message: status.message,
    toolCount: 0,
    status: 'connecting'
  };
});

connection.on("ai_mcp_connected", (username, messageId, statusJson) => {
  const status = JSON.parse(statusJson);
  mcpHealthStatus.value = {
    isHealthy: true,
    serverUrl: status.serverUrl,
    message: "MCP Server is connected and ready",
    toolCount: status.toolCount,
    status: 'connected'
  };
});

connection.on("ai_mcp_disconnected", (username, messageId, statusJson) => {
  const status = JSON.parse(statusJson);
  mcpHealthStatus.value = {
    isHealthy: false,
    serverUrl: status.serverUrl,
    message: "MCP Server is disconnected - AI operating in degraded mode",
    toolCount: 0,
    status: 'disconnected'
  };
});
```

### Session Management

The MCP client manages sessions automatically:

1. **Initialize:** Sends initialize request, extracts session ID from response headers
2. **Subsequent Calls:** Includes `Mcp-Session-Id` header in all requests
3. **Session Lifecycle:** Session persists for client lifetime

### Error Handling

```csharp
try
{
    var result = await _mcpClient.CallToolAsync("list_products", new(), ct);
    // Process result
}
catch (Exception ex)
{
    _logger.LogError(ex, "MCP tool call failed");
    return $"Error: {ex.Message}";
}
```

## AI Integration

### Tool Calling Flow

The AI service integrates MCP tools for function calling:

```
User Query
    │
    ▼
AIService.StreamResponseAsync()
    │
    ├─ 1. List MCP Tools
    │   └─ mcpClient.ListToolsAsync()
    │
    ├─ 2. Convert to LLM Functions
    │   └─ ConvertMcpToolsToLlmFunctions()
    │       (MCP inputSchema → LLM parameters)
    │
    ├─ 3. Call LLM with Tools
    │   └─ CallLlmWithToolsAsync(messages, toolDefinitions)
    │
    ├─ 4. LLM Returns Tool Call
    │   └─ { tool_calls: [{ function: { name: "list_products", arguments: {} } }] }
    │
    ├─ 5. Execute Tool via MCP
    │   └─ mcpClient.CallToolAsync("list_products", {})
    │
    ├─ 6. Return Result to LLM
    │   └─ Append tool result to message history
    │
    └─ 7. Generate Final Response
        └─ Stream tokens to user
```

### Function Schema Conversion

MCP uses `inputSchema`, LLM uses `parameters`:

```csharp
private object ConvertMcpToolsToLlmFunctions(List<McpTool> mcpTools)
{
    return new
    {
        tools = mcpTools.Select(t => new
        {
            type = "function",
            @function = new
            {
                name = t.Name,
                description = t.Description,
                parameters = t.InputSchema  // MCP → LLM conversion
            }
        })
    };
}
```

## Testing MCP

### Test with Curl

```bash
# 1. Initialize (get session ID)
curl -X POST http://localhost:15000/mcp \
  -H "Content-Type: application/json" \
  -H "Accept: application/json, text/event-stream" \
  -d '{
    "jsonrpc": "2.0",
    "id": 1,
    "method": "initialize",
    "params": {
      "protocolVersion": "2024-11-05",
      "clientInfo": {"name": "TestClient", "version": "1.0.0"}
    }
  }'

# 2. List tools (use session ID from response)
curl -X POST http://localhost:15000/mcp \
  -H "Content-Type: application/json" \
  -H "Mcp-Session-Id: YOUR_SESSION_ID" \
  -d '{
    "jsonrpc": "2.0",
    "id": 2,
    "method": "tools/list"
  }'

# 3. Call tool
curl -X POST http://localhost:15000/mcp \
  -H "Content-Type: application/json" \
  -H "Mcp-Session-Id: YOUR_SESSION_ID" \
  -d '{
    "jsonrpc": "2.0",
    "id": 3,
    "method": "tools/call",
    "params": {
      "name": "list_products",
      "arguments": {}
    }
  }'
```

### Test with AI

Start the application and use the chat interface:

```
User: /ai ask What products do you have?
AI: [Calls list_products tool, displays results]
```

## Troubleshooting

### Session Not Initialized

**Error:** "MCP session not initialized"

**Solution:** Call `InitializeAsync()` before `ListToolsAsync()` or `CallToolAsync()`.

### Tool Not Found

**Error:** "Tool not found"

**Solution:** Verify tool name matches MCP server definition. Check `/mcp` with `tools/list`.

### Connection Refused

**Error:** Cannot connect to MCP server

**Solution:**
1. Verify REST API is running on port 15000
2. Check MCP server URL in configuration
3. Ensure `/mcp` endpoint is mapped in `Program.cs`

### SSE Format Issues

**Error:** Cannot parse SSE response

**Solution:** Ensure `Accept: application/json, text/event-stream` header is set.

---

*For MCP client details, see: [ARCHITECTURE.md](./ARCHITECTURE.md)*
*For tool definitions, see: [API_REFERENCE.md](./API_REFERENCE.md)*
