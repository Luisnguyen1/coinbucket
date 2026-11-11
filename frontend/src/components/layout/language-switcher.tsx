import { Check, Globe } from 'lucide-react'
import { useTranslation } from 'react-i18next'

import { Button } from '@/components/ui/button'
import {
  DropdownMenu,
  DropdownMenuContent,
  DropdownMenuRadioGroup,
  DropdownMenuRadioItem,
  DropdownMenuTrigger,
} from '@/components/ui/dropdown-menu'
import {
  changeAppLanguage,
  LANGUAGE_NAMES,
  SUPPORTED_LANGUAGES,
  type AppLanguage,
} from '@/lib/i18n'

/** VI/EN quick switch; persists the choice to localStorage ('cb:lang'). */
export function LanguageSwitcher() {
  const { t, i18n } = useTranslation()
  const current = i18n.language.startsWith('en') ? 'en' : 'vi'

  return (
    <DropdownMenu>
      <DropdownMenuTrigger asChild>
        <Button variant="ghost" size="icon" aria-label={t('common.language')}>
          <Globe className="size-4" />
        </Button>
      </DropdownMenuTrigger>
      <DropdownMenuContent align="end" className="min-w-[10rem]">
        <DropdownMenuRadioGroup
          value={current}
          onValueChange={(value) => void changeAppLanguage(value as AppLanguage)}
        >
          {SUPPORTED_LANGUAGES.map((language) => (
            <DropdownMenuRadioItem key={language} value={language}>
              {LANGUAGE_NAMES[language]}
            </DropdownMenuRadioItem>
          ))}
        </DropdownMenuRadioGroup>
      </DropdownMenuContent>
    </DropdownMenu>
  )
}

/** Footer variant: plain text buttons instead of a dropdown. */
export function LanguageInlineSwitcher({ className }: { className?: string }) {
  const { i18n } = useTranslation()
  const current = i18n.language.startsWith('en') ? 'en' : 'vi'

  return (
    <span className={className}>
      {SUPPORTED_LANGUAGES.map((language, index) => (
        <span key={language} className="flex items-center gap-1.5">
          {index > 0 && (
            <span aria-hidden className="text-muted-foreground">
              ·
            </span>
          )}
          <button
            type="button"
            onClick={() => void changeAppLanguage(language)}
            aria-current={current === language || undefined}
            className={
              current === language
                ? 'text-sm font-medium text-foreground'
                : 'text-sm text-muted-foreground transition-colors hover:text-foreground'
            }
          >
            {LANGUAGE_NAMES[language]}
          </button>
          {current === language && <Check aria-hidden className="size-3 text-primary" />}
        </span>
      ))}
    </span>
  )
}
