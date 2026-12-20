<template>
    <SearchComponent
        title="Search Vendor"
        url="vendor/suggestions"
        :item-label="vendorLabel"
        :selected="selectedVendor"
        @update:selected="selectVendor" />
    <VendorHQEditor v-model:vendorHQ="vendor.vendorHQ">
        <div class="vendor-editor">
            <input v-model="vendor.name" placeholder="Vendor Name" />
            <AddressEditor v-model:address="vendor.address" />
        </div>
    </VendorHQEditor>
</template>
<script setup lang="ts">
import SearchComponent from './SearchComponent.vue'
import { Vendor } from '@/DTOs/Vendor'
import VendorHQEditor from './VendorHQEditor.vue'
import AddressEditor from './AddressEditor.vue'
import { ref, watch } from 'vue'
const vendor = defineModel<Vendor>('vendor', { required: true });
const selectedVendor = ref<Vendor | null>(null)

watch(vendor, (current) => {
    if (current !== selectedVendor.value) selectedVendor.value = null
})

function vendorLabel(item: Vendor) {
    const headquarters = item.vendorHQ?.name
    return headquarters ? `${item.name} (${headquarters})` : item.name
}

function selectVendor(item: Vendor | null) {
    selectedVendor.value = item ? Vendor.from(item) : null
    if (selectedVendor.value) vendor.value = selectedVendor.value
}
</script>
<style scoped>
.vendor-editor input {
    margin: 0 0.5em 0.5em 0;
}
</style>
