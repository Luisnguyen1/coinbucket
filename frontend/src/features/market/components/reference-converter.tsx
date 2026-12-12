import { ArrowLeftRight, Calculator, Info } from 'lucide-react'
import { useState } from 'react'
import { useTranslation } from 'react-i18next'

import { Card, CardContent, CardHeader, CardTitle } from '@/components/ui/card'
import { Input } from '@/components/ui/input'
import { Label } from '@/components/ui/label'
import {
  CURRENCY_SYMBOLS,
  DISPLAY_CURRENCIES,
  currentFxRates,
  useCurrencyStore,
  useDisplayCurrency,
  type DisplayCurrency,
} from '@/lib/currency'
import { formatPrice } from '@/lib/format'
import { localeOf } from '@/lib/i18n'
import { cn } from '@/lib/utils'

import { CoinIcon } from './coin-icon'

export type ReferenceConverterCoin = {
  slug: string
  symbol: string
  name: string
  price: number
  imageUrl?: string | null
}

/** Canonical editing string: dot decimals, no grouping, trailing zeros trimmed. */
function canonical(value: number, digits: number): string {
  if (!Number.isFinite(value) || value <= 0) return '0'
  return String(Number(value.toFixed(digits)))
}

/**
 * Reads a typed amount in either locale. The last '.' or ',' wins as the decimal
 * separator; every other separator is grouping, so "69.386,37" and "69,386.37" both parse.
 */
function parseAmount(text: string): number {
  const clean = text.replace(/[^\d.,-]/g, '')
  if (clean === '') return Number.NaN
  const lastComma = clean.lastIndexOf(',')
  const lastDot = clean.lastIndexOf('.')
  const decimalAt = Math.max(lastComma, lastDot)
  if (decimalAt === -1) return Number(clean)
  const head = clean.slice(0, decimalAt).replace(/[.,]/g, '')
  const tail = clean.slice(decimalAt + 1).replace(/[.,]/g, '')
  return Number(`${head}.${tail}`)
}

/**
 * Two-way informational snapshot converter between a coin and USD/VND/EUR using
 * the active display FX rates. Read-only reference tool — never a live quote.
 * Amounts render with the active locale's separators; editing switches to plain decimals.
 */
export function ReferenceConverter({ coin }: { coin: ReferenceConverterCoin }) {
  const { t, i18n } = useTranslation()
  const globalCurrency = useDisplayCurrency()
  useCurrencyStore((s) => s.fxVersion)
  const rates = currentFxRates()
  const locale = localeOf(i18n.language)

  const [selectedCurrency, setSelectedCurrency] = useState<DisplayCurrency | null>(null)
  const currency = selectedCurrency ?? globalCurrency
  const rate = rates[currency]

  const [lastEdited, setLastEdited] = useState<'coin' | 'fiat'>('coin')
  const [focus, setFocus] = useState<'coin' | 'fiat' | null>(null)
  const [coinRaw, setCoinRaw] = useState('1')
  const [fiatRaw, setFiatRaw] = useState(() => canonical(coin.price * rate, 2))

  const symbol = coin.symbol.toUpperCase()
  const parsedCoin = parseAmount(coinRaw)
  const parsedFiat = parseAmount(fiatRaw)

  const coinValue =
    lastEdited === 'coin'
      ? parsedCoin
      : Number.isFinite(parsedFiat) && parsedFiat >= 0 && coin.price > 0 && rate > 0
        ? parsedFiat / (coin.price * rate)
        : Number.NaN

  const fiatValue =
    lastEdited === 'fiat'
      ? parsedFiat
      : Number.isFinite(parsedCoin) && parsedCoin >= 0 && coin.price > 0
        ? parsedCoin * coin.price * rate
        : Number.NaN

  const display = (value: number, maxFractionDigits: number) =>
    Number.isFinite(value)
      ? new Intl.NumberFormat(locale, { maximumFractionDigits: maxFractionDigits }).format(value)
      : ''

  const displayedCoin = focus === 'coin' ? coinRaw : display(coinValue, 8)

  const displayedFiat =
    focus === 'fiat'
      ? fiatRaw
      : display(
          fiatValue,
          currency === 'VND' ? 0 : Number.isFinite(fiatValue) && fiatValue < 1 ? 6 : 2,
        )

  const handleCoinChange = (next: string) => {
    setLastEdited('coin')
    setCoinRaw(next)
  }

  const handleFiatChange = (next: string) => {
    setLastEdited('fiat')
    setFiatRaw(next)
  }

  const handleCurrencyChange = (nextCurrency: DisplayCurrency) => {
    setSelectedCurrency(nextCurrency)
    // Preserve coin quantity as the anchor when switching fiat units so the conversion stays intuitive.
    const anchorCoin =
      lastEdited === 'coin'
        ? parsedCoin
        : Number.isFinite(parsedFiat) && coin.price > 0 && rate > 0
          ? parsedFiat / (coin.price * rate)
          : 1
    if (lastEdited === 'fiat' && Number.isFinite(anchorCoin)) {
      setCoinRaw(canonical(anchorCoin, 8))
      setLastEdited('coin')
    }
  }

  const unitPriceInCurrency = coin.price > 0 ? coin.price * rate : null

  return (
    <Card className="enter-up">
      <CardHeader className="flex-row flex-wrap items-start justify-between gap-3">
        <div className="flex flex-col gap-1">
          <CardTitle className="flex items-center gap-2 text-base">
            <Calculator aria-hidden className="size-4 text-primary" />
            {t('market.converter.title')}
          </CardTitle>
        </div>

        <div
          role="group"
          aria-label={t('common.currency')}
          className="inline-flex rounded-lg border bg-muted/40 p-0.5"
        >
          {DISPLAY_CURRENCIES.map((code) => {
            const active = currency === code
            return (
              <button
                key={code}
                type="button"
                aria-pressed={active}
                onClick={() => handleCurrencyChange(code)}
                className={cn(
                  'rounded-md px-2.5 py-1 text-xs font-medium transition-colors',
                  active
                    ? 'bg-primary text-primary-foreground'
                    : 'text-muted-foreground hover:text-foreground',
                )}
              >
                {code}
              </button>
            )
          })}
        </div>
      </CardHeader>

      <CardContent className="flex flex-col gap-4">
        <div className="grid items-end gap-3 sm:grid-cols-[1fr_auto_1fr]">
          <div className="flex flex-col gap-1.5">
            <Label htmlFor={`conv-coin-${coin.slug}`} className="text-xs text-muted-foreground">
              {t('market.converter.coinAmount', { symbol })}
            </Label>
            <div className="relative flex items-center">
              <span className="pointer-events-none absolute left-3 flex items-center gap-1.5">
                <CoinIcon
                  src={coin.imageUrl ?? null}
                  symbol={coin.symbol}
                  slug={coin.slug}
                  className="size-4"
                />
                <span className="text-xs font-semibold text-muted-foreground">{symbol}</span>
              </span>
              <Input
                id={`conv-coin-${coin.slug}`}
                type="text"
                inputMode="decimal"
                value={displayedCoin}
                onFocus={() => {
                  setFocus('coin')
                  setCoinRaw(canonical(coinValue, 8))
                }}
                onBlur={() => setFocus(null)}
                onChange={(e) => handleCoinChange(e.target.value)}
                className="pl-20 text-right font-medium tabular-nums"
              />
            </div>
          </div>

          <div className="hidden h-9 items-center justify-center sm:flex" aria-hidden>
            <span className="flex size-8 items-center justify-center rounded-full border bg-muted/40 text-muted-foreground">
              <ArrowLeftRight className="size-3.5" />
            </span>
          </div>

          <div className="flex flex-col gap-1.5">
            <Label htmlFor={`conv-fiat-${coin.slug}`} className="text-xs text-muted-foreground">
              {t('market.converter.fiatAmount', { currency })}
            </Label>
            <div className="relative flex items-center">
              <span className="pointer-events-none absolute left-3 flex items-center gap-1 text-xs font-semibold text-muted-foreground">
                <span>{CURRENCY_SYMBOLS[currency]}</span>
                <span>{currency}</span>
              </span>
              <Input
                id={`conv-fiat-${coin.slug}`}
                type="text"
                inputMode="decimal"
                value={displayedFiat}
                onFocus={() => {
                  setFocus('fiat')
                  setFiatRaw(canonical(fiatValue, currency === 'VND' ? 0 : 6))
                }}
                onBlur={() => setFocus(null)}
                onChange={(e) => handleFiatChange(e.target.value)}
                className="pl-20 text-right font-medium tabular-nums"
              />
            </div>
          </div>
        </div>

        <div className="flex flex-wrap items-center justify-between gap-2 rounded-lg border bg-muted/25 px-3 py-2 text-xs text-muted-foreground">
          <span className="tabular-nums">
            1 {symbol} ≈{' '}
            <strong className="font-semibold text-foreground">
              {unitPriceInCurrency != null ? formatPrice(unitPriceInCurrency, currency, locale) : '—'}
            </strong>
          </span>
          
        </div>

        <p className="flex items-start gap-2 text-xs leading-relaxed text-muted-foreground">
          <Info aria-hidden className="mt-0.5 size-3.5 shrink-0 text-primary" />
          <span>{t('market.converter.referenceNote')}</span>
        </p>
      </CardContent>
    </Card>
  )
}
