<script setup lang="ts">
import { ref, computed, nextTick, watch } from 'vue';
import { X, Info } from 'lucide-vue-next';
import type { MessagePill } from '../../types';

const props = defineProps<{
  disabled?: boolean;
}>();

const emit = defineEmits<{
  (e: 'sendMessage', content: string, pills?: MessagePill[]): void;
  (e: 'sendAIMessage', content: string, pills?: MessagePill[]): void;
  (e: 'sendCommand', content: string, pills?: MessagePill[]): void;
  (e: 'sendCommandWithParams', command: string, params: Record<string, any>): void;
  (e: 'sendPrivateMessage', toUser: string, content: string, pills?: MessagePill[]): void;
}>();

// Input state
const input = ref('');
const inputElement = ref<HTMLTextAreaElement | null>(null);

// Command menu state
const showCommandMenu = ref(false);
const selectedCommandIndex = ref(0);
const searchQuery = ref('');

// Pills state - tracks command badges added to input
const pills = ref<Array<{ id: string; type: 'command'; value: string; label: string }>>([]);

// Modal states
const showParamModal = ref(false);
const showHelpModal = ref(false);
const selectedCommand = ref('');
const paramValue = ref('');
const paramLabel = ref('');
const paramPlaceholder = ref('');

// All available commands with icons
const commands = [
  {
    name: 'ask',
    fullName: '/ai ask',
    description: 'Ask AI with optional tool calling',
    icon: '🤖',
    requiresParam: true,
    paramLabel: 'Your Query',
    paramPlaceholder: 'What would you like to ask?'
  },
  {
    name: 'read',
    fullName: '/ai read',
    description: 'Read recent messages',
    icon: '📖',
    requiresParam: true,
    paramLabel: 'Number of Messages',
    paramPlaceholder: 'Enter number (default: 10)',
    defaultValue: '10'
  },
  {
    name: 'summary',
    fullName: '/ai summary',
    description: 'Get conversation summary',
    icon: '📋',
    requiresParam: true,
    paramLabel: 'Number of Messages',
    paramPlaceholder: 'Enter number (default: 20)',
    defaultValue: '20'
  },
  {
    name: 'help',
    fullName: '/help',
    description: 'Show available commands',
    icon: '❓',
    requiresParam: false
  },
  {
    name: 'broadcast',
    fullName: '/broadcast',
    description: 'Broadcast message to all users',
    icon: '📢',
    requiresParam: false
  },
  {
    name: 'tell',
    fullName: '/tell',
    description: 'Send private message to user',
    icon: '💬',
    requiresParam: false
  },
];

// Filter commands based on search query
const filteredCommands = computed(() => {
  if (!searchQuery.value) return commands;
  const query = searchQuery.value.toLowerCase();
  return commands.filter(cmd =>
    cmd.name.toLowerCase().includes(query) ||
    cmd.fullName.toLowerCase().includes(query) ||
    cmd.description.toLowerCase().includes(query)
  );
});

// Check if input should show command menu
const shouldShowMenu = computed(() => {
  return showCommandMenu.value && filteredCommands.value.length > 0;
});

// Focus input
function focusInput() {
  nextTick(() => {
    inputElement.value?.focus();
  });
}

// Dynamic placeholder based on active pills
const dynamicPlaceholder = computed(() => {
  if (pills.value.length === 0) {
    return 'Type / for commands...';
  }

  // Use the last (most recent) pill for placeholder
  const lastPill = pills.value[pills.value.length - 1];
  const command = commands.find(c => c.fullName === lastPill.value);

  if (command?.paramPlaceholder) {
    return command.paramPlaceholder;
  }

  return '';
});

// Auto-resize textarea based on content
watch(input, () => {
  nextTick(() => {
    if (inputElement.value) {
      // Reset height to auto to get the correct scroll height
      inputElement.value.style.height = 'auto';

      // Calculate new height (with min and max constraints)
      // Min: 24px (1 line), Max: 135px (6 lines = 6 × 15px × 1.5)
      const scrollHeight = inputElement.value.scrollHeight;
      const newHeight = Math.max(24, Math.min(135, scrollHeight));

      inputElement.value.style.height = `${newHeight}px`;
    }
  });
});

// Handle input changes
function handleInput(event: Event) {
  const target = event.target as HTMLTextAreaElement;
  const value = target.value;

  // Auto-convert typed commands to pills (when user presses space after command)
  // This check must happen FIRST, before the command menu logic
  // IMPORTANT: Only auto-convert when NO pills exist yet
  // Pattern: "/ai ask " or "/ai/ask " -> convert to pill
  // This matches: "/ai ask ", "/ai read ", "/ai summary ", "/ai/ask ", "/ai/read ", "/ai/summary "
  const commandPattern = /^\/ai\s+(ask|read|summary)\s+|^\/ai\/(ask|read|summary)\s+/i;

  if (commandPattern.test(value) && pills.value.length === 0) {
    // Close command menu if open
    if (showCommandMenu.value) {
      showCommandMenu.value = false;
      searchQuery.value = '';
      selectedCommandIndex.value = 0;
    }

    const trimmedValue = value.trimEnd(); // Remove trailing space
    const parts = trimmedValue.split(' ');
    const firstPart = parts[0].toLowerCase(); // "/ai"
    const secondPart = parts.length >= 2 ? parts[1].toLowerCase() : ''; // "ask", "read", or "summary"

    // Build the full command name
    let fullCommand = '';
    if (secondPart && ['ask', 'read', 'summary'].includes(secondPart)) {
      fullCommand = `/ai ${secondPart}`;
    } else if (firstPart === '/ai') {
      // Handle "/ai/ask" format
      const cmdWithoutSlash = secondPart.replace(/^\/+/, '');
      if (['ask', 'read', 'summary'].includes(cmdWithoutSlash)) {
        fullCommand = `/ai ${cmdWithoutSlash}`;
      }
    }

    // Check if it's a known AI command
    const knownCommand = commands.find(cmd => cmd.fullName === fullCommand);

    if (knownCommand) {
      // Create pill for the command (same behavior as selectCommand)
      const pill = {
        id: `cmd-${Date.now()}`,
        type: 'command' as const,
        value: knownCommand.fullName,
        label: knownCommand.fullName
      };
      pills.value.push(pill);

      // Clear input and keep any remaining text after the command
      const wordsInCommand = knownCommand.fullName.split(' ').length;
      const remainingText = parts.slice(wordsInCommand).join(' ');
      input.value = remainingText;

      focusInput();
      return;
    }
  }

  // Check if user typed "/" at the start or after existing pills
  if (value === '/' || (value.endsWith('/') && !input.value.includes('/'))) {
    showCommandMenu.value = true;
    searchQuery.value = '';
    selectedCommandIndex.value = 0;
    input.value = value;
    return;
  }

  // Update search query if menu is open (but only if not a complete command)
  if (showCommandMenu.value) {
    if (value.startsWith('/')) {
      const queryPart = value.slice(1);
      searchQuery.value = queryPart;
      selectedCommandIndex.value = 0;
      input.value = value;
      return;
    } else {
      // Command menu is open but value doesn't start with '/', close it
      showCommandMenu.value = false;
      searchQuery.value = '';
    }
  }

  input.value = value;
}

// Handle keyboard navigation
function handleKeydown(event: KeyboardEvent) {
  // Command menu navigation
  if (showCommandMenu.value) {
    if (event.key === 'ArrowDown') {
      event.preventDefault();
      selectedCommandIndex.value = (selectedCommandIndex.value + 1) % filteredCommands.value.length;
    } else if (event.key === 'ArrowUp') {
      event.preventDefault();
      selectedCommandIndex.value = selectedCommandIndex.value === 0
        ? filteredCommands.value.length - 1
        : selectedCommandIndex.value - 1;
    } else if (event.key === 'Enter') {
      event.preventDefault();
      selectCommand(filteredCommands.value[selectedCommandIndex.value]);
    } else if (event.key === 'Escape') {
      event.preventDefault();
      closeCommandMenu();
    } else if (event.key === 'Tab') {
      event.preventDefault();
      selectCommand(filteredCommands.value[selectedCommandIndex.value]);
    }
    return;
  }

  // Handle backspace to remove pills
  if ((event.key === 'Backspace' || event.key === 'Delete') && input.value === '' && pills.value.length > 0) {
    event.preventDefault();
    removePill(pills.value[pills.value.length - 1].id);
    return;
  }

  // Cmd/Ctrl+Enter to submit (textarea: Enter = newline, Cmd+Enter = submit)
  if (event.key === 'Enter' && (event.metaKey || event.ctrlKey)) {
    event.preventDefault();
    handleSubmit();
  }
}

// Select a command from menu
function selectCommand(command: any) {
  closeCommandMenu();

  // Handle help command specially - show modal immediately
  if (command.name === 'help') {
    showHelpModal.value = true;
    return;
  }

  // Create pill for all other commands
  const pill = {
    id: `cmd-${Date.now()}`,
    type: 'command' as const,
    value: command.fullName,
    label: command.fullName
  };
  pills.value.push(pill);
  input.value = '';
  focusInput();
}

// Remove a pill
function removePill(pillId: string) {
  const index = pills.value.findIndex(p => p.id === pillId);
  if (index !== -1) {
    pills.value.splice(index, 1);
    focusInput();
  }
}

// Close command menu
function closeCommandMenu() {
  showCommandMenu.value = false;
  searchQuery.value = '';
  selectedCommandIndex.value = 0;
}

// Submit message or command
function handleSubmit() {
  const content = input.value.trim();
  const hasPills = pills.value.length > 0;

  if (!content && !hasPills) return;
  if (props.disabled) return;

  // Build command string from pills
  let commandString = '';

  if (hasPills) {
    commandString = pills.value.map(p => p.value).join(' ');
    if (content) {
      commandString += ' ' + content;
    }
  } else {
    commandString = content;
  }

  // Route to handlers
  if (pills.value.some(p => p.value === '/help')) {
    showHelpModal.value = true;
    clearAll();
    return;
  }

  // Handle /broadcast pill
  if (pills.value.some(p => p.value === '/broadcast')) {
    const message = content.trim();
    if (message) {
      // Convert pills to MessagePill format with icons
      const messagePills: MessagePill[] = pills.value.map(pill => ({
        id: pill.id,
        type: 'command' as const,
        value: pill.value,
        label: pill.label,
        icon: commands.find(c => c.fullName === pill.value)?.icon || '📌'
      }));
      emit('sendMessage', message, messagePills);
    }
    clearAll();
    return;
  }

  // Handle /tell pill
  if (pills.value.some(p => p.value === '/tell')) {
    const parts = content.trim().split(' ');
    if (parts.length < 2) {
      console.warn('[CommandInput] /tell requires username and message');
      clearAll();
      return;
    }
    const toUser = parts[0];
    const message = parts.slice(1).join(' ');
    if (message) {
      // Convert pills to MessagePill format with icons
      const messagePills: MessagePill[] = pills.value.map(pill => ({
        id: pill.id,
        type: 'command' as const,
        value: pill.value,
        label: pill.label,
        icon: commands.find(c => c.fullName === pill.value)?.icon || '📌'
      }));
      emit('sendPrivateMessage', toUser, message, messagePills);
    }
    clearAll();
    return;
  }

  // Check for /broadcast or /tell without pills (typed directly)
  if (!hasPills) {
    const parts = content.split(' ');
    const command = parts[0].toLowerCase();

    if (command === '/broadcast') {
      const message = parts.slice(1).join(' ');
      if (message) {
        emit('sendMessage', message);
      }
      clearAll();
      return;
    }

    if (command === '/tell') {
      if (parts.length < 3) {
        console.warn('[CommandInput] /tell requires username and message');
        clearAll();
        return;
      }
      const toUser = parts[1];
      const message = parts.slice(2).join(' ');
      emit('sendPrivateMessage', toUser, message);
      clearAll();
      return;
    }
  }

  // Handle AI commands - check pills array directly
  if (hasPills) {
    const hasAIAsk = pills.value.some(p => p.value === '/ai ask');
    const hasAIRead = pills.value.some(p => p.value === '/ai read');
    const constAISummary = pills.value.some(p => p.value === '/ai summary');

    if (hasAIAsk) {
      // Extract the query text from content
      const query = content.trim();

      if (query) {
        // Convert pills to MessagePill format with icons
        const messagePills: MessagePill[] = pills.value.map(pill => ({
          id: pill.id,
          type: 'command' as const,
          value: pill.value,
          label: pill.label,
          icon: commands.find(c => c.fullName === pill.value)?.icon || '📌'
        }));
        emit('sendAIMessage', query, messagePills);
      }
      clearAll();
      return;
    }

    if (hasAIRead) {
      const count = parseInt(content) || 10;
      emit('sendCommandWithParams', '/ai read', { count });
      clearAll();
      return;
    }

    if (constAISummary) {
      const count = parseInt(content) || 20;
      emit('sendCommandWithParams', '/ai summary', { count });
      clearAll();
      return;
    }
  }

  // Handle commands without pills (typed directly)
  const parts = commandString.split(' ');
  const firstCommand = parts[0].toLowerCase();

  // Check for two-word commands like "/ai ask", "/ai read", "/ai summary"
  const twoWordCommand = parts.length >= 2 ? `${firstCommand} ${parts[1].toLowerCase()}` : firstCommand;

  if (twoWordCommand === '/ai ask' || firstCommand === '/ai/ask') {
    // Extract query after the command
    const queryParts = firstCommand === '/ai/ask' ? parts.slice(1) : parts.slice(2);
    const query = queryParts.join(' ').trim();

    if (query) {
      // Create a pill for the /ai ask command
      const askPill: MessagePill = {
        id: `cmd-${Date.now()}`,
        type: 'command',
        value: '/ai ask',
        label: '/ai ask',
        icon: '🤖'
      };
      emit('sendAIMessage', query, [askPill]);
    }
    clearAll();
    return;
  }

  if (twoWordCommand === '/ai read' || twoWordCommand === '/ai summary' ||
      firstCommand === '/ai/read' || firstCommand === '/ai/summary') {
    const count = parseInt(parts[2]) || (twoWordCommand.includes('read') || firstCommand.includes('read') ? 10 : 20);
    const normalizedCommand = twoWordCommand.startsWith('/ai ') ? twoWordCommand.replace('/ai ', '/ai/') : firstCommand.replace('/', '/ai/');
    emit('sendCommandWithParams', normalizedCommand, { count });
    clearAll();
    return;
  }

  // Default: regular message with pills
  const messagePills: MessagePill[] = pills.value.map(pill => ({
    id: pill.id,
    type: 'command' as const,
    value: pill.value,
    label: pill.label,
    icon: commands.find(c => c.fullName === pill.value)?.icon || '📌'
  }));

  if (!commandString.startsWith('/')) {
    emit('sendMessage', commandString, messagePills.length > 0 ? messagePills : undefined);
  } else {
    emit('sendCommand', commandString, messagePills.length > 0 ? messagePills : undefined);
  }

  clearAll();
}

// Handle parameter modal submit
function handleParamSubmit() {
  if (!selectedCommand.value) return;

  // Create the pill now that user has confirmed
  const command = commands.find(c => c.fullName === selectedCommand.value);
  if (command) {
    const pill = {
      id: `cmd-${Date.now()}`,
      type: 'command' as const,
      value: command.fullName,
      label: command.fullName
    };
    pills.value.push(pill);
  }

  if (selectedCommand.value === '/ai ask' || selectedCommand.value.includes('ask')) {
    const query = paramValue.value.trim();
    if (query) {
      // Convert pills to MessagePill format with icons
      const messagePills: MessagePill[] = pills.value.map(pill => ({
        id: pill.id,
        type: 'command' as const,
        value: pill.value,
        label: pill.label,
        icon: commands.find(c => c.fullName === pill.value)?.icon || '📌'
      }));
      emit('sendAIMessage', query, messagePills);
    }
  } else {
    const count = parseInt(paramValue.value) || (
      selectedCommand.value === '/ai read' ? 10 : 20
    );
    emit('sendCommandWithParams', selectedCommand.value, { count });
  }

  closeParamModal();
  clearAll();
}

// Close parameter modal
function closeParamModal() {
  showParamModal.value = false;
  selectedCommand.value = '';
  paramValue.value = '';
  paramLabel.value = '';
  paramPlaceholder.value = '';
}

function clearAll() {
  input.value = '';
  pills.value = [];
  showCommandMenu.value = false;
}

function handleParamKeydown(event: KeyboardEvent) {
  if (event.key === 'Enter') {
    handleParamSubmit();
  } else if (event.key === 'Escape') {
    closeParamModal();
  }
}
</script>

<template>
  <div class="command-input">
    <!-- Input Field with Pills -->
    <div class="input-wrapper" @click="focusInput">
      <!-- Pills/Badges Container -->
      <div v-if="pills.length > 0" class="pills-container">
        <div
          v-for="pill in pills"
          :key="pill.id"
          class="pill"
          @click.stop="removePill(pill.id)"
        >
          <span class="pill-icon">{{ commands.find(c => c.fullName === pill.value)?.icon || '📌' }}</span>
          <span class="pill-text">{{ pill.label }}</span>
          <span class="pill-remove">
            <X :size="12" />
          </span>
        </div>
      </div>

      <!-- Actual Input -->
      <textarea
        ref="inputElement"
        v-model="input"
        :placeholder="dynamicPlaceholder"
        :disabled="disabled"
        @input="handleInput"
        @keydown="handleKeydown"
        class="message-input"
        rows="1"
      ></textarea>
    </div>

    <!-- Send Button -->
    <button
      @click="handleSubmit"
      :disabled="disabled || (!input.trim() && pills.length === 0)"
      class="send-btn"
      :title="input.trim() || pills.length > 0 ? 'Send message (Cmd+Enter)' : ''"
    >
      ➤
    </button>

    <!-- Command Menu Popover -->
    <div v-if="shouldShowMenu" class="command-menu">
      <div class="menu-header">
        <Info :size="14" />
        <span>Commands</span>
      </div>
      <div class="menu-items">
        <div
          v-for="(cmd, index) in filteredCommands"
          :key="cmd.name"
          class="menu-item"
          :class="{ selected: index === selectedCommandIndex }"
          @click="selectCommand(cmd)"
        >
          <span class="menu-icon">{{ cmd.icon }}</span>
          <div class="menu-content">
            <span class="menu-name">{{ cmd.fullName }}</span>
            <span class="menu-description">{{ cmd.description }}</span>
          </div>
        </div>
      </div>
      <div class="menu-footer">
        <span>↑↓ Navigate</span>
        <span>Enter to select</span>
        <span>Esc to close</span>
      </div>
    </div>

    <!-- Parameter Modal -->
    <div v-if="showParamModal" class="param-modal-overlay" @click="closeParamModal">
      <div class="param-modal" @click.stop>
        <h3>
          <span class="modal-icon">{{ commands.find(c => c.fullName === selectedCommand)?.icon || '📝' }}</span>
          {{ selectedCommand === '/ai ask' ? 'Ask AI' : selectedCommand === '/ai read' ? 'Read Messages' : 'Summarize Conversation' }}
        </h3>
        <label>{{ paramLabel }}</label>
        <input
          v-model="paramValue"
          type="text"
          :placeholder="paramPlaceholder"
          @keydown="handleParamKeydown"
          class="param-input"
          ref="paramInputRef"
        />
        <div class="param-actions">
          <button @click="handleParamSubmit" :disabled="!paramValue.trim()" class="btn btn-primary">
            {{ selectedCommand === '/ai/ask' ? 'Send' : 'Execute' }}
          </button>
          <button @click="closeParamModal" class="btn btn-secondary">
            Cancel
          </button>
        </div>
      </div>
    </div>

    <!-- Help Modal -->
    <div v-if="showHelpModal" class="help-modal-overlay" @click="showHelpModal = false">
      <div class="help-modal" @click.stop>
        <h3>Available Commands</h3>
        <div class="command-list">
          <div v-for="cmd in commands" :key="cmd.name" class="command-item">
            <span class="command-icon">{{ cmd.icon }}</span>
            <code>{{ cmd.fullName }}</code>
            <p>{{ cmd.description }}</p>
          </div>
        </div>
        <div class="help-note">
          <p>💡 Type <code>/</code> to see commands. Use arrow keys to navigate, Enter to select.</p>
          <p style="margin-top: 8px; font-size: 11px; opacity: 0.8;">💡 Press <code>Cmd+Enter</code> (Mac) or <code>Ctrl+Enter</code> (Windows) to send messages</p>
        </div>
        <button @click="showHelpModal = false" class="btn btn-primary">Close</button>
      </div>
    </div>
  </div>
</template>

<style scoped>
/* ============================================
   PROFESSIONAL COMMAND INPUT - LIGHT THEME
   Desktop-app inspired design with pills
   ============================================ */

.command-input {
  display: flex;
  align-items: center;
  gap: 12px;
  padding: 12px 16px;
  position: relative;
  max-width: 100%;
}

/* ============================================
   INPUT WRAPPER
   ============================================ */
.input-wrapper {
  flex: 1;
  display: flex;
  align-items: center;
  flex-wrap: wrap;
  gap: 6px;
  background: rgba(255, 255, 255, 0.9);
  border: 1px solid rgba(203, 213, 225, 0.6);
  border-radius: 12px;
  padding: 8px 12px;
  transition: all 0.2s cubic-bezier(0.4, 0, 0.2, 1);
  backdrop-filter: blur(4px);
  cursor: text;
}

.input-wrapper:focus-within {
  border-color: #6366f1;
  box-shadow: 0 0 0 3px rgba(99, 102, 241, 0.12);
  background: rgba(255, 255, 255, 0.95);
}

.message-input {
  flex: 1;
  min-width: 120px;
  max-height: 135px; /* 6 lines max: 6 × 15px × 1.5 line-height */
  min-height: 24px; /* Single line: same as previous input-text */
  max-width: 100%;
  border: none;
  background: transparent;
  font-size: 15px;
  outline: none;
  color: #334155;
  font-weight: 400;
  letter-spacing: -0.01em;
  font-family: inherit;
  line-height: 1.5;
  padding: 0;
  resize: none;
  overflow-y: auto; /* Vertical scroll only when exceeding 6 lines */
  overflow-x: hidden; /* No horizontal scroll */
  white-space: pre-wrap; /* Enable word-wrap */
  word-wrap: break-word; /* Break long words */
}

.message-input::placeholder {
  color: #94a3b8;
}

.message-input:disabled {
  cursor: not-allowed;
  opacity: 0.6;
}

/* Auto-resize animation */
.message-input {
  transition: min-height 0.1s ease;
}

/* ============================================
   PILLS/BADGES
   ============================================ */
.pills-container {
  display: flex;
  flex-wrap: wrap;
  gap: 6px;
  align-items: center;
}

.pill {
  display: inline-flex;
  align-items: center;
  gap: 6px;
  padding: 4px 8px 4px 10px;
  background: linear-gradient(135deg, #6366f1 0%, #4f46e5 100%);
  border-radius: 16px;
  color: white;
  font-size: 13px;
  font-weight: 500;
  cursor: pointer;
  transition: all 0.2s ease;
  user-select: none;
  box-shadow: 0 2px 6px rgba(99, 102, 241, 0.2);
}

.pill:hover {
  background: linear-gradient(135deg, #4f46e5 0%, #4338ca 100%);
  box-shadow: 0 2px 8px rgba(99, 102, 241, 0.3);
}

.pill:active {
  transform: scale(0.98);
}

.pill-icon {
  font-size: 12px;
  opacity: 0.9;
}

.pill-text {
  font-family: 'SF Mono', 'Monaco', 'Menlo', 'Ubuntu Mono', 'Consolas', monospace;
  font-size: 12px;
}

.pill-remove {
  display: flex;
  align-items: center;
  justify-content: center;
  width: 16px;
  height: 16px;
  border-radius: 50%;
  background: rgba(255, 255, 255, 0.2);
  transition: all 0.2s ease;
  flex-shrink: 0;
}

.pill-remove:hover {
  background: rgba(255, 255, 255, 0.3);
}

/* ============================================
   SEND BUTTON
   ============================================ */
.send-btn {
  padding: 10px 14px;
  border: none;
  background: linear-gradient(135deg, #6366f1 0%, #4f46e5 100%);
  color: #fafafa;
  border-radius: 12px;
  cursor: pointer;
  font-size: 16px;
  transition: all 0.2s cubic-bezier(0.4, 0, 0.2, 1);
  width: 44px;
  height: 44px;
  display: flex;
  align-items: center;
  justify-content: center;
  box-shadow: 0 2px 8px rgba(99, 102, 241, 0.3);
  flex-shrink: 0;
}

.send-btn:hover:not(:disabled) {
  background: linear-gradient(135deg, #4f46e5 0%, #4338ca 100%);
  box-shadow: 0 4px 12px rgba(99, 102, 241, 0.4);
  transform: translateY(-1px);
}

.send-btn:active:not(:disabled) {
  transform: translateY(0);
}

.send-btn:disabled {
  background: rgba(203, 213, 225, 0.5);
  color: #94a3b8;
  cursor: not-allowed;
  transform: none;
  box-shadow: none;
}

/* ============================================
   COMMAND MENU POPOVER
   ============================================ */
.command-menu {
  position: absolute;
  bottom: calc(100% + 8px);
  left: 0;
  width: 360px;
  min-width: 320px;
  max-width: 420px;
  background: rgba(255, 255, 255, 0.98);
  border: 1px solid rgba(203, 213, 225, 0.7);
  border-radius: 12px;
  box-shadow: 0 8px 32px rgba(0, 0, 0, 0.15);
  max-height: 320px;
  overflow: hidden;
  z-index: 100;
  backdrop-filter: blur(12px);
  display: flex;
  flex-direction: column;
  animation: slideUp 0.2s ease-out;
}

@keyframes slideUp {
  from {
    opacity: 0;
    transform: translateY(8px);
  }
  to {
    opacity: 1;
    transform: translateY(0);
  }
}

.menu-header {
  display: flex;
  align-items: center;
  gap: 8px;
  padding: 10px 14px;
  background: rgba(241, 245, 249, 0.6);
  border-bottom: 1px solid rgba(203, 213, 225, 0.5);
  font-size: 12px;
  font-weight: 600;
  color: #64748b;
  text-transform: uppercase;
  letter-spacing: 0.05em;
}

.menu-header :deep(svg) {
  color: #6366f1;
}

.menu-items {
  overflow-y: auto;
  max-height: 240px;
  padding: 4px;
}

.menu-item {
  display: flex;
  align-items: center;
  gap: 12px;
  padding: 10px 12px;
  border-radius: 8px;
  cursor: pointer;
  transition: all 0.15s ease;
  border: 1px solid transparent;
}

.menu-item:hover {
  background: rgba(241, 245, 249, 0.8);
}

.menu-item.selected {
  background: rgba(99, 102, 241, 0.1);
  border-color: rgba(99, 102, 241, 0.2);
}

.menu-icon {
  font-size: 16px;
  width: 28px;
  height: 28px;
  display: flex;
  align-items: center;
  justify-content: center;
  background: rgba(99, 102, 241, 0.1);
  border-radius: 6px;
  flex-shrink: 0;
}

.menu-content {
  flex: 1;
  min-width: 0;
  display: flex;
  flex-direction: column;
  gap: 2px;
}

.menu-name {
  font-family: 'SF Mono', 'Monaco', 'Menlo', 'Ubuntu Mono', 'Consolas', monospace;
  font-weight: 600;
  color: #334155;
  font-size: 13px;
}

.menu-description {
  font-size: 12px;
  color: #64748b;
  line-height: 1.4;
}

.menu-footer {
  display: flex;
  align-items: center;
  justify-content: center;
  gap: 12px;
  padding: 8px 14px;
  background: rgba(241, 245, 249, 0.6);
  border-top: 1px solid rgba(203, 213, 225, 0.5);
  font-size: 11px;
  color: #94a3b8;
}

.menu-footer span {
  display: flex;
  align-items: center;
  gap: 4px;
}

.menu-footer kbd {
  background: rgba(255, 255, 255, 0.9);
  border: 1px solid rgba(203, 213, 225, 0.6);
  border-radius: 4px;
  padding: 2px 6px;
  font-family: 'SF Mono', 'Monaco', 'Menlo', monospace;
  font-size: 10px;
  font-weight: 500;
  box-shadow: 0 1px 2px rgba(0, 0, 0, 0.05);
}

/* ============================================
   PARAMETER MODAL
   ============================================ */
.param-modal-overlay {
  position: fixed;
  top: 0;
  left: 0;
  right: 0;
  bottom: 0;
  background: rgba(0, 0, 0, 0.4);
  backdrop-filter: blur(4px);
  display: flex;
  align-items: center;
  justify-content: center;
  z-index: 1000;
}

.param-modal {
  background: #ffffff;
  padding: 24px;
  border-radius: 16px;
  min-width: 360px;
  max-width: 420px;
  box-shadow: 0 20px 60px rgba(0, 0, 0, 0.15);
  border: 1px solid rgba(203, 213, 225, 0.7);
  animation: modalIn 0.2s ease-out;
}

@keyframes modalIn {
  from {
    opacity: 0;
    transform: scale(0.95);
  }
  to {
    opacity: 1;
    transform: scale(1);
  }
}

.param-modal h3 {
  margin: 0 0 16px 0;
  color: #1e293b;
  font-size: 18px;
  font-weight: 600;
  letter-spacing: -0.02em;
  display: flex;
  align-items: center;
  gap: 10px;
}

.modal-icon {
  font-size: 20px;
}

.param-modal label {
  display: block;
  margin-bottom: 8px;
  font-size: 13px;
  font-weight: 600;
  color: #475569;
  text-transform: uppercase;
  letter-spacing: 0.05em;
}

.param-input {
  width: 100%;
  padding: 12px 16px;
  border: 1px solid rgba(203, 213, 225, 0.7);
  border-radius: 8px;
  font-size: 15px;
  margin-bottom: 16px;
  outline: none;
  transition: all 0.2s;
  background: #f8fafc;
  color: #334155;
}

.param-input:focus {
  border-color: #6366f1;
  box-shadow: 0 0 0 3px rgba(99, 102, 241, 0.12);
  background: #ffffff;
}

.param-input::placeholder {
  color: #94a3b8;
}

.param-actions {
  display: flex;
  gap: 8px;
  justify-content: flex-end;
}

/* ============================================
   HELP MODAL
   ============================================ */
.help-modal-overlay {
  position: fixed;
  top: 0;
  left: 0;
  right: 0;
  bottom: 0;
  background: rgba(0, 0, 0, 0.4);
  backdrop-filter: blur(4px);
  display: flex;
  align-items: center;
  justify-content: center;
  z-index: 1000;
}

.help-modal {
  background: #ffffff;
  padding: 24px;
  border-radius: 16px;
  min-width: 440px;
  max-width: 520px;
  max-height: 85vh;
  overflow-y: auto;
  box-shadow: 0 20px 60px rgba(0, 0, 0, 0.15);
  border: 1px solid rgba(203, 213, 225, 0.7);
  animation: modalIn 0.2s ease-out;
}

.help-modal h3 {
  margin: 0 0 16px 0;
  color: #1e293b;
  font-size: 20px;
  font-weight: 600;
  letter-spacing: -0.02em;
}

.command-list {
  margin-bottom: 16px;
}

.command-item {
  padding: 12px;
  border-bottom: 1px solid rgba(226, 232, 240, 0.6);
  display: flex;
  gap: 12px;
  align-items: flex-start;
}

.command-item:last-child {
  border-bottom: none;
}

.command-icon {
  font-size: 18px;
  flex-shrink: 0;
  width: 24px;
  height: 24px;
  display: flex;
  align-items: center;
  justify-content: center;
}

.command-item code {
  font-family: 'SF Mono', 'Monaco', 'Menlo', 'Ubuntu Mono', 'Consolas', monospace;
  font-weight: 600;
  color: #6366f1;
  font-size: 13px;
  background: rgba(99, 102, 241, 0.1);
  padding: 4px 8px;
  border-radius: 6px;
}

.command-item p {
  margin: 0;
  font-size: 14px;
  color: #64748b;
  line-height: 1.5;
}

.help-note {
  background: rgba(99, 102, 241, 0.08);
  border-left: 3px solid #6366f1;
  padding: 12px 16px;
  margin-bottom: 16px;
  border-radius: 8px;
}

.help-note p {
  margin: 0;
  font-size: 13px;
  color: #475569;
  line-height: 1.6;
}

.help-note code {
  background: rgba(99, 102, 241, 0.15);
  padding: 2px 6px;
  border-radius: 4px;
  font-weight: 600;
  color: #6366f1;
}

/* ============================================
   BUTTONS
   ============================================ */
.btn {
  padding: 10px 16px;
  border: none;
  border-radius: 8px;
  font-size: 13px;
  font-weight: 600;
  cursor: pointer;
  transition: all 0.2s cubic-bezier(0.4, 0, 0.2, 1);
  letter-spacing: -0.01em;
}

.btn-primary {
  background: linear-gradient(135deg, #6366f1 0%, #4f46e5 100%);
  color: #fafafa;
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
  transform: none;
}

.btn-secondary {
  background: rgba(226, 232, 240, 0.7);
  color: #475569;
  border: 1px solid rgba(203, 213, 225, 0.6);
}

.btn-secondary:hover {
  background: rgba(203, 213, 225, 0.8);
  border-color: rgba(148, 163, 184, 0.5);
}
</style>
