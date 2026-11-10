import { ChevronsUpDown } from 'lucide-react'
import { type FormEvent, useMemo, useState } from 'react'

import { Button } from '@/components/ui/button'
import {
  Command,
  CommandCheck,
  CommandEmpty,
  CommandInput,
  CommandItem,
  CommandList,
} from '@/components/ui/command'
import { Label } from '@/components/ui/label'
import { Popover, PopoverContent, PopoverTrigger } from '@/components/ui/popover'
import {
  Select,
  SelectContent,
  SelectItem,
  SelectTrigger,
  SelectValue,
} from '@/components/ui/select'
import { ApiError } from '@/lib/api/client'
import type { Profile } from '@/lib/api/types'

import { useUpdatePreferences } from '../hooks/use-account'
import { DEFAULT_PREFERENCES, SUPPORTED_CURRENCIES, type Currency } from '../preferences-store'

const THEMES = [
  { value: 'system', label: 'System' },
  { value: 'light', label: 'Light' },
  { value: 'dark', label: 'Dark' },
] as const

type ThemeValue = (typeof THEMES)[number]['value']

const FALLBACK_TIME_ZONES = [
  'UTC',
  'Europe/London',
  'Europe/Berlin',
  'Asia/Ho_Chi_Minh',
  'Asia/Tokyo',
  'America/New_York',
  'America/Los_Angeles',
  'Australia/Sydney',
]

/** Every IANA zone the runtime knows, or a short list on old engines. */
function allTimeZones(): string[] {
  const intl = Intl as unknown as { supportedValuesOf?: (key: string) => string[] }
  const values = intl.supportedValuesOf?.('timeZone')
  const zones = values && values.length > 0 ? values : FALLBACK_TIME_ZONES
  return zones.includes('UTC') ? zones : ['UTC', ...zones]
}

function firstFieldErrors(error: unknown): Record<string, string> {
  if (!(error instanceof ApiError)) return {}
  return Object.fromEntries(
    Object.entries(error.fieldErrors).map(([field, messages]) => [field, messages[0] ?? '']),
  )
}

export function PreferencesForm({ profile }: { profile: Profile }) {
  const updatePreferences = useUpdatePreferences()
  const timeZones = useMemo(() => allTimeZones(), [])
  const [currency, setCurrency] = useState<Currency>(
    SUPPORTED_CURRENCIES.find((c) => c === profile.preferences.currency) ??
      DEFAULT_PREFERENCES.currency,
  )
  const [theme, setTheme] = useState<ThemeValue>(() =>
    THEMES.some((t) => t.value === profile.preferences.theme)
      ? (profile.preferences.theme as ThemeValue)
      : 'system',
  )
  const [timeZone, setTimeZone] = useState(profile.preferences.timeZone)
  const [timeZoneOpen, setTimeZoneOpen] = useState(false)
  const [saved, setSaved] = useState(false)
  const [error, setError] = useState<string | null>(null)
  const [fieldErrors, setFieldErrors] = useState<Record<string, string>>({})

  const onSubmit = async (event: FormEvent) => {
    event.preventDefault()
    setSaved(false)
    setError(null)
    setFieldErrors({})
    try {
      await updatePreferences.mutateAsync({ currency, theme, timeZone })
      setSaved(true)
    } catch (caught) {
      const fields = firstFieldErrors(caught)
      setFieldErrors(fields)
      if (Object.keys(fields).length === 0) {
        setError(caught instanceof Error ? caught.message : 'Could not save preferences.')
      }
    }
  }

  return (
    <form onSubmit={onSubmit} className="grid gap-4" noValidate>
      <div className="grid gap-2">
        <Label htmlFor="currency">Display currency</Label>
        <Select value={currency} onValueChange={(value) => setCurrency(value as Currency)}>
          <SelectTrigger
            id="currency"
            aria-describedby={fieldErrors.currency ? 'currency-error' : undefined}
          >
            <SelectValue />
          </SelectTrigger>
          <SelectContent>
            {SUPPORTED_CURRENCIES.map((value) => (
              <SelectItem key={value} value={value}>
                {value}
              </SelectItem>
            ))}
          </SelectContent>
        </Select>
        {fieldErrors.currency && (
          <p id="currency-error" className="text-sm text-destructive">
            {fieldErrors.currency}
          </p>
        )}
      </div>

      <div className="grid gap-2">
        <Label htmlFor="theme">Theme</Label>
        <Select value={theme} onValueChange={(value) => setTheme(value as ThemeValue)}>
          <SelectTrigger
            id="theme"
            aria-describedby={fieldErrors.theme ? 'theme-error' : undefined}
          >
            <SelectValue />
          </SelectTrigger>
          <SelectContent>
            {THEMES.map((option) => (
              <SelectItem key={option.value} value={option.value}>
                {option.label}
              </SelectItem>
            ))}
          </SelectContent>
        </Select>
        {fieldErrors.theme && (
          <p id="theme-error" className="text-sm text-destructive">
            {fieldErrors.theme}
          </p>
        )}
      </div>

      <div className="grid gap-2">
        <Label htmlFor="timeZone">Time zone</Label>
        <Popover open={timeZoneOpen} onOpenChange={setTimeZoneOpen}>
          <PopoverTrigger asChild>
            <Button
              id="timeZone"
              type="button"
              variant="outline"
              role="combobox"
              aria-expanded={timeZoneOpen}
              aria-label="Time zone"
              className="justify-between font-normal"
            >
              {timeZone}
              <ChevronsUpDown className="size-4 opacity-50" />
            </Button>
          </PopoverTrigger>
          <PopoverContent className="w-[--radix-popover-trigger-width] p-0">
            <Command>
              <CommandInput placeholder="Search time zones…" aria-label="Search time zones" />
              <CommandList>
                <CommandEmpty>No time zone found.</CommandEmpty>
                {timeZones.map((zone) => (
                  <CommandItem
                    key={zone}
                    value={zone}
                    onSelect={(value) => {
                      setTimeZone(value)
                      setTimeZoneOpen(false)
                    }}
                  >
                    {zone}
                    {zone === timeZone && <CommandCheck className="ml-auto" />}
                  </CommandItem>
                ))}
              </CommandList>
            </Command>
          </PopoverContent>
        </Popover>
        {fieldErrors.timeZone && <p className="text-sm text-destructive">{fieldErrors.timeZone}</p>}
      </div>

      {saved && (
        <p role="status" className="text-sm text-up">
          Preferences saved.
        </p>
      )}
      {error && (
        <p role="alert" className="text-sm text-destructive">
          {error}
        </p>
      )}

      <div>
        <Button type="submit" disabled={updatePreferences.isPending}>
          {updatePreferences.isPending ? 'Saving…' : 'Save preferences'}
        </Button>
      </div>
    </form>
  )
}
