<template>
  <pre class="json-viewer">{{ formattedJson }}</pre>
</template>

<script setup lang="ts">
import { computed } from 'vue';

const props = defineProps<{
  data: any;
  indent?: number;
  expanded?: boolean;
}>();

const formattedJson = computed(() => {
  return JSON.stringify(props.data, null, 2);
});
</script>

<style scoped>
.json-viewer {
  font-family: 'SF Mono', 'Monaco', 'Menlo', 'Ubuntu Mono', 'Consolas', monospace;
  font-size: 12px;
  line-height: 1.5;
  color: #1e293b;
  background: #ffffff;
  margin: 0;
  white-space: pre-wrap;
  word-break: break-word;
}
</style>
