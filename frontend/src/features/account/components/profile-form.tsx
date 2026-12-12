import { zodResolver } from '@hookform/resolvers/zod'
import { useQueryClient } from '@tanstack/react-query'
import type { TFunction } from 'i18next'
import { Check, Loader2 } from 'lucide-react'
import { useEffect, useMemo, useState } from 'react'
import { useForm, useWatch } from 'react-hook-form'
import { useTranslation } from 'react-i18next'
import { toast } from 'sonner'
import { z } from 'zod'

import { Button } from '@/components/ui/button'
import { Card, CardContent, CardDescription, CardHeader, CardTitle } from '@/components/ui/card'
import { Input } from '@/components/ui/input'
import { Label } from '@/components/ui/label'
import {
  Select,
  SelectContent,
  SelectItem,
  SelectTrigger,
  SelectValue,
} from '@/components/ui/select'
import { Skeleton } from '@/components/ui/skeleton'
import {
  CURRENCY_SYMBOLS,
  DISPLAY_CURRENCIES,
  isDisplayCurrency,
  useCurrencyStore,
} from '@/lib/currency'
import { applyServerErrors } from '@/lib/forms'
import {
  changeAppLanguage,
  LANGUAGE_NAMES,
  normalizeLanguage,
  SUPPORTED_LANGUAGES,
  type AppLanguage,
} from '@/lib/i18n'
import { useThemeStore, type ThemePreference } from '@/lib/theme'

import { accountKeys } from '../api/account-api'
import { useUpdateUserProfile, useUserProfile } from '../hooks/use-profile'

const FALLBACK_TIME_ZONES = [
  'Asia/Ho_Chi_Minh',
  'Asia/Singapore',
  'Asia/Tokyo',
  'Asia/Shanghai',
  'Europe/London',
  'Europe/Berlin',
  'America/New_York',
  'America/Los_Angeles',
  'UTC',
]

function timeZones(): string[] {
  try {
    const supported = (Intl as unknown as { supportedValuesOf?: (key: string) => string[] })
      .supportedValuesOf
    return supported ? supported('timeZone') : FALLBACK_TIME_ZONES
  } catch {
    return FALLBACK_TIME_ZONES
  }
}

const makeSchema = (t: TFunction) =>
  z.object({
    displayName: z
      .string()
      .trim()
      .min(2, t('auth.errors.displayNameMin'))
      .max(50, t('auth.errors.displayNameMax')),
    preferredCurrency: z.enum(DISPLAY_CURRENCIES),
    language: z.enum(SUPPORTED_LANGUAGES),
    theme: z.enum(['system', 'dark', 'light']),
    timeZone: z.string().min(1),
  })

type ProfileValues = {
  displayName: string
  preferredCurrency: (typeof DISPLAY_CURRENCIES)[number]
  language: AppLanguage
  theme: ThemePreference
  timeZone: string
}

function toValues(data: {
  displayName: string
  preferredCurrency: string
  language: string
  theme: string
  timeZone: string
}): ProfileValues {
  const currency = isDisplayCurrency(data.preferredCurrency) ? data.preferredCurrency : 'USD'
  const theme: ThemePreference =
    data.theme === 'light' || data.theme === 'dark' || data.theme === 'system' ? data.theme : 'dark'
  return {
    displayName: data.displayName,
    preferredCurrency: currency,
    language: normalizeLanguage(data.language),
    theme,
    timeZone: data.timeZone,
  }
}

const THEME_KEYS = {
  system: 'account.profile.themeSystem',
  dark: 'common.switchToDarkTheme',
  light: 'common.switchToLightTheme',
} as const satisfies Record<ThemePreference, string>

/**
 * Profile settings. Saving also applies the preference locally — the language switcher,
 * display currency and theme follow immediately so the app never disagrees with the profile.
 */
export function ProfileForm() {
  const { t } = useTranslation()
  const profile = useUserProfile()
  const update = useUpdateUserProfile()
  const setCurrency = useCurrencyStore((s) => s.setCurrency)
  const setThemePreference = useThemeStore((s) => s.setPreference)
  const queryClient = useQueryClient()
  const [justSaved, setJustSaved] = useState(false)

  const schema = useMemo(() => makeSchema(t), [t])
  const form = useForm<ProfileValues>({ resolver: zodResolver(schema) })
  // Selects read live values via useWatch (controlled, compiler-friendly).
  const currencyValue = useWatch({ control: form.control, name: 'preferredCurrency' })
  const languageValue = useWatch({ control: form.control, name: 'language' })
  const themeValue = useWatch({ control: form.control, name: 'theme' })
  const timeZoneValue = useWatch({ control: form.control, name: 'timeZone' })

  // Hydrate the form once the profile loads (and re-hydrate if the cache is replaced).
  useEffect(() => {
    if (profile.data) form.reset(toValues(profile.data))
  }, [profile.data, form])

  const onSubmit = form.handleSubmit(async (values) => {
    try {
      const saved = await update.mutateAsync(values)
      // Apply locally so switchers, formatting and the rendered theme follow the profile.
      void changeAppLanguage(normalizeLanguage(saved.language))
      if (isDisplayCurrency(saved.preferredCurrency)) setCurrency(saved.preferredCurrency)
      if (saved.theme === 'light' || saved.theme === 'dark' || saved.theme === 'system') {
        setThemePreference(saved.theme)
      }
      toast.success(t('account.profile.savedToast'))
      setJustSaved(true)
      window.setTimeout(() => setJustSaved(false), 2_000)
    } catch (error) {
      applyServerErrors(
        error,
        form.setError,
        ['displayName', 'preferredCurrency', 'language', 'theme', 'timeZone'],
        t('auth.errors.network'),
      )
    }
  })

  const zones = useMemo(() => timeZones(), [])
  // The stored id may be a valid IANA alias that `supportedValuesOf` leaves out (UTC,
  // Asia/Saigon…). Keep it as the first option so the select never renders blank.
  const currentZone = timeZoneValue ?? profile.data?.timeZone
  const zoneOptions =
    currentZone && !zones.includes(currentZone) ? [currentZone, ...zones] : zones

  if (profile.isError) {
    return (
      <Card>
        <CardHeader>
          <CardTitle>{t('account.profile.title')}</CardTitle>
        </CardHeader>
        <CardContent>
          <p className="py-6 text-center text-sm text-destructive">
            {t('account.common.loadError', { message: profile.error.message })}
          </p>
        </CardContent>
      </Card>
    )
  }

  if (profile.isLoading || !profile.data) {
    return (
      <Card>
        <CardHeader>
          <CardTitle>{t('account.profile.title')}</CardTitle>
          <CardDescription>{t('account.profile.description')}</CardDescription>
        </CardHeader>
        <CardContent className="flex flex-col gap-4">
          {[0, 1, 2, 3, 4].map((i) => (
            <Skeleton key={i} className="h-11 w-full max-w-md" />
          ))}
        </CardContent>
      </Card>
    )
  }

  const errors = form.formState.errors
  const displayName = profile.data.displayName.trim()
  const initials = displayName
    ? displayName
        .split(/\s+/)
        .slice(0, 2)
        .map((part) => part.charAt(0).toUpperCase())
        .join('')
    : '@'

  return (
    <Card>
      <CardHeader className="flex-row items-center gap-4">
        <span
          aria-hidden
          className="flex size-12 shrink-0 items-center justify-center rounded-full bg-primary/15 text-base font-semibold text-primary"
        >
          {initials}
        </span>
        <div className="flex min-w-0 flex-col gap-0.5">
          <CardTitle>{t('account.profile.title')}</CardTitle>
          <CardDescription className="truncate">{profile.data.email}</CardDescription>
        </div>
      </CardHeader>
      <CardContent>
        <form onSubmit={onSubmit} className="grid max-w-md gap-5" noValidate>
          <div className="grid gap-2">
            <Label htmlFor="profile-email">{t('auth.fields.email')}</Label>
            <Input id="profile-email" value={profile.data.email} disabled readOnly />
            <p className="text-xs text-muted-foreground">{t('account.profile.emailReadOnly')}</p>
          </div>

          <div className="grid gap-2">
            <Label htmlFor="profile-display-name">{t('auth.fields.displayName')}</Label>
            <Input
              id="profile-display-name"
              autoComplete="name"
              aria-invalid={errors.displayName ? true : undefined}
              {...form.register('displayName')}
            />
            {errors.displayName && (
              <p role="alert" className="text-sm text-destructive">
                {errors.displayName.message}
              </p>
            )}
          </div>

          <div className="grid gap-2">
            <Label htmlFor="profile-currency">{t('common.currency')}</Label>
            <Select
              value={currencyValue ?? 'USD'}
              onValueChange={(value) =>
                form.setValue('preferredCurrency', value as ProfileValues['preferredCurrency'], {
                  shouldValidate: true,
                })
              }
            >
              <SelectTrigger id="profile-currency">
                <SelectValue />
              </SelectTrigger>
              <SelectContent>
                {DISPLAY_CURRENCIES.map((code) => (
                  <SelectItem key={code} value={code}>
                    {code} ({CURRENCY_SYMBOLS[code]})
                  </SelectItem>
                ))}
              </SelectContent>
            </Select>
          </div>

          <div className="grid gap-2">
            <Label htmlFor="profile-language">{t('common.language')}</Label>
            <Select
              value={languageValue ?? 'vi'}
              onValueChange={(value) =>
                form.setValue('language', value as AppLanguage, { shouldValidate: true })
              }
            >
              <SelectTrigger id="profile-language">
                <SelectValue />
              </SelectTrigger>
              <SelectContent>
                {SUPPORTED_LANGUAGES.map((code) => (
                  <SelectItem key={code} value={code}>
                    {LANGUAGE_NAMES[code]}
                  </SelectItem>
                ))}
              </SelectContent>
            </Select>
            <p className="text-xs text-muted-foreground">{t('account.profile.languageHint')}</p>
          </div>

          <div className="grid gap-2">
            <Label htmlFor="profile-theme">{t('account.profile.theme')}</Label>
            <Select
              value={themeValue ?? 'dark'}
              onValueChange={(value) =>
                form.setValue('theme', value as ThemePreference, { shouldValidate: true })
              }
            >
              <SelectTrigger id="profile-theme">
                <SelectValue />
              </SelectTrigger>
              <SelectContent>
                {(['system', 'dark', 'light'] as const).map((option) => (
                  <SelectItem key={option} value={option}>
                    {t(THEME_KEYS[option])}
                  </SelectItem>
                ))}
              </SelectContent>
            </Select>
          </div>

          <div className="grid gap-2">
            <Label htmlFor="profile-timezone">{t('account.profile.timeZone')}</Label>
            <Select
              value={timeZoneValue ?? profile.data.timeZone}
              onValueChange={(value) => form.setValue('timeZone', value, { shouldValidate: true })}
            >
              <SelectTrigger id="profile-timezone" aria-label={t('account.profile.timeZone')}>
                <SelectValue placeholder={t('account.profile.timeZonePlaceholder')} />
              </SelectTrigger>
              <SelectContent>
                {zoneOptions.map((zone) => (
                  <SelectItem key={zone} value={zone}>
                    {zone}
                  </SelectItem>
                ))}
              </SelectContent>
            </Select>
          </div>

          {errors.root?.server && (
            <p role="alert" className="text-sm text-destructive">
              {errors.root.server.message}
            </p>
          )}
          <div className="flex items-center gap-3">
            <Button type="submit" disabled={form.formState.isSubmitting} aria-busy={form.formState.isSubmitting}>
              {form.formState.isSubmitting ? (
                <>
                  <Loader2 aria-hidden className="size-4 animate-spin motion-reduce:animate-none" />
                  {t('account.common.saving')}
                </>
              ) : justSaved ? (
                <>
                  <Check aria-hidden className="size-4 text-up" />
                  {t('account.common.saved')}
                </>
              ) : (
                t('account.common.save')
              )}
            </Button>
            <Button
              type="button"
              variant="ghost"
              onClick={() => {
                void queryClient.invalidateQueries({ queryKey: accountKeys.profile() })
                if (profile.data) form.reset(toValues(profile.data))
              }}
            >
              {t('account.profile.reset')}
            </Button>
          </div>
        </form>
      </CardContent>
    </Card>
  )
}
