// Self-hosted Be Vietnam Pro (excellent Vietnamese diacritics); weights used by the UI scale.
// 800 preloaded for hero numerals (count-up stats / display figures).
import '@fontsource/be-vietnam-pro/400.css'
import '@fontsource/be-vietnam-pro/500.css'
import '@fontsource/be-vietnam-pro/600.css'
import '@fontsource/be-vietnam-pro/700.css'
import '@fontsource/be-vietnam-pro/800.css'

import './index.css'
// Side-effect imports: apply the stored theme and wire auth into the API client before render.
import './lib/theme'
import './features/auth/store'
import './lib/i18n'

import { QueryClientProvider } from '@tanstack/react-query'
import { createRouter, RouterProvider } from '@tanstack/react-router'
import { StrictMode } from 'react'
import { createRoot } from 'react-dom/client'

import { BrandLoader } from './components/layout/brand-loader'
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
  // Whole-page waits: show the brand loader only after 400ms so fast navigations
  // never flash it, and keep it up for at least 300ms once shown.
  defaultPendingComponent: BrandLoader,
  defaultPendingMs: 400,
  defaultPendingMinMs: 300,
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

  // The static splash in index.html covers the pre-React frame; fade it out after
  // the first mount instead of letting it flash away.
  const splash = document.getElementById('boot-splash')
  if (splash) {
    requestAnimationFrame(() => {
      splash.classList.add('is-done')
      window.setTimeout(() => splash.remove(), 220)
    })
  }
})
