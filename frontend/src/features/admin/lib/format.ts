import { useMemo } from 'react'

/** Length of the leading slice shown for raw uuids (mono is reserved for ids/hashes). */
const ID_PREFIX = 8
const HASH_PREFIX = 12

function prefix(value: string | null | undefined, length: number): string {
  if (!value) return '—'
  return value.length <= length ? value : value.slice(0, length)
}

/** Admin-local formatters for dense tables: short uuids and chain-hash prefixes. */
export function useAdminFormat() {
  return useMemo(
    () => ({
      /** Leading slice of a uuid ("019a23b4"), for dense table cells. */
      shortId: (value: string | null | undefined) => prefix(value, ID_PREFIX),
      /** Leading slice of a chain hash. */
      hashPrefix: (value: string | null | undefined) => prefix(value, HASH_PREFIX),
    }),
    [],
  )
}
