import { ref } from 'vue';
import { defineStore } from 'pinia';

export interface Toast {
  id: string;
  type: 'success' | 'error' | 'warning' | 'info';
  title?: string;
  message: string;
  duration?: number;
  persistent?: boolean;
}

const toasts = ref<Toast[]>([]);

export const useToastStore = defineStore('toast', () => {
  function addToast(toast: Omit<Toast, 'id'>): string {
    const id = crypto.randomUUID();
    const newToast: Toast = {
      id,
      duration: toast.persistent ? undefined : (toast.duration || 4000),
      ...toast
    };

    toasts.value.push(newToast);

    // Auto-dismiss after duration (if not persistent)
    if (!newToast.persistent && newToast.duration) {
      setTimeout(() => {
        removeToast(id);
      }, newToast.duration);
    }

    return id;
  }

  function removeToast(id: string): void {
    const index = toasts.value.findIndex(t => t.id === id);
    if (index > -1) {
      toasts.value.splice(index, 1);
    }
  }

  function success(message: string, title?: string): string {
    return addToast({ type: 'success', message, title });
  }

  function error(message: string, title?: string): string {
    return addToast({ type: 'error', message, title, duration: 6000 });
  }

  function warning(message: string, title?: string): string {
    return addToast({ type: 'warning', message, title, duration: 5000 });
  }

  function info(message: string, title?: string): string {
    return addToast({ type: 'info', message, title });
  }

  function clear(): void {
    toasts.value = [];
  }

  return {
    toasts,
    addToast,
    removeToast,
    success,
    error,
    warning,
    info,
    clear
  };
});
