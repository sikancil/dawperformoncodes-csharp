# API Reference

Complete reference for all commands, events, and endpoints in the DAWPerformOnCodes application.

## Table of Contents

- [Data Structures](#data-structures)
- [Chat Commands](#chat-commands)
- [SignalR Hub Methods](#signalr-hub-methods)
- [SignalR Client Events](#signalr-client-events)
- [REST API Endpoints](#rest-api-endpoints)
- [MCP Tools](#mcp-tools)

---

## Data Structures

### MessagePill

Represents a command pill/badge in a message. Used to provide interactive elements within messages.

**Type**: `websocket.Models.MessagePill`

**Properties:**

| Property | Type | Description |
|----------|------|-------------|
| `Id` | string | Unique identifier for the pill |
| `Type` | string | Pill type (default: "command") |
| `Value` | string | Value/command to execute |
| `Label` | string | Display label text |
| `Icon` | string | Optional icon identifier |

**Usage Example:**
```csharp
var pills = new List<MessagePill>
{
    new() { Id = "1", Type = "command", Value = "/help", Label = "Help", Icon = "?" }
};

await SendMessage("John", "Hello!", pills);
```

**SignalR Transmission:**
- Pills are serialized to JSON with camelCase naming policy
- Sent as third parameter in `SendMessage`, `SendPrivateMessage`, `SendAIMessage`
- Frontend receives as JSON string and parses for display

**Frontend (TypeScript):**
```typescript
interface MessagePill {
  id: string;
  type: string;
  value: string;
  label: string;
  icon: string;
}
```

---

## Chat Commands

Commands are entered in the chat input. Commands start with `/`.

### `/help`

Display available commands.

**Usage:** `/help`

**Response:** Help text modal showing all commands.

---

### `/broadcast <message>`

Explicitly broadcast a message to all connected users.

**Usage:** `/broadcast Hello everyone!`

**Note:** Regular messages (without `/`) are broadcast automatically.

---

### `/tell <user> <message>`

Send a private message to a specific user.

**Usage:** `/tell John Hey, are you there?`

**Response:** Message appears only for sender and recipient with lock icon.

---

### `/ai ask <query>`

Ask AI a question with tool calling support.

**Usage:** `/ai ask What products do you have in stock?`

**Response:** Streaming AI response with real-time tool calls.

---

### `/ai read [count]`

Read recent messages from chat history.

**Usage:**
- `/ai read` - Read last 10 messages (default)
- `/ai read 20` - Read last 20 messages

**Note:** Message persistence must be configured for this to work.

---

### `/ai summary [count]`

Get AI-generated summary of recent messages.

**Usage:**
- `/ai summary` - Summarize last 20 messages (default)
- `/ai summary 50` - Summarize last 50 messages

---

## SignalR Hub Methods

### Connection

#### Connect

**URL:** `http://localhost:15100/chathub?username=<username>`

**Method:** GET (WebSocket handshake)

**Description:** Establish SignalR connection with username.

**Example:**
```javascript
const connection = new signalR.HubConnectionBuilder()
    .withUrl("http://localhost:15100/chathub?username=John")
    .build();
await connection.start();
```

---

### Messaging

#### SendMessage

Broadcast a message to all connected clients.

**Method:** `SendMessage(username, message)`

**Parameters:**
- `username` (string) - Sender's username
- `message` (string) - Message content

**Event Sent:** `ReceiveMessage`

**Example:**
```javascript
await connection.invoke("SendMessage", "John", "Hello everyone!");
```

---

#### SendPrivateMessage

Send a private message to a specific user.

**Method:** `SendPrivateMessage(toUser, fromUser, message)`

**Parameters:**
- `toUser` (string) - Recipient's username
- `fromUser` (string) - Sender's username
- `message` (string) - Message content

**Event Sent:** `ReceivePrivateMessage`

**Example:**
```javascript
await connection.invoke("SendPrivateMessage", "Alice", "John", "Hey Alice!");
```

---

#### SendAIMessage

Send a message to AI with streaming response and tool calling.

**Method:** `SendAIMessage(username, message)`

**Parameters:**
- `username` (string) - Sender's username
- `message` (string) - Question/prompt for AI

**Events Sent:**
- `ai_tool_call` - Tool being called
- `ai_tool_error` - Tool execution error
- `ai_response_start` - AI response starting
- `ai_response_token` - Response token (streaming)
- `ai_response_complete` - AI response finished

**Example:**
```javascript
await connection.invoke("SendAIMessage", "John", "What products do you have?");
```

---

#### ProcessAICommand

Execute an AI command (`/help`, `/ai read`, `/ai summary`).

**Method:** `ProcessAICommand(command)`

**Parameters:**
- `command` (string) - Full command string

**Event Sent:** `AICommandResult`

**Example:**
```javascript
await connection.invoke("ProcessAICommand", "/ai read 10");
```

---

### Rooms

#### JoinRoom

Add current connection to a room.

**Method:** `JoinRoom(roomName)`

**Parameters:**
- `roomName` (string) - Room name to join

**Event Sent:** `UserJoinedRoom`

**Example:**
```javascript
await connection.invoke("JoinRoom", "general");
```

---

#### LeaveRoom

Remove current connection from a room.

**Method:** `LeaveRoom(roomName)`

**Parameters:**
- `roomName` (string) - Room name to leave

**Event Sent:** `UserLeftRoom`

**Example:**
```javascript
await connection.invoke("LeaveRoom", "general");
```

---

#### SendRoomMessage

Send a message to all members of a specific room.

**Method:** `SendRoomMessage(roomName, username, message)`

**Parameters:**
- `roomName` (string) - Target room name
- `username` (string) - Sender's username
- `message` (string) - Message content

**Event Sent:** `ReceiveRoomMessage`

**Example:**
```javascript
await connection.invoke("SendRoomMessage", "general", "John", "Hello room!");
```

---

### Indicators

#### Typing

Send typing indicator to all other users.

**Method:** `Typing(username)`

**Parameters:**
- `username` (string) - Username who is typing

**Event Sent:** `UserTyping`

**Example:**
```javascript
await connection.invoke("Typing", "John");
```

---

## SignalR Client Events

### Event Flow Diagram

```mermaid
graph LR
    subgraph ClientEvents["Client → Server (Hub Methods)"]
        SendMessage["SendMessage"]
        SendAIMessage["SendAIMessage"]
        SendPrivateMessage["SendPrivateMessage"]
        JoinRoom["JoinRoom"]
        Typing["Typing"]
    end

    subgraph BroadcastEvents["Server → All Clients"]
        ReceiveMessage["ReceiveMessage"]
        UserJoined["UserJoined"]
        UserLeft["UserLeft"]
        ConnectedUsers["ConnectedUsers"]
        UserTyping["UserTyping"]
    end

    subgraph PrivateEvents["Server → Specific Client"]
        ReceivePrivateMessage["ReceivePrivateMessage"]
    end

    subgraph AIEvents["Server → All Clients (Streaming)"]
        AIResponseStart["ai_response_start"]
        AIResponseToken["ai_response_token"]
        AIResponseComplete["ai_response_complete"]
        AIToolCallStart["ai_tool_call_start"]
        AIToolCallComplete["ai_tool_call_complete"]
        AITurnStart["ai_turn_start"]
        AITurnComplete["ai_turn_complete"]
    end

    subgraph MCPEvents["Server → All Clients (Status)"]
        MCPConnecting["ai_mcp_connecting"]
        MCPConnected["ai_mcp_connected"]
        MCPDisconnected["ai_mcp_disconnected"]
        MCPStatus["ai_mcp_status"]
    end

    SendMessage --> BroadcastEvents
    SendAIMessage --> AIEvents
    SendAIMessage --> MCPEvents
    SendPrivateMessage --> PrivateEvents
    JoinRoom --> BroadcastEvents
    Typing --> BroadcastEvents

    classDef client fill:#e1f5fe,stroke:#01579b,stroke-width:2px
    classDef broadcast fill:#e8f5e9,stroke:#1b5e20,stroke-width:2px
    classDef private fill:#fff3e0,stroke:#e65100,stroke-width:2px
    classDef ai fill:#f3e5f5,stroke:#4a148c,stroke-width:2px
    classDef mcp fill:#fce4ec,stroke:#880e4f,stroke-width:2px

    class SendMessage,SendAIMessage,SendPrivateMessage,JoinRoom,Typing client
    class ReceiveMessage,UserJoined,UserLeft,ConnectedUsers,UserTyping broadcast
    class ReceivePrivateMessage private
    class AIResponseStart,AIResponseToken,AIResponseComplete,AIToolCallStart,AIToolCallComplete,AITurnStart,AITurnComplete ai
    class MCPConnecting,MCPConnected,MCPDisconnected,MCPStatus mcp
```

### Connection Events

#### UserJoined

Fired when a new user connects.

**Parameters:**
- `username` (string) - Username of new user

**Example:**
```javascript
connection.on("UserJoined", (username) => {
    console.log(`${username} joined the chat`);
});
```

---

#### UserLeft

Fired when a user disconnects.

**Parameters:**
- `username` (string) - Username of user who left

**Example:**
```javascript
connection.on("UserLeft", (username) => {
    console.log(`${username} left the chat`);
});
```

---

#### ConnectedUsers

Fired when the list of connected users changes.

**Parameters:**
- `usernames` (string[]) - Array of connected usernames

**Example:**
```javascript
connection.on("ConnectedUsers", (usernames) => {
    console.log("Connected users:", usernames);
});
```

---

### Message Events

#### ReceiveMessage

Fired when a broadcast message is received.

**Parameters:**
- `username` (string) - Sender's username
- `message` (string) - Message content

**Example:**
```javascript
connection.on("ReceiveMessage", (username, message) => {
    addMessageToChat(username, message, false);
});
```

---

#### ReceivePrivateMessage

Fired when a private message is received.

**Parameters:**
- `fromUser` (string) - Sender's username
- `message` (string) - Message content

**Example:**
```javascript
connection.on("ReceivePrivateMessage", (fromUser, message) => {
    addPrivateMessageToChat(fromUser, message);
});
```

---

#### ReceiveRoomMessage

Fired when a room message is received.

**Parameters:**
- `roomName` (string) - Room name
- `username` (string) - Sender's username
- `message` (string) - Message content

**Example:**
```javascript
connection.on("ReceiveRoomMessage", (roomName, username, message) => {
    addRoomMessageToChat(roomName, username, message);
});
```

---

### Room Events

#### UserJoinedRoom

Fired when a user joins a room.

**Parameters:**
- `username` (string) - Username of user who joined
- `roomName` (string) - Room name

**Example:**
```javascript
connection.on("UserJoinedRoom", (username, roomName) => {
    console.log(`${username} joined ${roomName}`);
});
```

---

#### UserLeftRoom

Fired when a user leaves a room.

**Parameters:**
- `username` (string) - Username of user who left
- `roomName` (string) - Room name

**Example:**
```javascript
connection.on("UserLeftRoom", (username, roomName) => {
    console.log(`${username} left ${roomName}`);
});
```

---

### Indicator Events

#### UserTyping

Fired when a user is typing.

**Parameters:**
- `username` (string) - Username of user typing

**Example:**
```javascript
connection.on("UserTyping", (username) => {
    showTypingIndicator(username);
});
```

---

### AI Events

#### ai_tool_call_start (NEW)

Fired when AI begins executing an MCP tool with metadata.

**Parameters:**
- `username` (string) - Username who triggered the AI
- `messageId` (string) - Unique message ID for correlation
- `toolName` (string) - Name of tool being called
- `metadata` (string) - JSON string with tool metadata

**Example:**
```javascript
connection.on("ai_tool_call_start", (username, messageId, toolName, metadata) => {
    showToolCallStart(toolName, JSON.parse(metadata));
});
```

---

#### ai_tool_call_complete (NEW)

Fired when an MCP tool execution completes with result.

**Parameters:**
- `username` (string) - Username who triggered the AI
- `messageId` (string) - Unique message ID for correlation
- `toolName` (string) - Name of tool that was called
- `result` (string) - JSON string with tool result

**Example:**
```javascript
connection.on("ai_tool_call_complete", (username, messageId, toolName, result) => {
    showToolCallComplete(toolName, JSON.parse(result));
});
```

---

#### ai_turn_start (NEW)

Fired when AI starts a new turn (for grouping multiple tool calls).

**Parameters:**
- `username` (string) - Username who triggered the AI
- `messageId` (string) - Unique message ID for correlation
- `metadata` (string) - JSON string with turn metadata

**Example:**
```javascript
connection.on("ai_turn_start", (username, messageId, metadata) => {
    startAITurn(JSON.parse(metadata));
});
```

---

#### ai_turn_complete (NEW)

Fired when AI completes a turn (all tool calls finished).

**Parameters:**
- `username` (string) - Username who triggered the AI
- `messageId` (string) - Unique message ID for correlation
- `metadata` (string) - JSON string with turn completion metadata

**Example:**
```javascript
connection.on("ai_turn_complete", (username, messageId, metadata) => {
    completeAITurn(JSON.parse(metadata));
});
```

---

#### ai_tool_call (DEPRECATED - Legacy)

**DEPRECATED:** Use `ai_tool_call_start` and `ai_tool_call_complete` instead.
Fired when AI calls an MCP tool (legacy single event).

**Parameters:**
- `username` (string) - Username who triggered the AI
- `messageId` (string) - Unique message ID for correlation
- `toolName` (string) - Name of tool being called
- `content` (string) - Tool call description

**Example:**
```javascript
connection.on("ai_tool_call", (username, messageId, toolName, content) => {
    showToolCall(toolName, content);
});
```

---

#### ai_tool_error

Fired when an MCP tool returns an error.

**Parameters:**
- `username` (string) - Username who triggered the AI
- `messageId` (string) - Unique message ID for correlation
- `content` (string) - Error message

**Example:**
```javascript
connection.on("ai_tool_error", (username, messageId, content) => {
    showToolError(content);
});
```

---

#### ai_response_start

Fired when AI response starts streaming.

**Parameters:**
- `username` (string) - Username who triggered the AI
- `messageId` (string) - Unique message ID for correlation

**Example:**
```javascript
connection.on("ai_response_start", (username, messageId) => {
    startStreamingResponse(messageId);
});
```

---

#### ai_response_token

Fired for each token in the AI response stream.

**Parameters:**
- `username` (string) - Username who triggered the AI
- `messageId` (string) - Unique message ID for correlation
- `token` (string) - Response token

**Example:**
```javascript
connection.on("ai_response_token", (username, messageId, token) => {
    appendStreamingToken(messageId, token);
});
```

---

#### ai_response_complete

Fired when AI response streaming is complete.

**Parameters:**
- `username` (string) - Username who triggered the AI
- `messageId` (string) - Unique message ID for correlation

**Example:**
```javascript
connection.on("ai_response_complete", (username, messageId) => {
    finishStreamingResponse(messageId);
});
```

---

#### AICommandResult

Fired when an AI command completes (`/ai read`, `/ai summary`, `/help`).

**Parameters:**
- `result` (string) - Command result text

**Example:**
```javascript
connection.on("AICommandResult", (result) => {
    displayCommandResult(result);
});
```

---

### MCP Status Events

#### ai_mcp_status

Fired with current MCP server health status.

**Parameters:**
- `username` (string) - Username who triggered the status check
- `messageId` (string) - Unique message ID for correlation
- `statusJson` (string) - JSON string with MCP health status

**Status JSON Schema:**
```json
{
  "isHealthy": true,
  "serverUrl": "http://localhost:15000",
  "message": "MCP Server is connected and ready",
  "toolCount": 18,
  "status": "connected"
}
```

**Status Values:** `connecting`, `connected`, `disconnected`, `failed`

**Example:**
```javascript
connection.on("ai_mcp_status", (username, messageId, statusJson) => {
    const status = JSON.parse(statusJson);
    updateMCPStatus(status);
});
```

---

#### ai_mcp_connecting

Fired when MCP client is connecting (retry in progress).

**Parameters:**
- `username` (string) - Username who triggered the status check
- `messageId` (string) - Unique message ID for correlation
- `statusJson` (string) - JSON string with connection status

**Example:**
```javascript
connection.on("ai_mcp_connecting", (username, messageId, statusJson) => {
    const status = JSON.parse(statusJson);
    showConnecting(status.message); // "Connecting to MCP Server... (Attempt 2/5)"
});
```

---

#### ai_mcp_connected

Fired when MCP client successfully connects.

**Parameters:**
- `username` (string) - Username who triggered the status check
- `messageId` (string) - Unique message ID for correlation
- `statusJson` (string) - JSON string with connection status

**Example:**
```javascript
connection.on("ai_mcp_connected", (username, messageId, statusJson) => {
    const status = JSON.parse(statusJson);
    showConnected(status.toolCount); // "MCP Server is connected - 18 tools available"
});
```

---

#### ai_mcp_disconnected

Fired when MCP client is disconnected (graceful degradation mode).

**Parameters:**
- `username` (string) - Username who triggered the status check
- `messageId` (string) - Unique message ID for correlation
- `statusJson` (string) - JSON string with disconnection status

**Example:**
```javascript
connection.on("ai_mcp_disconnected", (username, messageId, statusJson) => {
    const status = JSON.parse(statusJson);
    showDisconnected(status.message); // "MCP Server is disconnected - AI operating in degraded mode"
});
```

---

## REST API Endpoints

### Products

#### GET /products

Get all products.

**Response:** 200 OK

```json
[
  {
    "id": "550e8400-e29b-41d4-a716-446655440001",
    "name": "Sample Product",
    "description": "A sample product",
    "price": 99.99,
    "stock": 10
  }
]
```

---

#### GET /products/{id}

Get a specific product by ID.

**Parameters:**
- `id` (GUID) - Product ID

**Response:** 200 OK or 404 Not Found

```json
{
  "id": "550e8400-e29b-41d4-a716-446655440001",
  "name": "Sample Product",
  "description": "A sample product",
  "price": 99.99,
  "stock": 10
}
```

---

#### POST /products

Create a new product.

**Request Body:**
```json
{
  "id": "550e8400-new-product",
  "name": "New Product",
  "description": "A new product",
  "price": 99.99,
  "stock": 10
}
```

**Response:** 201 Created

**Location Header:** `/products/{id}`

---

#### PUT /products/{id}

Update an existing product.

**Parameters:**
- `id` (GUID) - Product ID

**Request Body:**
```json
{
  "id": "550e8400-e29b-41d4-a716-446655440001",
  "name": "Updated Product",
  "description": "Updated description",
  "price": 149.99,
  "stock": 15
}
```

**Response:** 200 OK or 404 Not Found

---

#### DELETE /products/{id}

Delete a product.

**Parameters:**
- `id` (GUID) - Product ID

**Response:** 204 No Content or 404 Not Found

---

#### POST /api/reset

Reset the database to initial state (re-runs seeders).

**Response:** 200 OK

```json
{
  "message": "Database reset successfully. All data restored to initial state.",
  "timestamp": "2026-03-26T07:30:00Z"
}
```

---

### Categories

#### GET /categories

Get all product categories.

**Response:** 200 OK

```json
[
  {
    "id": "electronics",
    "name": "Electronics",
    "description": "Electronic devices and accessories"
  },
  {
    "id": "office",
    "name": "Office Supplies",
    "description": "Office equipment and supplies"
  }
]
```

---

### Health

#### GET /health

Check API and database health.

**Response:** 200 OK

```json
{
  "status": "healthy",
  "database": "connected",
  "timestamp": "2026-03-26T07:30:00Z"
}
```

---

## MCP Tools

### list_products

List all products in the catalog with optional filtering, sorting, and pagination.

**Parameters:**
- `minStock` (int, optional) - Minimum stock level filter
- `maxStock` (int, optional) - Maximum stock level filter
- `sortBy` (string, optional) - Sort field: "name", "price", or "stock" (default: "name")
- `sortOrder` (string, optional) - Sort order: "asc" or "desc" (default: "asc")
- `limit` (int, optional) - Items per page, max 100 (default: 50)
- `page` (int, optional) - Page number (default: 1)

**Returns:** JSON with products array and pagination info

```json
{
  "products": [
    {
      "id": "550e8400-e29b-41d4-a716-446655440001",
      "name": "Sample Product",
      "description": "A sample product",
      "price": 99.99,
      "stock": 10
    }
  ],
  "pagination": {
    "page": 1,
    "limit": 50,
    "total": 150,
    "pages": 3
  },
  "filters": {
    "minStock": null,
    "maxStock": null
  }
}
```

---

### get_product

Get a specific product by ID.

**Parameters:**
- `id` (string) - Product GUID

**Returns:** Single product object or error

```json
{
  "id": "550e8400-e29b-41d4-a716-446655440001",
  "name": "Sample Product",
  "description": "A sample product",
  "price": 99.99,
  "stock": 10
}
```

---

### create_product

Create a new product.

**Parameters:**
- `name` (string) - Product name
- `description` (string) - Product description
- `price` (decimal) - Product price (> 0)
- `stock` (int) - Stock quantity (>= 0)

**Returns:** Created product with new ID

```json
{
  "id": "new-guid-here",
  "name": "New Product",
  "description": "A new product",
  "price": 99.99,
  "stock": 10
}
```

---

### update_product

Update an existing product.

**Parameters:**
- `id` (string) - Product GUID
- `name` (string) - New product name
- `description` (string) - New product description
- `price` (decimal) - New price
- `stock` (int) - New stock quantity

**Returns:** Updated product or error

---

### delete_product

Delete a product by ID.

**Parameters:**
- `id` (string) - Product GUID

**Returns:** Success message or error

```json
{
  "success": true,
  "message": "Product 550e8400-e29b-41d4-a716-446655440001 deleted"
}
```

---

### get_all_categories

Get all product categories with their details.

**Parameters:** None

**Returns:** JSON array of categories

```json
[
  {
    "id": "electronics",
    "name": "Electronics",
    "description": "Electronic devices and accessories"
  }
]
```

---

### search_categories

Search for categories by name with partial matching.

**Parameters:**
- `query` (string) - Search query for category name

**Returns:** JSON array of matching categories

```json
[
  {
    "id": "electronics",
    "name": "Electronics",
    "description": "Electronic devices and accessories"
  }
]
```

---

### get_category_statistics

Get aggregated statistics for all categories including total stock (SUM), product count, minimum price, maximum price, and average price. Includes an 'ALL_CATEGORIES' summary row with pre-computed grand totals.

**Parameters:** None

**Use cases:**
- "What's the total stock across all products?"
- "Show me category totals and stock levels"
- "What's the average price per category?"
- "Which category has the most products?"

**Returns:** JSON array with statistics for each category

```json
[
  {
    "category_id": "electronics",
    "total_stock": 125,
    "product_count": 8,
    "min_price": 29.99,
    "max_price": 2499.99,
    "avg_price": 849.50
  },
  {
    "category_id": "ALL_CATEGORIES",
    "total_stock": 350,
    "product_count": 25,
    "min_price": 9.99,
    "max_price": 2499.99,
    "avg_price": 455.30
  }
]
```

---

### get_products_by_category

Get products in a specific category with sorting and pagination.

**Parameters:**
- `categoryId` (string) - Category ID (e.g., "electronics", "office")
- `sortBy` (string, optional) - Sort field: "name", "price", or "stock" (default: "name")
- `sortOrder` (string, optional) - Sort order: "asc" or "desc" (default: "asc")
- `limit` (int, optional) - Items per page, max 100 (default: 10)
- `page` (int, optional) - Page number (default: 1)

**Returns:** JSON with products array and pagination info

```json
{
  "category_id": "electronics",
  "products": [
    {
      "id": "550e8400-e29b-41d4-a716-446655440001",
      "name": "Laptop",
      "description": "High-performance laptop",
      "price": 1299.99,
      "stock": 15,
      "category_id": "electronics"
    }
  ],
  "pagination": {
    "page": 1,
    "limit": 10,
    "total": 25,
    "pages": 3
  }
}
```

---

### get_all_products_in_category

Get all products in a specific category without pagination.

**Parameters:**
- `categoryId` (string) - Category ID (e.g., "electronics", "office")

**Returns:** JSON array of all products in the category

```json
[
  {
    "id": "550e8400-e29b-41d4-a716-446655440001",
    "name": "Laptop",
    "description": "High-performance laptop",
    "price": 1299.99,
    "stock": 15
  }
]
```

---

### search_products

Search products by name with partial matching, sorting, and pagination.

**Parameters:**
- `query` (string) - Search query for product name (partial match)
- `sortBy` (string, optional) - Sort field: "name", "price", or "stock" (default: "name")
- `sortOrder` (string, optional) - Sort order: "asc" or "desc" (default: "asc")
- `limit` (int, optional) - Items per page, max 100 (default: 10)
- `page` (int, optional) - Page number (default: 1)

**Returns:** JSON with matching products and pagination info

```json
{
  "query": "laptop",
  "products": [
    {
      "id": "550e8400-e29b-41d4-a716-446655440001",
      "name": "Laptop",
      "description": "High-performance laptop",
      "price": 1299.99,
      "stock": 15,
      "category_id": "electronics"
    }
  ],
  "pagination": {
    "page": 1,
    "limit": 10,
    "total": 5,
    "pages": 1
  }
}
```

---

### count_products

Count the total number of products in the catalog.

**Parameters:** None

**Returns:** Count result

```json
{
  "total": 150,
  "message": "Total products: 150"
}
```

---

### count_products_in_category

Count the number of products in a specific category.

**Parameters:**
- `categoryId` (string) - Category ID (e.g., "electronics", "office")

**Returns:** Count result for the category

```json
{
  "category_id": "electronics",
  "total": 45,
  "message": "Total products in category 'electronics': 45"
}
```

---

## Error Codes

### HTTP Status Codes

| Code | Meaning |
|------|---------|
| 200 | OK - Request successful |
| 201 | Created - Resource created |
| 204 | No Content - Deletion successful |
| 400 | Bad Request - Invalid input |
| 404 | Not Found - Resource doesn't exist |
| 500 | Internal Server Error |

### SignalR Errors

| Error | Cause | Solution |
|-------|-------|----------|
| Connection failed | Backend not running | Start WebSocket backend |
| CORS error | Origin not allowed | Check CORS configuration |
| Hub method not found | Method name typo | Verify method name |

---

*For architecture details, see: [ARCHITECTURE.md](./ARCHITECTURE.md)*
*For development setup, see: [DEVELOPMENT.md](./DEVELOPMENT.md)*
