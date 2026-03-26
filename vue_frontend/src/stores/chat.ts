import { defineStore } from 'pinia';
import { ref, shallowRef, computed, triggerRef } from 'vue';
import type { Message, MessagePill, ConnectionState, AIToolExecution, AIHealthStatus, MCPHealthStatus, StructuredAIResponse, ToolCallNode, TurnGroup, ToolCallMetadata } from '../types';
import { signalRService } from '../services/signalr';
import { useToastStore } from './toast';
import { rafBatcher } from '../utils/performance';

/**
 * Pinia store for chat state and AI interaction
 * Manages messages, streaming AI responses, and connection state
 * Uses message_id for explicit event correlation (replaces timing-based pooling)
 *
 * AUTO-CONNECT BEHAVIOR:
 * - On page load, generates random 8-char username and session ID
 * - Automatically connects to the chat server
 * - On page refresh/close, properly disconnects and destroys session
 * - On new page load, generates fresh credentials and auto-connects
 */
export const useChatStore = defineStore('chat', () => {
  // Track registered SignalR event handlers to prevent duplicates
  const registeredHandlers = ref<Map<string, (...args: any[]) => void>>(new Map());

  // User session state (auto-generated)
  const sessionId = ref<string>('');
  const currentUsername = ref<string>('');

  // State - use shallowRef for large arrays to avoid deep proxy overhead
  const messages = shallowRef<Message[]>([]);
  const MAX_MESSAGES = 100; // Keep last 100 messages
  const TRIM_THRESHOLD = 120; // Start trimming at 120 messages
  const streamingMessage = ref('');
  const isStreaming = ref(false);
  const connectionState = ref<ConnectionState>('disconnected');
  const connectedUsers = ref<string[]>([]);
  const typingUsers = ref<Set<string>>(new Set());
  const commandResult = ref<string | null>(null);

  // AI tool execution state
  const currentToolExecution = ref<AIToolExecution | null>(null);

  // Tool execution tree for hierarchical display - use shallowRef for performance
  const toolExecutionTree = shallowRef<TurnGroup[]>([]);
  const currentTurnNumber = ref<number>(0);
  const isExecutingTools = ref(false);

  // Map to track tool calls by ID for real-time updates
  const toolCallMap = ref<Map<string, ToolCallNode>>(new Map());

  // Structured AI response state (for building during streaming)
  const currentStructuredResponse = ref<Partial<StructuredAIResponse>>({
    toolCalls: [],
  });

  // AI health status
  const aiHealthStatus = ref<AIHealthStatus | null>(null);
  let healthCheckInterval: ReturnType<typeof setInterval> | null = null;

  // MCP health status
  const mcpHealthStatus = ref<MCPHealthStatus | null>(null);

  // AI response session management using message_id for correlation
  // Each AI response session is uniquely identified by its message_id
  const activeAIMessageId = ref<string | null>(null);
  const pendingAIMessages = ref<Map<string, {
    streamingContent: string;
    structuredResponse: Partial<StructuredAIResponse>;
    isComplete: boolean;
  }>>(new Map());

  // Track messages that are currently being finalized to prevent duplicates
  // This is necessary because event handlers can be registered multiple times
  const finalizingMessages = ref<Set<string>>(new Set());

  // Streaming buffer state for RAF batching
  const streamingBuffer = ref<Map<string, string>>(new Map());
  const streamingScheduled = ref<Set<string>>(new Set());

  // Computed
  const messageCount = computed(() => messages.value.length);
  const hasUnreadAI = computed(() => messages.value.some(m => m.isAI && !m.read));
  const hasActiveTool = computed(() => currentToolExecution.value !== null);

  // ============================================
  // USER SESSION UTILITIES
  // ============================================

  /**
   * Generate a random 8-character username
   * Uses only alphanumeric characters for readability
   */
  function generateRandomUsername(): string {
    const chars = 'ABCDEFGHJKLMNPQRSTUVWXYZabcdefghjkmnpqrstuvwxyz23456789';
    let result = '';
    for (let i = 0; i < 8; i++) {
      result += chars.charAt(Math.floor(Math.random() * chars.length));
    }
    return result;
  }

  /**
   * Generate a unique session ID
   * Uses timestamp + random component for uniqueness
   */
  function generateSessionId(): string {
    const timestamp = Date.now().toString(36);
    const random = Math.random().toString(36).substring(2, 8);
    return `${timestamp}-${random}`;
  }

  /**
   * Initialize user session with random credentials
   * Called on page load/mount
   */
  function initializeSession() {
    sessionId.value = generateSessionId();
    currentUsername.value = generateRandomUsername();

    // Clear all messages on new session
    messages.value = [];
    streamingMessage.value = '';

    // Reset streaming state
    isStreaming.value = false;
    activeAIMessageId.value = null;
    pendingAIMessages.value.clear();

    console.log('[ChatStore] Session initialized', {
      sessionId: sessionId.value,
      username: currentUsername.value,
      messagesCleared: true
    });
  }

  /**
   * Auto-connect with generated credentials
   * Called automatically after session initialization
   */
  async function autoConnect() {
    if (!currentUsername.value) {
      initializeSession();
    }
    console.log('[ChatStore] Auto-connecting with username', currentUsername.value);
    await connect(currentUsername.value);
  }

  /**
   * Setup beforeunload handler for proper cleanup
   * Ensures disconnection happens before page closes/refreshes
   */
  function setupBeforeUnloadHandler() {
    const handleBeforeUnload = () => {
      console.log('[ChatStore] Page unloading, disconnecting...');
      // Synchronous disconnect - best effort before page closes
      if (connectionState.value === 'connected') {
        signalRService.disconnect();
      }
    };

    window.addEventListener('beforeunload', handleBeforeUnload);

    // Return cleanup function
    return () => {
      window.removeEventListener('beforeunload', handleBeforeUnload);
    };
  }

  /**
   * Finalize AI response by creating a message from all accumulated streaming data.
   * Uses message_id to identify which pending message to finalize.
   */
  function finalizeAIResponse(messageId: string) {
    console.log('[ChatStore] finalizeAIResponse called', { messageId, finalizingSet: Array.from(finalizingMessages.value) });

    // Check if this message is already being finalized (prevents duplicates from multiple handler registrations)
    if (finalizingMessages.value.has(messageId)) {
      console.warn('[ChatStore] Message already being finalized, skipping duplicate', { messageId });
      return;
    }

    const pendingData = pendingAIMessages.value.get(messageId);
    if (!pendingData) {
      console.warn('[ChatStore] No pending data found for message_id (already finalized?)', { messageId });
      return;
    }

    // Mark as finalizing and remove from pending to prevent duplicate finalization
    // This must happen synchronously to prevent race conditions
    finalizingMessages.value.add(messageId);
    pendingAIMessages.value.delete(messageId);

    console.log('[ChatStore] Finalizing AI response', {
      messageId,
      messageLength: pendingData.streamingContent.length,
      hasToolCalls: !!(pendingData.structuredResponse.toolCalls?.length),
      hasThinking: !!pendingData.structuredResponse.thinking
    });

    // Build message with structured response if available
    const messageData: Message = {
      id: messageId, // Use the same message_id from backend
      user: 'AI',
      content: pendingData.streamingContent,
      timestamp: new Date(),
      isAI: true,
      isStreaming: false, // Ensure streaming flag is cleared on completion
    };

    // Attach structured response - ALWAYS attach it with finalResponse set to streaming content
    // This ensures the UI can display the response correctly even without tool calls
    const hasStructuredData = pendingData.structuredResponse.toolCalls &&
      pendingData.structuredResponse.toolCalls.length > 0;

    if (hasStructuredData || pendingData.structuredResponse.thinking) {
      // Create a deep copy of toolCalls to break reactivity proxy chain
      // Array.from() creates shallow copy - we need to clone each tool object
      const toolCallsCopy = pendingData.structuredResponse.toolCalls
        ? pendingData.structuredResponse.toolCalls.map(tool => ({ ...tool }))
        : [];

      messageData.structuredResponse = {
        thinking: pendingData.structuredResponse.thinking || '',
        toolCalls: toolCallsCopy,
        finalResponse: pendingData.streamingContent,
      };
      console.log('[ChatStore] Created message with structured response', {
        messageId,
        toolCallCount: messageData.structuredResponse.toolCalls?.length || 0,
        hasThinking: !!messageData.structuredResponse.thinking,
        finalResponseLength: messageData.structuredResponse.finalResponse?.length || 0,
        toolCallsType: Array.isArray(messageData.structuredResponse.toolCalls) ? 'array' : typeof messageData.structuredResponse.toolCalls,
        firstToolKeys: messageData.structuredResponse.toolCalls?.[0] ? Object.keys(messageData.structuredResponse.toolCalls[0]) : []
      });
    } else {
      // No tool calls or thinking, but still attach structured response with finalResponse
      // This ensures the UI can display the response correctly
      messageData.structuredResponse = {
        toolCalls: [],
        finalResponse: pendingData.streamingContent,
      };
      console.log('[ChatStore] Created message with minimal structured response', {
        messageId,
        finalResponseLength: messageData.structuredResponse.finalResponse?.length || 0,
        streamingContentLength: pendingData.streamingContent.length
      });
    }

    // PRESERVE tool execution tree with the message to prevent consolidation issue
    // Capture the current tree (built from ai_tool_call_start events) and store it with the message
    // This ensures each message displays its own correct multi-turn tool execution history
    if (toolExecutionTree.value.length > 0) {
      // Deep clone the tree to break reactivity and prevent mutations
      messageData.toolExecutionTree = toolExecutionTree.value.map(turn => ({
        ...turn,
        tools: turn.tools.map(tool => ({ ...tool }))
      }));
      console.log('[ChatStore] Preserved tool execution tree with message', {
        messageId,
        turnCount: messageData.toolExecutionTree.length,
        totalToolCalls: messageData.toolExecutionTree.reduce((sum, turn) => sum + turn.tools.length, 0)
      });
    }

    // Check if a message with this ID already exists (prevents duplicate cards from multiple backend responses)
    // The backend sometimes sends ai_response_complete twice with the same message_id
    const existingMessage = messages.value.find(m => m.id === messageId);

    if (existingMessage) {
      console.warn('[ChatStore] Message with this ID already exists, merging content', {
        messageId,
        existingContentLength: existingMessage.content?.length || 0,
        newContentLength: pendingData.streamingContent.length,
        hasExistingStructured: !!existingMessage.structuredResponse,
        hasNewStructured: !!(pendingData.structuredResponse.toolCalls?.length || pendingData.structuredResponse.thinking)
      });

      // ALWAYS update the existing message with new content
      // This handles the case where backend sends: 1) tool calls (empty content), 2) actual text
      // Also ensures skeleton messages are always replaced with actual content
      console.log('[ChatStore] Updating existing message with new content', {
        messageId,
        oldLength: existingMessage.content?.length || 0,
        newLength: pendingData.streamingContent.length
      });

      // Create a new message object to ensure Vue detects the change
      // This is critical for the :key binding in VirtualMessageList to work correctly
      const updatedMessage: Message = {
        ...existingMessage,
        content: pendingData.streamingContent,
        isStreaming: false, // IMPORTANT: Clear streaming flag to trigger key change
        structuredResponse: {
          toolCalls: pendingData.structuredResponse.toolCalls?.map(tool => ({ ...tool })) || [],
          finalResponse: pendingData.streamingContent,
        },
      };

      // PRESERVE tool execution tree when updating existing message
      // Capture the current tree if not already present in the message
      if (!existingMessage.toolExecutionTree && toolExecutionTree.value.length > 0) {
        updatedMessage.toolExecutionTree = toolExecutionTree.value.map(turn => ({
          ...turn,
          tools: turn.tools.map(tool => ({ ...tool }))
        }));
        console.log('[ChatStore] Preserved tool execution tree when updating existing message', {
          messageId,
          turnCount: updatedMessage.toolExecutionTree.length
        });
      }

      // Replace the message in the array (find index and replace)
      const messageIndex = messages.value.findIndex(m => m.id === messageId);
      if (messageIndex !== -1) {
        // Create new array reference for shallowRef to detect change
        messages.value = [
          ...messages.value.slice(0, messageIndex),
          updatedMessage,
          ...messages.value.slice(messageIndex + 1)
        ];
        console.log('[ChatStore] Replaced message object to trigger Vue reactivity', {
          messageId,
          wasStreaming: existingMessage.isStreaming,
          nowStreaming: updatedMessage.isStreaming
        });
      }

      // Still clean up finalizing state
      finalizingMessages.value.delete(messageId);
      return;
    }

    addMessage(messageData);

    // Reset active message_id if this was the active one
    // Note: pending message already deleted at the start of this function to prevent duplicates
    if (activeAIMessageId.value === messageId) {
      activeAIMessageId.value = null;
      streamingMessage.value = '';
      isStreaming.value = false;
    }

    // Remove from finalizing set after completion
    finalizingMessages.value.delete(messageId);

    console.log('[ChatStore] AI response finalized', { messageId });
  }

  // Actions
  function registerSignalRListeners() {
    // Prevent duplicate registration
    if (registeredHandlers.value.size > 0) {
      console.log('[ChatStore] Skipping listener registration - already registered');
      return;
    }

    // Helper to register and track handler
    const registerHandler = (event: string, handler: (...args: any[]) => void) => {
      signalRService.on(event, handler);
      registeredHandlers.value.set(event, handler);
    };

    // User joined
    registerHandler('userjoined', (username: string) => {
      console.log('[Chat] User joined:', username);
    });

    // User left
    registerHandler('userleft', (username: string) => {
      console.log('[Chat] User left:', username);
    });

    // Connected users list
    registerHandler('connectedusers', (users: string[]) => {
      connectedUsers.value = users;
    });

    // Receive message
    registerHandler('receivemessage', (user: string, content: string, pillsJson?: string) => {
      console.log('[ChatStore] receivemessage event received', { user, content, pillsJson });

      // Deserialize pills from JSON string
      let pills: MessagePill[] | undefined = undefined;
      if (pillsJson) {
        try {
          const parsed = JSON.parse(pillsJson);
          if (Array.isArray(parsed) && parsed.length > 0) {
            pills = parsed as MessagePill[];
          }
        } catch (e) {
          console.warn('[ChatStore] Failed to parse pills JSON', { pillsJson, error: e });
        }
      }

      addMessage({
        id: crypto.randomUUID(),
        user,
        content,
        timestamp: new Date(),
        isAI: false,
        pills: pills,
      });
    });

    // Receive private message
    registerHandler('receiveprivatemessage', (user: string, content: string, pillsJson?: string) => {
      console.log('[ChatStore] receiveprivatemessage event received', { user, content, pillsJson });

      // Deserialize pills from JSON string
      let pills: MessagePill[] | undefined = undefined;
      if (pillsJson) {
        try {
          const parsed = JSON.parse(pillsJson);
          if (Array.isArray(parsed) && parsed.length > 0) {
            pills = parsed as MessagePill[];
          }
        } catch (e) {
          console.warn('[ChatStore] Failed to parse pills JSON', { pillsJson, error: e });
        }
      }

      addMessage({
        id: crypto.randomUUID(),
        user,
        content,
        timestamp: new Date(),
        isAI: false,
        isPrivate: true,
        pills: pills,
      });
    });

    // AI tool call started
    registerHandler('ai_tool_call', (_user: string, messageId: string, toolName: string, status: string) => {
      console.log('[ChatStore] ai_tool_call received', { messageId, toolName, status });
      currentToolExecution.value = {
        toolName,
        status: 'calling',
      };
    });

    // AI tool error
    registerHandler('ai_tool_error', (_user: string, messageId: string, error: string) => {
      console.log('[ChatStore] ai_tool_error received', { messageId, error });
      if (currentToolExecution.value) {
        currentToolExecution.value.status = 'error';
        currentToolExecution.value.error = error;
      }
      // Add error message as a system message
      addMessage({
        id: crypto.randomUUID(),
        user: 'System',
        content: `⚠️ ${error}`,
        timestamp: new Date(),
        isAI: false,
      });
    });

    // AI response starting
    registerHandler('ai_response_start', (_user: string, messageId: string) => {
      console.log('[ChatStore] ai_response_start received', { messageId });

      // Reset tool execution tree for new AI response
      resetToolExecutionTree();

      // Initialize pending message data for this message_id
      if (!pendingAIMessages.value.has(messageId)) {
        pendingAIMessages.value.set(messageId, {
          streamingContent: '',
          structuredResponse: { toolCalls: [] },
          isComplete: false,
        });
      }

      // Set this as the active message
      activeAIMessageId.value = messageId;
      isStreaming.value = true;
      streamingMessage.value = pendingAIMessages.value.get(messageId)!.streamingContent;

      // IMMEDIATE UI: Add message to messages array right away with skeleton state
      // This allows the UI to show the message card immediately while content streams in
      const skeletonMessage: Message = {
        id: messageId,
        user: '🤖 AI',
        content: '',
        timestamp: new Date(),
        isAI: true,
        isStreaming: true,
        structuredResponse: { finalResponse: '', toolCalls: [] } // Empty initially, fills as tools execute
      };

      // With shallowRef, we must replace the entire array reference
      messages.value = [...messages.value, skeletonMessage];
      console.log('[ChatStore] Added skeleton message immediately for streaming UI', { messageId });
    });

    // AI response token (streaming) - with RAF batching
    registerHandler('ai_response_token', (_user: string, messageId: string, token: string) => {
      console.log('[ChatStore] ai_response_token received', {
        messageId,
        token: token.substring(0, 50),
        totalLength: token.length
      });

      // Get or create pending message data
      let pendingData = pendingAIMessages.value.get(messageId);
      if (!pendingData) {
        console.warn('[ChatStore] Received token for unknown message_id, creating pending data', { messageId });
        pendingData = {
          streamingContent: '',
          structuredResponse: { finalResponse: '', toolCalls: [] },
          isComplete: false,
        };
        pendingAIMessages.value.set(messageId, pendingData);
      }

      // Check if token contains structured response JSON (starts with __STRUCTURED__:)
      if (token.startsWith('__STRUCTURED__:')) {
        try {
          const jsonData = token.replace('__STRUCTURED__:', '');
          const structured = JSON.parse(jsonData) as StructuredAIResponse;

          // PRESERVE existing toolCalls if new structured response has empty toolCalls
          // This handles the case where backend sends multiple structured responses:
          // 1) First with tool calls (during tool execution)
          // 2) Second with empty tool calls (during final text streaming)
          const existingToolCalls = pendingData.structuredResponse.toolCalls || [];
          const newToolCalls = structured.toolCalls || [];

          // Use new toolCalls if available, otherwise preserve existing ones
          const mergedToolCalls = newToolCalls.length > 0 ? newToolCalls : existingToolCalls;

          pendingData.structuredResponse = {
            ...structured,
            toolCalls: mergedToolCalls,
          };
          console.log('[ChatStore] Parsed structured response', {
            messageId,
            structured,
            newToolCallsCount: newToolCalls.length,
            existingToolCallsCount: existingToolCalls.length,
            mergedToolCallsCount: mergedToolCalls.length
          });
        } catch (e) {
          console.error('[ChatStore] Failed to parse structured response', e);
          pendingData.streamingContent += token; // Fallback: add as regular text
        }
      } else {
        pendingData.streamingContent += token;
      }

      // Update streaming message if this is the active message
      if (activeAIMessageId.value === messageId) {
        streamingMessage.value = pendingData.streamingContent;
      }

      // BATCHED UI UPDATE: Buffer update and schedule RAF
      streamingBuffer.value.set(messageId, pendingData.streamingContent);

      if (!streamingScheduled.value.has(messageId)) {
        streamingScheduled.value.add(messageId);

        rafBatcher.schedule(() => {
          const bufferedContent = streamingBuffer.value.get(messageId);
          if (bufferedContent !== undefined) {
            const existingMessage = messages.value.find(m => m.id === messageId);
            if (existingMessage) {
              existingMessage.content = bufferedContent;
              existingMessage.structuredResponse = {
                // Use streamingContent as finalResponse since that's where the actual text accumulates
                finalResponse: bufferedContent || '',
                toolCalls: pendingAIMessages.value.get(messageId)?.structuredResponse.toolCalls || []
              };
              // Trigger reactivity for shallowRef (contents changed but reference didn't)
              triggerRef(messages);
              console.log('[ChatStore] RAF batched streaming message update', {
                messageId,
                contentLength: bufferedContent.length,
                hasToolCalls: !!pendingAIMessages.value.get(messageId)?.structuredResponse.toolCalls?.length
              });
            }
          }
          streamingScheduled.value.delete(messageId);
          streamingBuffer.value.delete(messageId);
        });
      }
    });

    // AI response complete
    registerHandler('ai_response_complete', (_user: string, messageId: string) => {
      console.log('[ChatStore] ai_response_complete received', { messageId });

      const pendingData = pendingAIMessages.value.get(messageId);
      if (pendingData) {
        console.log('[ChatStore] Finalizing AI response', {
          messageId,
          finalMessageLength: pendingData.streamingContent.length,
          hasStructured: !!pendingData.structuredResponse.toolCalls,
          toolCallCount: pendingData.structuredResponse.toolCalls?.length || 0
        });

        pendingData.isComplete = true;

        // Finalize immediately (no timeout needed with message_id correlation)
        finalizeAIResponse(messageId);

        // Clear tool execution state when the entire AI response is complete
        isExecutingTools.value = false;
      } else {
        console.warn('[ChatStore] Received ai_response_complete for unknown message_id', { messageId });
      }
    });

    // AI command result
    registerHandler('aicommandresult', (result: string) => {
      console.log('[Chat] AI command result:', result);

      // Detect error/warning messages and show as toast
      const resultLower = result.toLowerCase();
      const isError = resultLower.includes('unknown') || resultLower.includes('error') || resultLower.includes('failed');
      const isWarning = resultLower.includes('warning') || resultLower.includes('invalid');

      if (isError) {
        const toastStore = useToastStore();
        toastStore.error(result, 'Command Error');
        // Don't display error messages in the command-result div
        return;
      }

      if (isWarning) {
        const toastStore = useToastStore();
        toastStore.warning(result, 'Command Warning');
        // Don't display warning messages in the command-result div
        return;
      }

      // For success/info messages, still show in command-result div (for help text, etc.)
      commandResult.value = result;
    });

    // User typing
    registerHandler('usertyping', (username: string) => {
      typingUsers.value.add(username);
      setTimeout(() => {
        typingUsers.value.delete(username);
      }, 3000);
    });

    // Connection state changes
    registerHandler('connectionstate', (state: ConnectionState) => {
      connectionState.value = state;
    });

    // Tool execution tree events
    registerHandler('ai_turn_start', (_user: string, messageId: string, turnDataJson: string) => {
      console.log('[ChatStore] ai_turn_start received', { messageId, turnDataJson });
      try {
        const turnData = JSON.parse(turnDataJson) as { turnNumber: number; isParallel: boolean };
        currentTurnNumber.value = turnData.turnNumber;
        isExecutingTools.value = true;

        // Create new turn group if it doesn't exist
        if (!toolExecutionTree.value[turnData.turnNumber - 1]) {
          // With shallowRef, replace entire array
          toolExecutionTree.value = [...toolExecutionTree.value, {
            number: turnData.turnNumber,
            isParallel: turnData.isParallel,
            tools: []
          }];
        }
      } catch (e) {
        console.error('[ChatStore] Failed to parse turn data', e);
      }
    });

    registerHandler('ai_tool_call_start', (_user: string, messageId: string, toolName: string, metadataJson: string) => {
      console.log('[ChatStore] ai_tool_call_start received', { messageId, toolName, metadataJson });
      try {
        const metadata = JSON.parse(metadataJson) as ToolCallMetadata;

        // Create tool call node
        const toolNode: ToolCallNode = {
          id: metadata.id,
          turnNumber: metadata.turnNumber,
          parallelIndex: metadata.parallelIndex,
          isParallel: metadata.isParallel,
          toolName: metadata.toolName,
          input: metadata.input,
          status: 'calling',
          startTime: metadata.startTime
        };

        // Add to map for real-time updates
        toolCallMap.value.set(metadata.id, toolNode);

        // Add to turn group - with shallowRef, replace entire array
        const turnGroupIndex = metadata.turnNumber - 1;
        if (toolExecutionTree.value[turnGroupIndex]) {
          const updatedTurnGroup = {
            ...toolExecutionTree.value[turnGroupIndex],
            tools: [...toolExecutionTree.value[turnGroupIndex].tools, toolNode]
          };
          toolExecutionTree.value = [
            ...toolExecutionTree.value.slice(0, turnGroupIndex),
            updatedTurnGroup,
            ...toolExecutionTree.value.slice(turnGroupIndex + 1)
          ];
          // No need for triggerRef here - we're replacing the entire array reference
        }

        // Update current tool execution for backward compatibility
        currentToolExecution.value = {
          toolName: metadata.toolName,
          status: 'calling'
        };
      } catch (e) {
        console.error('[ChatStore] Failed to parse tool call start data', e);
      }
    });

    registerHandler('ai_tool_call_complete', (_user: string, messageId: string, toolName: string, metadataJson: string) => {
      console.log('[ChatStore] ai_tool_call_complete received', { messageId, toolName, metadataJson });
      try {
        const metadata = JSON.parse(metadataJson) as ToolCallMetadata;

        // Update tool node in map
        const toolNode = toolCallMap.value.get(metadata.id);
        if (toolNode) {
          toolNode.status = metadata.status;
          toolNode.result = metadata.result;
          toolNode.error = metadata.error;
          toolNode.duration = metadata.duration;
        }

        // Check if turn is complete (all tools in turn finished)
        const turnGroup = toolExecutionTree.value[metadata.turnNumber - 1];
        if (turnGroup) {
          const allComplete = turnGroup.tools.every(t => t.status !== 'calling');
          if (allComplete) {
            isExecutingTools.value = false;
          }
        }

        // REAL-TIME UI UPDATE: Update the existing message with current tool execution tree
        // This makes the tool execution tree build up progressively in the UI
        const existingMessage = messages.value.find(m => m.id === messageId);
        if (existingMessage) {
          // Convert toolExecutionTree to StructuredAIResponse format
          existingMessage.structuredResponse = {
            finalResponse: existingMessage.structuredResponse?.finalResponse || '',
            toolCalls: toolExecutionTree.value.flatMap(tg => tg.tools).map(t => ({
              toolName: t.toolName,
              input: t.input,
              result: t.result,
              error: t.error,
              status: t.status === 'success' ? 'success' : 'error',
              timestamp: new Date(t.startTime)
            }))
          };
          // Trigger reactivity for shallowRef (contents changed but reference didn't)
          triggerRef(messages);
          console.log('[ChatStore] Updated message with tool execution tree', {
            messageId,
            toolCount: existingMessage.structuredResponse.toolCalls?.length || 0
          });
        }
      } catch (e) {
        console.error('[ChatStore] Failed to parse tool call complete data', e);
      }
    });

    registerHandler('ai_turn_complete', (_user: string, messageId: string, turnDataJson: string) => {
      console.log('[ChatStore] ai_turn_complete received', { messageId, turnDataJson });
      // Don't clear isExecutingTools here - keep it true until the entire AI response is complete
      // This allows the progress indicator to remain visible during multi-turn execution
    });

    // MCP status events for monitoring connection state
    registerHandler('ai_mcp_connecting', (_user: string, messageId: string, statusJson: string) => {
      console.log('[ChatStore] ai_mcp_connecting received', { messageId, statusJson });
      try {
        const status = JSON.parse(statusJson);
        mcpHealthStatus.value = {
          isHealthy: false,
          serverUrl: status.serverUrl || 'unknown',
          message: status.message || 'Connecting to MCP Server...',
          toolCount: 0,
          status: 'connecting'
        };
        console.log('[ChatStore] MCP status updated:', mcpHealthStatus.value);
      } catch (e) {
        console.error('[ChatStore] Failed to parse MCP connecting status', e);
      }
    });

    registerHandler('ai_mcp_connected', (_user: string, messageId: string, statusJson: string) => {
      console.log('[ChatStore] ai_mcp_connected received', { messageId, statusJson });
      try {
        const status = JSON.parse(statusJson);
        mcpHealthStatus.value = {
          isHealthy: true,
          serverUrl: status.serverUrl || 'unknown',
          message: status.message || 'MCP Server is connected and ready',
          toolCount: status.toolCount || 0,
          status: 'connected'
        };
        console.log('[ChatStore] MCP status updated: Connected', mcpHealthStatus.value);
      } catch (e) {
        console.error('[ChatStore] Failed to parse MCP connected status', e);
      }
    });

    registerHandler('ai_mcp_disconnected', (_user: string, messageId: string, statusJson: string) => {
      console.log('[ChatStore] ai_mcp_disconnected received', { messageId, statusJson });
      try {
        const status = JSON.parse(statusJson);
        mcpHealthStatus.value = {
          isHealthy: false,
          serverUrl: status.serverUrl || 'unknown',
          message: status.message || 'MCP Server is disconnected - AI operating in degraded mode',
          toolCount: 0,
          status: 'disconnected'
        };
        console.log('[ChatStore] MCP status updated: Disconnected', mcpHealthStatus.value);
      } catch (e) {
        console.error('[ChatStore] Failed to parse MCP disconnected status', e);
      }
    });

    registerHandler('ai_mcp_status', (_user: string, messageId: string, statusJson: string) => {
      console.log('[ChatStore] ai_mcp_status received', { messageId, statusJson });
      try {
        const status = JSON.parse(statusJson);
        mcpHealthStatus.value = {
          isHealthy: status.isHealthy || false,
          serverUrl: status.serverUrl || 'unknown',
          message: status.message || 'MCP Server status update',
          toolCount: status.toolCount || 0,
          status: status.status?.toLowerCase() || 'unknown'
        };
        console.log('[ChatStore] MCP status updated:', mcpHealthStatus.value);
      } catch (e) {
        console.error('[ChatStore] Failed to parse MCP status', e);
      }
    });
  }

  function unregisterSignalRListeners() {
    // Remove all tracked handlers from SignalR
    registeredHandlers.value.forEach((handler, event) => {
      signalRService.off(event, handler);
    });
    // Clear the tracking map
    registeredHandlers.value.clear();
  }

  async function connect(username: string) {
    // Clean up any existing listeners first to prevent duplicates
    unregisterSignalRListeners();
    registerSignalRListeners();
    await signalRService.connect(username);
    connectionState.value = signalRService.getConnectionState();

    // Start health checks
    await checkAIHealth();
    startHealthCheckInterval();
  }

  async function disconnect() {
    // Finalize all pending AI messages before disconnecting
    pendingAIMessages.value.forEach((data, messageId) => {
      if (!data.isComplete && data.streamingContent.length > 0) {
        console.log('[ChatStore] Finalizing pending AI message on disconnect', { messageId });
        finalizeAIResponse(messageId);
      }
    });

    // Clear all pending messages
    pendingAIMessages.value.clear();
    activeAIMessageId.value = null;
    finalizingMessages.value.clear();

    unregisterSignalRListeners();
    await signalRService.disconnect();
    connectionState.value = 'disconnected';

    // Stop health checks
    stopHealthCheckInterval();
  }

  async function checkAIHealth() {
    try {
      // For unified deployment, use proxied health check endpoint
      // The WebSocket service's /health endpoint is proxied through /api/chathub-health
      const response = await fetch('/api/chathub-health');
      const status = response.status;

      // Determine availability based on HTTP status code
      // 2xx, 3xx, 4xx = available/healthy
      // 5xx = unavailable/unhealthy
      const isAvailable = status >= 200 && status < 500;

      let data: Record<string, unknown> = {};
      try {
        data = await response.json() as Record<string, unknown>;
      } catch {
        // If JSON parsing fails, use minimal data
      }

      aiHealthStatus.value = {
        isHealthy: isAvailable,
        providerUrl: (data.provider as string) || 'unknown',
        model: (data.model as string) || 'unknown',
        modelAvailable: isAvailable,
        message: isAvailable ? ((data.message as string) || 'OK') : `HTTP ${status}`
      };
      console.log('[ChatStore] AI health check:', { status, isAvailable, aiHealthStatus: aiHealthStatus.value });
    } catch (error) {
      console.error('[ChatStore] AI health check failed:', error);
      aiHealthStatus.value = {
        isHealthy: false,
        providerUrl: 'unknown',
        model: 'unknown',
        modelAvailable: false,
        message: 'Connection failed'
      };
    }
  }

  function startHealthCheckInterval() {
    // Check health every 30 seconds
    healthCheckInterval = setInterval(() => {
      checkAIHealth();
    }, 30000);
  }

  function stopHealthCheckInterval() {
    if (healthCheckInterval) {
      clearInterval(healthCheckInterval);
      healthCheckInterval = null;
    }
  }

  async function sendMessage(content: string, pills?: MessagePill[]) {
    if (!content.trim()) return;
    await signalRService.sendMessage(content, pills);
  }

  async function sendAIMessage(content: string, pills?: MessagePill[]) {
    console.log('[ChatStore] sendAIMessage called', { content, trimmed: content.trim(), pills });
    if (!content.trim()) {
      console.warn('[ChatStore] sendAIMessage skipped: empty content');
      return;
    }

    // Finalize all pending incomplete messages before starting a new one
    pendingAIMessages.value.forEach((data, messageId) => {
      if (!data.isComplete && data.streamingContent.length > 0) {
        console.log('[ChatStore] Finalizing pending AI message before starting new one', { messageId });
        finalizeAIResponse(messageId);
      }
    });

    // Clear pending messages and reset state
    pendingAIMessages.value.clear();
    activeAIMessageId.value = null;
    streamingMessage.value = '';
    currentStructuredResponse.value = { toolCalls: [] };
    currentToolExecution.value = null;
    resetToolExecutionTree();

    await signalRService.sendAIMessage(content, pills);
  }

  async function sendCommand(command: string, pills?: MessagePill[]) {
    await signalRService.processAICommand(command, pills);
  }

  async function sendPrivateMessage(toUser: string, content: string, pills?: MessagePill[]) {
    if (!content.trim()) return;
    await signalRService.sendPrivateMessage(toUser, content, pills);
  }

  async function joinRoom(roomName: string) {
    await signalRService.joinRoom(roomName);
  }

  async function leaveRoom(roomName: string) {
    await signalRService.leaveRoom(roomName);
  }

  async function sendRoomMessage(roomName: string, content: string) {
    if (!content.trim()) return;
    await signalRService.sendRoomMessage(roomName, content);
  }

  function sendTyping() {
    signalRService.sendTyping();
  }

  function addMessage(message: Message) {
    // With shallowRef, replace entire array reference
    const newMessages = [...messages.value, message];

    // Trim old messages if exceeding threshold
    if (newMessages.length > TRIM_THRESHOLD) {
      const trimCount = newMessages.length - MAX_MESSAGES;
      console.log('[ChatStore] Trimming messages', {
        original: newMessages.length,
        removing: trimCount,
        remaining: MAX_MESSAGES
      });
      newMessages.splice(0, trimCount);
    }

    messages.value = newMessages;
  }

  function clearMessages() {
    // With shallowRef, create new array reference
    messages.value = [];
    // Also clear any pending AI messages
    pendingAIMessages.value.clear();
    activeAIMessageId.value = null;
    streamingMessage.value = '';
  }

  function clearCommandResult() {
    commandResult.value = null;
  }

  function resetToolExecutionTree() {
    // With shallowRef, always create a new array reference
    toolExecutionTree.value = [];
    currentTurnNumber.value = 0;
    isExecutingTools.value = false;
    toolCallMap.value.clear();
  }

  return {
    // State
    messages,
    streamingMessage,
    isStreaming,
    connectionState,
    connectedUsers,
    typingUsers,
    commandResult,
    currentToolExecution,
    currentStructuredResponse,
    aiHealthStatus,
    mcpHealthStatus,
    // Tool execution tree state
    toolExecutionTree,
    currentTurnNumber,
    isExecutingTools,
    // User session state
    sessionId,
    currentUsername,
    // Computed
    messageCount,
    hasUnreadAI,
    hasActiveTool,
    // Actions
    registerSignalRListeners,
    resetToolExecutionTree,
    unregisterSignalRListeners,
    connect,
    disconnect,
    autoConnect,
    initializeSession,
    setupBeforeUnloadHandler,
    sendMessage,
    sendAIMessage,
    sendCommand,
    sendPrivateMessage,
    joinRoom,
    leaveRoom,
    sendRoomMessage,
    sendTyping,
    addMessage,
    clearMessages,
    clearCommandResult,
    checkAIHealth,
  };
});
