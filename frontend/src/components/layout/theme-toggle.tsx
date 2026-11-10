import { Moon, Sun } from 'lucide-react'
import { useEffect, useRef } from 'react'

import { Button } from '@/components/ui/button'
import { useUpdatePreferences } from '@/features/account/hooks/use-account'
import { usePreferencesStore } from '@/features/account/preferences-store'
import { useAuthStore } from '@/features/auth/store'
import { useThemeStore } from '@/lib/theme'

/** Minimum gap between preference writes while the user keeps clicking. */
const SYNC_DELAY_MS = 500

export function ThemeToggle() {
  const resolvedTheme = useThemeStore((s) => s.resolvedTheme)
  const setTheme = useThemeStore((s) => s.setTheme)
  const user = useAuthStore((s) => s.user)
  const currency = usePreferencesStore((s) => s.currency)
  const timeZone = usePreferencesStore((s) => s.timeZone)
  const updatePreferences = useUpdatePreferences()
  const pending = useRef<number | undefined>(undefined)

  useEffect(() => () => window.clearTimeout(pending.current), [])

  const onToggle = () => {
    const next = resolvedTheme === 'dark' ? 'light' : 'dark'
    setTheme(next)
    if (!user) return

    // Signed-in users own their theme on the server, so other devices follow.
    window.clearTimeout(pending.current)
    pending.current = window.setTimeout(() => {
      updatePreferences.mutate({ currency, theme: next, timeZone })
    }, SYNC_DELAY_MS)
  }

  return (
    <Button
      variant="ghost"
      size="icon"
      onClick={onToggle}
      aria-label={`Switch to ${resolvedTheme === 'dark' ? 'light' : 'dark'} theme`}
    >
      {resolvedTheme === 'dark' ? <Sun className="size-4" /> : <Moon className="size-4" />}
    </Button>
  )
}
