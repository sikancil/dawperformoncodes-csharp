<script setup lang="ts">
import { computed } from 'vue';
import { MdPreview } from 'md-editor-v3';
import 'md-editor-v3/lib/preview.css';
import { User } from 'lucide-vue-next';
import type { Message } from '../../types';

const props = defineProps<{
  message: Message;
  isOwn: boolean;
}>();

// Generate unique ID for catalog (TOC)
const previewId = computed(() => `msg-preview-${props.message.id || Date.now()}`);

// Check if content contains markdown patterns
const hasMarkdown = computed(() => {
  const content = props.message.content;
  return /\*|_.*?_|#|```|!\[.*?\]\(.*?\)|\+\s|-\s|^>\s/m.test(content);
});

// Convert message content to markdown-friendly format
const markdownContent = computed(() => {
  let content = props.message.content;

  // Format tool call results with icons
  content = content
    .replace(/🔧 Tool:/gm, '### 🔧 **Tool:**')
    .replace(/✅.*?Success:/gm, match => `### ${match}`)
    .replace(/❌.*?Failed:/gm, match => `### ${match}`)
    .replace(/📋 Result from /gm, '### 📋 **Result from**')
    .replace(/📋 /gm, '### 📋 ');

  // Convert plain URLs to markdown links
  content = content.replace(
    /(https?:\/\/[^\s\)]+)/g,
    '[$1]($1)'
  );

  // Format lists with proper spacing
  content = content.replace(/^(\d+)\.\s/gm, '$1. ');
  content = content.replace(/^[-•]\s/gm, '- ');

  // Format code blocks if not properly formatted
  if (!content.includes('```')) {
    content = content.replace(/`([^`]+)`/g, '`$1`');
  }

  return content;
});
</script>

<template>
  <!-- Standard message bubble for user messages -->
  <div
    class="message-bubble"
    :class="{
      own: isOwn,
      private: message.isPrivate
    }"
    v-memo="[message.id, message.content, message.isPrivate, message.pills?.length]"
  >
    <div class="message-header">
      <span class="message-user">
        <div class="user-icon">
          <User :size="14" />
        </div>
        <span v-if="message.isPrivate" class="private-badge">🔒 Private</span>
        {{ message.user }}
      </span>
      <span class="message-time">{{ formatTime(message.timestamp) }}</span>
    </div>

    <!-- Command Pills + Message Content (inline layout) -->
    <div class="message-body-inline">
      <!-- Command Pills displayed inline before content -->
      <div v-if="message.pills && message.pills.length > 0" class="inline-pills">
        <div v-for="pill in message.pills" :key="pill.id" class="inline-pill">
          <span class="pill-icon">{{ pill.icon }}</span>
          <span class="pill-label">{{ pill.label }}</span>
        </div>
      </div>

      <!-- Use Markdown Preview for messages with markdown -->
      <div v-if="hasMarkdown" class="message-content markdown-content inline-content">
        <MdPreview
          :id="previewId"
          :modelValue="markdownContent"
          theme="dark"
        />
      </div>

      <!-- Plain text for simple messages -->
      <div v-else class="message-content inline-content">
        {{ message.content }}
      </div>
    </div>
  </div>
</template>

<script lang="ts">
function formatTime(date: Date): string {
  const d = new Date(date);
  const hours = d.getHours().toString().padStart(2, '0');
  const minutes = d.getMinutes().toString().padStart(2, '0');
  return `${hours}:${minutes}`;
}
</script>

<style scoped>
/* ============================================
   PROFESSIONAL MESSAGE BUBBLES - LIGHT THEME
   For user messages only (AI messages use UnifiedAIResponse)
   ============================================ */

/* ============================================
   STANDARD MESSAGE BUBBLES
   Consistent purple gradient styling for all user messages
   ============================================ */
.message-bubble {
  margin-bottom: 16px;
  max-width: 85%;
  padding: 12px 16px;
  border-radius: 12px;
  word-wrap: break-word;
  line-height: 1.6;
  transition: all 0.2s ease;
  /* Consistent purple gradient background */
  background: linear-gradient(135deg, #6366f1 0%, #4f46e5 100%);
  color: #ffffff;
  box-shadow: 0 2px 12px rgba(99, 102, 241, 0.15);
}

/* Own messages - right aligned */
.message-bubble.own {
  margin-left: auto;
  border-radius: 12px 12px 0 12px;
}

/* Other user messages - left aligned */
.message-bubble:not(.own):not(.ai):not(.private) {
  margin-left: 0;
  margin-right: auto;
  border-radius: 12px 12px 12px 0;
}

/* Consistent text colors for all user messages */
.message-bubble .message-user {
  color: rgba(255, 255, 255, 0.95);
}

.message-bubble .message-content {
  color: #ffffff;
}

.message-bubble .message-time {
  color: rgba(255, 255, 255, 0.7);
}

/* ============================================
   PRIVATE MESSAGES (yellow tint override)
   ============================================ */
.message-bubble.private {
  background: rgba(234, 179, 8, 0.25) !important;
  border: 1px solid rgba(234, 179, 8, 0.5) !important;
  color: #713f12 !important;
  box-shadow: 0 2px 12px rgba(234, 179, 8, 0.15);
}

.message-bubble.private .message-user {
  color: #713f12 !important;
}

.message-bubble.private .message-content {
  color: #713f12 !important;
}

.message-bubble.private .message-time {
  color: rgba(113, 63, 18, 0.7) !important;
}

/* ============================================
   MESSAGE HEADER
   ============================================ */
.message-header {
  display: flex;
  justify-content: space-between;
  align-items: center;
  margin-bottom: 6px;
  font-size: 12px;
  line-height: 1.2;
}

.message-user {
  font-weight: 600;
  display: flex;
  align-items: center;
  gap: 8px;
}

.user-icon {
  display: flex;
  align-items: center;
  justify-content: center;
  width: 24px;
  height: 24px;
  background: linear-gradient(135deg, #6366f1 0%, #4f46e5 100%);
  border-radius: 50%;
  box-shadow: 0 2px 6px rgba(99, 102, 241, 0.25);
  flex-shrink: 0;
  color: white;
}

.user-icon :deep(svg) {
  stroke-width: 2.5;
}

.message-time {
  opacity: 0.6;
  font-size: 11px;
  font-weight: 500;
  letter-spacing: 0.02em;
}

/* ============================================
   HEADER ACTIONS GROUP
   ============================================ */
.header-actions {
  display: flex;
  align-items: center;
  gap: 8px;
}

/* ============================================
   MESSAGE PILLS (Command Badges)
   ============================================ */
.message-pills {
  display: flex;
  flex-wrap: wrap;
  gap: 4px;
  align-items: center;
}

.message-pill {
  display: inline-flex;
  align-items: center;
  gap: 4px;
  padding: 3px 8px 3px 6px;
  background: rgba(255, 255, 255, 0.2);
  border: 1px solid rgba(255, 255, 255, 0.3);
  border-radius: 12px;
  color: #ffffff;
  font-size: 11px;
  font-weight: 500;
  font-family: 'SF Mono', 'Monaco', 'Menlo', 'Ubuntu Mono', 'Consolas', monospace;
  box-shadow: 0 1px 3px rgba(0, 0, 0, 0.1);
}

.message-bubble.private .message-pill {
  background: rgba(234, 179, 8, 0.15);
  border-color: rgba(234, 179, 8, 0.3);
  color: #713f12;
}

.pill-icon {
  font-size: 10px;
  line-height: 1;
}

.pill-label {
  font-size: 10px;
  line-height: 1.2;
}

/* ============================================
   INLINE MESSAGE BODY (Pills + Content on same line)
   ============================================ */
.message-body-inline {
  display: flex;
  flex-wrap: wrap;
  align-items: baseline;
  gap: 8px;
  line-height: 1.7;
}

.inline-pills {
  display: flex;
  flex-wrap: wrap;
  gap: 6px;
  align-items: baseline;
}

.inline-pill {
  display: inline-flex;
  align-items: center;
  gap: 4px;
  padding: 3px 8px 3px 6px;
  background: rgba(255, 255, 255, 0.2);
  border: 1px solid rgba(255, 255, 255, 0.3);
  border-radius: 12px;
  color: #ffffff;
  font-size: 11px;
  font-weight: 500;
  font-family: 'SF Mono', 'Monaco', 'Menlo', 'Ubuntu Mono', 'Consolas', monospace;
  box-shadow: 0 1px 3px rgba(0, 0, 0, 0.1);
  flex-shrink: 0;
}

.message-bubble.private .inline-pill {
  background: rgba(234, 179, 8, 0.15);
  border-color: rgba(234, 179, 8, 0.3);
  color: #713f12;
}

.inline-content {
  flex: 1;
  min-width: 0;
}

/* ============================================
   BADGES
   ============================================ */
.ai-badge {
  background: rgba(255, 255, 255, 0.2);
  padding: 3px 8px;
  border-radius: 6px;
  font-size: 10px;
  text-transform: uppercase;
  font-weight: 700;
  letter-spacing: 0.05em;
  border: 1px solid rgba(255, 255, 255, 0.3);
  color: #ffffff;
  box-shadow: 0 2px 4px rgba(0, 0, 0, 0.1);
}

.private-badge {
  background: rgba(234, 179, 8, 0.15);
  padding: 2px 6px;
  border-radius: 4px;
  font-size: 10px;
  margin-right: 4px;
  border: 1px solid rgba(234, 179, 8, 0.4);
}

/* ============================================
   MESSAGE CONTENT
   ============================================ */
.message-content {
  line-height: 1.7;
}

.message-content:not(.markdown-content) {
  white-space: pre-wrap;
}

/* Structured Response Container */
.message-content.structured-response {
  padding: 0;
  width: 100%;
}

/* ============================================
   MARKDOWN CONTENT STYLING
   md-editor-v3 uses .md-editor-preview class
   ============================================ */
.markdown-content {
  overflow-x: auto;
}

/* Force all md-editor containers to be transparent */
.markdown-content :deep(.md-editor),
.markdown-content :deep(.md-editor-preview),
.markdown-content :deep(.md-editor-preview-only) {
  background: transparent !important;
}

.markdown-content :deep(.md-editor) {
  padding: 0 !important;
}

/* Override default theme styling */
.markdown-content :deep(.default-theme) {
  background: transparent !important;
}

.markdown-content :deep(.default-theme *) {
  background-color: transparent !important;
}

/* UNIVERSAL TEXT COLOR OVERRIDE - Force all text to white */
.markdown-content :deep(*) {
  color: #ffffff !important;
}

/* Paragraph text - white */
.markdown-content :deep(.md-editor-preview p) {
  color: #ffffff !important;
  background: transparent !important;
}

/* Markdown Headings - Consistent white text */
.message-bubble .markdown-content :deep(.md-preview h1),
.message-bubble .markdown-content :deep(.md-preview h2),
.message-bubble .markdown-content :deep(.md-preview h3),
.message-bubble .markdown-content :deep(.md-preview h4),
.message-bubble .markdown-content :deep(.md-preview h5),
.message-bubble .markdown-content :deep(.md-preview h6) {
  color: #ffffff !important;
  border-bottom: 1px solid rgba(255, 255, 255, 0.2);
  margin-top: 16px;
  margin-bottom: 8px;
  font-weight: 600;
}

/* Markdown content - consistent white text */
.message-bubble .markdown-content :deep(.md-preview .md-preview-content) {
  color: #ffffff !important;
}

.message-bubble .markdown-content :deep(.md-preview p) {
  color: #ffffff !important;
}

/* Private message headings override */
.message-bubble.private .markdown-content :deep(.md-preview h1),
.message-bubble.private .markdown-content :deep(.md-preview h2),
.message-bubble.private .markdown-content :deep(.md-preview h3),
.message-bubble.private .markdown-content :deep(.md-preview h4),
.message-bubble.private .markdown-content :deep(.md-preview h5),
.message-bubble.private .markdown-content :deep(.md-preview h6) {
  color: #713f12;
  border-bottom-color: rgba(113, 63, 18, 0.2);
}

.message-bubble.private .markdown-content :deep(.md-preview p) {
  color: #713f12;
}

/* Lists */
.markdown-content :deep(.md-preview ul),
.markdown-content :deep(.md-preview ol) {
  margin-bottom: 12px;
  padding-left: 20px;
  color: #ffffff !important;
}

.markdown-content :deep(.md-preview li) {
  margin-bottom: 6px;
  color: #ffffff !important;
}

.message-bubble.private .markdown-content :deep(.md-preview ul),
.message-bubble.private .markdown-content :deep(.md-preview ol) {
  color: #713f12 !important;
}

.message-bubble.private .markdown-content :deep(.md-preview li) {
  color: #713f12 !important;
}

/* Inline Code - Consistent styling */
.markdown-content :deep(.md-preview code) {
  background: rgba(255, 255, 255, 0.2) !important;
  color: #ffffff !important;
  padding: 3px 6px;
  border-radius: 4px;
  font-size: 13px;
  font-family: 'SF Mono', 'Monaco', 'Menlo', 'Ubuntu Mono', 'Consolas', monospace;
}

.message-bubble.private .markdown-content :deep(.md-preview code) {
  background: rgba(113, 63, 18, 0.1) !important;
  color: #713f12 !important;
}

/* Code Blocks - Consistent styling */
.markdown-content :deep(.md-preview pre) {
  background: rgba(255, 255, 255, 0.15) !important;
  border-radius: 8px;
  padding: 16px;
  margin-bottom: 16px;
  overflow-x: auto;
  border: 1px solid rgba(255, 255, 255, 0.2);
}

.message-bubble.private .markdown-content :deep(.md-preview pre) {
  background: rgba(113, 63, 18, 0.08) !important;
  border-color: rgba(113, 63, 18, 0.2);
}

.markdown-content :deep(.md-preview pre code) {
  background: transparent !important;
  padding: 0;
  color: #ffffff !important;
  font-size: 13px;
  line-height: 1.6;
}

.message-bubble.private .markdown-content :deep(.md-preview pre code) {
  color: #713f12 !important;
}

/* Blockquotes - Consistent styling */
.markdown-content :deep(.md-preview blockquote) {
  border-left: 3px solid rgba(255, 255, 255, 0.3) !important;
  padding-left: 12px;
  margin: 12px 0;
  color: rgba(255, 255, 255, 0.8) !important;
  font-style: italic;
}

.message-bubble.private .markdown-content :deep(.md-preview blockquote) {
  border-left-color: rgba(113, 63, 18, 0.3) !important;
  color: rgba(113, 63, 18, 0.7) !important;
}

/* Tables - Consistent styling */
.markdown-content :deep(.md-preview table) {
  border-collapse: collapse;
  width: 100%;
  margin-bottom: 16px;
}

.markdown-content :deep(.md-preview th),
.markdown-content :deep(.md-preview td) {
  border: 1px solid rgba(255, 255, 255, 0.2);
  padding: 8px 12px;
  text-align: left;
  color: #ffffff !important;
}

.markdown-content :deep(.md-preview th) {
  background: rgba(255, 255, 255, 0.15) !important;
  font-weight: 600;
}

.message-bubble.private .markdown-content :deep(.md-preview th),
.message-bubble.private .markdown-content :deep(.md-preview td) {
  border-color: rgba(113, 63, 18, 0.2);
  color: #713f12 !important;
}

.message-bubble.private .markdown-content :deep(.md-preview th) {
  background: rgba(113, 63, 18, 0.1) !important;
}

/* Links */
.markdown-content :deep(.md-preview a) {
  color: #ffffff !important;
  text-decoration: underline;
  text-decoration-thickness: 1px;
  text-underline-offset: 2px;
}

.markdown-content :deep(.md-preview a:hover) {
  text-decoration-thickness: 2px;
}

.message-bubble.private .markdown-content :deep(.md-preview a) {
  color: #713f12 !important;
}

/* Strong and Emphasis - Consistent styling */
.markdown-content :deep(.md-preview strong) {
  font-weight: 600;
  color: #ffffff !important;
}

.message-bubble.private .markdown-content :deep(.md-preview strong) {
  color: #713f12 !important;
}

.markdown-content :deep(.md-preview em) {
  font-style: italic;
  color: #ffffff !important;
}

.message-bubble.private .markdown-content :deep(.md-preview em) {
  color: #713f12 !important;
}

/* JSON Code Block Styling */
.markdown-content :deep(.md-preview pre code) {
  font-family: 'SF Mono', 'Monaco', 'Menlo', 'Ubuntu Mono', 'Consolas', monospace;
  font-size: 13px;
  line-height: 1.6;
}
</style>
