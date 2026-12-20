<template>
  <div class="search">
    <label :for="inputId">{{ title }}</label>
    <div class="search-field">
      <svg class="search-icon" viewBox="0 0 24 24" fill="none" stroke="currentColor"
        stroke-width="2" aria-hidden="true">
        <circle cx="10.5" cy="10.5" r="6.5" />
        <path d="m16 16 4 4" />
      </svg>
      <input
        :id="inputId"
        ref="searchInput"
        v-model="inputValue"
        type="text"
        role="combobox"
        autocomplete="off"
        aria-autocomplete="list"
        :aria-expanded="showResults"
        :aria-controls="showResults ? listId : undefined"
        :aria-activedescendant="showResults && activeIndex >= 0 ? optionId(activeIndex) : undefined"
        @focus="open = true"
        @blur="open = false; activeIndex = -1"
        @keydown.down.prevent="moveActive(1)"
        @keydown.up.prevent="moveActive(-1)"
        @keydown.enter="selectActive"
        @keydown.esc="closeOnEscape"
      />
      <button v-if="selected !== null" class="search-clear" type="button"
        aria-label="Clear selection" @click="clearSelection">
        <span aria-hidden="true">&times;</span>
      </button>
    </div>
    <div v-if="open && selected === null && query.trim()" class="search-dropdown">
      <p v-if="loading" role="status">Searching...</p>
      <p v-else-if="error" role="alert">{{ error }}</p>
      <p v-else-if="!items.length" role="status">No results.</p>
      <ul v-else :id="listId" role="listbox" :aria-label="`${title} results`">
        <li
          v-for="(item, index) in items"
          :id="optionId(index)"
          :key="index"
          role="option"
          :aria-label="itemLabel(item)"
          :aria-selected="index === activeIndex"
          @mousedown.prevent
          @click="selectItem(item)"
        >
          <slot name="row" :item="item">{{ itemLabel(item) }}</slot>
        </li>
      </ul>
    </div>
  </div>
</template>

<script setup lang="ts" generic="T extends object">
import { computed, nextTick, ref, useId, useTemplateRef, watch } from 'vue'
import { ApiClient } from '@/utils/ApiClient'

const props = withDefaults(defineProps<{
  title: string
  url: string
  itemLabel: (item: T) => string
  queryParam?: string
}>(), { queryParam: 'query' })

defineSlots<{ row?(props: { item: T }): unknown }>()
const selected = defineModel<T | null>('selected', { default: null })
const items = defineModel<T[]>('items', { default: () => [] })

const inputId = useId()
const listId = `${inputId}-results`
const searchInput = useTemplateRef('searchInput')
const query = ref('')
const open = ref(false)
const activeIndex = ref(-1)
const loading = ref(false)
const error = ref('')
const inputValue = computed({
  get: () => query.value,
  set: (value: string) => {
    selected.value = null
    query.value = value
    open.value = true
  },
})
const showResults = computed(() =>
  open.value && selected.value === null && !!query.value.trim() && !loading.value &&
  !error.value && items.value.length > 0,
)

watch([query, () => props.url, () => props.queryParam],
  ([value, url, param], _, onCleanup) => {
    const text = value.trim()
    items.value = []
    activeIndex.value = -1
    error.value = ''
    loading.value = !!text
    if (!text) return

    let stale = false
    const timer = setTimeout(async () => {
      try {
        const result = await ApiClient.get<T[]>(url, { [param]: text })
        if (stale) return
        if (!Array.isArray(result) ||
            result.some(item => item === null || typeof item !== 'object' || Array.isArray(item))) {
          error.value = 'Search returned an invalid result list.'
          return
        }
        items.value = result
      } catch (cause) {
        if (!stale) error.value = cause instanceof Error ? cause.message : 'Search failed.'
      } finally {
        if (!stale) loading.value = false
      }
    }, 100)

    onCleanup(() => {
      stale = true
      clearTimeout(timer)
    })
  },
)

function optionId(index: number) {
  return `${listId}-${index}`
}

async function moveActive(direction: number) {
  open.value = true
  if (!showResults.value) return
  const count = items.value.length
  activeIndex.value = activeIndex.value < 0
    ? (direction > 0 ? 0 : count - 1)
    : (activeIndex.value + direction + count) % count
  await nextTick()
  document.getElementById(optionId(activeIndex.value))?.scrollIntoView({ block: 'nearest' })
}

function selectActive(event: KeyboardEvent) {
  const item = items.value[activeIndex.value]
  if (!showResults.value || !item) return
  event.preventDefault()
  selectItem(item)
}

function selectItem(item: T) {
  selected.value = item
  open.value = false
  activeIndex.value = -1
}

function clearSelection() {
  query.value = ''
  selected.value = null
  searchInput.value?.focus()
}

function closeOnEscape(event: KeyboardEvent) {
  if (!open.value) return
  event.stopPropagation()
  open.value = false
  activeIndex.value = -1
}
</script>

<style scoped>
.search {
  position: relative;
}
.search-field {
  position: relative;
}
.search-field input {
  box-sizing: border-box;
  width: 100%;
  padding-inline: 2rem;
  min-height: 2rem;
}
.search-icon, .search-clear {
  position: absolute;
  top: 50%;
  transform: translateY(-50%);
}
.search-icon {
  left: 0.5rem;
  width: 1rem;
  pointer-events: none;
}
.search-clear {
  right: 0.25rem;
  line-height: 1;
  padding: 0.2rem 0.4rem;
}
.search-dropdown {
  position: absolute;
  inset-inline: 0;
  top: 100%;
  z-index: 1;
  background: var(--color-background-card);
  border: 1px solid var(--color-border);
  border-radius: 4px;
}
.search-dropdown p, .search-dropdown li {
  padding: 0.4rem 0.6rem;
}
.search-dropdown ul {
  max-height: 16rem;
  overflow: auto;
  list-style: none;
  margin: 0;
  padding: 0;
}
.search-dropdown li {
  cursor: pointer;
}
.search-dropdown li:hover, .search-dropdown li[aria-selected='true'] {
  background: var(--color-button-hover);
}
</style>
