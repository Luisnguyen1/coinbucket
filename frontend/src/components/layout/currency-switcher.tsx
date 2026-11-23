import { ChevronDown } from 'lucide-react'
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
  CURRENCY_SYMBOLS,
  DISPLAY_CURRENCIES,
  useCurrencyStore,
  useDisplayCurrency,
  type DisplayCurrency,
} from '@/lib/currency'

/** USD/VND/EUR display currency; persists the choice to localStorage ('cb:currency'). */
export function CurrencySwitcher() {
  const { t } = useTranslation()
  const currency = useDisplayCurrency()
  const setCurrency = useCurrencyStore((s) => s.setCurrency)

  return (
    <DropdownMenu>
      <DropdownMenuTrigger asChild>
        <Button variant="ghost" size="sm" className="gap-1 px-2" aria-label={t('common.currency')}>
          <span className="text-xs font-semibold tabular-nums">{currency}</span>
          <ChevronDown aria-hidden className="size-3.5 text-muted-foreground" />
        </Button>
      </DropdownMenuTrigger>
      <DropdownMenuContent align="end" className="min-w-[10rem]">
        <DropdownMenuRadioGroup
          value={currency}
          onValueChange={(value) => setCurrency(value as DisplayCurrency)}
        >
          {DISPLAY_CURRENCIES.map((code) => (
            <DropdownMenuRadioItem key={code} value={code}>
              <span className="font-medium">{code}</span>
              <span aria-hidden className="text-muted-foreground">
                {CURRENCY_SYMBOLS[code]}
              </span>
            </DropdownMenuRadioItem>
          ))}
        </DropdownMenuRadioGroup>
      </DropdownMenuContent>
    </DropdownMenu>
  )
}
