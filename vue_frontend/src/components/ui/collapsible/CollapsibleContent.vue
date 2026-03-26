<script setup lang="ts">
import { CollapsibleContent, type CollapsibleContentProps } from 'reka-ui'
import { cn } from '@/lib/utils'

interface Props extends CollapsibleContentProps {
  class?: string
}
const props = defineProps<Props>()
</script>

<template>
  <CollapsibleContent
    v-bind="props"
    :class="cn(
      'overflow-hidden text-sm transition-all data-[state=closed]:animate-collapsible-up data-[state=open]:animate-collapsible-down',
      props.class
    )"
  >
    <slot />
  </CollapsibleContent>
</template>
