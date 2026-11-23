import { describe, expect, it } from 'vitest'

import en from './en.json'
import vi from './vi.json'

type Dictionary = Record<string, unknown>

/** Recursively collects every key path ("a.b.c") of a dictionary. */
function flatten(object: Dictionary, prefix = ''): string[] {
  return Object.entries(object).flatMap(([key, value]) => {
    const path = prefix ? `${prefix}.${key}` : key
    return typeof value === 'object' && value !== null ? flatten(value as Dictionary, path) : [path]
  })
}

describe('i18n dictionaries', () => {
  it('en.json has exactly the same keys as vi.json', () => {
    expect(flatten(en)).toEqual(flatten(vi))
  })

  it('every translation value is a non-empty string', () => {
    const leaves = flatten(vi)
    expect(leaves.length).toBeGreaterThan(20)
    for (const path of leaves) {
      const value = path
        .split('.')
        .reduce<unknown>((node, key) => (node as Dictionary)[key], vi as unknown as Dictionary)
      expect(value, path).toBeTypeOf('string')
      expect((value as string).trim().length, path).toBeGreaterThan(0)
    }
  })
})
