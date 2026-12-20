<script setup lang="ts">
import { RouterView } from 'vue-router'
import SidebarMenu from './components/SidebarMenu.vue'
import { token } from '@/store/authStore'
</script>

<template>
  <div class="app-layout">
    <SidebarMenu />
    <div class="main-content">
      <RouterView :key="token ?? ''" />
    </div>
  </div>
</template>

<style scoped>
.app-layout {
  display: flex;
  flex-direction: row;
  min-height: 100vh;
  min-width: 100vh;
}
.main-content {
  flex: 1 1 0;
  display: flex;
  align-items: center;
  justify-content: center;
  min-width: 0;
}
</style>