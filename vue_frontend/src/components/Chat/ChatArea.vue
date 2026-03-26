<script setup lang="ts">
import { ref, watch, nextTick, onMounted, onUnmounted } from 'vue';
import { useChatStore } from '../../stores/chat';
import type { MessagePill } from '../../types';
import CommandInput from './CommandInput.vue';
import VirtualMessageList from './VirtualMessageList.vue';

const chatStore = useChatStore();

const messageContainer = ref<HTMLElement | null>(null);

const commands = [
  { name: '/ai ask <query>', description: 'Ask AI with optional tool/function calling' },
  { name: '/ai read', description: 'Read recent messages (shows param modal)' },
  { name: '/ai summary', description: 'Get AI summary of conversation (shows param modal)' },
];

// PERFORMANCE OPTIMIZATION: Auto-scroll to bottom using lightweight watchers
// Avoid deep watching large arrays - watch length and specific values instead
watch(
  () => chatStore.messages.length,
  () => {
    nextTick(() => {
      if (messageContainer.value) {
        messageContainer.value.scrollTop = messageContainer.value.scrollHeight;
      }
    });
  }
);

// Watch streaming message content (no deep needed - it's a string)
watch(
  () => chatStore.streamingMessage,
  () => {
    nextTick(() => {
      if (messageContainer.value) {
        messageContainer.value.scrollTop = messageContainer.value.scrollHeight;
      }
    });
  }
);

// Watch tool execution state changes (no deep needed)
watch(
  () => chatStore.isExecutingTools,
  () => {
    nextTick(() => {
      if (messageContainer.value) {
        messageContainer.value.scrollTop = messageContainer.value.scrollHeight;
      }
    });
  }
);

// Cleanup handler for beforeunload
let cleanupBeforeUnload: (() => void) | null = null;

onMounted(async () => {
  // Setup beforeunload handler for proper disconnect
  cleanupBeforeUnload = chatStore.setupBeforeUnloadHandler();

  // Auto-connect with generated username
  await chatStore.autoConnect();
});

onUnmounted(() => {
  // Cleanup beforeunload handler
  if (cleanupBeforeUnload) {
    cleanupBeforeUnload();
  }

  // Disconnect properly
  if (chatStore.connectionState === 'connected') {
    chatStore.disconnect();
  }
});

async function handleReconnect() {
  // Generate new session and reconnect
  chatStore.initializeSession();
  await chatStore.autoConnect();
}

async function handleSendMessage(content: string, pills?: MessagePill[]) {
  console.log('[ChatArea] handleSendMessage called', { content, pills });
  try {
    await chatStore.sendMessage(content, pills);
  } catch (error) {
    console.error('[ChatArea] Failed to send message:', error);
  }
}

async function handleSendAIMessage(content: string, pills?: MessagePill[]) {
  console.log('[ChatArea] handleSendAIMessage called', { content, pills, timestamp: new Date().toISOString() });
  try {
    await chatStore.sendAIMessage(content, pills);
  } catch (error) {
    console.error('[ChatArea] Failed to send AI message:', error);
  }
}

async function handleSendCommand(command: string, pills?: MessagePill[]) {
  console.log('[ChatArea] handleSendCommand called', { command, pills });
  try {
    await chatStore.sendCommand(command, pills);
  } catch (error) {
    console.error('[ChatArea] Failed to send command:', error);
  }
}

async function handleSendCommandWithParams(command: string, params: Record<string, any>) {
  // Send the command with parameters
  const fullCommand = `${command} ${JSON.stringify(params)}`;
  console.log('[ChatArea] handleSendCommandWithParams called', { command, params, fullCommand });
  try {
    await chatStore.sendCommand(fullCommand);
  } catch (error) {
    console.error('[ChatArea] Failed to send command with params:', error);
  }
}

async function handleSendPrivateMessage(toUser: string, content: string, pills?: MessagePill[]) {
  console.log('[ChatArea] handleSendPrivateMessage called', { toUser, content, pills });
  try {
    await chatStore.sendPrivateMessage(toUser, content, pills);
  } catch (error) {
    console.error('[ChatArea] Failed to send private message:', error);
  }
}
</script>

<template>
  <div class="chat-area">
    <!-- Connection Status Bar -->
    <div class="connection-bar">
      <div class="connection-status" :class="chatStore.connectionState">
        <span class="status-dot"></span>
        <span class="status-text">{{ chatStore.connectionState }}</span>
      </div>

      <!-- AI Health Indicator -->
      <div v-if="chatStore.connectionState === 'connected'" class="ai-health" :class="{ healthy: chatStore.aiHealthStatus?.isHealthy, unhealthy: !chatStore.aiHealthStatus?.isHealthy }">
        <span class="health-dot"></span>
        <span class="health-text">
          {{ chatStore.aiHealthStatus?.isHealthy ? 'AI Ready' : 'AI Unavailable' }}
        </span>
      </div>

      <!-- User Info - Auto-generated username -->
      <div v-if="chatStore.connectionState === 'connected'" class="user-info">
        <span class="user-label">User:</span>
        <strong class="username">{{ chatStore.currentUsername }}</strong>
      </div>

      <!-- Connection Actions -->
      <div class="connection-actions">
        <button
          v-if="chatStore.connectionState === 'disconnected'"
          @click="handleReconnect"
          class="btn btn-sm btn-primary"
        >
          Reconnect
        </button>
        <button
          v-else-if="chatStore.connectionState === 'connected'"
          @click="chatStore.disconnect()"
          class="btn btn-sm btn-destructive"
        >
          Disconnect
        </button>
        <div v-else class="connecting-text">
          Connecting...
        </div>
      </div>
    </div>

    <!-- Messages Container -->
    <div ref="messageContainer" class="messages-container">
      <div v-if="chatStore.messages.length === 0 && !chatStore.isStreaming && chatStore.connectionState === 'connected'" class="empty-state">
        <h3>Welcome to AI Chat</h3>
        <p>You're connected as <strong>{{ chatStore.currentUsername }}</strong></p>
        <p class="session-info">Session ID: {{ chatStore.sessionId }}</p>
        <div class="commands-list">
          <h4>Available Commands:</h4>
          <ul>
            <li v-for="cmd in commands" :key="cmd.name">
              <code>{{ cmd.name }}</code> - {{ cmd.description }}
            </li>
          </ul>
        </div>
      </div>

      <div v-else-if="chatStore.connectionState === 'disconnected'" class="empty-state">
        <h3>Disconnected</h3>
        <p>Click "Reconnect" to join with a new random username.</p>
      </div>

      <!-- Render messages using VirtualMessageList for performance -->
      <VirtualMessageList
        :messages="chatStore.messages"
        :is-streaming="chatStore.isStreaming"
        :current-username="chatStore.currentUsername"
      />

      <!-- Command Result -->
      <div v-if="chatStore.commandResult" class="command-result">
        <pre>{{ chatStore.commandResult }}</pre>
        <button @click="chatStore.clearCommandResult()" class="dismiss-btn">×</button>
      </div>
    </div>

    <!-- Input Area -->
    <div class="input-area">
      <CommandInput
        :disabled="chatStore.connectionState !== 'connected' || (chatStore.aiHealthStatus !== null && !chatStore.aiHealthStatus.isHealthy)"
        @sendMessage="handleSendMessage"
        @sendAIMessage="handleSendAIMessage"
        @sendCommand="handleSendCommand"
        @sendCommandWithParams="handleSendCommandWithParams"
        @sendPrivateMessage="handleSendPrivateMessage"
      />
    </div>
  </div>
</template>

<style scoped>
/* ============================================
   PROFESSIONAL CHAT AREA - LIGHT THEME
   Desktop-app inspired design
   ============================================ */

.chat-area {
  display: flex;
  flex-direction: column;
  height: 100%;
  background: rgba(255, 255, 255, 0.95);
  overflow: hidden;
  border: 1px solid rgba(203, 213, 225, 0.6);
}

/* ============================================
   PROFESSIONAL HEADER BAR
   ============================================ */
.connection-bar {
  display: flex;
  align-items: center;
  gap: 16px;
  padding: 8px;
  background: rgba(255, 255, 255, 0.9);
  border-bottom: 1px solid rgba(203, 213, 225, 0.6);
  min-height: 54px;
}

/* Connection Status Indicator */
.connection-status {
  display: flex;
  align-items: center;
  gap: 8px;
  padding: 4px 10px;
  border-radius: 20px;
  font-size: 13px;
  font-weight: 500;
  background: rgba(241, 245, 249, 0.8);
  border: 1px solid rgba(203, 213, 225, 0.5);
}

.connection-status.connected {
  background: rgba(34, 197, 94, 0.1);
  border-color: rgba(34, 197, 94, 0.2);
}

.connection-status.connected .status-dot {
  background: #22c55e;
  box-shadow: 0 0 8px rgba(34, 197, 94, 0.4);
}

.connection-status.connecting .status-dot,
.connection-status.reconnecting .status-dot {
  background: #f59e0b;
  box-shadow: 0 0 8px rgba(245, 158, 11, 0.4);
  animation: pulse-glow 1.5s ease-in-out infinite;
}

.connection-status.disconnected {
  background: rgba(239, 68, 68, 0.1);
  border-color: rgba(239, 68, 68, 0.2);
}

.connection-status.disconnected .status-dot {
  background: #ef4444;
  box-shadow: 0 0 8px rgba(239, 68, 68, 0.4);
}

.status-dot {
  width: 8px;
  height: 8px;
  border-radius: 50%;
  transition: all 0.3s ease;
}

.status-text {
  color: #64748b;
  font-weight: 500;
}

.connection-status.connected .status-text {
  color: #16a34a;
}

@keyframes pulse-glow {
  0%, 100% { opacity: 1; }
  50% { opacity: 0.4; }
}

/* AI Health Indicator */
.ai-health {
  display: flex;
  align-items: center;
  gap: 8px;
  padding: 6px 12px;
  border-radius: 20px;
  font-size: 13px;
  font-weight: 500;
  background: rgba(241, 245, 249, 0.8);
  border: 1px solid rgba(203, 213, 225, 0.5);
}

.ai-health.healthy {
  background: rgba(34, 197, 94, 0.1);
  border-color: rgba(34, 197, 94, 0.3);
}

.ai-health.healthy .health-dot {
  background: #22c55e;
  box-shadow: 0 0 6px rgba(34, 197, 94, 0.25);
}

.ai-health.unhealthy {
  background: rgba(239, 68, 68, 0.1);
  border-color: rgba(239, 68, 68, 0.3);
}

.ai-health.unhealthy .health-dot {
  background: #ef4444;
  box-shadow: 0 0 6px rgba(239, 68, 68, 0.25);
}

.health-dot {
  width: 8px;
  height: 8px;
  border-radius: 50%;
}

.health-text {
  color: #64748b;
}

.ai-health.healthy .health-text {
  color: #16a34a;
}

.ai-health.unhealthy .health-text {
  color: #dc2626;
}

/* User Info */
.user-info {
  flex: 1;
  font-size: 13px;
  color: #64748b;
  padding-left: 8px;
}

.user-label {
  margin-right: 4px;
}

.username {
  color: #334155;
  font-weight: 600;
  font-family: 'SF Mono', 'Monaco', 'Menlo', 'Ubuntu Mono', 'Consolas', monospace;
  font-size: 12px;
  background: rgba(99, 102, 241, 0.1);
  padding: 2px 8px;
  border-radius: 4px;
}

/* Connection Actions */
.connection-actions {
  display: flex;
  gap: 8px;
  align-items: center;
}

.connecting-text {
  font-size: 13px;
  color: #64748b;
  font-style: italic;
}

/* Button Styling */
.btn {
  padding: 8px 16px;
  border: none;
  border-radius: 8px;
  font-size: 13px;
  font-weight: 600;
  cursor: pointer;
  transition: background 0.2s cubic-bezier(0.4, 0, 0.2, 1),
              transform 0.2s cubic-bezier(0.4, 0, 0.2, 1),
              box-shadow 0.2s cubic-bezier(0.4, 0, 0.2, 1);
  letter-spacing: -0.01em;
}

.btn-sm {
  padding: 6px 12px;
  font-size: 12px;
}

.btn-primary {
  background: linear-gradient(135deg, #6366f1 0%, #4f46e5 100%);
  color: #fff;
  box-shadow: 0 2px 8px rgba(99, 102, 241, 0.3);
}

.btn-primary:hover:not(:disabled) {
  background: linear-gradient(135deg, #4f46e5 0%, #4338ca 100%);
  box-shadow: 0 4px 12px rgba(99, 102, 241, 0.4);
  transform: translateY(-1px);
}

.btn-primary:active:not(:disabled) {
  transform: translateY(0);
}

.btn-primary:disabled {
  opacity: 0.5;
  cursor: not-allowed;
  box-shadow: none;
}

.btn-secondary {
  background: rgba(226, 232, 240, 0.7);
  color: #475569;
  border: 1px solid rgba(148, 163, 184, 0.4);
}

.btn-secondary:hover {
  background: rgba(203, 213, 225, 0.85);
  border-color: rgba(100, 116, 139, 0.5);
}

/* Destructive button variant for Disconnect */
.btn-destructive {
  background: rgba(239, 68, 68, 0.1);
  color: #dc2626;
  border: 1px solid rgba(239, 68, 68, 0.3);
}

.btn-destructive:hover {
  background: rgba(239, 68, 68, 0.2);
  border-color: rgba(239, 68, 68, 0.4);
}

/* ============================================
   MESSAGES CONTAINER
   ============================================ */
.messages-container {
  flex: 1;
  overflow-y: auto;
  padding: 16px;
  background: transparent;
  scroll-behavior: auto;
}

.empty-state {
  text-align: center;
  color: #64748b;
  padding: 48px 16px;
}

.empty-state h3 {
  margin-bottom: 8px;
  color: #1e293b;
  font-size: 24px;
  font-weight: 600;
  letter-spacing: -0.02em;
}

.empty-state p {
  margin-bottom: 8px;
  color: #64748b;
  font-size: 15px;
}

.session-info {
  font-size: 12px;
  color: #94a3b8;
  font-family: 'SF Mono', 'Monaco', 'Menlo', 'Ubuntu Mono', 'Consolas', monospace;
}

.commands-list {
  margin-top: 32px;
  text-align: left;
  max-width: 480px;
  margin-left: auto;
  margin-right: auto;
}

.commands-list h4 {
  margin-bottom: 12px;
  color: #1e293b;
  font-size: 16px;
  font-weight: 600;
}

.commands-list ul {
  list-style: none;
  padding: 0;
}

.commands-list li {
  padding: 12px;
  border-bottom: 1px solid rgba(203, 213, 225, 0.5);
  display: flex;
  align-items: flex-start;
  gap: 12px;
}

.commands-list li:last-child {
  border-bottom: none;
}

.commands-list code {
  background: rgba(99, 102, 241, 0.12);
  color: #6366f1;
  padding: 4px 8px;
  border-radius: 6px;
  font-family: 'SF Mono', 'Monaco', 'Menlo', 'Ubuntu Mono', 'Consolas', monospace;
  font-size: 13px;
  font-weight: 500;
  flex-shrink: 0;
}

/* ============================================
   COMMAND RESULT
   ============================================ */
.command-result {
  background: rgba(241, 245, 249, 0.8);
  border: 1px solid rgba(203, 213, 225, 0.6);
  border-left: 3px solid #6366f1;
  padding: 16px;
  margin-bottom: 12px;
  border-radius: 8px;
  position: relative;
}

.command-result pre {
  margin: 0;
  white-space: pre-wrap;
  word-break: break-word;
  font-size: 13px;
  color: #334155;
  font-family: 'SF Mono', 'Monaco', 'Menlo', 'Ubuntu Mono', 'Consolas', monospace;
  line-height: 1.6;
}

.dismiss-btn {
  position: absolute;
  top: 8px;
  right: 8px;
  background: rgba(226, 232, 240, 0.7);
  border: none;
  border-radius: 6px;
  width: 28px;
  height: 28px;
  font-size: 18px;
  cursor: pointer;
  color: #64748b;
  display: flex;
  align-items: center;
  justify-content: center;
  transition: all 0.2s;
}

.dismiss-btn:hover {
  background: rgba(203, 213, 225, 0.85);
  color: #334155;
}

/* ============================================
   INPUT AREA
   ============================================ */
.input-area {
  border-top: 1px solid rgba(203, 213, 225, 0.6);
  background: rgba(255, 255, 255, 0.98);
}

/* ============================================
   AI MESSAGE WRAPPER
   Wrapper for the unified AI response card
   ============================================ */
.ai-message-wrapper {
  width: 100%;
  margin-bottom: 16px;
}

.ai-message-time {
  font-size: 11px;
  color: #94a3b8;
  margin-top: 8px;
  text-align: right;
}

/* ============================================
   REAL-TIME TOOL EXECUTION PROGRESS
   Shows while AI is actively processing tools
   ============================================ */
.ai-message-wrapper.streaming-active {
  animation: slideInUp 0.3s ease-out;
  border: 2px solid rgba(99, 102, 241, 0.3);
  border-radius: 12px;
  padding: 4px;
  background: rgba(99, 102, 241, 0.02);
}

@keyframes slideInUp {
  from {
    opacity: 0;
    transform: translateY(12px);
  }
  to {
    opacity: 1;
    transform: translateY(0);
  }
}

.execution-progress-indicator {
  display: flex;
  align-items: center;
  justify-content: center;
  gap: 10px;
  padding: 10px 16px;
  background: rgba(99, 102, 241, 0.06);
  border: 1px solid rgba(99, 102, 241, 0.15);
  border-radius: 8px;
  margin-top: 8px;
  font-size: 13px;
  font-weight: 500;
  color: #6366f1;
}

.pulse-dot {
  width: 8px;
  height: 8px;
  background: #6366f1;
  border-radius: 50%;
  animation: pulse 1.5s ease-in-out infinite;
  box-shadow: 0 0 8px rgba(99, 102, 241, 0.4);
}

@keyframes pulse {
  0%, 100% {
    opacity: 1;
    transform: scale(1);
  }
  50% {
    opacity: 0.5;
    transform: scale(0.85);
  }
}

.progress-text {
  letter-spacing: 0.02em;
}
</style>
