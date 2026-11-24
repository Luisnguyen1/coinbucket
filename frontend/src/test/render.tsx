import { QueryClient, QueryClientProvider } from '@tanstack/react-query'
import {
  createMemoryHistory,
  createRootRoute,
  createRoute,
  createRouter,
  RouterProvider,
} from '@tanstack/react-router'
import { createInstance } from 'i18next'
import { I18nextProvider } from 'react-i18next'
import { render } from '@testing-library/react'
import type { ReactElement } from 'react'

import en from '@/lib/i18n/en.json'
import vi from '@/lib/i18n/vi.json'

/**
 * Standalone i18n instance for tests: deterministic English, no localStorage/navigator
 * detection, no side effects on <html lang>.
 */
const testI18n = createInstance({
  resources: {
    vi: { translation: vi },
    en: { translation: en },
  },
  lng: 'en',
  fallbackLng: 'en',
  interpolation: { escapeValue: false },
  react: { useSuspense: false },
})
void testI18n.init()

/**
 * Renders `ui` inside a fresh QueryClient, a memory router and the test i18n instance,
 * so components using <Link>, router hooks, TanStack Query or `useTranslation()` work
 * in tests. Await a `findBy*` query afterwards.
 */
export function renderWithProviders(ui: ReactElement) {
  const queryClient = new QueryClient({
    defaultOptions: { queries: { retry: false }, mutations: { retry: false } },
  })

  const rootRoute = createRootRoute()
  const indexRoute = createRoute({
    getParentRoute: () => rootRoute,
    path: '/',
    component: () => ui,
  })
  // Catch-all so links like /coins/$slug resolve during tests.
  const splatRoute = createRoute({ getParentRoute: () => rootRoute, path: '$' })
  const router = createRouter({
    routeTree: rootRoute.addChildren([indexRoute, splatRoute]),
    history: createMemoryHistory({ initialEntries: ['/'] }),
  })

  return {
    queryClient,
    router,
    ...render(
      <QueryClientProvider client={queryClient}>
        <I18nextProvider i18n={testI18n}>
          {/* eslint-disable-next-line @typescript-eslint/no-explicit-any -- test router isn't the registered app router */}
          <RouterProvider router={router as any} />
        </I18nextProvider>
      </QueryClientProvider>,
    ),
  }
}

export { testI18n }
