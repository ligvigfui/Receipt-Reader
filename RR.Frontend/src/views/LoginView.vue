<template>
  <div class="login-container">
    <form class="login-form" @submit.prevent="OnSubmit">
      <h2>Log In</h2>
      <div v-if="state.errorMessage" class="login-error">{{ state.errorMessage }}</div>
      <input type="email" v-model="state.loginCredentials.email" placeholder="Email" required />
      <input type="password" v-model="state.loginCredentials.password" placeholder="Password" required />
      <button type="submit">Submit</button>
    </form>
  </div>
</template>
<script setup lang="ts">
import { reactive } from 'vue'
import { ApiClient } from '@/utils/ApiClient'
import { setToken } from '@/store/authStore'
import type { AuthResponse } from '@/DTOs/Responses/AuthResponse'
import { useRouter } from 'vue-router'

const router = useRouter()
const state = reactive({
  loginCredentials: {
    email: '',
    password: ''
  },
  errorMessage: ''
})

async function OnSubmit() {
  state.errorMessage = ''
  try {
    const result = await ApiClient.postJson<AuthResponse>('account/login', state.loginCredentials)
    if (!result.token) throw new Error('The server did not return a login token.')
    setToken(result.token)
    await router.push('/receipts')
  } catch (error) {
    state.errorMessage = error instanceof Error ? error.message : 'Login failed.'
  }
}
</script>
<style>
.login-error {
  color: #b00020;
  background: #ffeaea;
  border: 1px solid #b00020;
  border-radius: 6px;
  padding: 0.7em 1em;
  margin-bottom: 1em;
  font-size: 1.05em;
  text-align: center;
}
.login-container {
  min-height: 100vh;
  display: flex;
  align-items: center;
  justify-content: center;
  background: var(--color-background-soft);
}
.login-form {
  background: var(--color-background-card);
  color: var(--color-text);
  padding: 2rem 2.5rem;
  border-radius: 12px;
  box-shadow: var(--color-background-card-shadow);
  display: flex;
  flex-direction: column;
  gap: 1.2rem;
  min-width: 320px;
}
.login-form h2 {
  margin: 0 0 1rem 0;
  text-align: center;
  color: var(--color-accent);
}
.login-form input {
  font-size: 1rem;
}
.login-form button {
  background: var(--color-accent);
  color: #fff;
  border: none;
  border-radius: 6px;
  padding: 0.7em 0;
  font-size: 1.1rem;
  cursor: pointer;
  transition: background 0.2s;
}
.login-form button:hover {
  background: var(--color-button-hover);
}
</style>
