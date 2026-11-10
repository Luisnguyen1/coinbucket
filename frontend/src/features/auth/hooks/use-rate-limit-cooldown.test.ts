import { act, renderHook } from '@testing-library/react'
import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest'

import { useRateLimitCooldown } from './use-rate-limit-cooldown'

describe('useRateLimitCooldown', () => {
  beforeEach(() => vi.useFakeTimers())
  afterEach(() => vi.useRealTimers())

  it('counts down once per second and unlocks at zero', () => {
    const { result } = renderHook(() => useRateLimitCooldown())

    act(() => result.current.start(2))
    expect(result.current.seconds).toBe(2)
    expect(result.current.isCoolingDown).toBe(true)

    act(() => vi.advanceTimersByTime(1000))
    expect(result.current.seconds).toBe(1)

    act(() => vi.advanceTimersByTime(1000))
    expect(result.current.seconds).toBe(0)
    expect(result.current.isCoolingDown).toBe(false)
  })

  it('never starts below one second', () => {
    const { result } = renderHook(() => useRateLimitCooldown())

    act(() => result.current.start(0))
    expect(result.current.seconds).toBe(1)
  })
})
