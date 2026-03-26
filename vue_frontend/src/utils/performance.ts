/**
 * Performance optimization utilities for Vue.js Chat Application
 * Provides throttling, debouncing, and RAF batching for high-frequency updates
 */

/**
 * Throttle function to limit execution rate
 * @param fn Function to throttle
 * @param delay Minimum time between executions (ms)
 * @returns Throttled function
 */
export function throttle<T extends (...args: any[]) => any>(
  fn: T,
  delay: number
): (...args: Parameters<T>) => void {
  let lastCall = 0;
  let timeoutId: ReturnType<typeof setTimeout> | null = null;

  return function(this: any, ...args: Parameters<T>) {
    const now = Date.now();
    const remaining = delay - (now - lastCall);

    if (remaining <= 0) {
      if (timeoutId) {
        clearTimeout(timeoutId);
        timeoutId = null;
      }
      lastCall = now;
      fn.apply(this, args);
    } else if (!timeoutId) {
      timeoutId = setTimeout(() => {
        lastCall = Date.now();
        timeoutId = null;
        fn.apply(this, args);
      }, remaining);
    }
  };
}

/**
 * Debounce function to delay execution until after delay ms have elapsed
 * @param fn Function to debounce
 * @param delay Time to wait before executing (ms)
 * @returns Debounced function
 */
export function debounce<T extends (...args: any[]) => any>(
  fn: T,
  delay: number
): (...args: Parameters<T>) => void {
  let timeoutId: ReturnType<typeof setTimeout> | null = null;

  return function(this: any, ...args: Parameters<T>) {
    if (timeoutId) {
      clearTimeout(timeoutId);
    }
    timeoutId = setTimeout(() => {
      fn.apply(this, args);
    }, delay);
  };
}

/**
 * RequestAnimationFrame batcher for high-frequency updates
 * Batches multiple calls into a single RAF cycle
 */
export class RAFBatcher {
  private scheduled = false;
  private callbacks: Set<() => void> = new Set();

  schedule(callback: () => void): void {
    this.callbacks.add(callback);

    if (!this.scheduled) {
      this.scheduled = true;
      requestAnimationFrame(() => {
        this.scheduled = false;
        // Execute all callbacks and clear
        for (const cb of this.callbacks) {
          cb();
        }
        this.callbacks.clear();
      });
    }
  }
}

// Singleton instance for app-wide use
export const rafBatcher = new RAFBatcher();
