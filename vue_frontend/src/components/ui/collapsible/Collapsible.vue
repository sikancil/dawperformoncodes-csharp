<script setup lang="ts">
import { CollapsibleRoot, type CollapsibleRootEmits, type CollapsibleRootProps } from 'reka-ui'

interface Props extends CollapsibleRootProps {
  as?: typeof CollapsibleRoot
  class?: string
}
const props = defineProps<Props>()
const emits = defineEmits<CollapsibleRootEmits>()
</script>

<template>
  <CollapsibleRoot v-bind="props" @update:open="emits('update:open', $event)">
    <slot />
  </CollapsibleRoot>
</template>
