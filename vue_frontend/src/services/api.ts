import type { Product, Category } from '../types';

const API_URL = import.meta.env.VITE_API_URL || 'http://localhost:15000';

/**
 * REST API service for product CRUD operations
 */
class APIService {
  private baseUrl: string;

  constructor() {
    this.baseUrl = API_URL;
  }

  /**
   * Get all products
   */
  async getProducts(): Promise<Product[]> {
    const response = await fetch(`${this.baseUrl}/products`);
    if (!response.ok) {
      throw new Error(`Failed to fetch products: ${response.statusText}`);
    }
    return response.json();
  }

  /**
   * Get a specific product by ID
   */
  async getProduct(id: string): Promise<Product> {
    const response = await fetch(`${this.baseUrl}/products/${id}`);
    if (!response.ok) {
      throw new Error(`Failed to fetch product: ${response.statusText}`);
    }
    return response.json();
  }

  /**
   * Create a new product
   */
  async createProduct(product: Omit<Product, 'id'>): Promise<Product> {
    const response = await fetch(`${this.baseUrl}/products`, {
      method: 'POST',
      headers: {
        'Content-Type': 'application/json',
      },
      body: JSON.stringify({
        ...product,
        id: crypto.randomUUID(),
      }),
    });
    if (!response.ok) {
      const error = await response.json().catch(() => ({ error: 'Unknown error' }));
      throw new Error(error.error || 'Failed to create product');
    }
    return response.json();
  }

  /**
   * Update an existing product
   */
  async updateProduct(product: Product): Promise<Product> {
    const response = await fetch(`${this.baseUrl}/products/${product.id}`, {
      method: 'PUT',
      headers: {
        'Content-Type': 'application/json',
      },
      body: JSON.stringify(product),
    });
    if (!response.ok) {
      const error = await response.json().catch(() => ({ error: 'Unknown error' }));
      throw new Error(error.error || 'Failed to update product');
    }
    return response.json();
  }

  /**
   * Delete a product by ID
   */
  async deleteProduct(id: string): Promise<void> {
    const response = await fetch(`${this.baseUrl}/products/${id}`, {
      method: 'DELETE',
    });
    if (!response.ok) {
      throw new Error(`Failed to delete product: ${response.statusText}`);
    }
  }

  /**
   * Check API health
   */
  async healthCheck(): Promise<{ status: string; database: string; timestamp: string }> {
    const response = await fetch(`${this.baseUrl}/health`);
    if (!response.ok) {
      throw new Error(`Health check failed: ${response.statusText}`);
    }
    return response.json();
  }

  /**
   * Get all categories for filtering
   */
  async getCategories(): Promise<Category[]> {
    const response = await fetch(`${this.baseUrl}/categories`);
    if (!response.ok) {
      throw new Error(`Failed to fetch categories: ${response.statusText}`);
    }
    return response.json();
  }

  /**
   * Reset database to initial state (re-runs seeders)
   */
  async resetDatabase(): Promise<{ message: string; timestamp: string }> {
    const response = await fetch(`${this.baseUrl}/api/reset`, {
      method: 'POST',
    });
    if (!response.ok) {
      throw new Error(`Failed to reset database: ${response.statusText}`);
    }
    return response.json();
  }
}

// Export singleton instance
export const apiService = new APIService();
