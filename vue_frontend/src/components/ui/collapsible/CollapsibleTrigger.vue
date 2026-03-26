<script setup lang="ts">
import { CollapsibleTrigger, type CollapsibleTriggerProps } from 'reka-ui'
import { cn } from '@/lib/utils'

interface Props extends CollapsibleTriggerProps {
  class?: string
}
const props = defineProps<Props>()
</script>

<template>
  <CollapsibleTrigger
    v-bind="props"
    :class="cn(
      'flex flex-1 items-center justify-between py-4 font-medium transition-all hover:underline [&[data-state=open]>:truncate',
      props.class
    )"
  >
    <slot />
  </CollapsibleTrigger>
</template>
