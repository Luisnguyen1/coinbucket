import type vi from './vi.json'

/**
 * Typed i18n keys: every `t('...')` call is checked against the shape of `vi.json`
 * (the default language and source of truth). `en.json` must keep the same key set —
 * enforced by the parity test in `src/lib/i18n/i18n.test.ts`.
 */
declare module 'i18next' {
  interface CustomTypeOptions {
    defaultNS: 'translation'
    resources: {
      translation: typeof vi
    }
  }
}
