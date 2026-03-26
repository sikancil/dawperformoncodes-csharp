# Vue Frontend Documentation

Complete guide to the Vue 3 frontend component of the DAWPerformOnCodes application.

## Overview

The Vue 3 frontend provides a real-time chat interface with AI assistance and product management capabilities.

**Location:** `vue_frontend/`
**Port:** 15173 (dev)
**Framework:** Vue 3 with TypeScript
**State Management:** Pinia
**Real-time:** SignalR

## Quick Reference

| Component | Location | Purpose |
|-----------|----------|---------|
| ProductList | `components/Sidebar/` | Display product list with pagination |
| ProductForm | `components/Sidebar/` | Create/edit products |
| ApiStatus | `components/Sidebar/` | API health indicator |
| MCPStatusModal | `components/Sidebar/` | MCP server status modal |
| ChatArea | `components/Chat/` | Main chat container |
| CommandInput | `components/Chat/` | Command routing and input |
| MessageBubble | `components/Chat/` | Individual message display |
| UnifiedAIResponse | `components/Chat/` | AI response with tool calls |
| JsonViewer | `components/Chat/` | JSON data viewer |
| SelectDropdown | `components/common/` | Reusable dropdown with direction |
| DropdownMenu | `components/common/` | 3-dot menu for actions |
| ConfirmDialog | `components/common/` | Confirmation dialog |
| ToastContainer | `components/Toast/` | Toast notifications |
| Collapsible | `components/ui/collapsible/` | Collapsible root (reka-ui wrapper) |
| CollapsibleTrigger | `components/ui/collapsible/` | Collapsible trigger button |
| CollapsibleContent | `components/ui/collapsible/` | Collapsible content area |
| CheckIcon | `components/ui/icons/` | Success checkmark icon |
| ChevronDownIcon | `components/ui/icons/` | Down arrow icon |
| ChevronRightIcon | `components/ui/icons/` | Right arrow icon |
| LoaderIcon | `components/ui/icons/` | Loading spinner icon |
| XIcon | `components/ui/icons/` | Close/X icon |

## Project Structure

```
vue_frontend/
├── src/
│   ├── App.vue                 # Root component
│   ├── main.ts                 # App entry point
│   ├── vite-env.d.ts           # Vite type definitions
│   │
│   ├── components/
│   │   ├── Sidebar/
│   │   │   ├── ProductList.vue
│   │   │   ├── ProductForm.vue
│   │   │   └── ApiStatus.vue
│   │   │
│   │   ├── Chat/
│   │   │   ├── ChatArea.vue
│   │   │   ├── CommandInput.vue
│   │   │   ├── MessageBubble.vue
│   │   │   └── UnifiedAIResponse.vue
│   │   │
│   │   ├── common/
│   │   │   ├── SelectDropdown.vue
│   │   │   ├── DropdownMenu.vue
│   │   │   └── ConfirmDialog.vue
│   │   │
│   │   ├── Toast/
│   │   │   └── ToastContainer.vue
│   │   │
│   │   ├── ui/
│   │   │   ├── collapsible/
│   │   │   │   ├── Collapsible.vue
│   │   │   │   ├── CollapsibleTrigger.vue
│   │   │   │   └── CollapsibleContent.vue
│   │   │   └── icons/
│   │   │       ├── CheckIcon.vue
│   │   │       ├── ChevronDownIcon.vue
│   │   │       ├── ChevronRightIcon.vue
│   │   │       ├── LoaderIcon.vue
│   │   │       └── XIcon.vue
│   │   │
│   │   ├── lib/
│   │   │   └── utils.ts            # Utility functions (cn for className merging)
│   │
│   ├── stores/
│   │   ├── api.ts              # Combined API store (products, categories, health, reset)
│   │   ├── chat.ts             # Chat history and AI interaction store
│   │   └── toast.ts            # Toast notification store
│   │
│   ├── services/
│   │   ├── api.ts              # REST API client
│   │   └── signalr.ts          # SignalR connection wrapper
│   │
│   └── types/
│       └── index.ts            # TypeScript definitions
│
├── public/                     # Static assets
├── index.html                  # HTML entry point
├── vite.config.ts              # Vite configuration
└── package.json                # Dependencies
```

## Components

### Sidebar Components

#### ProductList.vue

Displays all products from the REST API.

**Props:** None

**State:**
- `products` - From api store
- `loading` - Loading indicator

**Actions:**
- Select product for editing
- Delete product

**Usage:**
```vue
<ProductList />
```

---

#### ProductForm.vue

Form for creating and editing products.

**Props:**
- `product` - Product to edit (optional)

**Emits:**
- `submit` - Form submitted with product data
- `cancel` - Form cancelled

**Fields:**
- Name (text, required)
- Description (textarea, required)
- Price (number, min 0.01)
- Stock (number, min 0)

**Usage:**
```vue
<ProductForm @submit="handleSubmit" @cancel="handleCancel" />
```

---

#### ApiStatus.vue

Displays API health status with visual indicator.

**State:**
- `isHealthy` - API health status
- `lastCheck` - Last check timestamp

**Indicators:**
- Green dot - Healthy
- Red dot - Unhealthy
- Yellow dot - Unknown

---

#### MCPStatusModal.vue

Modal dialog for displaying MCP server status and connection details.

**Purpose:** Shows MCP server connection state, tool count, and error messages.

**State:**
- `mcpHealth` - MCP health status from store
- `show` - Modal visibility state

**Displays:**
- Connection status (connecting/connected/disconnected/failed)
- Server URL
- Tool count available
- Error messages (if any)

**Usage:**
```vue
<MCPStatusModal
  :show="showMCPStatus"
  @close="showMCPStatus = false"
/>
```

---

### Chat Components

#### ChatArea.vue

Main chat interface container.

**Responsibilities:**
- Display message list
- Handle incoming SignalR events
- Route outgoing messages
- Show typing indicators

**Usage:**
```vue
<ChatArea />
```

---

#### CommandInput.vue

Input field with command routing.

**Commands:**
- `/help` - Show help modal
- `/broadcast <message>` - Broadcast message
- `/tell <user> <message>` - Private message
- `/ai ask <query>` - Ask AI
- `/ai read [count]` - Read messages
- `/ai summary [count]` - Summarize

**Usage:**
```vue
<CommandInput
  :disabled="isStreaming"
  @sendMessage="handleSendMessage"
  @sendPrivateMessage="handleSendPrivateMessage"
  @sendAIMessage="handleSendAIMessage"
/>
```

---

#### MessageBubble.vue

Display individual chat message.

**Props:**
- `message` - Message object
- `username` - Current username

**Variants:**
- `own` - Sent by current user
- `ai` - AI message
- `private` - Private message (with lock icon)

**Usage:**
```vue
<MessageBubble
  :message="message"
  :username="currentUsername"
/>
```

---

#### UnifiedAIResponse.vue

Display streaming AI response.

**Props:**
- `content` - Response content
- `isStreaming` - Streaming state
- `toolCalls` - Tool call information

**Features:**
- Token-by-token display
- Tool call indicators
- Copy to clipboard

---

#### JsonViewer.vue

JSON data viewer for displaying structured data.

**Props:**
- `data` (any, required) - JSON data to display
- `indent` (number, optional) - JSON indentation (default: 2)
- `expanded` (boolean, optional) - Reserved for future use

**Features:**
- Syntax-highlighted JSON output
- Pretty-printed with 2-space indentation
- Monospace font (SF Mono, Monaco, Menlo)
- Word-wrap for long lines
- Auto-formats using JSON.stringify()

**Usage:**
```vue
<JsonViewer :data="{ foo: 'bar', nested: { value: 123 } }" />
```

---

### Common Components

#### SelectDropdown

Reusable dropdown select component with directional support.

**Props:**
- `modelValue` (string, required) - Selected value
- `options` (SelectOption[], required) - Available options
- `placeholder` (string, optional) - Placeholder text
- `disabled` (boolean, optional) - Disable the dropdown
- `direction` ('down' | 'up', optional) - Dropdown direction (default: 'down')

**Emits:**
- `update:modelValue` - Value changed

**Usage:**
```vue
<SelectDropdown
  v-model="itemsPerPage"
  :options="[
    { value: '5', label: '5' },
    { value: '10', label: '10' },
    { value: '20', label: '20' }
  ]"
  direction="up"
/>
```

---

#### DropdownMenu

3-dot menu component for actions (edit, delete, etc.).

**Props:**
- `items` (MenuItem[], required) - Menu items
- `position` ('left' | 'right', optional) - Menu position (default: 'right')

**MenuItem Interface:**
```typescript
interface MenuItem {
  id: string;
  label: string;
  icon?: string;
  type?: 'normal' | 'danger' | 'divider';
  action?: () => void;
}
```

**Usage:**
```vue
<DropdownMenu
  :items="[
    { id: 'edit', label: 'Edit', icon: '✏️', action: handleEdit },
    { id: 'divider', type: 'divider' },
    { id: 'delete', label: 'Delete', icon: '🗑️', type: 'danger', action: handleDelete }
  ]"
/>
```

---

#### ConfirmDialog

Modal dialog for confirming destructive actions.

**Props:**
- `show` (boolean, required) - Show/hide dialog
- `title` (string, required) - Dialog title
- `message` (string, required) - Confirmation message
- `confirmText` (string, optional) - Confirm button text (default: 'Confirm')
- `cancelText` (string, optional) - Cancel button text (default: 'Cancel')

**Emits:**
- `confirm` - User confirmed
- `cancel` - User cancelled

**Usage:**
```vue
<ConfirmDialog
  :show="showDeleteDialog"
  title="Delete Product"
  :message="`Are you sure you want to delete ${product.name}?`"
  confirmText="Delete"
  cancelText="Cancel"
  @confirm="handleConfirmDelete"
  @cancel="showDeleteDialog = false"
/>
```

---

### UI Framework Components

#### Collapsible

Wrapper around reka-ui's Collapsible component for creating expandable/collapsible content sections.

**Components:**
- `Collapsible.vue` - Root wrapper (reka-ui CollapsibleRoot)
- `CollapsibleTrigger.vue` - Trigger button wrapper (reka-ui CollapsibleTrigger)
- `CollapsibleContent.vue` - Content area wrapper (reka-ui CollapsibleContent)

**Props (from reka-ui):**
- `open` (boolean) - Controlled open state
- `disabled` (boolean) - Disable the collapsible
- `defaultOpen` (boolean) - Default open state (uncontrolled)

**Emits:**
- `update:open` - Open state changed

**Usage:**
```vue
<script setup>
import { ref } from 'vue'
import { Collapsible, CollapsibleTrigger, CollapsibleContent } from '@/components/ui/collapsible'

const isOpen = ref(false)
</script>

<template>
  <Collapsible v-model:open="isOpen">
    <CollapsibleTrigger>
      Click to toggle {{ isOpen ? '▼' : '▶' }}
    </CollapsibleTrigger>
    <CollapsibleContent>
      Content to show/hide
    </CollapsibleContent>
  </Collapsible>
</template>
```

**Source Library**: [reka-ui](https://reka-ui.com/) v2.9.2

---

#### JsonViewer

Simple JSON data viewer for displaying structured data.

**Props:**
- `data` (any, required) - JSON data to display
- `indent` (number, optional) - JSON indentation (default: 2)
- `expanded` (boolean, optional) - Not currently used

**Features:**
- Syntax-highlighted JSON output
- Pretty-printed with 2-space indentation
- Monospace font (SF Mono, Monaco, Menlo)
- Word-wrap for long lines

**Usage:**
```vue
<JsonViewer :data="{ foo: 'bar', nested: { value: 123 }" } />
```

---

### Icon Components

SVG icon components used throughout the UI.

#### CheckIcon

Success checkmark icon (green checkmark).

**Size:** 16×16px

**Usage:**
```vue
<CheckIcon />
```

---

#### ChevronDownIcon

Down arrow icon (expanded state indicator).

**Size:** 16×16px

**Usage:**
```vue
<ChevronDownIcon />
```

---

#### ChevronRightIcon

Right arrow icon (collapsed state indicator).

**Size:** 16×16px

**Usage:**
```vue
<ChevronRightIcon />
```

---

#### LoaderIcon

Loading/spinner icon with rotation animation.

**Size:** 16×16px
**Animation:** 0.75s linear infinite rotation

**Usage:**
```vue
<LoaderIcon />
```

---

#### XIcon

Close/X icon (error/cancel indicator).

**Size:** 16×16px

**Usage:**
```vue
<XIcon />
```

---

### Utility Functions

#### lib/utils.ts

Utility functions for common operations.

**cn()** - Conditional className merging

Combines clsx and tailwind-merge for intelligent Tailwind CSS class merging.

```typescript
import { cn } from '@/lib/utils'

// Merge classes with conflict resolution
cn('px-4 py-2', isActive && 'bg-blue-500', 'hover:bg-gray-100')
// Output: 'px-4 py-2 hover:bg-gray-100' (if isActive is true, bg-blue-500 overrides hover)
```

**Dependencies:**
- `clsx` - Conditional className utility
- `tailwind-merge` - Tailwind CSS conflict resolution

---

## Pinia Stores

### api.ts

Combined API data management for products, categories, health checks, and database reset.

```typescript
interface Product {
  id: string;
  name: string;
  description: string;
  price: number;
  stock: number;
  categoryId?: string;  // Optional category ID
}

interface Category {
  id: string;
  name: string;
  description: string;
}

interface ApiState {
  products: Product[];
  categories: Category[];
  loading: boolean;
  error: string | null;
  apiHealth: { status: string; database: string; timestamp: string } | null;
}

// Computed
productsCount: number
totalStock: number
totalValue: number

// Actions - Products
fetchProducts()
createProduct(product: Omit<Product, 'id'>)
updateProduct(product: Product)
deleteProduct(id: string)

// Actions - Categories
fetchCategories()

// Actions - Health & Reset
checkHealth()
resetDatabase()

// Actions - Utility
clearError()
```

**Usage:**
```vue
<script setup lang="ts">
import { useApiStore } from '@/stores/api';

const apiStore = useApiStore();

onMounted(() => {
  apiStore.fetchProducts();
});
</script>
```

---

### chat.ts

Chat history and state management.

```typescript
interface Message {
  id: string;
  user: string;
  content: string;
  timestamp: Date;
  isAI?: boolean;
  isPrivate?: boolean;
}

interface ChatState {
  messages: Message[];
  streamingMessage: string;
  isStreaming: boolean;
  connectedUsers: string[];
}

// Actions
addMessage(message: Message)
appendStreamingToken(token: string)
completeStreaming()
sendMessage(content: string)
sendPrivateMessage(toUser: string, content: string)
```

**Usage:**
```vue
<script setup lang="ts">
import { useChatStore } from '@/stores/chat';
import { storeToRefs } from 'pinia';

const chatStore = useChatStore();
const { messages, isStreaming } = storeToRefs(chatStore);
</script>
```

---

### toast.ts

Toast notification management.

```typescript
interface Toast {
  id: string;
  type: 'success' | 'error' | 'warning' | 'info';
  title?: string;
  message: string;
  duration?: number;
  persistent?: boolean;
}

interface ToastState {
  toasts: Toast[];
}

// Actions
addToast(toast: Omit<Toast, 'id'>): string
removeToast(id: string): void
success(message: string, title?: string): string
error(message: string, title?: string): string
warning(message: string, title?: string): string
info(message: string, title?: string): string
clear(): void
```

**Usage:**
```vue
<script setup lang="ts">
import { useToastStore } from '@/stores/toast';

const toastStore = useToastStore();

// Show success toast
toastStore.success('Product created successfully');

// Show error toast with custom title
toastStore.error('Failed to load data', 'Error');
</script>
```

---

## Services

### api.ts

REST API client for product operations.

```typescript
class ApiService {
  private baseUrl: string;

  async getProducts(): Promise<Product[]>;
  async getProduct(id: string): Promise<Product>;
  async createProduct(product: Omit<Product, 'id'>): Promise<Product>;
  async updateProduct(product: Product): Promise<Product>;
  async deleteProduct(id: string): Promise<void>;
}
```

**Usage:**
```typescript
import { apiService } from '@/services/api';

const products = await apiService.getProducts();
```

---

### signalr.ts

SignalR connection wrapper.

```typescript
class SignalRService {
  private connection: HubConnection;
  private hubUrl: string;

  async connect(username: string): Promise<void>;
  async disconnect(): Promise<void>;

  // Hub methods
  async sendMessage(message: string): Promise<void>;
  async sendPrivateMessage(toUser: string, message: string): Promise<void>;
  async sendAIMessage(message: string): Promise<void>;
  async processCommand(command: string): Promise<void>;

  // Event handlers
  on(event: string, callback: (...args: any[]) => void): void;
  off(event: string): void;
}
```

**Events:**
- `ReceiveMessage` - Broadcast message received
- `ReceivePrivateMessage` - Private message received
- `UserJoined` - User joined chat
- `UserLeft` - User left chat
- `ConnectedUsers` - User list updated
- `ai_response_start` - AI response starting
- `ai_response_token` - AI token received
- `ai_response_complete` - AI response finished
- `ai_tool_call_start` - Tool execution starting with metadata (NEW)
- `ai_tool_call_complete` - Tool execution completed with result (NEW)
- `ai_turn_start` - AI turn starting for grouping tools (NEW)
- `ai_turn_complete` - AI turn completed (NEW)
- `ai_tool_call` - DEPRECATED: Use `ai_tool_call_start/complete` instead
- `ai_tool_error` - Tool error

**Usage:**
```typescript
import { signalrService } from '@/services/signalr';

await signalrService.connect('John');

signalrService.on('ReceiveMessage', (user, message) => {
  console.log(`${user}: ${message}`);
});

await signalrService.sendMessage('Hello everyone!');
```

---

## TypeScript Types

**File:** `src/types/index.ts`

```typescript
export interface Product {
  id: string;
  name: string;
  description: string;
  price: number;
  stock: number;
  categoryId?: string;  // Optional category ID
}

export interface Message {
  id: string;
  user: string;
  content: string;
  timestamp: Date;
  isAI?: boolean;
  isStreaming?: boolean;
  isPrivate?: boolean;
  read?: boolean;
  messageId?: string;  // For AI response correlation
}

export interface ToolCall {
  name: string;
  arguments: Record<string, unknown>;
  messageId?: string;  // For AI response correlation
}
```

---

## Dependencies

### Production Dependencies

**File:** `package.json`

| Package | Version | Purpose |
|---------|---------|---------|
| `vue` | ^3.5.30 | Vue 3 framework |
| `pinia` | ^3.0.4 | State management |
| `@microsoft/signalr` | ^10.0.0 | SignalR client for real-time communication |
| `lucide-vue-next` | ^0.577.0 | Icon library |
| `md-editor-v3` | ^6.4.0 | Markdown editor component |
| `@tailwindcss/postcss` | ^4.2.1 | Tailwind CSS PostCSS integration |
| `tailwindcss` | ^4.2.1 | CSS framework |

### Development Dependencies

| Package | Version | Purpose |
|---------|---------|---------|
| `vite` | ^8.0.0 | Build tool and dev server |
| `vue-tsc` | ^3.2.5 | TypeScript type checking for Vue |
| `typescript` | ~5.9.3 | TypeScript compiler |
| `@vitejs/plugin-vue` | ^6.0.5 | Vue 3 plugin for Vite |
| `reka-ui` | ^2.9.2 | Unstyled UI component library (Collapsible, etc.) |
| `tailwind-merge` | ^3.5.0 | Merge Tailwind classes intelligently |
| `clsx` | ^2.1.1 | Conditional className utility |
| `class-variance-authority` | ^0.7.1 | Variant-based component styling |
| `autoprefixer` | ^10.4.27 | PostCSS plugin for vendor prefixes |
| `postcss` | ^8.5.8 | CSS transformation |
| `esbuild` | ^0.27.4 | JavaScript bundler/minifier |
| `terser` | ^5.46.1 | JavaScript compressor |
| `@types/node` | ^24.12.0 | Node.js type definitions |
| `@vue/tsconfig` | ^0.9.0 | Vue TypeScript config |

### reka-ui Components Used

The project uses reka-ui v2.9.2 for the following UI primitives:

- **Collapsible suite** (3 components):
  - `CollapsibleRoot` - Root component with controlled state
  - `CollapsibleTrigger` - Clickable trigger button
  - `CollapsibleContent` - Expandable content area with animations

**Source**: [reka-ui Documentation](https://reka-ui.com/)

---

## Configuration

### Environment Variables

**Development:** `.env.development`
```env
VITE_API_URL=http://localhost:15000
VITE_HUB_URL=http://localhost:15100/chathub
```

**Production:** Build-time variables
```bash
npm run build -- --mode production
VITE_API_URL=https://api.example.com
VITE_HUB_URL=https://hub.example.com/chathub
```

### Vite Config

**File:** `vite.config.ts`

```typescript
import { defineConfig } from 'vite'
import vue from '@vitejs/plugin-vue'
import { fileURLToPath } from 'node:url'
import { envConfigPlugin } from './vite-plugin-env-config'
import { frontendSchema } from './src/config/schema'

export default defineConfig({
  plugins: [
    vue(),
    // Env config plugin handles all VITE_ prefixed variables
    envConfigPlugin(frontendSchema, {
      verbose: true,
      strictMode: false
    })
  ],
  resolve: {
    alias: {
      '@': fileURLToPath(new URL('./src', import.meta.url))
    }
  },
  server: {
    port: 15173,              // Vue frontend dev server port
    host: true,               // Listen on all addresses
    strictPort: true,         // Enforce port 15173
    cors: true                // Allow CORS from backend during development
  }
})
```

**Configuration:**
- **Dev Server Port:** 15173 (enforced, fails if in use)
- **Host:** All network interfaces (0.0.0.0)
- **Strict Port:** Yes - fails if port 15173 is unavailable
- **CORS:** Enabled for development
- **Env Plugin:** Custom `vite-plugin-env-config` for VITE_ variables

## Styling

The components use scoped CSS with a consistent design system:

**Colors:**
- Primary: Blue (#3b82f6)
- Success: Green (#10b981)
- Warning: Yellow (#f59e0b)
- Error: Red (#ef4444)
- Background: Gray (#f9fafb)

**Spacing:** Tailwind-style scale (4px base unit)

**Typography:** System fonts with clear hierarchy

## Development

### Dev Server

```bash
npm run dev
```

Access at: `http://localhost:15173`

### Type Checking

```bash
npm run type-check
```

### Building

```bash
npm run build
```

Output: `dist/` directory

### Preview

```bash
npm run preview
```

Serve production build locally.

---

*For API reference, see: [API_REFERENCE.md](./API_REFERENCE.md)*
*For architecture, see: [ARCHITECTURE.md](./ARCHITECTURE.md)*
