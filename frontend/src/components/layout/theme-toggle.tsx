import { Monitor, Moon, Sun } from 'lucide-react'
import { useTranslation } from 'react-i18next'

import { Button } from '@/components/ui/button'
import {
  DropdownMenu,
  DropdownMenuContent,
  DropdownMenuLabel,
  DropdownMenuRadioGroup,
  DropdownMenuRadioItem,
  DropdownMenuTrigger,
} from '@/components/ui/dropdown-menu'
import type { ThemePreference } from '@/lib/theme'
import { useThemeStore } from '@/lib/theme'

/**
 * Three-way theme choice: follow the OS, or pin light/dark. The trigger icon shows
 * the preference (not just the resolved colour) so "system" is visible at a glance.
 */
export function ThemeToggle() {
  const { t } = useTranslation()
  const preference = useThemeStore((s) => s.preference)
  const setPreference = useThemeStore((s) => s.setPreference)

  const Icon = preference === 'system' ? Monitor : preference === 'light' ? Sun : Moon

  return (
    <DropdownMenu>
      <DropdownMenuTrigger asChild>
        <Button variant="ghost" size="icon" aria-label={t('common.theme')}>
          <Icon aria-hidden className="size-4" />
        </Button>
      </DropdownMenuTrigger>
      <DropdownMenuContent align="end" className="min-w-44">
        <DropdownMenuLabel>{t('common.theme')}</DropdownMenuLabel>
        <DropdownMenuRadioGroup
          value={preference}
          onValueChange={(value) => setPreference(value as ThemePreference)}
        >
          <DropdownMenuRadioItem value="system">{t('common.themeSystem')}</DropdownMenuRadioItem>
          <DropdownMenuRadioItem value="light">{t('common.themeLight')}</DropdownMenuRadioItem>
          <DropdownMenuRadioItem value="dark">{t('common.themeDark')}</DropdownMenuRadioItem>
        </DropdownMenuRadioGroup>
      </DropdownMenuContent>
    </DropdownMenu>
  )
}
