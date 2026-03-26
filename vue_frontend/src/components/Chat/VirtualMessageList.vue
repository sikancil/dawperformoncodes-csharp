<script setup lang="ts">
import { ref, computed, onMounted, onUnmounted, watch, nextTick } from 'vue';
import type { Message } from '@/types';
import MessageBubble from './MessageBubble.vue';
import UnifiedAIResponse from './UnifiedAIResponse.vue';

const props = defineProps<{
  messages: Message[];
  isStreaming?: boolean;
  currentUsername?: string;
}>();

const emit = defineEmits<{
  (e: 'scroll', value: { scrollTop: number, scrollHeight: number }): void;
}>();

// Virtual list state
const containerRef = ref<HTMLElement | null>(null);
const viewportHeight = ref(0);
const itemHeightCache = ref<Map<string, number>>(new Map());
const scrollTop = ref(0);

// Virtual list configuration
const OVERSCAN = 3; // Number of extra items to render above/below viewport
const DEFAULT_ITEM_HEIGHT = 100; // Estimated height for unmeasured items
const AI_MESSAGE_HEIGHT = 400; // Estimated height for AI messages
const USER_MESSAGE_HEIGHT = 80; // Estimated height for user messages

// Get estimated height for a message
function getItemHeight(message: Message): number {
  // Check cache first
  if (itemHeightCache.value.has(message.id)) {
    return itemHeightCache.value.get(message.id)!;
  }

  // Estimate based on message type
  if (message.isAI) {
    return AI_MESSAGE_HEIGHT;
  }
  return USER_MESSAGE_HEIGHT;
}

// Calculate which messages should be visible
const visibleRange = computed(() => {
  if (!containerRef.value || props.messages.length === 0) {
    return { start: 0, end: 0 };
  }

  let startIndex = 0;
  let currentY = 0;
  const scrollTopValue = scrollTop.value;

  // Find start index (first visible item)
  for (let i = 0; i < props.messages.length; i++) {
    const height = getItemHeight(props.messages[i]);
    if (currentY + height >= scrollTopValue - OVERSCAN * DEFAULT_ITEM_HEIGHT) {
      startIndex = Math.max(0, i - OVERSCAN);
      break;
    }
    currentY += height;
  }

  // Find end index (last visible item)
  let endIndex = startIndex;
  currentY = 0;
  for (let i = 0; i < startIndex; i++) {
    currentY += getItemHeight(props.messages[i]);
  }

  for (let i = startIndex; i < props.messages.length; i++) {
    const height = getItemHeight(props.messages[i]);
    if (currentY > scrollTopValue + viewportHeight.value + OVERSCAN * DEFAULT_ITEM_HEIGHT) {
      endIndex = Math.min(props.messages.length - 1, i + OVERSCAN);
      break;
    }
    currentY += height;
    endIndex = i;
  }

  return { start: startIndex, end: endIndex + 1 };
});

// Visible messages to render
const visibleMessages = computed(() => {
  const { start, end } = visibleRange.value;
  return props.messages.slice(start, end);
});

// Calculate offset (spacer) heights
const offsetBefore = computed(() => {
  const { start } = visibleRange.value;
  let height = 0;
  for (let i = 0; i < start; i++) {
    height += getItemHeight(props.messages[i]);
  }
  return height;
});

const offsetAfter = computed(() => {
  const { end } = visibleRange.value;
  let height = 0;
  for (let i = end; i < props.messages.length; i++) {
    height += getItemHeight(props.messages[i]);
  }
  return height;
});

// Handle scroll events
const handleScroll = (event: Event) => {
  const target = event.target as HTMLElement;
  scrollTop.value = target.scrollTop;
  emit('scroll', {
    scrollTop: target.scrollTop,
    scrollHeight: target.scrollHeight
  });
};

// Measure viewport height
const measureViewport = () => {
  if (containerRef.value) {
    viewportHeight.value = containerRef.value.clientHeight;
  }
};

// Update item height cache when messages are rendered
const updateItemHeight = (messageId: string, height: number) => {
  if (!itemHeightCache.value.has(messageId) || itemHeightCache.value.get(messageId) !== height) {
    itemHeightCache.value.set(messageId, height);
  }
};

// Lifecycle
onMounted(() => {
  measureViewport();
  window.addEventListener('resize', measureViewport);
});

onUnmounted(() => {
  window.removeEventListener('resize', measureViewport);
});

// Watch for new messages and scroll to bottom
watch(() => props.messages.length, () => {
  nextTick(() => {
    if (containerRef.value && props.isStreaming) {
      containerRef.value.scrollTop = containerRef.value.scrollHeight;
    }
  });
});

function formatTime(date: Date): string {
  const d = new Date(date);
  const hours = d.getHours().toString().padStart(2, '0');
  const minutes = d.getMinutes().toString().padStart(2, '0');
  return `${hours}:${minutes}`;
}
</script>

<template>
  <div
    ref="containerRef"
    class="virtual-message-list"
    @scroll="handleScroll"
  >
    <!-- Top spacer (invisible, maintains scroll position) -->
    <div class="spacer-before" :style="{ height: `${offsetBefore}px` }"></div>

    <!-- Visible messages -->
    <template v-for="message in visibleMessages" :key="message.id">
      <!-- User Messages -->
      <MessageBubble
        v-if="!message.isAI"
        :message="message"
        :is-own="message.user === currentUsername"
        @rendered="updateItemHeight(message.id, $event)"
      />

      <!-- AI Messages -->
      <div v-else class="ai-message-wrapper">
        <UnifiedAIResponse
          :key="`${message.id}-${message.isStreaming ? 'streaming' : 'complete'}`"
          :is-streaming="message.isStreaming || false"
          :streaming-content="message.content"
          :structured-response="message.structuredResponse || null"
          :tool-execution-tree="message.toolExecutionTree"
        />
        <div class="ai-message-time">{{ formatTime(message.timestamp) }}</div>
      </div>
    </template>

    <!-- Bottom spacer (invisible, maintains scroll position) -->
    <div class="spacer-after" :style="{ height: `${offsetAfter}px` }"></div>
  </div>
</template>

<style scoped>
.virtual-message-list {
  height: 100%;
  overflow-y: auto;
  overflow-x: hidden;
  scroll-behavior: auto;
  /* Enable native scroll anchoring */
  overflow-anchor: auto;
}

.spacer-before,
.spacer-after {
  flex-shrink: 0;
  pointer-events: none;
}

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
</style>
