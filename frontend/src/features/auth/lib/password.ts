import { z } from 'zod'

// Shared password policy (SEC-006): 12..128 characters, no required character classes.
// The backend Identity policy is the source of truth; this only mirrors it for UX.
export const passwordSchema = z
  .string()
  .min(12, 'At least 12 characters')
  .max(128, 'At most 128 characters')

export const passwordHint = 'Minimum 12 characters. A memorable phrase is recommended.'
