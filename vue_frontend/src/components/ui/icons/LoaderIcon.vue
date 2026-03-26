<template>
  <svg xmlns="http://www.w3.org/2000/svg" viewBox="0 0 16 16" fill="none" class="icon">
    <path d="M8 0a8 8 0 1 0 0 16A8 8 0 0 0 8 0zM7 1.07a7 7 0 0 1 0 13.86V11.5a.5.5 0 0 0-1 0v3.43A7 7 0 0 1 7 1.07z" fill="currentColor" opacity="0.25"/>
    <path d="M8 1a7 7 0 0 1 0 14V8H1a7 7 0 0 1 7-7z" fill="currentColor"/>
  </svg>
</template>

<script setup lang="ts">
// Loading/spinner icon
</script>

<style scoped>
.icon {
  width: 16px;
  height: 16px;
  animation: spin 0.75s linear infinite;
}

@keyframes spin {
  from { transform: rotate(0deg); }
  to { transform: rotate(360deg); }
}
</style>
