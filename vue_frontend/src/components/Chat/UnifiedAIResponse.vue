<script setup lang="ts">
import { ref, computed, watch, nextTick } from 'vue';
import { MdPreview } from 'md-editor-v3';
import 'md-editor-v3/lib/preview.css';
import { useChatStore } from '@/stores/chat';
import { CheckIcon, XIcon, LoaderIcon, ChevronRightIcon, ChevronDownIcon } from '@/components/ui/icons';
import { Bot } from 'lucide-vue-next';
import JsonViewer from './JsonViewer.vue';
import { throttle } from '@/utils/performance';
import type { StructuredAIResponse, TurnGroup, ToolCallNode } from '../../types';

const props = defineProps<{
  isStreaming: boolean;
  streamingContent: string;
  structuredResponse: StructuredAIResponse | Partial<StructuredAIResponse> | null;
  toolExecutionTree?: TurnGroup[]; // Preserved tree from the message (prevents consolidation)
}>();

const chatStore = useChatStore();

// Refs for auto-scrolling
const executionTreeRef = ref<HTMLElement | null>(null);
const toolInspectorRef = ref<HTMLElement | null>(null);

// Section expand states
const thinkingOpen = ref(true);
const treeViewOpen = ref(true);

// Selected tool for inspector panel
const selectedTool = ref<ToolCallNode | null>(null);
const selectedTurn = ref<number | null>(null);

// Computed: Show thinking section if content exists
const hasThinking = computed(() => {
  const thinking = props.structuredResponse?.thinking;
  return thinking !== undefined && thinking !== null && thinking.trim().length > 0;
});

// Computed: Show tools section if tool calls exist
const hasTools = computed(() => {
  const hasStructuredTools = props.structuredResponse?.toolCalls && props.structuredResponse.toolCalls.length > 0;
  const hasTreeTools = chatStore.toolExecutionTree.length > 0;
  return hasStructuredTools || hasTreeTools;
});

// Computed: Tool execution tree - PREFER message's own tree (prevents consolidation)
// Priority: 1) Message's preserved tree (from prop), 2) Global store (for streaming), 3) Fallback to structuredResponse.toolCalls
const toolTurns = computed<TurnGroup[]>(() => {
  // FIRST: Prefer message's own preserved tree (captured at finalization)
  // This ensures each message displays its correct multi-turn history
  if (props.toolExecutionTree && props.toolExecutionTree.length > 0) {
    return props.toolExecutionTree;
  }

  // SECOND: Use global store for real-time updates during active streaming
  if (chatStore.toolExecutionTree.length > 0 && (props.isStreaming || chatStore.isExecutingTools)) {
    return chatStore.toolExecutionTree;
  }

  // THIRD: Fall back to structuredResponse.toolCalls (may be consolidated into single turn)
  if (props.structuredResponse?.toolCalls && props.structuredResponse.toolCalls.length > 0) {
    // Convert flat toolCalls array into hierarchical TurnGroups for display
    const toolCalls = props.structuredResponse.toolCalls;

    // Group tool calls by turn (using turnNumber if available, or single turn)
    const turnMap = new Map<number, typeof toolCalls>();
    toolCalls.forEach((tool) => {
      // Extract turn number from metadata if available, otherwise default to turn 1
      const turnNum = (tool as any).turnNumber || 1;
      if (!turnMap.has(turnNum)) {
        turnMap.set(turnNum, []);
      }
      turnMap.get(turnNum)!.push(tool);
    });

    // Convert to TurnGroups format with proper ToolCallNode structure
    return Array.from(turnMap.entries()).map(([turnNum, tools]) => ({
      number: turnNum,
      isParallel: tools.length > 1,
      tools: tools.map((tool, toolIdx) => ({
        id: (tool as any).id || `tool_${turnNum}_${toolIdx}`,
        turnNumber: turnNum,
        parallelIndex: toolIdx,
        isParallel: tools.length > 1,
        toolName: tool.toolName,
        input: tool.input || {},
        status: (tool as any).status || 'success',
        result: (tool as any).result,
        error: (tool as any).error,
        duration: (tool as any).duration,
        startTime: tool.timestamp ? new Date(tool.timestamp).getTime() : Date.now()
      }))
    }));
  }

  return [];
});

// Computed: Is currently executing tools
const isExecutingTools = computed(() => {
  // Use streaming state from props first, then fall back to store
  return props.isStreaming || chatStore.isExecutingTools;
});

// Computed: Final response content
const finalContent = computed(() => {
  if (props.isStreaming && props.streamingContent) {
    return props.streamingContent;
  }
  return props.structuredResponse?.finalResponse || '';
});

// Computed: Total tool count across all turns
const totalToolCount = computed(() => {
  return toolTurns.value.reduce((sum, turn) => sum + turn.tools.length, 0);
});

// Computed: Total duration
const totalDuration = computed(() => {
  const durations = toolTurns.value.flatMap(turn =>
    turn.tools.map(tool => tool.duration || 0)
  ).filter(d => d > 0);
  if (durations.length === 0) return 0;
  return durations.reduce((sum, d) => sum + d, 0);
});

// Helper: Format duration
const formatDuration = (ms?: number): string => {
  if (!ms) return '';
  if (ms < 1000) return `${ms}ms`;
  return `${(ms / 1000).toFixed(1)}s`;
};

// ============================================
// AUTO-SCROLL FUNCTIONALITY
// Scroll execution tree to bottom when new tools arrive
// ============================================

// Scroll execution tree to bottom (throttled to 60fps)
const scrollExecutionTreeToBottom = throttle(() => {
  nextTick(() => {
    if (executionTreeRef.value) {
      executionTreeRef.value.scrollTop = executionTreeRef.value.scrollHeight;
    }
  });
}, 16); // Throttle to 60fps (16ms)

// Scroll tool inspector to bottom (throttled to 60fps)
const scrollInspectorToBottom = throttle(() => {
  nextTick(() => {
    if (toolInspectorRef.value) {
      toolInspectorRef.value.scrollTop = toolInspectorRef.value.scrollHeight;
    }
  });
}, 16); // Throttle to 60fps (16ms)

// Watch for changes in tool execution tree (throttled to ~30fps)
watch(
  () => chatStore.toolExecutionTree,
  throttle(() => {
    if (isExecutingTools.value || props.isStreaming) {
      scrollExecutionTreeToBottom();
    }
  }, 32), // Throttle to ~30fps
  { deep: true } // Watch deep mutations to detect new tool calls during streaming
);

// Watch for selected tool changes to scroll inspector
watch(
  selectedTool,
  () => {
    if (selectedTool.value && (selectedTool.value.status === 'calling' || props.isStreaming)) {
      scrollInspectorToBottom();
    }
  }
);

// Watch for streaming state
watch(
  () => props.isStreaming,
  (isStreaming) => {
    if (isStreaming) {
      scrollExecutionTreeToBottom();
    }
  }
);

// Helper: Get status class
const getStatusClass = (status: string): string => {
  switch (status) {
    case 'calling': return 'status-calling';
    case 'success': return 'status-success';
    case 'error': return 'status-error';
    default: return 'status-pending';
  }
};

// Helper: Select a tool for inspector
const selectTool = (tool: ToolCallNode, turnNumber: number) => {
  selectedTool.value = tool;
  selectedTurn.value = turnNumber;
};

// Helper: Format input for display (returns object for JsonViewer)
const formatInput = (input: Record<string, unknown>): Record<string, unknown> | string => {
  return input;
};

// Helper: Parse output for display (returns object for JsonViewer)
const parseOutput = (tool: ToolCallNode): Record<string, unknown> | string => {
  if (tool.error) {
    return { error: tool.error };
  }
  if (tool.result) {
    try {
      const parsed = JSON.parse(tool.result);
      return parsed;
    } catch {
      return { output: tool.result };
    }
  }
  return { status: 'waiting for response...' };
};

// Helper: Get call ID for display
const getCallId = (turnNumber: number, toolIdx: number, isParallel: boolean): string => {
  if (isParallel) {
    return `call_${turnNumber}${String.fromCharCode(97 + toolIdx)}`;
  }
  return `call_${turnNumber}`;
};

// Generate unique IDs for markdown preview
const thinkingId = `thinking-${Date.now()}-${Math.random().toString(36).substr(2, 9)}`;
const finalId = `final-${Date.now()}-${Math.random().toString(36).substr(2, 9)}`;
</script>

<template>
  <div class="unified-ai-card">
    <!-- Card Header -->
    <div class="ai-card-header">
      <div class="ai-badge">
        <div class="ai-icon" v-once>
          <Bot :size="16" />
        </div>
        <span class="ai-name" v-once>assistant</span>
      </div>
      <div class="ai-status">
        <span v-if="isStreaming" class="status-indicator streaming">
          <span class="pulse"></span>
          Generating...
        </span>
        <span v-else class="status-indicator complete">
          <CheckIcon />
          Complete
        </span>
      </div>
    </div>

    <!-- Card Body -->
    <div class="ai-card-body">
      <!-- Section 1: Thinking Process (collapsible) -->
      <div v-if="hasThinking" class="card-section">
        <div class="section-header" @click="thinkingOpen = !thinkingOpen">
          <span class="section-icon">🧠</span>
          <span class="section-title">THINKING PROCESS</span>
          <span class="section-toggle">
            <ChevronDownIcon v-if="thinkingOpen" />
            <ChevronRightIcon v-else />
          </span>
        </div>
        <div v-if="thinkingOpen" class="section-content">
          <MdPreview
            :id="thinkingId"
            :model-value="structuredResponse?.thinking || ''"
            theme="light"
            class="markdown-content"
          />
        </div>
      </div>

      <!-- SKELETON: Tool Execution Loading (shows during streaming before tools arrive) -->
      <div v-if="isStreaming && !hasTools" class="card-section skeleton-section">
        <div class="section-header skeleton-header">
          <span class="section-icon">⚡</span>
          <span class="section-title">EXECUTION</span>
          <span class="executing-indicator">
            <LoaderIcon />
            Starting...
          </span>
        </div>
        <div class="skeleton-content">
          <div class="skeleton-tree">
            <div class="skeleton-turn">
              <div class="skeleton-turn-header"></div>
              <div class="skeleton-tool"></div>
            </div>
          </div>
        </div>
      </div>

      <!-- Section 2: Tool Execution Tree (split-pane) -->
      <div v-if="hasTools" class="card-section tree-section">
        <div class="section-header" @click="treeViewOpen = !treeViewOpen">
          <span class="section-icon">⚡</span>
          <span class="section-title">EXECUTION</span>
          <span class="section-count">{{ totalToolCount }}</span>
          <span v-if="isExecutingTools" class="executing-indicator">
            <LoaderIcon />
            Running...
          </span>
          <span class="section-toggle">
            <ChevronDownIcon v-if="treeViewOpen" />
            <ChevronRightIcon v-else />
          </span>
        </div>
        <div v-if="treeViewOpen" class="tree-view-container">
          <!-- Left Panel: Execution Tree -->
          <div ref="executionTreeRef" class="execution-tree">
            <div v-if="toolTurns.length === 0" class="tree-empty">
              <span class="empty-icon">⏳</span>
              <span class="empty-text">Waiting for tool calls...</span>
            </div>
            <div v-else class="tree-content">
              <div v-for="(turn, turnIdx) in toolTurns" :key="turn.number" class="turn-container">
                <!-- Turn header -->
                <div class="turn-header" :class="turn.isParallel ? 'parallel' : 'serial'">
                  <span class="turn-number">{{ turn.number }}</span>
                  <span class="turn-label">Turn {{ turn.number }}</span>
                  <span class="turn-badge">
                    {{ turn.isParallel ? 'Parallel' : 'Serial' }}
                  </span>
                </div>

                <!-- Tool items with CSS tree structure -->
                <div class="turn-tools">
                  <div
                    v-for="(tool, toolIdx) in turn.tools"
                    :key="tool.id"
                    class="tree-item"
                    :class="{
                      'selected': selectedTool?.id === tool.id,
                      'last-item': toolIdx === turn.tools.length - 1,
                      [getStatusClass(tool.status)]: true
                    }"
                    @click="selectTool(tool, turn.number)"
                  >
                    <!-- Tree node with CSS-based connector -->
                    <div class="tree-node">
                      <!-- Status icon -->
                      <div class="tree-status" :class="getStatusClass(tool.status)">
                        <LoaderIcon v-if="tool.status === 'calling'" />
                        <CheckIcon v-else-if="tool.status === 'success'" />
                        <XIcon v-else />
                      </div>

                      <!-- Tool info -->
                      <div class="tree-info">
                        <div class="tool-header">
                          <span class="call-id">{{ getCallId(turn.number, toolIdx, turn.isParallel) }}</span>
                          <span class="tool-name">{{ tool.toolName }}</span>
                        </div>
                        <div v-if="tool.status === 'calling'" class="tool-status-text">
                          Initializing...
                        </div>
                      </div>

                      <!-- Duration -->
                      <div v-if="tool.duration" class="tree-duration">
                        {{ formatDuration(tool.duration) }}
                      </div>
                    </div>

                    <!-- Child node for selected item -->
                    <div v-if="selectedTool?.id === tool.id && Object.keys(tool.input).length > 0" class="tree-preview">
                      <div class="preview-content">
                        <span class="preview-key">{{ Object.keys(tool.input)[0] }}</span>
                        <span class="preview-value">
                          {{ JSON.stringify(Object.values(tool.input)[0]).slice(0, 40) }}…
                        </span>
                      </div>
                    </div>
                  </div>
                </div>

                <!-- Turn separator -->
                <div v-if="turnIdx < toolTurns.length - 1" class="turn-separator"></div>
              </div>
            </div>
          </div>

          <!-- Right Panel: Tool Inspector -->
          <div ref="toolInspectorRef" class="tool-inspector">
            <div v-if="!selectedTool" class="inspector-empty">
              <span class="empty-icon">🔍</span>
              <span class="empty-text">Select a tool call to inspect</span>
            </div>
            <div v-else class="inspector-content">
              <!-- Selected tool header -->
              <div class="inspector-header">
                <div class="inspector-status" :class="getStatusClass(selectedTool.status)">
                  <LoaderIcon v-if="selectedTool.status === 'calling'" />
                  <CheckIcon v-else-if="selectedTool.status === 'success'" />
                  <XIcon v-else />
                </div>
                <div class="inspector-info">
                  <span class="inspector-title">{{ selectedTool.toolName }}</span>
                  <span class="inspector-turn">Turn {{ selectedTurn }}</span>
                </div>
              </div>

              <!-- Input/Arguments panel -->
              <div class="inspector-panel">
                <div class="panel-header">
                  <span class="panel-icon">📥</span>
                  <span class="panel-title">Input Arguments</span>
                </div>
                <div class="panel-content json-content">
                  <JsonViewer :data="formatInput(selectedTool.input)" :indent="16" />
                </div>
              </div>

              <!-- Output/Response panel -->
              <div class="inspector-panel" :class="{ 'panel-error': selectedTool.status === 'error' }">
                <div class="panel-header">
                  <span class="panel-icon">📤</span>
                  <span class="panel-title">Output Response</span>
                </div>
                <div class="panel-content json-content">
                  <div v-if="selectedTool.status === 'calling'" class="streaming-indicator">
                    <LoaderIcon />
                    Streaming response...
                  </div>
                  <JsonViewer v-else :data="parseOutput(selectedTool)" :indent="16" />
                </div>
              </div>

              <!-- Timing info -->
              <div v-if="selectedTool.duration" class="inspector-footer">
                <span class="footer-label">Duration</span>
                <span class="footer-value">{{ formatDuration(selectedTool.duration) }}</span>
              </div>
            </div>
          </div>
        </div>
      </div>

      <!-- Status Bar -->
      <div v-if="hasTools && totalToolCount > 0" class="status-bar">
        <span class="status-item">
          <span class="status-dot"></span>
          {{ totalToolCount }} call{{ totalToolCount > 1 ? 's' : '' }}
        </span>
        <span class="status-separator">·</span>
        <span class="status-item">{{ formatDuration(totalDuration) }}</span>
        <span class="status-separator">·</span>
        <span class="status-item">{{ toolTurns.length }} turn{{ toolTurns.length > 1 ? 's' : '' }}</span>
      </div>

      <!-- Section 3: Final Response (always visible, markdown) -->
      <div class="card-section final-response">
        <MdPreview
          :id="finalId"
          :model-value="finalContent"
          theme="light"
          class="markdown-content"
        />
        <span v-if="isStreaming" class="cursor">▋</span>
      </div>
    </div>
  </div>
</template>

<style scoped>
/* ============================================
   PROFESSIONAL AI RESPONSE CARD
   Modern design with CSS-based tree structure
   ============================================ */

/* Card Container */
.unified-ai-card {
  width: 100%;
  border-radius: 12px;
  overflow: hidden;
  background: #ffffff;
  border: 1px solid #e2e8f0;
  box-shadow: 0 1px 3px rgba(0, 0, 0, 0.08), 0 1px 2px rgba(0, 0, 0, 0.06);
}

/* ============================================
   CARD HEADER
   ============================================ */
.ai-card-header {
  display: flex;
  justify-content: space-between;
  align-items: center;
  padding: 8px 14px;
  background: linear-gradient(135deg, #0f172a 0%, #1e293b 100%);
  color: #f8fafc;
  border-bottom: 1px solid rgba(255, 255, 255, 0.1);
}

.ai-badge {
  display: flex;
  align-items: center;
  gap: 10px;
}

.ai-icon {
  display: flex;
  align-items: center;
  justify-content: center;
  width: 28px;
  height: 28px;
  background: linear-gradient(135deg, #22c55e 0%, #16a34a 100%);
  border-radius: 50%;
  box-shadow: 0 2px 6px rgba(34, 197, 94, 0.25);
  flex-shrink: 0;
  color: white;
}

.ai-icon :deep(svg) {
  stroke-width: 2.5;
}

.ai-name {
  font-weight: 600;
  font-size: 13px;
  letter-spacing: 0.03em;
  text-transform: uppercase;
}

.status-indicator {
  display: flex;
  align-items: center;
  gap: 8px;
  font-size: 12px;
  font-weight: 500;
}

.status-indicator.streaming {
  color: #22c55e;
}

.status-indicator.streaming .pulse {
  width: 8px;
  height: 8px;
  background: #22c55e;
  border-radius: 50%;
}

.status-indicator.complete {
  color: #22c55e;
  display: flex;
  align-items: center;
  gap: 4px;
}

.status-indicator.complete :deep(.icon) {
  width: 16px;
  height: 16px;
  color: #22c55e;
}


/* ============================================
   CARD BODY
   ============================================ */
.ai-card-body {
  display: flex;
  flex-direction: column;
}

.card-section {
  border-bottom: 1px solid #f1f5f9;
}

.card-section:last-of-type {
  border-bottom: none;
}

.section-header {
  display: flex;
  align-items: center;
  gap: 10px;
  padding: 12px 18px;
  cursor: pointer;
  user-select: none;
  background: #fafbfc;
  transition: all 0.2s ease;
  font-size: 11px;
  font-weight: 600;
  letter-spacing: 0.06em;
  text-transform: uppercase;
  color: #64748b;
}

.section-header:hover {
  background: #f1f5f9;
}

.section-icon {
  font-size: 16px;
}

.section-title {
  flex: 1;
}

.section-count {
  padding: 3px 10px;
  background: #e2e8f0;
  border-radius: 12px;
  font-size: 10px;
  font-weight: 600;
  color: #475569;
}

.executing-indicator {
  margin-left: auto;
  display: flex;
  align-items: center;
  gap: 6px;
  font-size: 10px;
  color: #f59e0b;
  font-weight: 500;
}

.executing-indicator :deep(.icon) {
  width: 14px;
  height: 14px;
}

.section-toggle {
  display: flex;
  align-items: center;
  color: #94a3b8;
  transition: transform 0.2s ease;
}

.section-toggle :deep(.icon) {
  width: 16px;
  height: 16px;
}

.section-content {
  padding: 16px 18px;
  border-top: 1px solid #f1f5f9;
}

/* ============================================
   TREE VIEW (SPLIT-PANE)
   ============================================ */
.tree-view-container {
  display: grid;
  grid-template-columns: 1fr 1fr;
  gap: 1px;
  background: #e2e8f0;
  border-top: 1px solid #e2e8f0;
  border-bottom: 1px solid #e2e8f0;
}

/* ============================================
   EXECUTION TREE (LEFT PANEL)
   ============================================ */
.execution-tree {
  background: #ffffff;
  padding: 16px;
  min-height: 240px;
  max-height: 480px;
  overflow-y: auto;
  scroll-behavior: auto;
}

.tree-empty {
  display: flex;
  flex-direction: column;
  align-items: center;
  justify-content: center;
  height: 100%;
  min-height: 200px;
  color: #94a3b8;
  gap: 12px;
}

.tree-empty .empty-icon {
  font-size: 32px;
  opacity: 0.6;
}

.tree-empty .empty-text {
  font-size: 13px;
}

.tree-content {
  font-family: -apple-system, BlinkMacSystemFont, 'Segoe UI', Roboto, sans-serif;
  font-size: 13px;
}

/* Turn Container */
.turn-container {
  margin-bottom: 16px;
}

.turn-container:last-child {
  margin-bottom: 0;
}

.turn-header {
  display: flex;
  align-items: center;
  gap: 12px;
  padding: 10px 14px;
  background: #f8fafc;
  border-radius: 10px;
  margin-bottom: 6px;
  font-weight: 600;
  border: 1px solid #e2e8f0;
  transition: all 0.2s ease;
}

.turn-header.parallel {
  background: linear-gradient(135deg, rgba(34, 197, 94, 0.06) 0%, rgba(34, 197, 94, 0.03) 100%);
  border-color: rgba(34, 197, 94, 0.15);
}

.turn-header.serial {
  background: linear-gradient(135deg, rgba(99, 102, 241, 0.06) 0%, rgba(99, 102, 241, 0.03) 100%);
  border-color: rgba(99, 102, 241, 0.15);
}

.turn-number {
  display: flex;
  align-items: center;
  justify-content: center;
  width: 28px;
  height: 28px;
  background: #6366f1;
  color: white;
  border-radius: 50%;
  font-size: 12px;
  font-weight: 600;
  box-shadow: 0 2px 4px rgba(99, 102, 241, 0.2);
}

.turn-header.parallel .turn-number {
  background: #22c55e;
  box-shadow: 0 2px 4px rgba(34, 197, 94, 0.2);
}

.turn-label {
  color: #475569;
  font-size: 12px;
  font-weight: 600;
}

.turn-badge {
  margin-left: auto;
  font-size: 10px;
  padding: 4px 10px;
  border-radius: 12px;
  font-weight: 600;
  text-transform: uppercase;
  letter-spacing: 0.03em;
}

.turn-header.parallel .turn-badge {
  background: rgba(34, 197, 94, 0.12);
  color: #16a34a;
}

.turn-header.serial .turn-badge {
  background: rgba(99, 102, 241, 0.12);
  color: #6366f1;
}

/* Tree Items - CSS-based Structure */
.turn-tools {
  display: flex;
  flex-direction: column;
  gap: 2px;
  padding-left: 20px;
  position: relative;
}

/* Vertical connector line - REMOVED */

.tree-item {
  position: relative;
  display: flex;
  flex-direction: column;
  cursor: pointer;
  border-radius: 10px;
  transition: all 0.2s ease;
  animation: slideIn 0.3s ease-out;
  animation-fill-mode: both;
}

.tree-item:nth-child(1) { animation-delay: 0.05s; }
.tree-item:nth-child(2) { animation-delay: 0.1s; }
.tree-item:nth-child(3) { animation-delay: 0.15s; }
.tree-item:nth-child(4) { animation-delay: 0.2s; }

@keyframes slideIn {
  from {
    opacity: 0;
    transform: translateX(-8px);
  }
  to {
    opacity: 1;
    transform: translateX(0);
  }
}

.tree-item:hover {
  background: #f8fafc;
  transform: translateX(2px);
}

.tree-item.selected {
  background: rgba(99, 102, 241, 0.08);
  box-shadow: 0 0 0 2px rgba(99, 102, 241, 0.1);
}

.tree-item.selected .tree-node {
  background: white;
  border-color: #6366f1;
}

.tree-node {
  display: flex;
  align-items: center;
  gap: 12px;
  padding: 10px 12px 10px 20px;
  background: #ffffff;
  border: 1px solid #e2e8f0;
  border-radius: 10px;
  transition: all 0.2s ease;
  position: relative;
  z-index: 1;
  box-shadow: 0 1px 2px rgba(0, 0, 0, 0.04);
}

/* Tree status icon */
.tree-status {
  flex-shrink: 0;
  width: 24px;
  height: 24px;
  display: flex;
  align-items: center;
  justify-content: center;
  border-radius: 50%;
  transition: all 0.3s ease;
}

.tree-status.status-calling {
  background: rgba(245, 158, 11, 0.12);
  color: #f59e0b;
}

.tree-status.status-success {
  background: rgba(34, 197, 94, 0.12);
  color: #22c55e;
}

.tree-status.status-error {
  background: rgba(239, 68, 68, 0.12);
  color: #ef4444;
}

.tree-status.status-pending {
  background: rgba(148, 163, 184, 0.12);
  color: #94a3b8;
}

.tree-status :deep(.icon) {
  width: 14px;
  height: 14px;
}

/* Tree info */
.tree-info {
  flex: 1;
  display: flex;
  flex-direction: column;
  gap: 2px;
}

.tool-header {
  display: flex;
  align-items: center;
  gap: 6px;
}

.call-id {
  font-family: 'SF Mono', 'Monaco', 'Menlo', 'Ubuntu Mono', 'Consolas', monospace;
  font-size: 11px;
  font-weight: 600;
  color: #6366f1;
  background: rgba(99, 102, 241, 0.08);
  padding: 2px 6px;
  border-radius: 4px;
}

.tool-name {
  font-weight: 500;
  color: #0f172a;
  font-size: 13px;
}

.tool-status-text {
  font-size: 11px;
  color: #f59e0b;
  font-style: italic;
}

.tree-duration {
  margin-left: auto;
  font-size: 11px;
  font-weight: 500;
  color: #64748b;
  font-family: 'SF Mono', 'Monaco', 'Menlo', 'Ubuntu Mono', 'Consolas', monospace;
  background: #f1f5f9;
  padding: 3px 8px;
  border-radius: 12px;
}

/* Tree preview (child node) */
.tree-preview {
  margin-top: 4px;
  margin-left: 48px;
  padding: 8px 10px;
  background: #f8fafc;
  border-radius: 6px;
  border: 1px solid #e2e8f0;
  font-size: 11px;
  animation: expandPreview 0.2s ease-out;
}

@keyframes expandPreview {
  from {
    opacity: 0;
    max-height: 0;
    padding-top: 0;
    padding-bottom: 0;
  }
  to {
    opacity: 1;
    max-height: 100px;
    padding-top: 8px;
    padding-bottom: 8px;
  }
}

.preview-content {
  display: flex;
  gap: 6px;
}

.preview-key {
  font-weight: 600;
  color: #6366f1;
}

.preview-value {
  color: #64748b;
}

/* Turn separator */
.turn-separator {
  height: 1px;
  background: linear-gradient(to right, transparent, #e2e8f0, transparent);
  margin: 16px 0;
}

/* ============================================
   TOOL INSPECTOR (RIGHT PANEL)
   ============================================ */
.tool-inspector {
  background: #f8fafc;
  padding: 16px;
  min-height: 240px;
  max-height: 480px;
  overflow-y: auto;
  scroll-behavior: auto;
}

.inspector-empty {
  display: flex;
  flex-direction: column;
  align-items: center;
  justify-content: center;
  height: 100%;
  min-height: 200px;
  color: #94a3b8;
  gap: 12px;
}

.inspector-empty .empty-icon {
  font-size: 32px;
  opacity: 0.5;
}

.inspector-empty .empty-text {
  font-size: 13px;
}

.inspector-content {
  display: flex;
  flex-direction: column;
  gap: 16px;
}

.inspector-header {
  display: flex;
  align-items: center;
  gap: 12px;
  padding: 12px;
  background: white;
  border-radius: 8px;
  border: 1px solid #e2e8f0;
  box-shadow: 0 1px 2px rgba(0, 0, 0, 0.05);
}

.inspector-status {
  width: 24px;
  height: 24px;
  display: flex;
  align-items: center;
  justify-content: center;
  border-radius: 50%;
  flex-shrink: 0;
}

.inspector-status.status-calling {
  background: rgba(245, 158, 11, 0.12);
  color: #f59e0b;
}

.inspector-status.status-success {
  background: rgba(34, 197, 94, 0.12);
  color: #22c55e;
}

.inspector-status.status-error {
  background: rgba(239, 68, 68, 0.12);
  color: #ef4444;
}

.inspector-status :deep(.icon) {
  width: 14px;
  height: 14px;
}

.inspector-info {
  flex: 1;
  display: flex;
  flex-direction: column;
  gap: 2px;
}

.inspector-title {
  font-family: 'SF Mono', 'Monaco', 'Menlo', 'Ubuntu Mono', 'Consolas', monospace;
  font-size: 13px;
  font-weight: 600;
  color: #0f172a;
}

.inspector-turn {
  font-size: 11px;
  color: #94a3b8;
}

.inspector-panel {
  background: white;
  border-radius: 8px;
  border: 1px solid #e2e8f0;
  overflow: hidden;
  box-shadow: 0 1px 2px rgba(0, 0, 0, 0.05);
}

.panel-header {
  display: flex;
  align-items: center;
  gap: 8px;
  padding: 10px 14px;
  background: #f8fafc;
  border-bottom: 1px solid #e2e8f0;
  font-size: 11px;
  font-weight: 600;
  color: #475569;
  letter-spacing: 0.05em;
  text-transform: uppercase;
}

.panel-icon {
  font-size: 14px;
}

.panel-content {
  padding: 10px 12px;
}

.panel-content.json-content {
  padding: 8px 10px;
  font-size: 11px;
  line-height: 1.4;
}

/* Error state for inspector panel */
.inspector-panel.panel-error {
  border-color: rgba(239, 68, 68, 0.3);
  background: rgba(239, 68, 68, 0.02);
}

.inspector-panel.panel-error .panel-header {
  background: rgba(239, 68, 68, 0.05);
  color: #dc2626;
}

.code-block {
  font-family: 'SF Mono', 'Monaco', 'Menlo', 'Ubuntu Mono', 'Consolas', monospace;
  font-size: 12px;
  line-height: 1.6;
  color: #334155;
  background: #f8fafc;
  border: 1px solid #e2e8f0;
  border-radius: 6px;
  padding: 12px;
  margin: 0;
  overflow-x: auto;
  white-space: pre-wrap;
  word-break: break-word;
}

.code-block.error-block {
  color: #ef4444;
  border-color: rgba(239, 68, 68, 0.2);
  background: rgba(239, 68, 68, 0.03);
}

.streaming-indicator {
  display: flex;
  align-items: center;
  gap: 8px;
  font-family: 'SF Mono', 'Monaco', 'Menlo', 'Ubuntu Mono', 'Consolas', monospace;
  font-size: 12px;
  color: #f59e0b;
  padding: 12px;
}

.streaming-indicator :deep(.icon) {
  width: 14px;
  height: 14px;
}

.inspector-footer {
  display: flex;
  align-items: center;
  justify-content: space-between;
  padding: 12px;
  background: white;
  border-radius: 8px;
  border: 1px solid #e2e8f0;
  font-size: 12px;
}

.footer-label {
  color: #94a3b8;
  font-weight: 500;
}

.footer-value {
  color: #0f172a;
  font-weight: 600;
  font-family: 'SF Mono', 'Monaco', 'Menlo', 'Ubuntu Mono', 'Consolas', monospace;
}

/* ============================================
   STATUS BAR
   ============================================ */
.status-bar {
  display: flex;
  align-items: center;
  gap: 8px;
  padding: 10px 18px;
  background: #f8fafc;
  border-top: 1px solid #f1f5f9;
  font-size: 12px;
  color: #64748b;
}

.status-item {
  display: flex;
  align-items: center;
  gap: 6px;
}

.status-dot {
  width: 6px;
  height: 6px;
  background: #6366f1;
  border-radius: 50%;
}

.status-separator {
  color: #cbd5e1;
}

/* ============================================
   FINAL RESPONSE
   ============================================ */
.final-response {
  padding: 18px;
}

.markdown-content {
  font-size: 14px;
  line-height: 1.7;
  color: #334155;
}

.markdown-content :deep(.md-preview) {
  background: transparent !important;
  padding: 0 !important;
}

.markdown-content :deep(.md-preview h1),
.markdown-content :deep(.md-preview h2),
.markdown-content :deep(.md-preview h3),
.markdown-content :deep(.md-preview h4) {
  color: #1e293b;
  border-bottom: 1px solid #e2e8f0;
  margin-top: 16px;
  margin-bottom: 8px;
  font-weight: 600;
  padding-bottom: 4px;
}

.markdown-content :deep(.md-preview p) {
  margin-bottom: 12px;
}

.markdown-content :deep(.md-preview code) {
  background: #f1f5f9;
  color: #334155;
  padding: 3px 6px;
  border-radius: 4px;
  font-size: 13px;
  font-family: 'SF Mono', 'Monaco', 'Menlo', 'Ubuntu Mono', 'Consolas', monospace;
}

.markdown-content :deep(.md-preview pre) {
  background: #f8fafc !important;
  border-radius: 8px;
  padding: 16px;
  margin-bottom: 16px;
  border: 1px solid #e2e8f0;
}

.cursor {
  display: inline-block;
  animation: blink 1s infinite;
  margin-left: 2px;
  color: #6366f1;
  font-size: 16px;
}

@keyframes blink {
  0%, 50% { opacity: 1; }
  51%, 100% { opacity: 0; }
}

/* ============================================
   RESPONSIVE DESIGN
   ============================================ */
@media (max-width: 768px) {
  .tree-view-container {
    grid-template-columns: 1fr;
  }

  .tool-inspector {
    border-top: 1px solid #e2e8f0;
    min-height: 200px;
  }
}

/* ============================================
   SKELETON LOADING STATES
   Shows during streaming before tools arrive
   ============================================ */
.skeleton-section {
  animation: fadeIn 0.3s ease-out;
}

@keyframes fadeIn {
  from { opacity: 0; transform: translateY(-5px); }
  to { opacity: 1; transform: translateY(0); }
}

.skeleton-header {
  background: linear-gradient(135deg, #f8fafc 0%, #f1f5f9 100%);
}

.skeleton-content {
  padding: 16px;
}

.skeleton-tree {
  display: flex;
  flex-direction: column;
  gap: 12px;
}

.skeleton-turn {
  display: flex;
  flex-direction: column;
  gap: 8px;
  padding-left: 20px;
}

.skeleton-turn-header {
  height: 24px;
  width: 120px;
  background: linear-gradient(90deg, #e2e8f0 25%, #f1f5f9 50%, #e2e8f0 75%);
  background-size: 200% 100%;
  border-radius: 6px;
  animation: shimmer 1.5s infinite;
}

.skeleton-tool {
  height: 32px;
  width: 180px;
  background: linear-gradient(90deg, #e2e8f0 25%, #f1f5f9 50%, #e2e8f0 75%);
  background-size: 200% 100%;
  border-radius: 6px;
  animation: shimmer 1.5s infinite;
  animation-delay: 0.3s;
}

@keyframes shimmer {
  0% { background-position: 200% 0; }
  100% { background-position: -200% 0; }
}
</style>
