import { createRouter, createWebHistory } from 'vue-router'
import { isAuthenticated } from '@/store/authStore'

const router = createRouter({
  history: createWebHistory(import.meta.env.BASE_URL),
  routes: [
    {
      path: '/login',
      name: 'login',
      // route level code-splitting
      // this generates a separate chunk (About.[hash].js) for this route
      // which is lazy-loaded when the route is visited.
      component: () => import('../views/LoginView.vue')
    },
    {
      path: '/profile',
      name: 'profile',
      meta: { requiresAuth: true },
      component: () => import('../views/ProfileView.vue')
    },
    {
      path: '/receipts',
      name: 'receipts',
      meta: { requiresAuth: true },
      component: () => import('../views/ReceiptsView.vue')
    },
    {
      path: '/product-editor',
      name: 'product-editor',
      component: () => import('../views/ProductEditorView.vue')
    },
    {
      path: '/products',
      name: 'products',
      component: () => import('../views/ProductPageView.vue')
    }
  ]
})

router.beforeEach(to => {
  if (to.meta.requiresAuth && !isAuthenticated.value)
    return { name: 'login' }
})

export default router
