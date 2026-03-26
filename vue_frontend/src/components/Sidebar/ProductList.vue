<script setup lang="ts">
import { ref, computed, onMounted } from 'vue';
import { useApiStore } from '../../stores/api';
import ConfirmDialog from '../common/ConfirmDialog.vue';
import DropdownMenu from '../common/DropdownMenu.vue';
import SelectDropdown from '../common/SelectDropdown.vue';
import { ChevronsLeft, ChevronLeft, ChevronRight, ChevronsRight, RefreshCw } from 'lucide-vue-next';
import type { Product } from '../../types';

const emit = defineEmits<{
  selectProduct: [product: Product];
}>();

const apiStore = useApiStore();

// Search and filter state
const searchTerm = ref('');
const sortBy = ref<'name' | 'price' | 'stock'>('name');
const sortAsc = ref(true);
const filterCategory = ref<string>('all');

// Pagination state
const currentPage = ref(1);
const itemsPerPage = ref<string>('10');

// Items per page options
const itemsPerPageOptions = [
  { value: '5', label: '5' },
  { value: '10', label: '10' },
  { value: '20', label: '20' },
  { value: '50', label: '50' }
];

// Reset confirmation dialog
const showResetConfirm = ref(false);

// Delete confirmation dialog
const showDeleteConfirm = ref(false);
const productToDelete = ref<Product | null>(null);

// Sort options for dropdown
const sortOptions = [
  { value: 'name', label: 'Name' },
  { value: 'price', label: 'Price' },
  { value: 'stock', label: 'Stock' }
];

// Categories for filter dropdown (computed to include 'All' option)
const filterCategories = computed(() => {
  return [
    { value: 'all', label: 'All Categories' },
    ...apiStore.categories.map(cat => ({ value: cat.id, label: cat.name }))
  ];
});

// Delete confirmation message
const deleteConfirmMessage = computed(() => {
  if (productToDelete.value) {
    return `Are you sure you want to delete "${productToDelete.value.name}"? This action cannot be undone.`;
  }
  return 'Are you sure you want to delete this product?';
});

const filteredProducts = computed(() => {
  let filtered = apiStore.products;

  // Search filter
  if (searchTerm.value) {
    const term = searchTerm.value.toLowerCase();
    filtered = filtered.filter(p =>
      p.name.toLowerCase().includes(term) ||
      p.description.toLowerCase().includes(term)
    );
  }

  // Category filter
  if (filterCategory.value && filterCategory.value !== 'all') {
    filtered = filtered.filter(p => p.categoryId === filterCategory.value);
  }

  // Sort
  filtered = [...filtered].sort((a, b) => {
    const aVal: any = a[sortBy.value as keyof Product];
    const bVal: any = b[sortBy.value as keyof Product];
    const comparison = aVal < bVal ? -1 : aVal > bVal ? 1 : 0;
    return sortAsc.value ? comparison : -comparison;
  });

  return filtered;
});

// Pagination computed properties
const totalPages = computed(() => Math.ceil(filteredProducts.value.length / parseInt(itemsPerPage.value)));

const showingStart = computed(() => {
  if (filteredProducts.value.length === 0) return 0;
  return (currentPage.value - 1) * parseInt(itemsPerPage.value) + 1;
});

const showingEnd = computed(() => {
  const end = currentPage.value * parseInt(itemsPerPage.value);
  return Math.min(end, filteredProducts.value.length);
});

const paginatedProducts = computed(() => {
  const start = (currentPage.value - 1) * parseInt(itemsPerPage.value);
  const end = start + parseInt(itemsPerPage.value);
  return filteredProducts.value.slice(start, end);
});

// Reset to page 1 when filters change
function resetPagination() {
  currentPage.value = 1;
}

// Get category name by ID
function getCategoryName(categoryId: string | undefined): string {
  if (!categoryId) return 'Uncategorized';
  const category = apiStore.categories.find(cat => cat.id === categoryId);
  return category?.name || 'Uncategorized';
}

// Get category badge color
function getCategoryColor(categoryId: string | undefined): string {
  if (!categoryId) return '#495057';
  const colors: Record<string, string> = {
    electronics: '#4f46e5',
    office: '#059669',
    accessories: '#d97706',
    furniture: '#7c3aed',
    software: '#0891b2'
  };
  return colors[categoryId] || '#495057';
}

onMounted(() => {
  apiStore.fetchProducts();
  apiStore.fetchCategories();
});

function handleResetClick() {
  showResetConfirm.value = true;
}

async function handleResetConfirmed() {
  try {
    await apiStore.resetDatabase();
    showResetConfirm.value = false;
    resetPagination();
  } catch (error) {
    console.error('Failed to reset database:', error);
  }
}

async function handleRefresh() {
  try {
    await apiStore.fetchProducts();
  } catch (error) {
    console.error('Failed to refresh products:', error);
  }
}

function handleDeleteClick(product: Product, event: Event) {
  event.stopPropagation();
  productToDelete.value = product;
  showDeleteConfirm.value = true;
}

async function handleDeleteConfirmed() {
  if (productToDelete.value) {
    try {
      await apiStore.deleteProduct(productToDelete.value.id);
      showDeleteConfirm.value = false;
      productToDelete.value = null;
      // Adjust pagination if needed
      if (paginatedProducts.value.length === 0 && currentPage.value > 1) {
        currentPage.value--;
      }
    } catch (error) {
      console.error('Failed to delete product:', error);
    }
  }
}

function handleUpdateProduct(product: Product, event: Event) {
  event.stopPropagation();
  emit('selectProduct', product);
}

function selectProduct(product: Product) {
  emit('selectProduct', product);
}

function goToPage(page: number) {
  if (page >= 1 && page <= totalPages.value) {
    currentPage.value = page;
  }
}

function getProductMenuItems(product: Product) {
  return [
    {
      id: 'update',
      label: 'Update Product',
      icon: '✏️',
      action: () => handleUpdateProduct(product, new Event('click'))
    },
    {
      id: 'divider1',
      label: '',
      type: 'divider' as const
    },
    {
      id: 'delete',
      label: 'Delete Product',
      icon: '🗑️',
      type: 'danger' as const,
      action: () => handleDeleteClick(product, new Event('click'))
    }
  ];
}
</script>

<template>
  <div class="product-list">
    <!-- Header with Reset button -->
    <div class="product-list-header">
      <h3>Products</h3>
      <div class="header-actions">
        <div class="product-count">{{ apiStore.productsCount }} items</div>
        <button @click="handleResetClick" class="reset-btn" title="Reset Database">
          ↻ Reset Data
        </button>
      </div>
    </div>

    <!-- Search input with refresh button -->
    <div class="search-row">
      <input
        v-model="searchTerm"
        @input="resetPagination"
        type="text"
        placeholder="Search products..."
        class="search-input"
      />
      <button
        @click="handleRefresh"
        class="refresh-btn"
        title="Refresh products"
        :disabled="apiStore.loading"
      >
        <RefreshCw :size="16" />
      </button>
    </div>

    <!-- Sort and Filter row -->
    <div class="sort-filter-row">
      <div class="sort-column">
        <SelectDropdown
          v-model="sortBy"
          @update:model-value="resetPagination"
          :options="sortOptions"
          placeholder="Sort by..."
        />
        <button @click="sortAsc = !sortAsc; resetPagination()" class="sort-toggle" :class="{ desc: !sortAsc }">
          {{ sortAsc ? '↑' : '↓' }}
        </button>
      </div>
      <div class="filter-column">
        <SelectDropdown
          v-model="filterCategory"
          @update:model-value="resetPagination"
          :options="filterCategories"
          placeholder="Filter by category..."
        />
      </div>
    </div>

    <!-- Product list -->
    <div class="product-items" :class="{ loading: apiStore.loading }">
      <div v-if="apiStore.error" class="error-message">
        {{ apiStore.error }}
        <button @click="apiStore.clearError()" class="dismiss-btn">×</button>
      </div>

      <div v-if="!apiStore.loading && filteredProducts.length === 0" class="empty-state">
        No products found
      </div>

      <div
        v-for="product in paginatedProducts"
        :key="product.id"
        class="product-item"
        @click="selectProduct(product)"
      >
        <div class="product-main">
          <div class="product-info">
            <div class="product-name">{{ product.name }}</div>
            <div class="product-description">{{ product.description }}</div>
          </div>
          <DropdownMenu :items="getProductMenuItems(product)" position="right">
            <template #default>
              <button class="dots-btn">
                ⋮
              </button>
            </template>
          </DropdownMenu>
        </div>
        <div class="product-details">
          <div class="product-details-left">
            <span
              class="category-badge"
              :style="{ backgroundColor: getCategoryColor(product.categoryId) }"
            >
              {{ getCategoryName(product.categoryId) }}
            </span>
            <span class="product-price">${{ product.price.toFixed(2) }}</span>
          </div>
          <span class="product-stock" :class="{ low: product.stock < 10 }">
            Qty: {{ product.stock }}
          </span>
        </div>
      </div>
    </div>

    <!-- Pagination Footer -->
    <div v-if="filteredProducts.length > 0" class="pagination-footer">
      <div class="pagination-nav">
        <button
          class="page-icon-btn"
          :disabled="currentPage === 1"
          @click="goToPage(1)"
          title="First page"
        >
          <ChevronsLeft :size="16" />
        </button>

        <button
          class="page-icon-btn"
          :disabled="currentPage === 1"
          @click="goToPage(currentPage - 1)"
          title="Previous page"
        >
          <ChevronLeft :size="16" />
        </button>

        <span class="page-indicator">{{ currentPage }} / {{ totalPages }}</span>

        <button
          class="page-icon-btn"
          :disabled="currentPage === totalPages"
          @click="goToPage(currentPage + 1)"
          title="Next page"
        >
          <ChevronRight :size="16" />
        </button>

        <button
          class="page-icon-btn"
          :disabled="currentPage === totalPages"
          @click="goToPage(totalPages)"
          title="Last page"
        >
          <ChevronsRight :size="16" />
        </button>
      </div>

      <div class="pagination-info">
        {{ showingStart }}-{{ showingEnd }} of {{ filteredProducts.length }}
      </div>

      <div class="items-per-page">
        <SelectDropdown
          v-model="itemsPerPage"
          @update:model-value="resetPagination"
          :options="itemsPerPageOptions"
          direction="up"
        />
      </div>
    </div>

    <!-- Reset Confirmation Dialog -->
    <ConfirmDialog
      :show="showResetConfirm"
      title="Reset Database"
      message="Are you sure you want to reset the database? This will delete all current data and restore the initial seed data. This action cannot be undone."
      confirm-text="Reset Data"
      cancel-text="Cancel"
      type="danger"
      @confirm="handleResetConfirmed"
      @cancel="showResetConfirm = false"
    />

    <!-- Delete Confirmation Dialog -->
    <ConfirmDialog
      :show="showDeleteConfirm"
      title="Delete Product"
      :message="deleteConfirmMessage"
      confirm-text="Delete"
      cancel-text="Cancel"
      type="danger"
      @confirm="handleDeleteConfirmed"
      @cancel="showDeleteConfirm = false"
    />
  </div>
</template>

<style scoped>
.product-list {
  display: flex;
  flex-direction: column;
  height: 100%;
  background: #f8f9fa;
  border-radius: 8px;
  overflow-x: hidden;
}

.product-list-header {
  display: flex;
  justify-content: space-between;
  align-items: center;
  padding: 1rem;
  background: #fff;
  border-bottom: 1px solid #dee2e6;
}

.product-list-header h3 {
  margin: 0;
  font-size: 1.1rem;
  color: #212529;
}

.header-actions {
  display: flex;
  align-items: center;
  gap: 0.75rem;
}

.product-count {
  font-size: 0.85rem;
  color: #6c757d;
  background: #e9ecef;
  padding: 0.25rem 0.5rem;
  border-radius: 12px;
}

.reset-btn {
  background: #dc3545;
  color: #fff;
  border: none;
  padding: 0.375rem 0.75rem;
  border-radius: 6px;
  font-size: 0.85rem;
  font-weight: 500;
  cursor: pointer;
  transition: all 0.2s;
}

.reset-btn:hover {
  background: #b02a37;
}

/* Search row */
.search-row {
  display: flex;
  gap: 0.5rem;
  padding: 0.75rem;
  background: #fff;
  border-bottom: 1px solid #dee2e6;
}

.search-input {
  flex: 1;
  padding: 0.625rem 0.75rem;
  border: 1px solid #ced4da;
  border-radius: 6px;
  font-size: 0.9rem;
}

.search-input:focus {
  outline: none;
  border-color: #6366f1;
  box-shadow: 0 0 0 3px rgba(99, 102, 241, 0.1);
}

.refresh-btn {
  display: flex;
  align-items: center;
  justify-content: center;
  padding: 0.625rem 0.75rem;
  background: #0d6efd;
  color: #fff;
  border: none;
  border-radius: 6px;
  cursor: pointer;
  transition: all 0.2s;
  flex-shrink: 0;
}

.refresh-btn:hover:not(:disabled) {
  background: #0b5ed7;
}

.refresh-btn:disabled {
  opacity: 0.5;
  cursor: not-allowed;
}

.refresh-btn:active:not(:disabled) {
  transform: scale(0.95);
}

.search-input:focus {
  outline: none;
  border-color: #6366f1;
  box-shadow: 0 0 0 3px rgba(99, 102, 241, 0.1);
}

/* Sort and Filter row */
.sort-filter-row {
  display: flex;
  gap: 0.5rem;
  padding: 0.75rem;
  background: #fff;
  border-bottom: 1px solid #dee2e6;
}

.sort-column,
.filter-column {
  display: flex;
  gap: 0.5rem;
  flex: 1;
}

.sort-column {
  flex: 1;
}

.filter-column {
  flex: 1;
}

.sort-toggle {
  padding: 0 0.75rem;
  border: 1px solid #ced4da;
  background: #fff;
  border-radius: 6px;
  cursor: pointer;
  font-size: 1rem;
  transition: all 0.2s;
}

.sort-toggle:hover {
  background: #e9ecef;
}

.sort-toggle.desc {
  color: #dc3545;
}

/* Product items */
.product-items {
  flex: 1;
  overflow-y: auto;
  padding: 0.5rem;
}

.product-items.loading {
  opacity: 0.5;
  pointer-events: none;
}

.error-message {
  background: #f8d7da;
  color: #721c24;
  padding: 0.75rem;
  border-radius: 6px;
  margin-bottom: 0.5rem;
  display: flex;
  justify-content: space-between;
  align-items: center;
}

.dismiss-btn {
  background: none;
  border: none;
  font-size: 1.2rem;
  cursor: pointer;
  color: #721c24;
}

.empty-state {
  text-align: center;
  color: #6c757d;
  padding: 2rem;
  font-style: italic;
}

.product-item {
  background: #fff;
  border: 1px solid #dee2e6;
  border-radius: 8px;
  padding: 0.75rem;
  margin-bottom: 0.5rem;
  cursor: pointer;
  transition: all 0.2s;
}

.product-item:hover {
  border-color: #0d6efd;
  box-shadow: 0 2px 4px rgba(0, 0, 0, 0.1);
}

.product-main {
  display: flex;
  justify-content: space-between;
  align-items: flex-start;
  gap: 0.5rem;
}

.product-info {
  flex: 1;
  min-width: 0;
}

.product-name {
  font-weight: 600;
  color: #212529;
  margin-bottom: 0.25rem;
}

.category-badge {
  font-size: 0.65rem;
  color: #fff;
  padding: 0.1rem 0.375rem;
  border-radius: 10px;
  font-weight: 500;
  white-space: nowrap;
  text-transform: capitalize;
}

.product-description {
  font-size: 0.75rem;
  color: #6c757d;
  line-height: 1.3;
  overflow: hidden;
  text-overflow: ellipsis;
  display: -webkit-box;
  -webkit-line-clamp: 2;
  -webkit-box-orient: vertical;
}

.dots-btn {
  background: transparent;
  border: none;
  cursor: pointer;
  padding: 4px 8px;
  border-radius: 4px;
  transition: background 0.2s;
  font-size: 18px;
  font-weight: bold;
  color: #6b7280;
  line-height: 1;
}

.dots-btn:hover {
  background: rgba(0, 0, 0, 0.05);
}

.product-details {
  display: flex;
  justify-content: space-between;
  align-items: center;
  gap: 0.5rem;
  font-size: 0.75rem;
  padding-top: 0.375rem;
  border-top: 1px solid #f1f3f4;
}

.product-details-left {
  display: flex;
  align-items: center;
  gap: 0.5rem;
}

.product-details .category-badge {
  flex-shrink: 0;
}

.product-price {
  color: #198754;
  font-weight: 600;
}

.product-stock {
  color: #6c757d;
  flex-shrink: 0;
  font-weight: bold;
}

.product-stock.low {
  color: #dc3545;
}

/* Pagination Footer */
.pagination-footer {
  display: flex;
  justify-content: space-between;
  align-items: center;
  padding: 0.375rem 0.5rem;
  background: #fff;
  border-top: 1px solid #dee2e6;
  gap: 0.375rem;
}

.pagination-nav {
  display: flex;
  align-items: center;
  gap: 0.125rem;
}

.page-icon-btn {
  display: flex;
  align-items: center;
  justify-content: center;
  width: 24px;
  height: 24px;
  padding: 0;
  border: 1px solid #dee2e6;
  background: #fff;
  border-radius: 3px;
  color: #495057;
  cursor: pointer;
  transition: all 0.15s;
}

.page-icon-btn:hover:not(:disabled) {
  background: #f8f9fa;
  border-color: #adb5bd;
}

.page-icon-btn:disabled {
  opacity: 0.35;
  cursor: not-allowed;
  background: #f8f9fa;
}

.page-indicator {
  font-size: 0.7rem;
  color: #495057;
  font-weight: 500;
  min-width: 32px;
  text-align: center;
  padding: 0 0.125rem;
}

.pagination-info {
  font-size: 0.7rem;
  color: #6c757d;
  white-space: nowrap;
}

.items-per-page {
  min-width: 52px;
}

.items-per-page :deep(.select-dropdown) {
  min-width: 52px;
}

.items-per-page :deep(.select-trigger) {
  padding: 0.375rem 0.5rem;
  min-height: 28px;
  font-size: 0.7rem;
}

.items-per-page :deep(.select-value) {
  font-size: 0.7rem;
}

.items-per-page :deep(.select-arrow) {
  font-size: 0.65rem;
  margin-left: 0.25rem;
}
</style>
