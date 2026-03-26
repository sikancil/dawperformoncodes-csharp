<script setup lang="ts">
import { onMounted, onUnmounted, ref, computed } from 'vue';
import { useApiStore } from '../../stores/api';
import { useChatStore } from '../../stores/chat';
import MCPStatusModal from './MCPStatusModal.vue';

const apiStore = useApiStore();
const chatStore = useChatStore();

const refreshing = ref(false);
const healthChecksRemaining = ref(6); // Check 6 times, then stop
const showMCPModal = ref(false);
let healthInterval: ReturnType<typeof setInterval> | null = null;

async function refreshHealth() {
  refreshing.value = true;
  await apiStore.checkHealth();
  refreshing.value = false;
}

function startHealthChecks() {
  healthChecksRemaining.value = 6; // Reset counter
  apiStore.checkHealth(); // Initial check

  healthInterval = setInterval(async () => {
    if (healthChecksRemaining.value > 0) {
      healthChecksRemaining.value--;
      await refreshHealth();

      // Stop after 6 checks (3 minutes total: 30s × 6)
      if (healthChecksRemaining.value <= 0) {
        stopHealthChecks();
      }
    }
  }, 30000); // Every 30 seconds
}

function stopHealthChecks() {
  if (healthInterval) {
    clearInterval(healthInterval);
    healthInterval = null;
  }
}

onMounted(() => {
  startHealthChecks();
});

// Cleanup on unmount
onUnmounted(() => {
  stopHealthChecks();
});

// MCP status computed properties
const mcpStatus = computed(() => chatStore.mcpHealthStatus);
const mcpStatusText = computed(() => {
  if (!mcpStatus.value) return 'Unknown';
  switch (mcpStatus.value.status) {
    case 'connected': return 'Connected';
    case 'connecting': return 'Connecting...';
    case 'disconnected': return 'Disconnected';
    case 'failed': return 'Failed';
    default: return 'Unknown';
  }
});

const mcpStatusClass = computed(() => {
  if (!mcpStatus.value) return 'unhealthy';
  return mcpStatus.value.isHealthy ? 'healthy' : 'unhealthy';
});
</script>

<template>
  <div class="api-status">
    <div class="status-header">
      <h4>System Status</h4>
    </div>

    <div class="status-items">
      <!-- REST API Status -->
      <div class="status-item">
        <div class="status-label">REST API</div>
        <div
          class="status-indicator"
          :class="{
            healthy: apiStore.apiHealth?.status === 'healthy',
            unhealthy: apiStore.apiHealth?.status !== 'healthy'
          }"
        >
          <span class="status-dot"></span>
          <span class="status-text">
            {{ apiStore.apiHealth?.status || 'Unknown' }}
          </span>
        </div>
      </div>

      <!-- Database Status -->
      <div class="status-item">
        <div class="status-label">Database</div>
        <div
          class="status-indicator"
          :class="{
            healthy: apiStore.apiHealth?.database === 'connected',
            unhealthy: apiStore.apiHealth?.database !== 'connected'
          }"
        >
          <span class="status-dot"></span>
          <span class="status-text">
            {{ apiStore.apiHealth?.database || 'Unknown' }}
          </span>
        </div>
      </div>

      <!-- WebSocket Status -->
      <div class="status-item">
        <div class="status-label">WebSocket</div>
        <div
          class="status-indicator"
          :class="{
            healthy: chatStore.connectionState === 'connected',
            unhealthy: chatStore.connectionState !== 'connected'
          }"
        >
          <span class="status-dot"></span>
          <span class="status-text">
            {{ chatStore.connectionState }}
          </span>
        </div>
      </div>

      <!-- MCP Server Status -->
      <div class="status-item clickable" @click="showMCPModal = true">
        <div class="status-label">MCP Server</div>
        <div
          class="status-indicator"
          :class="mcpStatusClass"
        >
          <span class="status-dot"></span>
          <span class="status-text">
            {{ mcpStatusText }}
          </span>
          <span class="status-arrow">→</span>
        </div>
      </div>

      <!-- Connected Users -->
      <div class="status-item">
        <div class="status-label">Users Online</div>
        <div class="status-value">{{ chatStore.connectedUsers.length }}</div>
      </div>

      <!-- Products Count -->
      <div class="status-item">
        <div class="status-label">Total Products</div>
        <div class="status-value">{{ apiStore.productsCount }}</div>
      </div>

      <!-- Total Stock -->
      <div class="status-item">
        <div class="status-label">Total Stock</div>
        <div class="status-value">{{ apiStore.totalStock }}</div>
      </div>

      <!-- Refresh Button -->
      <button
        @click="refreshHealth"
        :disabled="refreshing"
        class="refresh-btn"
      >
        {{ refreshing ? '...' : 'Refresh' }}
      </button>

      <!-- Health Check Status -->
      <div class="health-check-info">
        <small v-if="healthInterval" class="text-muted">
          Auto-checking... ({{ healthChecksRemaining }} remaining)
        </small>
        <small v-else class="text-muted">
          Auto-checks stopped
        </small>
      </div>
    </div>

    <!-- MCP Status Modal -->
    <MCPStatusModal :show="showMCPModal" @close="showMCPModal = false" />
  </div>
</template>

<style scoped>
.api-status {
  background: #f8f9fa;
  border-radius: 8px;
  overflow: hidden;
}

.status-header {
  padding: 1rem;
  background: #fff;
  border-bottom: 1px solid #dee2e6;
}

.status-header h4 {
  margin: 0;
  font-size: 1rem;
  color: #212529;
}

.status-items {
  padding: 1rem;
  display: flex;
  flex-direction: column;
  gap: 0.75rem;
}

.status-item {
  display: flex;
  justify-content: space-between;
  align-items: center;
}

.status-label {
  font-size: 0.85rem;
  color: #6c757d;
}

.status-indicator {
  display: flex;
  align-items: center;
  gap: 0.5rem;
}

.status-dot {
  width: 8px;
  height: 8px;
  border-radius: 50%;
}

.status-indicator.healthy .status-dot {
  background: #198754;
  box-shadow: 0 0 0 2px rgba(25, 135, 84, 0.2);
}

.status-indicator.unhealthy .status-dot {
  background: #dc3545;
  box-shadow: 0 0 0 2px rgba(220, 53, 69, 0.2);
}

.status-text {
  font-size: 0.8rem;
  font-weight: 600;
}

.status-indicator.healthy .status-text {
  color: #198754;
}

.status-indicator.unhealthy .status-text {
  color: #dc3545;
}

.status-value {
  font-size: 0.9rem;
  font-weight: 600;
  color: #212529;
}

.status-item.clickable {
  cursor: pointer;
  transition: background 0.2s;
  border-radius: 4px;
  padding: 0.25rem;
  margin: -0.25rem;
}

.status-item.clickable:hover {
  background: rgba(99, 102, 241, 0.08);
}

.status-arrow {
  font-size: 0.7rem;
  margin-left: 0.25rem;
  opacity: 0.5;
  transition: all 0.2s;
}

.status-item.clickable:hover .status-arrow {
  opacity: 1;
  transform: translateX(2px);
}

.refresh-btn {
  margin-top: 0.5rem;
  padding: 0.5rem 1rem;
  border: 1px solid #ced4da;
  background: #fff;
  border-radius: 4px;
  font-size: 0.85rem;
  cursor: pointer;
  transition: all 0.2s;
}

.refresh-btn:hover:not(:disabled) {
  background: #e9ecef;
}

.refresh-btn:disabled {
  opacity: 0.5;
  cursor: not-allowed;
}

.health-check-info {
  margin-top: 0.5rem;
  text-align: center;
}

.text-muted {
  color: #6c757d;
  font-size: 0.75rem;
}
</style>
