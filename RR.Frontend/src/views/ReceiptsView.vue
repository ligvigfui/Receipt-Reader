<template>
  <div class="receipts-view">
    <div class="receipts-header">
      <h1>Receipts</h1>
      <div class="button-group">
        <button @click="prevReceipt" :disabled="isBusy || currentReceiptIndex === 0 || receipts.length === 0">Previous</button>
        <button v-if="receipts[currentReceiptIndex]" class="danger" :disabled="isBusy" @click="deleteReceipt">
          {{ receipts[currentReceiptIndex].id ? 'Delete' : 'Discard draft' }}
        </button>
        <button @click="nextReceipt" :disabled="isBusy || (currentReceiptIndex >= receipts.length - 1 && !nextCursor)">Next</button>
      </div>
    </div>
    <p v-if="isLoading" role="status">Loading receipts...</p>
    <p v-if="loadError" class="analysis-error" role="alert">{{ loadError }} <button @click="loadReceipts" :disabled="isBusy">Retry</button></p>
    <div v-if="!isLoading && !loadError && receipts.length === 0">No receipts found.</div>
    <div v-else>
      <ul v-if="receipts[currentReceiptIndex]?.analysisWarnings.length" class="analysis-warnings" role="status">
        <li v-for="warning in receipts[currentReceiptIndex].analysisWarnings" :key="warning">{{ warning }}</li>
      </ul>
      <fieldset :disabled="isBusy" class="receipt-editor">
        <ReceiptEditorComponent
          v-if="receipts[currentReceiptIndex]"
          v-model:receipt="receipts[currentReceiptIndex]"
        />
      </fieldset>
    </div>
    <div class="upload-section">
      <div class="button-group">
        <button @click="openPhotoPopup" :disabled="isBusy">New from image</button>
        <button @click="addNewReceipt" :disabled="isBusy || hasEmptyReceipt">New receipt</button>
        <button @click="saveReceipt" :disabled="isBusy || !receipts[currentReceiptIndex]" title="Save">
          <span class="save-icon">💾</span>
          Save
        </button>
      </div>
      <p v-if="isAnalyzing" role="status">Analyzing receipt...</p>
      <p v-if="isSaving" role="status">Saving receipt...</p>
      <p v-if="isDeleting" role="status">Deleting receipt...</p>
      <p v-if="analysisError" class="analysis-error" role="alert">{{ analysisError }}</p>
      <p v-if="analysisSucceeded" role="status">Analysis saved. Review the fields above and save your edits.</p>
      <p v-if="saveError" class="analysis-error" role="alert">{{ saveError }}</p>
      <p v-if="saveSucceeded" role="status">Receipt saved.</p>
      <p v-if="deleteError" class="analysis-error" role="alert">{{ deleteError }}</p>
      <div v-if="imageUrl" class="image-preview">
        <img :src="imageUrl" alt="Uploaded" />
      </div>
      <PhotoCapture :show="showPhotoPopup" @close="showPhotoPopup = false" @photo="onPhotoCaptured" />
    </div>
  </div>
</template>

<script setup lang="ts">
import { ref, onMounted, computed, watch, nextTick } from 'vue'
import { Receipt } from '@/DTOs/Receipt'
import PhotoCapture from '@/components/PhotoCapture.vue'
import ReceiptEditorComponent from '@/components/ReceiptEditorComponent.vue'
import { ApiClient, ApiRequestError } from '@/utils/ApiClient'

const receipts = ref<Receipt[]>([])
const currentReceiptIndex = ref(0)

const showPhotoPopup = ref(false)
const imageUrl = ref<string | null>(null)
const isAnalyzing = ref(false)
const isSaving = ref(false)
const isDeleting = ref(false)
const isLoading = ref(false)
const isBusy = computed(() => isAnalyzing.value || isSaving.value || isDeleting.value || isLoading.value)
const nextCursor = ref<number | null>(null)
const loadError = ref('')
const analysisError = ref('')
const analysisSucceeded = ref(false)
const saveError = ref('')
const saveSucceeded = ref(false)
const deleteError = ref('')

watch(receipts, () => { saveSucceeded.value = false }, { deep: true })
watch(currentReceiptIndex, () => {
  saveError.value = ''
  saveSucceeded.value = false
  analysisSucceeded.value = false
  deleteError.value = ''
})

const hasEmptyReceipt = computed(() => {
  var result = receipts.value.some(r => !r.items || r.isEmpty());
  return result;
})

function openPhotoPopup() {
  showPhotoPopup.value = true
}

async function onPhotoCaptured(dataUrl: string, fileName?: string) {
  imageUrl.value = dataUrl
  showPhotoPopup.value = false
  analysisError.value = ''
  analysisSucceeded.value = false
  saveError.value = ''
  saveSucceeded.value = false
  isAnalyzing.value = true
  try {
    const imageResponse = await fetch(dataUrl)
    if (!imageResponse.ok) throw new Error('Could not read the selected image.')
    const image = await imageResponse.blob()
    const form = new FormData()
    const extension = image.type === 'image/jpeg' ? '.jpg' : '.png'
    form.append('image', image, fileName ?? `${formatFileTimestamp(new Date())}${extension}`)
    const result = await ApiClient.postForm<Receipt>('receipt/analyze', form)
    let receipt: Receipt
    try {
      receipt = Receipt.from(result)
    } catch {
      throw new ApiRequestError('invalid-response', 'The server returned an invalid receipt.')
    }
    receipts.value.push(receipt)
    currentReceiptIndex.value = receipts.value.length - 1
    await nextTick()
    analysisSucceeded.value = true
  } catch (error) {
    if (error instanceof ApiRequestError && error.kind !== 'http') {
      analysisError.value = `${error.message} The analysis may have completed; avoid retrying until you have checked.`
    } else {
      analysisError.value = error instanceof Error ? error.message : 'Receipt analysis failed.'
    }
  } finally {
    isAnalyzing.value = false
  }
}

function formatFileTimestamp(date: Date) {
  const pad = (value: number) => value.toString().padStart(2, '0')
  return `${date.getFullYear()}_${pad(date.getMonth() + 1)}_${pad(date.getDate())}_${pad(date.getHours())}_${pad(date.getMinutes())}_${pad(date.getSeconds())}`
}

async function saveReceipt() {
  const receipt = receipts.value[currentReceiptIndex.value]
  if (!receipt || isBusy.value) return
  const isNew = !receipt.id
  isSaving.value = true
  saveError.value = ''
  saveSucceeded.value = false
  analysisSucceeded.value = false
  try {
    const result = isNew
      ? await ApiClient.postJson<Receipt>('receipt', receipt)
      : await ApiClient.put<Receipt>(`receipt/${receipt.id}`, receipt)
    let updated: Receipt
    try {
      updated = Receipt.from(result)
    } catch {
      throw new ApiRequestError('invalid-response', 'The server returned an invalid receipt.')
    }
    if (!isNew && updated.id !== receipt.id)
      throw new Error('The server returned a different receipt. Your edits have been kept.')
    receipts.value[currentReceiptIndex.value] = updated
    await nextTick()
    saveSucceeded.value = true
  } catch (error) {
    const message = error instanceof Error ? error.message : 'Could not save receipt.'
    saveError.value = isNew && error instanceof ApiRequestError && error.kind !== 'http'
      ? `${message} The receipt may have been saved; check before retrying. Your edits have been kept.`
      : message
  } finally {
    isSaving.value = false
  }
}

async function deleteReceipt() {
  const receipt = receipts.value[currentReceiptIndex.value]
  if (!receipt || isBusy.value) return
  if (receipt.id && !window.confirm('Delete this receipt permanently?')) return
  deleteError.value = ''
  isDeleting.value = true
  try {
    if (receipt.id) await ApiClient.delete(`receipt/${receipt.id}`)
    receipts.value.splice(currentReceiptIndex.value, 1)
    currentReceiptIndex.value = Math.max(0, Math.min(currentReceiptIndex.value, receipts.value.length - 1))
    imageUrl.value = null
    analysisSucceeded.value = false
    saveSucceeded.value = false
    saveError.value = ''
  } catch (error) {
    const message = error instanceof Error ? error.message : 'Could not delete receipt.'
    deleteError.value = error instanceof ApiRequestError && error.kind !== 'http'
      ? `${message} The receipt may have been deleted; reload to check.`
      : message
  } finally {
    isDeleting.value = false
  }
  if (receipts.value.length === 0 && nextCursor.value) await loadReceipts()
}

interface ReceiptPage {
  receipts: Receipt[]
  nextCursor?: number | null
}

async function loadReceipts() {
  if (isBusy.value) return
  isLoading.value = true
  loadError.value = ''
  try {
    const page = await ApiClient.get<ReceiptPage>('receipt', { beforeId: nextCursor.value })
    if (!Array.isArray(page.receipts) ||
        (page.nextCursor != null && (!Number.isInteger(page.nextCursor) || page.nextCursor <= 0 ||
          (nextCursor.value !== null && page.nextCursor >= nextCursor.value))))
      throw new Error('The server returned an invalid receipt page.')
    const loaded = page.receipts.map(Receipt.from)
    const knownIds = new Set(receipts.value.map(receipt => receipt.id))
    receipts.value.push(...loaded.filter(receipt => !knownIds.has(receipt.id)))
    nextCursor.value = page.nextCursor ?? null
  } catch (error) {
    loadError.value = error instanceof Error ? error.message : 'Could not load receipts.'
  } finally {
    isLoading.value = false
  }
}

onMounted(loadReceipts)

function addNewReceipt() {
  receipts.value.push(new Receipt())
  currentReceiptIndex.value = receipts.value.length - 1
}
async function nextReceipt() {
  if (currentReceiptIndex.value >= receipts.value.length - 1 && nextCursor.value)
    await loadReceipts()
  if (currentReceiptIndex.value < receipts.value.length - 1)
    currentReceiptIndex.value++
}
function prevReceipt() {
  if (currentReceiptIndex.value > 0)
    currentReceiptIndex.value--
}
</script>

<style scoped>
.receipts-view {
  padding: 2rem;
  min-height: 100vh;
  background: var(--color-background-soft);
  color: var(--color-background);
}
.receipts-header {
  display: flex;
  align-items: center;
  gap: 1.5em;
  margin-bottom: 1.5em;
}
.receipt-editor {
  border: 0;
  padding: 0;
  margin: 0;
  min-width: 0;
}
.upload-section {
  display: flex;
  flex-direction: column;
  align-items: center;
  margin-top: 2em;
}
.image-preview img {
  max-width: 320px;
  max-height: 320px;
  border-radius: 8px;
  box-shadow: 0 2px 8px var(--color-background-card-shadow);
}
.save-icon {
  margin-right: 0.5em;
  font-size: 1.1em;
  vertical-align: middle;
}
.analysis-error {
  color: #b00020;
  white-space: pre-line;
}
.analysis-warnings {
  color: #8a5700;
}
</style>
