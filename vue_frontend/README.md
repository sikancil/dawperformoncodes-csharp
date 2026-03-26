# DAWPerformOnCodes Vue Frontend

> **Version**: 0.1.5
> **Author**: [Arif Widianto](https://github.com/sikancil)
> **Repository**: https://github.com/sikancil/dawperformoncodes-csharp

Vue 3 + TypeScript frontend with real-time chat, product management, and AI integration.

## Overview

Progressive web application built with Vue 3, TypeScript, and Vite. Features a split-pane interface with sidebar for product management and main area for real-time chat with AI streaming responses.

## Features

| Feature | Description |
|---------|-------------|
| Sidebar Tabs | Products, New Product Form, API Status |
| Real-time Chat | SignalR WebSocket connection |
| AI Streaming | Token-by-token AI responses |
| Product CRUD | Full create, read, update, delete |
| Commands | `/help`, `/ai ask`, `/ai read`, `/ai summary` |
| Auto-reconnect | SignalR automatic reconnection |
| State Management | Pinia stores for chat and API data |

## Architecture

```mermaid
graph TB
    subgraph Vue["Vue 3 Application"]
        App["App.vue"]
        Sidebar["Sidebar Component"]
        Chat["Chat Area Component"]
    end

    subgraph SidebarComp["Sidebar Components"]
        ProductList["ProductList.vue"]
        ProductForm["ProductForm.vue"]
        ApiStatus["ApiStatus.vue"]
    end

    subgraph ChatComp["Chat Components"]
        CommandInput["CommandInput.vue"]
        MessageBubble["MessageBubble.vue"]
        AIResponse["AIResponse.vue"]
    end

    subgraph Stores["Pinia Stores"]
        ApiStore["api.ts<br/>Products, Health"]
        ChatStore["chat.ts<br/>Messages, Connection"]
    end

    subgraph Services["Services"]
        SignalR["signalr.ts<br/>WebSocket Client"]
        API["api.ts<br/>REST Client"]
    end

    App --> Sidebar
    App --> Chat
    Sidebar --> SidebarComp
    Chat --> ChatComp
    SidebarComp --> Stores
    ChatComp --> Stores
    Stores --> Services

    classDef vue fill:#e1f5fe,stroke:#01579b,stroke-width:2px
    classDef comp fill:#f3e5f5,stroke:#4a148c,stroke-width:2px
    classDef store fill:#e8f5e9,stroke:#1b5e20,stroke-width:2px
    classDef svc fill:#fff3e0,stroke:#e65100,stroke-width:2px

    class App,Vue vue
    class SidebarComp,ChatComp comp
    class Stores store
    class Services svc
```

## Project Structure

```
vue_frontend/
├── src/
│   ├── main.ts              # Application entry
│   ├── App.vue              # Root component
│   ├── style.css            # Global styles
│   │
│   ├── components/
│   │   ├── Sidebar/
│   │   │   ├── ProductList.vue    # Products list with actions
│   │   │   ├── ProductForm.vue    # Create/edit form
│   │   │   └── ApiStatus.vue      # API health status
│   │   │
│   │   └── Chat/
│   │       ├── ChatArea.vue       # Main chat container
│   │       ├── CommandInput.vue   # Message/command input
│   │       ├── MessageBubble.vue  # Message display
│   │       └── AIResponse.vue     # AI streaming response
│   │
│   ├── stores/
│   │   ├── api.ts              # Product/health state
│   │   └── chat.ts             # Chat/connection state
│   │
│   ├── services/
│   │   ├── signalr.ts         # SignalR client wrapper
│   │   └── api.ts             # REST API client
│   │
│   ├── types/
│   │   └── index.ts           # TypeScript types
│   │
│   └── assets/
│       └── [images]
│
├── index.html
├── vite.config.ts
├── tsconfig.json
├── package.json
└── .env.development
```

## Component Overview

### Sidebar Components

| Component | Purpose |
|-----------|---------|
| `ProductList.vue` | Displays products list with edit/delete actions |
| `ProductForm.vue` | Form for creating/editing products |
| `ApiStatus.vue` | Shows REST API and WebSocket connection status |

### Chat Components

| Component | Purpose |
|-----------|---------|
| `ChatArea.vue` | Main chat container with message history |
| `CommandInput.vue` | Input field with command recognition |
| `MessageBubble.vue` | Individual message display (user/AI) |
| `AIResponse.vue` | Streaming AI response display |

## Pinia Stores

### API Store (`stores/api.ts`)

Manages product data and API health status.

```typescript
interface ApiStore {
  products: Product[]
  loading: boolean
  healthStatus: HealthStatus | null

  fetchProducts(): Promise<void>
  checkHealth(): Promise<void>
  createProduct(product: ProductInput): Promise<void>
  updateProduct(id: string, product: ProductInput): Promise<void>
  deleteProduct(id: string): Promise<void>
}
```

### Chat Store (`stores/chat.ts`)

Manages chat messages and SignalR connection.

```typescript
interface ChatStore {
  messages: Message[]
  streamingMessage: string
  connectionState: ConnectionState
  username: string

  connect(username: string): Promise<void>
  disconnect(): Promise<void>
  sendMessage(content: string): void
  sendAIMessage(content: string): void
  sendCommand(command: string): void
}
```

## SignalR Service

The `SignalRService` (`services/signalr.ts`) wraps the SignalR client.

### Connection
```typescript
import { signalRService } from './services/signalr';

// Connect to hub
await signalRService.connect('MyUsername');

// Check connection state
if (signalRService.isConnected()) {
  // Connected
}
```

### Events
```typescript
// Listen for messages
signalRService.on('ReceiveMessage', (user, message) => {
  console.log(`${user}: ${message}`);
});

// Listen for AI streaming
signalRService.on('ai_response_token', (user, token) => {
  console.log(`AI: ${token}`);
});

// Listen for connection state changes
signalRService.on('connectionState', (state) => {
  console.log('Connection:', state);
});
```

### Methods
```typescript
// Send broadcast message
await signalRService.sendMessage('Hello everyone!');

// Send AI message
await signalRService.sendAIMessage('What products do you have?');

// Send private message
await signalRService.sendPrivateMessage('Alice', 'Private message');

// Join room
await signalRService.joinRoom('general');
```

## Commands

| Command | Description | Example |
|---------|-------------|---------|
| `/help` | Show available commands | `/help` |
| `/ai ask <query>` | Ask AI with tool calling | `/ai ask List all products` |
| `/ai read [count]` | Read recent messages | `/ai read 20` |
| `/ai summary` | Get conversation summary | `/ai summary` |
| `/broadcast <msg>` | Broadcast to all users | `/broadcast Hello!` |
| `/tell <user> <msg>` | Send private message | `/tell Alice Hello!` |

## AI Response Events

The AI streaming works through these events:

| Event | Description |
|-------|-------------|
| `ai_response_start` | AI response starting |
| `ai_response_token` | Streaming token received |
| `ai_response_complete` | AI response finished |
| `ai_tool_call` | AI calling MCP tool |
| `ai_tool_error` | Tool call failed |

## Configuration

### Environment Variables

**File**: `.env.development`
```env
VITE_API_URL=http://localhost:15000
VITE_HUB_URL=http://localhost:15100/chathub
```

### TypeScript Types

**File**: `types/index.ts`
```typescript
export interface Product {
  id: string;
  name: string;
  description: string;
  price: number;
  stock: number;
}

export interface Message {
  id: string;
  user: string;
  content: string;
  timestamp: Date;
  isAI?: boolean;
  isPrivate?: boolean;
}

export type ConnectionState =
  | 'disconnected'
  | 'connecting'
  | 'connected'
  | 'reconnecting';
```

## Development

### Installation
```bash
cd vue_frontend
npm install
```

### Run Dev Server
```bash
npm run dev
# Access: http://localhost:15173
```

### Build for Production
```bash
npm run build
```

### Preview Production Build
```bash
npm run preview
```

## Browser Support

| Browser | Version |
|---------|---------|
| Chrome | 90+ |
| Firefox | 88+ |
| Safari | 14+ |
| Edge | 90+ |

WebSocket API required (all modern browsers).

## Technology Stack

| Category | Technology |
|----------|-----------|
| Framework | Vue 3 (Composition API) |
| Language | TypeScript |
| Build Tool | Vite |
| State | Pinia |
| Real-time | SignalR Client (@microsoft/signalr) |
| Styling | CSS (scoped) |

## Dependencies

```json
{
  "dependencies": {
    "@microsoft/signalr": "^10.0.0",
    "pinia": "^3.0.4",
    "vue": "^3.5.30"
  },
  "devDependencies": {
    "@types/node": "^24.12.0",
    "@vitejs/plugin-vue": "^6.0.5",
    "typescript": "~5.9.3",
    "vite": "^8.0.0",
    "vue-tsc": "^3.2.5"
  }
}
```

## Troubleshooting

### Issue: Cannot connect to SignalR
1. Verify WebSocket backend is running on port 15100
2. Check `VITE_HUB_URL` in `.env.development`
3. Check browser console for CORS errors

### Issue: Products not loading
1. Verify REST API is running on port 15000
2. Check `VITE_API_URL` in `.env.development`
3. Check Network tab for failed requests

### Issue: AI responses not streaming
1. Verify AI provider is configured
2. Check browser console for WebSocket errors
3. Ensure user is connected before sending AI message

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
