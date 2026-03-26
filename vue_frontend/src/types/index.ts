/**
 * Product type from REST API
 */
export interface Product {
  id: string;
  name: string;
  description: string;
  price: number;
  stock: number;
  categoryId?: string;  // Optional category ID
}

/**
 * Category type from REST API
 */
export interface Category {
  id: string;
  name: string;
  description?: string;
}

/**
 * Command pill/badge type
 */
export interface MessagePill {
  id: string;
  type: 'command';
  value: string;
  label: string;
  icon: string;
}

/**
 * Chat message type
 */
export interface Message {
  id: string;
  user: string;
  content: string;
  timestamp: Date;
  isAI?: boolean;
  isStreaming?: boolean;
  isPrivate?: boolean;
  read?: boolean;
  structuredResponse?: StructuredAIResponse; // Optional structured AI response
  pills?: MessagePill[]; // Command pills/badges in the message
  toolExecutionTree?: TurnGroup[]; // Preserved tool execution tree for this message (prevents consolidation issue)
}

/**
 * AI tool execution info
 * Tool results are not displayed to users (internal to AI processing)
 */
export interface AIToolExecution {
  toolName: string;
  status: 'calling' | 'error';
  error?: string;
}

/**
 * Structured AI response with multiple sections
 */
export interface StructuredAIResponse {
  thinking?: string;       // AI reasoning/thinking process (expandable)
  toolCalls?: ToolCall[];  // Tool/function calls made (expandable)
  finalResponse: string;   // Final synthesized response (always visible)
}

/**
 * Individual tool call result
 */
export interface ToolCall {
  toolName: string;
  input?: Record<string, unknown>;  // NEW: Input arguments passed to the tool
  status: 'success' | 'error';
  result?: string;
  error?: string;
  timestamp?: Date;
}

/**
 * Connected user type
 */
export interface ConnectedUser {
  connectionId: string;
  username: string;
}

/**
 * MCP Tool type
 */
export interface MCPTool {
  name: string;
  description: string;
}

/**
 * SignalR connection state
 */
export type ConnectionState = 'disconnected' | 'connecting' | 'connected' | 'reconnecting';

/**
 * AI Provider health status
 */
export interface AIHealthStatus {
  isHealthy: boolean;
  providerUrl: string;
  model: string;
  modelAvailable: boolean;
  message: string;
}

/**
 * MCP Server health status
 */
export interface MCPHealthStatus {
  isHealthy: boolean;
  serverUrl: string;
  message: string;
  toolCount: number;
  status: 'connecting' | 'connected' | 'disconnected' | 'failed';
}

/**
 * Tool call node for tree-view display
 * Contains metadata for hierarchical tool execution display
 */
export interface ToolCallNode {
  id: string;
  turnNumber: number;
  parallelIndex: number;
  isParallel: boolean;
  toolName: string;
  input: Record<string, unknown>;
  status: 'calling' | 'success' | 'error';
  result?: string;
  error?: string;
  startTime: number;
  duration?: number;
}

/**
 * Turn group for organizing tool calls
 * Groups tools executed in the same turn (serial or parallel)
 */
export interface TurnGroup {
  number: number;
  isParallel: boolean;
  tools: ToolCallNode[];
}

/**
 * Tool call metadata from backend
 * Matches ToolCallMetadata class in AIService.cs
 */
export interface ToolCallMetadata {
  turnNumber: number;
  parallelIndex: number;
  isParallel: boolean;
  toolName: string;
  input: Record<string, unknown>;
  status: 'calling' | 'success' | 'error';
  result?: string;
  error?: string;
  startTime: number;
  duration?: number;
  id: string;
}
