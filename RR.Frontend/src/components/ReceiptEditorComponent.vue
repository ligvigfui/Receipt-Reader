<template>
  <div class="receipt-card">
    <div>
      <strong>Vendor:</strong>
      <VendorEditor v-model:vendor="receipt.vendor" />
    </div>
    <ul>
      <li v-for="(item, iIdx) in receipt.items" :key="iIdx">
        <ReceiptItemEditor v-model:item="receipt.items[iIdx]" @delete="deleteItem(iIdx)" />
      </li>
      <li>
        <button class="circle" @click="addItem()">+</button>
      </li>
    </ul>
    <div>
      <strong>Total:</strong> {{ receipt.total.toFixed(2) }}
    </div>
    <div 
      style="
        display: flex;
        align-items: center;
      ">
      <label :for="dateInputId" style="margin-right: 0.5em;"><strong>Date:</strong></label>
      <VueDatePicker
        :model-value="pickerDateTime"
        @update:model-value="receipt.transactionDateTime = $event"
        :input-attrs="{ id: dateInputId }"
        model-type="yyyy-MM-dd'T'HH:mm"
        :formats="{ input: 'yyyy/MM/dd HH:mm' }"
        :flow="{ steps: pickerDateTime ? ['calendar'] : ['year', 'month', 'calendar', 'time'] }"
        :time-config="{ is24: true }"
        dark
        text-input
      />
    </div>
  </div>
</template>

<script setup lang="ts">
import { VueDatePicker } from '@vuepic/vue-datepicker'
import '@vuepic/vue-datepicker/dist/main.css'
import { computed, useId } from 'vue'
import VendorEditor from '@/components/VendorEditor.vue'
import ReceiptItemEditor from '@/components/ReceiptItemEditor.vue'
import type { Receipt } from '@/DTOs/Receipt'
import { ReceiptItem } from '@/DTOs/ReceiptItem';

const receipt = defineModel<Receipt>('receipt', { required: true });
const dateInputId = useId()
const pickerDateTime = computed(() => receipt.value.transactionDateTime?.slice(0, 16) || null)

function addItem() {
  receipt.value.items.push(new ReceiptItem())
}
function deleteItem(iIdx: number) {
  receipt.value.items.splice(iIdx, 1)
}
</script>

<style scoped>
.receipt-card {
  background: var(--color-background-card);
  color: var(--color-text);
  border-radius: 8px;
  padding: 1rem;
  margin-bottom: 1.5rem;
  box-shadow: 0 2px 8px var(--color-background-card-shadow);
}
.receipt-card strong {
  color: var(--color-heading);
}
.receipt-card ul {
  padding-left: 1.2em;
}
.receipt-card li {
  margin-bottom: 0.3em;
}
</style>