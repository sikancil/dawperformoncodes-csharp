<script setup lang="ts">
import { ref, onMounted } from 'vue';
import { useApiStore } from './stores/api';
import ProductList from './components/Sidebar/ProductList.vue';
import ProductForm from './components/Sidebar/ProductForm.vue';
import ApiStatus from './components/Sidebar/ApiStatus.vue';
import ChatArea from './components/Chat/ChatArea.vue';
import ToastContainer from './components/Toast/ToastContainer.vue';

const apiStore = useApiStore();
const sidebarTab = ref<'products' | 'form' | 'status'>('products');
const selectedProduct = ref<any>(null);

function showProductList() {
  sidebarTab.value = 'products';
}

function showProductForm() {
  sidebarTab.value = 'form';
}

function showStatus() {
  sidebarTab.value = 'status';
}

function handleProductSelect(product: any) {
  selectedProduct.value = product;
  showProductForm();
}

onMounted(() => {
  // Initial data load
  apiStore.fetchProducts();
  apiStore.checkHealth();
});
</script>

<template>
  <div class="app-container">
    <!-- Left Sidebar -->
    <aside class="sidebar">
      <!-- Sidebar Tabs -->
      <div class="sidebar-tabs">
        <button
          @click="showProductList"
          :class="{ active: sidebarTab === 'products' }"
          class="tab-btn"
        >
          📦 Products
        </button>
        <button
          @click="showProductForm"
          :class="{ active: sidebarTab === 'form' }"
          class="tab-btn"
        >
          ➕ New
        </button>
        <button
          @click="showStatus"
          :class="{ active: sidebarTab === 'status' }"
          class="tab-btn"
        >
          🔌 Status
        </button>
      </div>

      <!-- Sidebar Content -->
      <div class="sidebar-content">
        <ProductList
          v-if="sidebarTab === 'products'"
          @select-product="handleProductSelect"
        />
        <ProductForm
          v-if="sidebarTab === 'form'"
          :product="selectedProduct"
          @submit="showProductList"
          @cancel="showProductList"
        />
        <ApiStatus v-if="sidebarTab === 'status'" />
      </div>
    </aside>

    <!-- Main Chat Area -->
    <main class="main-content">
      <ChatArea />
    </main>

    <!-- Toast Notifications -->
    <ToastContainer />
  </div>
</template>

<style>
/* ============================================
   PROFESSIONAL DESKTOP-APP THEME
   Spacing: 4px base unit (0.25rem)
   Color System: Slate/Zinc inspired
   ============================================ */

/* Global Reset */
*,
*::before,
*::after {
  box-sizing: border-box;
  margin: 0;
  padding: 0;
}

body {
  font-family: -apple-system, BlinkMacSystemFont, 'Segoe UI', 'SF Pro Display',
               Roboto, Oxygen, Ubuntu, Cantarell, 'Helvetica Neue', sans-serif;
  -webkit-font-smoothing: antialiased;
  -moz-osx-font-smoothing: grayscale;
  background: #f8fafc;
  color: #334155;
}

#app {
  height: 100vh;
  overflow: hidden;
}

/* ============================================
   MAIN APP CONTAINER
   ============================================ */
.app-container {
  display: flex;
  height: 100%;
  background: linear-gradient(135deg, #f8fafc 0%, #f1f5f9 100%);
}

/* ============================================
   SIDEBAR
   Width: 320px (can be made resizable in future)
   ============================================ */
.sidebar {
  width: 320px;
  min-width: 280px;
  max-width: 400px;
  background: rgba(255, 255, 255, 0.95);
  border-right: 1px solid rgba(203, 213, 225, 0.6);
  display: flex;
  flex-direction: column;
  backdrop-filter: blur(12px);
}

/* Sidebar Tabs - Modern Tab Design */
.sidebar-tabs {
  display: flex;
  border-bottom: 1px solid rgba(203, 213, 225, 0.6);
  padding: 8px;
  gap: 4px;
}

.tab-btn {
  flex: 1;
  padding: 10px 12px;
  border: none;
  background: transparent;
  cursor: pointer;
  font-size: 13px;
  font-weight: 500;
  color: #64748b;
  transition: all 0.2s cubic-bezier(0.4, 0, 0.2, 1);
  border-radius: 8px;
  letter-spacing: -0.01em;
  display: flex;
  align-items: center;
  justify-content: center;
  gap: 6px;
}

.tab-btn:hover {
  background: rgba(226, 232, 240, 0.7);
  color: #475569;
}

.tab-btn.active {
  background: rgba(99, 102, 241, 0.12);
  color: #6366f1;
  font-weight: 600;
}

/* Sidebar Content */
.sidebar-content {
  flex: 1;
  overflow-y: auto;
}

/* ============================================
   MAIN CONTENT AREA
   ============================================ */
.main-content {
  flex: 1;
  padding: 0;
  display: flex;
  flex-direction: column;
  min-width: 0; /* Prevent flex overflow issues */
}

/* ============================================
   SCROLLBAR STYLING
   Modern, subtle scrollbars
   ============================================ */
::-webkit-scrollbar {
  width: 8px;
  height: 8px;
}

::-webkit-scrollbar-track {
  background: transparent;
}

::-webkit-scrollbar-thumb {
  background: rgba(148, 163, 184, 0.4);
  border-radius: 4px;
  transition: background 0.2s;
}

::-webkit-scrollbar-thumb:hover {
  background: rgba(100, 116, 139, 0.6);
}

/* Firefox Scrollbar */
* {
  scrollbar-width: thin;
  scrollbar-color: rgba(148, 163, 184, 0.4) transparent;
}

/* ============================================
   RESPONSIVE DESIGN
   ============================================ */
@media (max-width: 768px) {
  .sidebar {
    position: fixed;
    left: -320px;
    top: 0;
    bottom: 0;
    z-index: 1000;
    transition: left 0.3s cubic-bezier(0.4, 0, 0.2, 1);
  }

  .sidebar.open {
    left: 0;
  }

  .main-content {
    padding: 0;
  }
}

/* ============================================
   UTILITY CLASSES
   ============================================ */
/* Text selection */
::selection {
  background: rgba(99, 102, 241, 0.25);
  color: #334155;
}

/* Focus visible for keyboard navigation */
:focus-visible {
  outline: 2px solid rgba(99, 102, 241, 0.5);
  outline-offset: 2px;
}
</style>
