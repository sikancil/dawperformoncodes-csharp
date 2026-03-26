<script setup lang="ts">
import { computed } from 'vue';

interface Props {
  show: boolean;
  title?: string;
  message?: string;
  confirmText?: string;
  cancelText?: string;
  type?: 'danger' | 'warning' | 'info';
}

const props = withDefaults(defineProps<Props>(), {
  title: 'Confirm Action',
  message: 'Are you sure you want to proceed?',
  confirmText: 'Confirm',
  cancelText: 'Cancel',
  type: 'danger'
});

const emit = defineEmits<{
  confirm: [];
  cancel: [];
}>();

const isOpen = computed({
  get: () => props.show,
  set: (value) => {
    if (!value) emit('cancel');
  }
});

function handleConfirm() {
  emit('confirm');
}

function handleCancel() {
  emit('cancel');
}

function getTypeColor() {
  switch (props.type) {
    case 'danger':
      return { icon: '⚠️', iconColor: '#dc3545', buttonBg: '#dc3545', buttonHover: '#b02a37' };
    case 'warning':
      return { icon: '⚠️', iconColor: '#fd7e14', buttonBg: '#fd7e14', buttonHover: '#e0660b' };
    case 'info':
      return { icon: 'ℹ️', iconColor: '#0d6efd', buttonBg: '#0d6efd', buttonHover: '#0a58ca' };
    default:
      return { icon: '⚠️', iconColor: '#dc3545', buttonBg: '#dc3545', buttonHover: '#b02a37' };
  }
}

const typeStyles = computed(() => getTypeColor());
</script>

<template>
  <Teleport to="body">
    <Transition name="modal">
      <div v-if="isOpen" class="modal-backdrop" @click.self="handleCancel">
        <div class="modal-content" @click.stop>
          <!-- Header -->
          <div class="modal-header">
            <div class="modal-title">
              <span class="status-icon" :style="{ color: typeStyles.iconColor }">
                {{ typeStyles.icon }}
              </span>
              <h2>{{ title }}</h2>
            </div>
          </div>

          <!-- Body -->
          <div class="modal-body">
            <p class="message">{{ message }}</p>
          </div>

          <!-- Footer -->
          <div class="modal-footer">
            <button class="btn btn-secondary" @click="handleCancel">{{ cancelText }}</button>
            <button
              class="btn"
              :class="`btn-${type}`"
              :style="{ backgroundColor: typeStyles.buttonBg }"
              @click="handleConfirm"
            >
              {{ confirmText }}
            </button>
          </div>
        </div>
      </div>
    </Transition>
  </Teleport>
</template>

<style scoped>
.modal-backdrop {
  position: fixed;
  top: 0;
  left: 0;
  right: 0;
  bottom: 0;
  background: rgba(0, 0, 0, 0.5);
  display: flex;
  align-items: center;
  justify-content: center;
  z-index: 2000;
  padding: 1rem;
}

.modal-content {
  background: #fff;
  border-radius: 12px;
  max-width: 500px;
  width: 100%;
  display: flex;
  flex-direction: column;
  box-shadow: 0 20px 25px -5px rgba(0, 0, 0, 0.1), 0 10px 10px -5px rgba(0, 0, 0, 0.04);
}

.modal-header {
  display: flex;
  justify-content: space-between;
  align-items: center;
  padding: 1.25rem 1.5rem;
  border-bottom: 1px solid #e5e7eb;
}

.modal-title {
  display: flex;
  align-items: center;
  gap: 0.75rem;
}

.modal-title h2 {
  margin: 0;
  font-size: 1.25rem;
  font-weight: 600;
  color: #1f2937;
}

.status-icon {
  font-size: 1.5rem;
}

.modal-body {
  padding: 1.5rem;
}

.message {
  margin: 0;
  color: #4b5563;
  font-size: 1rem;
  line-height: 1.5;
}

.modal-footer {
  padding: 1rem 1.5rem;
  border-top: 1px solid #e5e7eb;
  display: flex;
  justify-content: flex-end;
  gap: 0.75rem;
}

.btn {
  padding: 0.625rem 1.25rem;
  border-radius: 6px;
  font-size: 0.9rem;
  font-weight: 500;
  cursor: pointer;
  transition: all 0.2s;
  border: none;
  color: #fff;
}

.btn-secondary {
  background: #f3f4f6;
  color: #374151;
}

.btn-secondary:hover {
  background: #e5e7eb;
}

.btn-danger:hover {
  filter: brightness(0.9);
}

.btn-warning:hover {
  filter: brightness(0.9);
}

.btn-info:hover {
  filter: brightness(0.9);
}

/* Modal Transitions */
.modal-enter-active,
.modal-leave-active {
  transition: opacity 0.3s ease;
}

.modal-enter-active .modal-content,
.modal-leave-active .modal-content {
  transition: transform 0.3s ease, opacity 0.3s ease;
}

.modal-enter-from,
.modal-leave-to {
  opacity: 0;
}

.modal-enter-from .modal-content,
.modal-leave-to .modal-content {
  transform: scale(0.95);
  opacity: 0;
}
</style>
