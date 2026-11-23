import i18next from 'i18next'
import LanguageDetector from 'i18next-browser-languagedetector'
import { initReactI18next } from 'react-i18next'

import en from './en.json'
import vi from './vi.json'

/**
 * CoinBucket i18n. Vietnamese (`vi`) is the default language, English (`en`) the fallback.
 * All user-facing strings live in `vi.json` / `en.json` under feature prefixes
 * (`common.*`, `nav.*`, `footer.*`, `market.*`, `watchlist.*`, `auth.*`).
 *
 * Detection order: localStorage ('cb:lang') → navigator → default 'vi'.
 * The chosen language is persisted back to 'cb:lang' by the detector's cache.
 */

export const SUPPORTED_LANGUAGES = ['vi', 'en'] as const
export type AppLanguage = (typeof SUPPORTED_LANGUAGES)[number]

export const DEFAULT_LANGUAGE: AppLanguage = 'vi'
export const LANGUAGE_STORAGE_KEY = 'cb:lang'

export const LANGUAGE_NAMES: Record<AppLanguage, string> = {
  vi: 'Tiếng Việt',
  en: 'English',
}

/** Any language whose base is not English resolves to the Vietnamese default. */
export function normalizeLanguage(language: string | null | undefined): AppLanguage {
  return language?.toLowerCase().startsWith('en') === true ? 'en' : 'vi'
}

/** Maps an i18next language to the Intl locale used by `src/lib/format.ts`. */
export function localeOf(language: string | null | undefined): 'vi-VN' | 'en-US' {
  return normalizeLanguage(language) === 'vi' ? 'vi-VN' : 'en-US'
}

void i18next
  .use(LanguageDetector)
  .use(initReactI18next)
  .init({
    resources: {
      vi: { translation: vi },
      en: { translation: en },
    },
    fallbackLng: 'en',
    load: 'languageOnly',
    interpolation: { escapeValue: false }, // React already escapes
    detection: {
      order: ['localStorage', 'navigator'],
      lookupLocalStorage: LANGUAGE_STORAGE_KEY,
      caches: ['localStorage'],
    },
    react: { useSuspense: false },
  })
  .then(() => {
    // After detection: collapse whatever was found (or nothing) onto a supported language.
    // Anything not English becomes the Vietnamese default.
    const language = normalizeLanguage(i18next.language)
    if (i18next.language !== language) {
      void i18next.changeLanguage(language)
    }
  })

// Keep <html lang> in sync for accessibility and correct diacritics rendering.
i18next.on('languageChanged', (lng) => {
  document.documentElement.lang = normalizeLanguage(lng)
})

/** Switches the app language and persists the choice to 'cb:lang'. */
export function changeAppLanguage(language: AppLanguage): Promise<void> {
  return i18next.changeLanguage(language).then(() => undefined)
}

export { i18next as i18n }
