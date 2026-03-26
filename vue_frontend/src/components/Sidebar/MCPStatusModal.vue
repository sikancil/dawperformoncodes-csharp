<script setup lang="ts">
import { ref, computed } from 'vue';
import { useChatStore } from '../../stores/chat';

const props = defineProps<{
  show: boolean;
}>();

const emit = defineEmits<{
  close: [];
}>();

const chatStore = useChatStore();
const selectedTool = ref<any>(null);

const mcpStatus = computed(() => chatStore.mcpHealthStatus);
const isOpen = computed({
  get: () => props.show,
  set: (value) => {
    if (!value) emit('close');
  }
});

// MCP tools list (this should be populated from the backend)
// For now, we'll show the static list that's available
const mcpTools = ref([
  { name: 'list_products', description: 'List all products with filtering, sorting, pagination' },
  { name: 'get_product', description: 'Get a specific product by ID' },
  { name: 'create_product', description: 'Create a new product' },
  { name: 'update_product', description: 'Update an existing product' },
  { name: 'delete_product', description: 'Delete a product by ID' },
  { name: 'get_all_categories', description: 'Get all product categories' },
  { name: 'search_categories', description: 'Search for categories by name' },
  { name: 'get_category_statistics', description: 'Get aggregated statistics (total stock, count, prices) for all categories' },
  { name: 'get_products_by_category', description: 'Get products in category (paginated)' },
  { name: 'get_all_products_in_category', description: 'Get all products in category (no pagination)' },
  { name: 'search_products', description: 'Search products by name' },
  { name: 'count_products', description: 'Count the total number of products' },
  { name: 'count_products_in_category', description: 'Count products in a specific category' },
  { name: 'get_products_by_category_snake_case', description: 'Get products by category (snake case)' },
  { name: 'list_products_snake_sort', description: 'List products with snake case sorting' },
  { name: 'search_products_snake_sort', description: 'Search products with snake case sorting' },
  { name: 'count_products_in_category_alias', description: 'Count products in category (alias)' },
  { name: 'get_all_products_in_category_alias', description: 'Get all products in category (alias)' }
]);

function selectTool(tool: any) {
  selectedTool.value = tool;
}

function closeToolDetail() {
  selectedTool.value = null;
}

function getStatusColor(status: string) {
  switch (status) {
    case 'connected':
      return '#198754';
    case 'connecting':
      return '#fd7e14';
    case 'disconnected':
    case 'failed':
      return '#dc3545';
    default:
      return '#6c757d';
  }
}

function getStatusIcon(status: string) {
  switch (status) {
    case 'connected':
      return '✅';
    case 'connecting':
      return '🔄';
    case 'disconnected':
    case 'failed':
      return '❌';
    default:
      return '⚠️';
  }
}
</script>

<template>
  <Teleport to="body">
    <Transition name="modal">
      <div v-if="isOpen" class="modal-backdrop" @click.self="emit('close')">
        <div class="modal-content" @click.stop>
          <!-- Header -->
          <div class="modal-header">
            <div class="modal-title">
              <span class="status-icon" :style="{ color: getStatusColor(mcpStatus?.status || 'unknown') }">
                {{ getStatusIcon(mcpStatus?.status || 'unknown') }}
              </span>
              <h2>MCP Server Status</h2>
            </div>
            <button class="close-btn" @click="emit('close')">&times;</button>
          </div>

          <!-- Body -->
          <div class="modal-body">
            <!-- Server Info -->
            <div class="server-info">
              <div class="info-row">
                <span class="info-label">Status:</span>
                <span class="info-value" :style="{ color: getStatusColor(mcpStatus?.status || 'unknown') }">
                  {{ mcpStatus?.status || 'Unknown' }}
                </span>
              </div>
              <div class="info-row">
                <span class="info-label">Server URL:</span>
                <span class="info-value">{{ mcpStatus?.serverUrl || 'N/A' }}</span>
              </div>
              <div class="info-row">
                <span class="info-label">Available Tools:</span>
                <span class="info-value">{{ mcpStatus?.toolCount || mcpTools.length }}</span>
              </div>
              <div class="info-row">
                <span class="info-label">Message:</span>
                <span class="info-value message">{{ mcpStatus?.message || 'No status message' }}</span>
              </div>
            </div>

            <!-- Tools List -->
            <div class="tools-section">
              <h3>Available Tools</h3>
              <div class="tools-list">
                <div
                  v-for="tool in mcpTools"
                  :key="tool.name"
                  class="tool-item"
                  :class="{ active: selectedTool?.name === tool.name }"
                  @click="selectTool(tool)"
                >
                  <div class="tool-name">{{ tool.name }}</div>
                  <div class="tool-description">{{ tool.description }}</div>
                </div>
              </div>
            </div>

            <!-- Tool Detail -->
            <Transition name="slide">
              <div v-if="selectedTool" class="tool-detail">
                <div class="detail-header">
                  <h4>{{ selectedTool.name }}</h4>
                  <button class="detail-close" @click="closeToolDetail">&times;</button>
                </div>
                <div class="detail-body">
                  <div class="detail-row">
                    <span class="detail-label">Description:</span>
                    <p class="detail-description">{{ selectedTool.description }}</p>
                  </div>
                  <div class="detail-row">
                    <span class="detail-label">Type:</span>
                    <span class="detail-value">Function</span>
                  </div>
                  <div class="detail-note">
                    <small>This tool is available through the MCP Server and can be called by the AI to perform operations on the product database.</small>
                  </div>
                </div>
              </div>
            </Transition>
          </div>

          <!-- Footer -->
          <div class="modal-footer">
            <button class="btn btn-secondary" @click="emit('close')">Close</button>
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
  max-width: 700px;
  width: 100%;
  max-height: 80vh;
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

.close-btn {
  background: none;
  border: none;
  font-size: 1.5rem;
  cursor: pointer;
  color: #6b7280;
  padding: 0;
  width: 2rem;
  height: 2rem;
  display: flex;
  align-items: center;
  justify-content: center;
  border-radius: 4px;
  transition: all 0.2s;
}

.close-btn:hover {
  background: #f3f4f6;
  color: #1f2937;
}

.modal-body {
  flex: 1;
  overflow-y: auto;
  padding: 1.5rem;
}

.server-info {
  background: #f9fafb;
  border-radius: 8px;
  padding: 1rem;
  margin-bottom: 1.5rem;
}

.info-row {
  display: flex;
  justify-content: space-between;
  align-items: center;
  padding: 0.5rem 0;
  border-bottom: 1px solid #e5e7eb;
}

.info-row:last-child {
  border-bottom: none;
}

.info-label {
  font-weight: 500;
  color: #6b7280;
  font-size: 0.9rem;
}

.info-value {
  font-weight: 600;
  color: #1f2937;
  font-size: 0.9rem;
}

.info-value.message {
  text-align: right;
  max-width: 60%;
}

.tools-section {
  margin-top: 1rem;
}

.tools-section h3 {
  margin: 0 0 1rem 0;
  font-size: 1rem;
  font-weight: 600;
  color: #1f2937;
}

.tools-list {
  display: grid;
  gap: 0.5rem;
}

.tool-item {
  padding: 0.75rem 1rem;
  background: #f9fafb;
  border: 1px solid #e5e7eb;
  border-radius: 6px;
  cursor: pointer;
  transition: all 0.2s;
}

.tool-item:hover {
  background: #f3f4f6;
  border-color: #d1d5db;
}

.tool-item.active {
  background: #eef2ff;
  border-color: #6366f1;
}

.tool-name {
  font-weight: 600;
  color: #1f2937;
  font-size: 0.9rem;
  margin-bottom: 0.25rem;
}

.tool-description {
  font-size: 0.85rem;
  color: #6b7280;
}

.tool-detail {
  margin-top: 1.5rem;
  background: #fefce8;
  border: 1px solid #fde047;
  border-radius: 8px;
  overflow: hidden;
}

.detail-header {
  display: flex;
  justify-content: space-between;
  align-items: center;
  padding: 0.75rem 1rem;
  background: #fef9c3;
  border-bottom: 1px solid #fde047;
}

.detail-header h4 {
  margin: 0;
  font-size: 1rem;
  font-weight: 600;
  color: #854d0e;
}

.detail-close {
  background: none;
  border: none;
  font-size: 1.25rem;
  cursor: pointer;
  color: #854d0e;
  padding: 0;
  width: 1.5rem;
  height: 1.5rem;
  display: flex;
  align-items: center;
  justify-content: center;
  border-radius: 4px;
}

.detail-close:hover {
  background: #fef08a;
}

.detail-body {
  padding: 1rem;
}

.detail-row {
  margin-bottom: 1rem;
}

.detail-row:last-child {
  margin-bottom: 0;
}

.detail-label {
  display: block;
  font-weight: 600;
  color: #854d0e;
  font-size: 0.85rem;
  margin-bottom: 0.5rem;
}

.detail-description {
  margin: 0;
  color: #713f12;
  font-size: 0.9rem;
  line-height: 1.5;
}

.detail-value {
  color: #713f12;
  font-size: 0.9rem;
}

.detail-note {
  background: #fef3c7;
  border-radius: 4px;
  padding: 0.75rem;
}

.detail-note small {
  color: #92400e;
  font-size: 0.8rem;
  line-height: 1.4;
}

.modal-footer {
  padding: 1rem 1.5rem;
  border-top: 1px solid #e5e7eb;
  display: flex;
  justify-content: flex-end;
  gap: 0.5rem;
}

.btn {
  padding: 0.625rem 1.25rem;
  border-radius: 6px;
  font-size: 0.9rem;
  font-weight: 500;
  cursor: pointer;
  transition: all 0.2s;
  border: none;
}

.btn-secondary {
  background: #f3f4f6;
  color: #374151;
}

.btn-secondary:hover {
  background: #e5e7eb;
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

/* Slide Transition for Tool Detail */
.slide-enter-active,
.slide-leave-active {
  transition: all 0.3s ease;
}

.slide-enter-from,
.slide-leave-to {
  opacity: 0;
  transform: translateY(-10px);
}
</style>
