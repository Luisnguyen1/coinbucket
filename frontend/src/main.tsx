import './index.css'
// Side-effect imports: apply the stored theme and wire auth into the API client before render.
import './lib/theme'
import './features/auth/store'

import { QueryClientProvider } from '@tanstack/react-query'
import { createRouter, RouterProvider } from '@tanstack/react-router'
import { StrictMode } from 'react'
import { createRoot } from 'react-dom/client'

import { bootstrapAuth, useAuthStore } from './features/auth/store'
import { queryClient } from './lib/query-client'
import { routeTree } from './routeTree.gen'

const router = createRouter({
  routeTree,
  context: {
    queryClient,
    isAuthenticated: () => useAuthStore.getState().status === 'authenticated',
  },
  defaultPreload: 'intent',
  // Freshness is owned by TanStack Query; let loaders always run.
  defaultPreloadStaleTime: 0,
  scrollRestoration: true,
})

declare module '@tanstack/react-router' {
  interface Register {
    router: typeof router
  }
}

// Restore the session (refresh cookie) before the first render so protected routes
// don't redirect a logged-in user to /login on page reload.
void bootstrapAuth().finally(() => {
  createRoot(document.getElementById('root')!).render(
    <StrictMode>
      <QueryClientProvider client={queryClient}>
        <RouterProvider router={router} />
      </QueryClientProvider>
    </StrictMode>,
  )
})
