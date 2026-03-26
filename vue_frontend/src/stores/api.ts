import { defineStore } from 'pinia';
import { ref, computed } from 'vue';
import type { Product, Category } from '../types';
import { apiService } from '../services/api';

/**
 * Pinia store for API data and operations
 * Manages product list, loading states, and CRUD operations
 */
export const useApiStore = defineStore('api', () => {
  // State
  const products = ref<Product[]>([]);
  const categories = ref<Category[]>([]);
  const loading = ref(false);
  const error = ref<string | null>(null);
  const apiHealth = ref<{ status: string; database: string; timestamp: string } | null>(null);

  // Computed
  const productsCount = computed(() => products.value.length);
  const totalStock = computed(() => products.value.reduce((sum, p) => sum + p.stock, 0));
  const totalValue = computed(() => products.value.reduce((sum, p) => sum + (p.price * p.stock), 0));

  // Actions
  async function fetchProducts() {
    loading.value = true;
    error.value = null;
    try {
      products.value = await apiService.getProducts();
    } catch (err) {
      error.value = err instanceof Error ? err.message : 'Failed to fetch products';
      console.error('[API Store] Failed to fetch products:', err);
    } finally {
      loading.value = false;
    }
  }

  async function createProduct(product: Omit<Product, 'id'>) {
    loading.value = true;
    error.value = null;
    try {
      const created = await apiService.createProduct(product);
      products.value.push(created);
      return created;
    } catch (err) {
      error.value = err instanceof Error ? err.message : 'Failed to create product';
      console.error('[API Store] Failed to create product:', err);
      throw err;
    } finally {
      loading.value = false;
    }
  }

  async function updateProduct(product: Product) {
    loading.value = true;
    error.value = null;
    try {
      const updated = await apiService.updateProduct(product);
      const index = products.value.findIndex(p => p.id === product.id);
      if (index !== -1) {
        products.value[index] = updated;
      }
      return updated;
    } catch (err) {
      error.value = err instanceof Error ? err.message : 'Failed to update product';
      console.error('[API Store] Failed to update product:', err);
      throw err;
    } finally {
      loading.value = false;
    }
  }

  async function deleteProduct(id: string) {
    loading.value = true;
    error.value = null;
    try {
      await apiService.deleteProduct(id);
      products.value = products.value.filter(p => p.id !== id);
    } catch (err) {
      error.value = err instanceof Error ? err.message : 'Failed to delete product';
      console.error('[API Store] Failed to delete product:', err);
      throw err;
    } finally {
      loading.value = false;
    }
  }

  async function checkHealth() {
    try {
      apiHealth.value = await apiService.healthCheck();
    } catch (err) {
      console.error('[API Store] Health check failed:', err);
      apiHealth.value = { status: 'unhealthy', database: 'unknown', timestamp: new Date().toISOString() };
    }
  }

  async function fetchCategories() {
    try {
      categories.value = await apiService.getCategories();
    } catch (err) {
      console.error('[API Store] Failed to fetch categories:', err);
      // Set default categories if API fails
      categories.value = [
        { id: 'electronics', name: 'Electronics', description: 'Electronic devices and accessories' },
        { id: 'office', name: 'Office Supplies', description: 'Office equipment and supplies' },
        { id: 'accessories', name: 'Accessories', description: 'Computer and laptop accessories' },
        { id: 'furniture', name: 'Furniture', description: 'Office furniture and equipment' },
        { id: 'software', name: 'Software', description: 'Software licenses and digital products' }
      ];
    }
  }

  async function resetDatabase() {
    loading.value = true;
    error.value = null;
    try {
      const result = await apiService.resetDatabase();
      // Refresh products after reset
      await fetchProducts();
      return result;
    } catch (err) {
      error.value = err instanceof Error ? err.message : 'Failed to reset database';
      console.error('[API Store] Failed to reset database:', err);
      throw err;
    } finally {
      loading.value = false;
    }
  }

  function clearError() {
    error.value = null;
  }

  return {
    // State
    products,
    categories,
    loading,
    error,
    apiHealth,
    // Computed
    productsCount,
    totalStock,
    totalValue,
    // Actions
    fetchProducts,
    fetchCategories,
    createProduct,
    updateProduct,
    deleteProduct,
    resetDatabase,
    checkHealth,
    clearError,
  };
});
