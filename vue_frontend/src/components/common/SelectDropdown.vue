<script setup lang="ts">
import { ref, computed, onMounted, onUnmounted } from 'vue';

interface SelectOption {
  value: string;
  label: string;
}

interface Props {
  modelValue: string;
  options: SelectOption[];
  placeholder?: string;
  disabled?: boolean;
  direction?: 'down' | 'up';
}

const props = withDefaults(defineProps<Props>(), {
  placeholder: 'Select...',
  disabled: false,
  direction: 'down'
});

const emit = defineEmits<{
  'update:modelValue': [value: string];
}>();

const isOpen = ref(false);
const dropdownRef = ref<HTMLElement | null>(null);

const selectedOption = computed(() => {
  return props.options.find(opt => opt.value === props.modelValue);
});

function toggle() {
  if (props.disabled) return;
  isOpen.value = !isOpen.value;
}

function selectOption(value: string) {
  emit('update:modelValue', value);
  isOpen.value = false;
}

function handleClickOutside(event: MouseEvent) {
  const target = event.target as Node;
  if (dropdownRef.value && !dropdownRef.value.contains(target)) {
    isOpen.value = false;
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
  <div class="select-dropdown" ref="dropdownRef" :class="{ disabled, open: isOpen, [`direction-${direction}`]: direction }">
    <div class="select-trigger" @click="toggle">
      <span class="select-value" :class="{ placeholder: !selectedOption }">
        {{ selectedOption ? selectedOption.label : placeholder }}
      </span>
      <span class="select-arrow">{{ isOpen ? (direction === 'up' ? '▼' : '▲') : (direction === 'up' ? '▲' : '▼') }}</span>
    </div>

    <Transition name="dropdown-menu">
      <div v-if="isOpen" class="select-menu" :class="`direction-${direction}`">
        <div
          v-for="option in options"
          :key="option.value"
          class="select-option"
          :class="{ selected: option.value === modelValue }"
          @click.stop="selectOption(option.value)"
        >
          <span class="option-label">{{ option.label }}</span>
          <span v-if="option.value === modelValue" class="option-check">✓</span>
        </div>
      </div>
    </Transition>
  </div>
</template>

<style scoped>
.select-dropdown {
  position: relative;
  width: 100%;
}

.select-trigger {
  display: flex;
  align-items: center;
  justify-content: space-between;
  padding: 8px 12px;
  background: #fff;
  border: 1px solid #d1d5db;
  border-radius: 6px;
  cursor: pointer;
  transition: all 0.2s;
  min-height: 38px;
}

.select-trigger:hover {
  border-color: #9ca3af;
}

.select-dropdown.open .select-trigger {
  border-color: #6366f1;
  box-shadow: 0 0 0 3px rgba(99, 102, 241, 0.1);
}

.select-dropdown.disabled .select-trigger {
  background: #f9fafb;
  cursor: not-allowed;
  opacity: 0.6;
}

.select-value {
  font-size: 0.9rem;
  color: #1f2937;
}

.select-value.placeholder {
  color: #9ca3af;
}

.select-arrow {
  font-size: 0.7rem;
  color: #6b7280;
  margin-left: 8px;
}

.select-menu {
  position: absolute;
  top: calc(100% + 4px);
  left: 0;
  right: 0;
  background: #fff;
  border: 1px solid #e5e7eb;
  border-radius: 6px;
  box-shadow: 0 4px 12px rgba(0, 0, 0, 0.15);
  max-height: 250px;
  overflow-y: auto;
  z-index: 100;
}

.select-menu.direction-up {
  top: auto;
  bottom: calc(100% + 4px);
}

.select-option {
  display: flex;
  align-items: center;
  justify-content: space-between;
  padding: 10px 12px;
  cursor: pointer;
  transition: background 0.15s;
}

.select-option:hover {
  background: #f3f4f6;
}

.select-option.selected {
  background: #eef2ff;
  color: #4f46e5;
}

.option-label {
  font-size: 0.7rem;
}

.option-check {
  color: #4f46e5;
  font-weight: bold;
}

/* Dropdown Menu Transition */
.dropdown-menu-enter-active,
.dropdown-menu-leave-active {
  transition: all 0.2s ease;
}

.dropdown-menu-enter-from,
.dropdown-menu-leave-to {
  opacity: 0;
  transform: translateY(-8px);
}

.select-dropdown.direction-up .dropdown-menu-enter-from,
.select-dropdown.direction-up .dropdown-menu-leave-to {
  opacity: 0;
  transform: translateY(8px);
}
</style>
