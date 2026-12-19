import { QueryClient } from '@tanstack/react-query'
import { createMemoryHistory, createRouter } from '@tanstack/react-router'
import { describe, expect, it } from 'vitest'

import { routeTree } from '@/routeTree.gen'

async function landingPath(url: string, authenticated: boolean) {
  const router = createRouter({
    routeTree,
    context: { queryClient: new QueryClient(), isAuthenticated: () => authenticated },
    history: createMemoryHistory({ initialEntries: [url] }),
  })
  await router.load()
  return router.state.location.pathname
}

describe('admin KYC routes', () => {
  it.each(['/admin/kyc', '/admin/kyc/limits', '/admin/kyc/019a1b2c-0000-7000-8000-00000000000f'])(
    'sends %s to the dashboard while KYC is off',
    async (url) => {
      expect(await landingPath(url, true)).toBe('/admin')
    },
  )

  it('still sends anonymous visitors to login', async () => {
    expect(await landingPath('/admin/kyc', false)).toBe('/login')
  })

  it('leaves the other consoles reachable', async () => {
    expect(await landingPath('/admin/users', true)).toBe('/admin/users')
  })
})
