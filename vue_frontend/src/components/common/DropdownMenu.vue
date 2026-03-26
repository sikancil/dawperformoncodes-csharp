<script setup lang="ts">
import { ref, onMounted, onUnmounted } from 'vue';

interface MenuItem {
  id: string;
  label: string;
  icon?: string;
  type?: 'normal' | 'danger' | 'divider';
  action?: () => void;  // Optional to support divider items
}

interface Props {
  items: MenuItem[];
  position?: 'left' | 'right';
}

const props = withDefaults(defineProps<Props>(), {
  position: 'right'
});

const emit = defineEmits<{
  close: [];
}>();

const isOpen = ref(false);
const menuRef = ref<HTMLElement | null>(null);
const triggerRef = ref<HTMLElement | null>(null);

function toggle() {
  isOpen.value = !isOpen.value;
}

function close() {
  isOpen.value = false;
  emit('close');
}

function handleClick(item: MenuItem) {
  if (item.type === 'divider') return;
  item.action?.();
  close();
}

function handleItemClick(item: MenuItem, event: Event) {
  event.stopPropagation();
  handleClick(item);
}

// Close menu when clicking outside
function handleClickOutside(event: MouseEvent) {
  const target = event.target as Node;
  if (menuRef.value && !menuRef.value.contains(target) && triggerRef.value && !triggerRef.value.contains(target)) {
    close();
  }
}

onMounted(() => {
  document.addEventListener('click', handleClickOutside);
});

onUnmounted(() => {
  document.removeEventListener('click', handleClickOutside);
});
</script>

<template>
  <div class="dropdown" ref="menuRef">
    <button
      ref="triggerRef"
      class="dropdown-trigger"
      @click.stop="toggle"
      :class="{ active: isOpen }"
    >
      <slot>
        <span class="dots-icon">⋮</span>
      </slot>
    </button>

    <Transition name="dropdown">
      <div v-if="isOpen" class="dropdown-menu" :class="`position-${position}`">
        <div
          v-for="(item, index) in items"
          :key="item.id || index"
          class="dropdown-item"
          :class="{
            'danger': item.type === 'danger',
            'divider': item.type === 'divider'
          }"
          @click="handleItemClick(item, $event)"
        >
          <template v-if="item.type === 'divider'">
            <div class="divider"></div>
          </template>
          <template v-else>
            <span v-if="item.icon" class="item-icon">{{ item.icon }}</span>
            <span class="item-label">{{ item.label }}</span>
          </template>
        </div>
      </div>
    </Transition>
  </div>
</template>

<style scoped>
.dropdown {
  position: relative;
  display: inline-block;
}

.dropdown-trigger {
  background: transparent;
  border: none;
  cursor: pointer;
  padding: 4px 8px;
  border-radius: 4px;
  transition: background 0.2s;
  display: flex;
  align-items: center;
  justify-content: center;
}

.dropdown-trigger:hover {
  background: rgba(0, 0, 0, 0.05);
}

.dropdown-trigger.active {
  background: rgba(0, 0, 0, 0.1);
}

.dots-icon {
  font-size: 20px;
  font-weight: bold;
  color: #6b7280;
  line-height: 1;
}

.dropdown-menu {
  position: absolute;
  top: calc(100% + 4px);
  min-width: 180px;
  background: #fff;
  border-radius: 8px;
  box-shadow: 0 4px 12px rgba(0, 0, 0, 0.15);
  border: 1px solid #e5e7eb;
  z-index: 100;
  overflow: hidden;
}

.dropdown-menu.position-left {
  left: 0;
}

.dropdown-menu.position-right {
  right: 0;
}

.dropdown-item {
  padding: 10px 16px;
  cursor: pointer;
  display: flex;
  align-items: center;
  gap: 10px;
  transition: background 0.15s;
  color: #374151;
  font-size: 0.9rem;
}

.dropdown-item:hover:not(.divider) {
  background: #f3f4f6;
}

.dropdown-item.divider {
  padding: 0;
  cursor: default;
}

.dropdown-item.divider:hover {
  background: transparent;
}

.divider {
  height: 1px;
  background: #e5e7eb;
  margin: 4px 0;
}

.dropdown-item.danger {
  color: #dc3545;
}

.dropdown-item.danger:hover {
  background: #fef2f2;
}

.item-icon {
  font-size: 1rem;
  width: 20px;
  text-align: center;
}

.item-label {
  flex: 1;
}

/* Dropdown Transition */
.dropdown-enter-active,
.dropdown-leave-active {
  transition: all 0.2s ease;
}

.dropdown-enter-from,
.dropdown-leave-to {
  opacity: 0;
  transform: translateY(-8px);
}
</style>
