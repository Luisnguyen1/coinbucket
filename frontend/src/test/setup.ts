import '@testing-library/jest-dom/vitest'

import { cleanup } from '@testing-library/react'
import { afterEach, vi } from 'vitest'

// jsdom doesn't implement scrolling; TanStack Router calls it on navigation.
window.scrollTo = vi.fn() as unknown as typeof window.scrollTo

// input-otp uses elementFromPoint for its fake caret; jsdom does not implement it.
document.elementFromPoint ??= () => null

afterEach(() => {
  cleanup()
})
