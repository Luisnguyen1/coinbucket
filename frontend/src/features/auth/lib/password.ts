import type { TFunction } from 'i18next'
import { z } from 'zod'

// Shared password policy (SEC-006): 12..128 characters, no required character classes.
// The backend Identity policy is the source of truth; this only mirrors it for UX.
export const PASSWORD_MIN_LENGTH = 12
export const PASSWORD_MAX_LENGTH = 128

/** Zod schema with messages from the active language; call inside a `useMemo` on `t`. */
export const makePasswordSchema = (t: TFunction) =>
  z
    .string()
    .min(PASSWORD_MIN_LENGTH, t('auth.errors.passwordMin'))
    .max(PASSWORD_MAX_LENGTH, t('auth.errors.passwordMax'))
