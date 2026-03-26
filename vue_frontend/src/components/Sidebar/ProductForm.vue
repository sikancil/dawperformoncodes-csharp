<script setup lang="ts">
import { ref, watch } from 'vue';
import { useApiStore } from '../../stores/api';
import type { Product } from '../../types';

const props = defineProps<{
  product?: Product;
}>();

const emit = defineEmits<{
  (e: 'submit', product: Omit<Product, 'id'>): void;
  (e: 'cancel'): void;
}>();

const apiStore = useApiStore();

const formData = ref({
  name: '',
  description: '',
  price: 0,
  stock: 0,
});

const errors = ref<Record<string, string>>({});

// Reset form
function reset() {
  formData.value = {
    name: '',
    description: '',
    price: 0,
    stock: 0,
  };
  errors.value = {};
}

// Populate form when product prop changes
watch(() => props.product, (product) => {
  if (product) {
    formData.value = {
      name: product.name,
      description: product.description,
      price: product.price,
      stock: product.stock,
    };
  } else {
    reset();
  }
}, { immediate: true });

function validate() {
  errors.value = {};

  if (!formData.value.name.trim()) {
    errors.value.name = 'Name is required';
  }

  if (!formData.value.description.trim()) {
    errors.value.description = 'Description is required';
  }

  if (formData.value.price <= 0) {
    errors.value.price = 'Price must be greater than 0';
  }

  if (formData.value.stock < 0) {
    errors.value.stock = 'Stock cannot be negative';
  }

  return Object.keys(errors.value).length === 0;
}

async function handleSubmit() {
  if (!validate()) return;

  try {
    if (props.product) {
      await apiStore.updateProduct({
        ...props.product,
        ...formData.value,
      });
    } else {
      await apiStore.createProduct(formData.value);
    }
    reset();
    emit('submit', formData.value);
  } catch (err) {
    console.error('Failed to save product:', err);
  }
}

function handleCancel() {
  reset();
  emit('cancel');
}
</script>

<template>
  <div class="product-form">
    <div class="form-header">
      <h3>{{ product ? 'Edit Product' : 'New Product' }}</h3>
      <button @click="handleCancel" class="close-btn" v-if="!product">×</button>
    </div>

    <form @submit.prevent="handleSubmit" class="form-body">
      <div class="form-group">
        <label for="name">Name *</label>
        <input
          id="name"
          v-model="formData.name"
          type="text"
          placeholder="Product name"
          :class="{ error: errors.name }"
        />
        <span v-if="errors.name" class="error-text">{{ errors.name }}</span>
      </div>

      <div class="form-group">
        <label for="description">Description *</label>
        <textarea
          id="description"
          v-model="formData.description"
          placeholder="Product description"
          rows="3"
          :class="{ error: errors.description }"
        ></textarea>
        <span v-if="errors.description" class="error-text">{{ errors.description }}</span>
      </div>

      <div class="form-row">
        <div class="form-group">
          <label for="price">Price ($) *</label>
          <input
            id="price"
            v-model.number="formData.price"
            type="number"
            step="0.01"
            min="0"
            placeholder="0.00"
            :class="{ error: errors.price }"
          />
          <span v-if="errors.price" class="error-text">{{ errors.price }}</span>
        </div>

        <div class="form-group">
          <label for="stock">Stock *</label>
          <input
            id="stock"
            v-model.number="formData.stock"
            type="number"
            min="0"
            placeholder="0"
            :class="{ error: errors.stock }"
          />
          <span v-if="errors.stock" class="error-text">{{ errors.stock }}</span>
        </div>
      </div>

      <div class="form-actions">
        <button type="submit" :disabled="apiStore.loading" class="btn btn-primary">
          {{ apiStore.loading ? 'Saving...' : (product ? 'Update' : 'Create') }}
        </button>
        <button type="button" @click="handleCancel" class="btn btn-secondary">
          Cancel
        </button>
      </div>
    </form>
  </div>
</template>

<style scoped>
.product-form {
  background: #f8f9fa;
  border-radius: 8px;
  overflow: hidden;
}

.form-header {
  display: flex;
  justify-content: space-between;
  align-items: center;
  padding: 1rem;
  background: #fff;
  border-bottom: 1px solid #dee2e6;
}

.form-header h3 {
  margin: 0;
  font-size: 1.1rem;
  color: #212529;
}

.close-btn {
  background: none;
  border: none;
  font-size: 1.5rem;
  cursor: pointer;
  color: #6c757d;
  padding: 0;
  width: 24px;
  height: 24px;
}

.form-body {
  padding: 1rem;
}

.form-group {
  margin-bottom: 1rem;
}

.form-row {
  display: flex;
  gap: 1rem;
}

.form-row .form-group {
  flex: 1;
}

label {
  display: block;
  font-size: 0.85rem;
  font-weight: 600;
  color: #495057;
  margin-bottom: 0.35rem;
}

input[type="text"],
input[type="number"],
textarea {
  width: 100%;
  padding: 0.5rem 0.75rem;
  border: 1px solid #ced4da;
  border-radius: 4px;
  font-size: 0.9rem;
  font-family: inherit;
}

input:focus,
textarea:focus {
  outline: none;
  border-color: #0d6efd;
  box-shadow: 0 0 0 2px rgba(13, 110, 253, 0.1);
}

input.error,
textarea.error {
  border-color: #dc3545;
}

.error-text {
  display: block;
  font-size: 0.75rem;
  color: #dc3545;
  margin-top: 0.25rem;
}

.form-actions {
  display: flex;
  gap: 0.5rem;
  margin-top: 1.5rem;
}

.btn {
  padding: 0.5rem 1rem;
  border: none;
  border-radius: 4px;
  font-size: 0.9rem;
  font-weight: 600;
  cursor: pointer;
  transition: all 0.2s;
}

.btn-primary {
  background: #0d6efd;
  color: #fff;
}

.btn-primary:hover:not(:disabled) {
  background: #0b5ed7;
}

.btn-primary:disabled {
  opacity: 0.6;
  cursor: not-allowed;
}

.btn-secondary {
  background: #6c757d;
  color: #fff;
}

.btn-secondary:hover {
  background: #5c636a;
}
</style>
