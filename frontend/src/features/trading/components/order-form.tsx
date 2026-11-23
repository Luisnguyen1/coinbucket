import { Link } from '@tanstack/react-router'
import { ChevronDown, Loader2, Minus, Plus } from 'lucide-react'
import { useEffect, useMemo, useRef, useState } from 'react'
import { useTranslation } from 'react-i18next'
import { toast } from 'sonner'

import { Button } from '@/components/ui/button'
import { Input } from '@/components/ui/input'
import {
  Select,
  SelectContent,
  SelectItem,
  SelectTrigger,
  SelectValue,
} from '@/components/ui/select'
import {
  Tabs,
  TabsList,
  TabsTrigger,
} from '@/components/ui/tabs'
import { cn } from '@/lib/utils'

import { newIdempotencyKey, usePlaceOrder } from '../api/mutations'
import type {
  AssetBalance,
  OrderSide,
  OrderType,
  StpMode,
  TimeInForce,
  TradingFees,
  TradingPair,
} from '../api/types'
import { dec, feeEstimate, orderTotal, sizeByPercent } from '../lib/math'
import { useTerminalFormat } from '../lib/format'
import { orderErrorCopy, reasonCopy, type TFn } from './order-copy'
import { issueForField, validateOrderForm, type OrderFormInput } from '../lib/validation'

export type PriceFill = { price: string; nonce: number }

/** Wire order types (TradingEnumNames): "limit" | "market" | "stopLimit". */
const ORDER_TYPES = [
  { value: 'limit', labelKey: 'trading.form.typeLimit' },
  { value: 'market', labelKey: 'trading.form.typeMarket' },
  { value: 'stopLimit', labelKey: 'trading.form.typeStopLimit' },
] as const satisfies readonly { value: OrderType; labelKey: string }[]

const TIF_OPTIONS = [
  { value: 'gtc', labelKey: 'trading.form.tifGtc' },
  { value: 'ioc', labelKey: 'trading.form.tifIoc' },
  { value: 'fok', labelKey: 'trading.form.tifFok' },
] as const satisfies readonly { value: TimeInForce; labelKey: string }[]

/** STP mode → i18n key (wire words are camelCase: "cancelNewest", …). */
const STP_KEYS = {
  none: 'trading.form.stp_none',
  cancelNewest: 'trading.form.stp_cancelnewer',
  cancelOldest: 'trading.form.stp_cancelolder',
  cancelBoth: 'trading.form.stp_cancelboth',
} as const satisfies Record<StpMode, string>

const PERCENTS = [25, 50, 75, 100] as const

/**
 * Limit / Market / Stop-limit ticket with buy/sell sides, live balances,
 * tick/step-aware math, %-quick sizing, server-mirroring validation and
 * idempotent submission (fresh Idempotency-Key per gesture).
 */
export function OrderForm({
  pair,
  halted,
  balances,
  bestBid,
  bestAsk,
  fees,
  priceFill,
  isAuthenticated,
}: {
  pair: TradingPair
  halted: boolean
  /** Live balances (base + quote), refreshed by BalancesChanged. */
  balances: AssetBalance[] | undefined
  /** Market-order reference prices from the book. */
  bestBid: string | null
  bestAsk: string | null
  /** Fee schedule for the estimate line (maker for resting, taker for market). */
  fees: TradingFees | undefined
  /** Price clicked in the book: fills + focuses the price input. */
  priceFill: PriceFill | null
  isAuthenticated: boolean
}) {
  const { t } = useTranslation()
  const fmt = useTerminalFormat()
  const placeOrder = usePlaceOrder()
  // Copy helpers take runtime-composed keys (reason codes, issue keys).
  const tAny = t as unknown as TFn

  const [side, setSide] = useState<OrderSide>('buy')
  const [type, setType] = useState<OrderType>('limit')
  const [timeInForce, setTimeInForce] = useState<TimeInForce>('gtc')
  const [stp, setStp] = useState<StpMode>('none')
  const [showAdvanced, setShowAdvanced] = useState(false)
  const [price, setPrice] = useState('')
  const [quantity, setQuantity] = useState('')
  const [stopPrice, setStopPrice] = useState('')
  const [submitted, setSubmitted] = useState(false)

  const priceInputRef = useRef<HTMLInputElement>(null)

  const baseBalance = balances?.find((b) => b.assetCode === pair.baseAsset)
  const quoteBalance = balances?.find((b) => b.assetCode === pair.quoteAsset)
  const available = side === 'buy' ? quoteBalance?.available : baseBalance?.available

  // Book price click → fill + focus (nonce allows repeated clicks of the same
  // price). State adjusts during render (derived-state pattern) so the fill is
  // applied in the same commit as the click; focus happens in the effect below.
  const [appliedFillNonce, setAppliedFillNonce] = useState<number | null>(null)
  if (priceFill && priceFill.nonce !== appliedFillNonce) {
    setAppliedFillNonce(priceFill.nonce)
    setPrice(priceFill.price)
    if (type === 'market') setType('limit')
  }

  useEffect(() => {
    if (appliedFillNonce !== null) priceInputRef.current?.focus()
  }, [appliedFillNonce])

  const referencePrice = type === 'market' ? (side === 'buy' ? bestAsk : bestBid) : price
  const total = useMemo(
    () => (referencePrice && quantity ? orderTotal(referencePrice, quantity) : ''),
    [referencePrice, quantity],
  )
  /** Market orders take; resting limit orders make (unless they cross). Bps → fraction. */
  const feeRate = fees ? (type === 'market' ? fees.takerBps : fees.makerBps) / 10_000 : undefined
  const fee = total && feeRate !== undefined ? feeEstimate(total, feeRate) : ''

  const input: OrderFormInput = { side, type, timeInForce, stp, price, quantity, stopPrice }
  const issues = useMemo(
    () => validateOrderForm(input, pair),
    // eslint-disable-next-line react-hooks/exhaustive-deps -- the primitive fields below ARE the input
    [side, type, price, quantity, stopPrice, pair],
  )
  const showErrors = submitted || placeOrder.isError

  const disabled = halted || !isAuthenticated
  const pending = placeOrder.isPending

  function applyPercent(percent: number) {
    if (!available) return
    const sized = sizeByPercent({
      side,
      percent,
      available,
      price: referencePrice,
      stepSize: pair.stepSize,
    })
    if (sized) setQuantity(sized)
  }

  function stepPrice(direction: 1 | -1) {
    const current = dec(price) ?? dec('0')!
    const next = current.plus(dec(pair.tickSize)!.mul(direction))
    setPrice(next.lte(0) ? '' : next.toFixed())
  }

  function stepQuantity(direction: 1 | -1) {
    const current = dec(quantity) ?? dec('0')!
    const next = current.plus(dec(pair.stepSize)!.mul(direction))
    setQuantity(next.lte(0) ? '' : next.toFixed())
  }

  function handleSubmit(event: React.FormEvent) {
    event.preventDefault()
    setSubmitted(true)
    if (issues.length > 0 || disabled || pending) return

    placeOrder.mutate(
      {
        idempotencyKey: newIdempotencyKey(),
        // Wire contract (PlaceOrderRequest): nullable fields are sent as null,
        // and a market order must carry NO timeInForce/price/stopPrice (the
        // backend rejects it with Trading.MarketOrderFields otherwise).
        request: {
          pair: pair.symbol,
          side,
          type,
          timeInForce: type === 'market' ? null : timeInForce,
          quantity,
          price: type === 'market' ? null : price,
          stopPrice: type === 'stopLimit' ? stopPrice : null,
          stp: stp === 'none' ? null : stp,
          clientOrderId: null,
        },
      },
      {
        onSuccess: (result) => {
          if (result.reason) {
            toast.error(
              reasonCopy(result.reason, tAny, {
                required: total || quantity,
                available: available ?? '0',
                quote: pair.quoteAsset,
              }),
            )
          } else {
            toast.success(
              t('trading.toast.placed', {
                side: t(`trading.side.${side}`),
                quantity,
                base: pair.baseAsset,
              }),
            )
            setQuantity('')
          }
        },
        onError: (error) => {
          toast.error(orderErrorCopy(error, tAny))
        },
      },
    )
  }

  return (
    <form
      className="flex min-h-0 flex-col gap-2.5 p-3"
      onSubmit={handleSubmit}
      aria-label={t('trading.form.title')}
    >
      <Tabs value={type} onValueChange={(value) => setType(value as OrderType)}>
        <TabsList className="h-8 w-full bg-muted/70 p-0.5">
          {ORDER_TYPES.map(({ value, labelKey }) => (
            <TabsTrigger key={value} value={value} className="h-7 px-2 text-xs">
              {t(labelKey)}
            </TabsTrigger>
          ))}
        </TabsList>
      </Tabs>

      {/* Buy/Sell side toggle — direction colors are reserved for exactly this.
          The tinted thumb slides between the two halves (150ms, transform only). */}
      <div
        className="relative grid grid-cols-2 rounded-lg bg-muted p-1"
        role="group"
        aria-label={t('trading.form.sideLabel')}
      >
        <span
          aria-hidden
          className={cn(
            'absolute top-1 bottom-1 left-1 w-[calc(50%-0.25rem)] rounded-md transition-[transform,background-color] duration-150 ease-out motion-reduce:transition-none',
            side === 'buy' ? 'translate-x-0 bg-up/15' : 'translate-x-full bg-down/15',
          )}
        />
        {(['buy', 'sell'] as const).map((option) => (
          <button
            key={option}
            type="button"
            aria-pressed={side === option}
            onClick={() => setSide(option)}
            className={cn(
              'relative z-10 h-8 rounded-md text-sm font-semibold transition-colors duration-150',
              side === option && option === 'buy' && 'text-up',
              side === option && option === 'sell' && 'text-down',
              side !== option && 'text-muted-foreground hover:text-foreground',
            )}
          >
            {t(`trading.side.${option}`)}
          </button>
        ))}
      </div>

      <div className="flex items-center justify-between text-xs">
        <span className="text-muted-foreground">{t('trading.form.available')}</span>
        {isAuthenticated ? (
          <span className="font-medium tabular-nums">
            {available !== undefined
              ? `${fmt.amount(available, 6)} ${side === 'buy' ? pair.quoteAsset : pair.baseAsset}`
              : '—'}
          </span>
        ) : (
          <Link to="/login" className="text-link underline-offset-4 hover:underline">
            {t('nav.login')}
          </Link>
        )}
      </div>

      {type === 'stopLimit' && (
        <Field
          label={t('trading.form.stopPrice', { quote: pair.quoteAsset })}
          error={showErrors ? t0(issueForField(issues, 'stopPrice'), tAny) : undefined}
        >
          <UnitSuffix unit={pair.quoteAsset} />
          <Input
            value={stopPrice}
            onChange={(e) => setStopPrice(e.target.value)}
            inputMode="decimal"
            autoComplete="off"
            placeholder="0"
            aria-label={t('trading.form.stopPrice', { quote: pair.quoteAsset })}
            className="h-9 pr-11 text-right tabular-nums"
            aria-invalid={(showErrors && !!issueForField(issues, 'stopPrice')) || undefined}
            disabled={disabled}
          />
        </Field>
      )}

      {type !== 'market' ? (
        <Field
          label={t('trading.form.price', { quote: pair.quoteAsset })}
          error={showErrors ? t0(issueForField(issues, 'price'), tAny) : undefined}
        >
          <StepButtons
            onMinus={() => stepPrice(-1)}
            onPlus={() => stepPrice(1)}
            disabled={disabled}
            unit={pair.quoteAsset}
            downLabel={t('trading.form.stepDown')}
            upLabel={t('trading.form.stepUp')}
          />
          <Input
            ref={priceInputRef}
            value={price}
            onChange={(e) => setPrice(e.target.value)}
            inputMode="decimal"
            autoComplete="off"
            placeholder="0"
            aria-label={t('trading.form.price', { quote: pair.quoteAsset })}
            className="h-9 pr-[104px] text-right tabular-nums"
            aria-invalid={(showErrors && !!issueForField(issues, 'price')) || undefined}
            disabled={disabled}
          />
        </Field>
      ) : (
        <div className="flex items-center justify-between rounded-md bg-muted/50 px-2.5 py-2 text-xs">
          <span className="text-muted-foreground">
            {t('trading.form.marketHint', { quote: pair.quoteAsset })}
          </span>
          <span className="font-medium tabular-nums">
            {referencePrice ? `≈ ${fmt.amount(referencePrice, 8)}` : '—'}
          </span>
        </div>
      )}

      <Field
        label={t('trading.form.quantity', { base: pair.baseAsset })}
        error={showErrors ? t0(issueForField(issues, 'quantity'), tAny) : undefined}
      >
        <StepButtons
          onMinus={() => stepQuantity(-1)}
          onPlus={() => stepQuantity(1)}
          disabled={disabled}
          unit={pair.baseAsset}
          downLabel={t('trading.form.stepDown')}
          upLabel={t('trading.form.stepUp')}
        />
        <Input
          value={quantity}
          onChange={(e) => setQuantity(e.target.value)}
          inputMode="decimal"
          autoComplete="off"
          placeholder="0"
          aria-label={t('trading.form.quantity', { base: pair.baseAsset })}
          className="h-9 pr-[104px] text-right tabular-nums"
          aria-invalid={(showErrors && !!issueForField(issues, 'quantity')) || undefined}
          disabled={disabled}
        />
      </Field>

      <div
        className="grid grid-cols-4 gap-1.5"
        role="group"
        aria-label={t('trading.form.percentLabel')}
      >
        {PERCENTS.map((percent) => (
          <Button
            key={percent}
            type="button"
            size="sm"
            variant="outline"
            className="h-7 text-[11px] font-medium tabular-nums transition-colors hover:border-primary/40 hover:text-primary max-lg:h-11"
            disabled={disabled}
            onClick={() => applyPercent(percent)}
          >
            {percent}%
          </Button>
        ))}
      </div>

      {/* Quiet estimate breakdown: total + fee, never fighting the inputs. */}
      <div className="flex flex-col gap-1.5 border-t border-dashed pt-2.5 text-xs">
        <div className="flex items-center justify-between">
          <span className="text-muted-foreground">
            {t('trading.form.total', { quote: pair.quoteAsset })}
          </span>
          <span className="font-medium tabular-nums">{total ? fmt.amount(total, 2) : '—'}</span>
        </div>
        <div className="flex items-center justify-between">
          <span className="text-muted-foreground">{t('trading.form.fee')}</span>
          <span className="text-muted-foreground tabular-nums">
            {fee ? `≈ ${fmt.amount(fee, 4)}` : '—'}
          </span>
        </div>
        {showErrors && issueForField(issues, 'total') && (
          <p className="text-destructive" role="alert">
            {t0(issueForField(issues, 'total'), tAny)}
          </p>
        )}
      </div>

      {/* Advanced: time-in-force + STP, collapsed by default. */}
      <div>
        <button
          type="button"
          className="flex w-full items-center justify-between text-xs text-muted-foreground transition-colors hover:text-foreground"
          aria-expanded={showAdvanced}
          onClick={() => setShowAdvanced((open) => !open)}
        >
          {t('trading.form.advanced')}
          <ChevronDown
            aria-hidden
            className={cn('size-4 transition-transform duration-150', showAdvanced && 'rotate-180')}
          />
        </button>
        {showAdvanced && (
          <div className="mt-2 grid grid-cols-2 gap-2">
            <Select
              value={timeInForce}
              onValueChange={(value) => setTimeInForce(value as TimeInForce)}
            >
              <SelectTrigger className="h-8 text-xs" aria-label={t('trading.form.tif')}>
                <SelectValue />
              </SelectTrigger>
              <SelectContent>
                {TIF_OPTIONS.map(({ value, labelKey }) => (
                  <SelectItem key={value} value={value}>
                    {t(labelKey)}
                  </SelectItem>
                ))}
              </SelectContent>
            </Select>
            <Select value={stp} onValueChange={(value) => setStp(value as StpMode)}>
              <SelectTrigger className="h-8 text-xs" aria-label={t('trading.form.stp')}>
                <SelectValue />
              </SelectTrigger>
              <SelectContent>
                {(Object.keys(STP_KEYS) as StpMode[]).map((mode) => (
                  <SelectItem key={mode} value={mode}>
                    {t(STP_KEYS[mode])}
                  </SelectItem>
                ))}
              </SelectContent>
            </Select>
          </div>
        )}
      </div>

      {halted ? (
        <Button type="submit" disabled className="h-10 text-sm font-semibold">
          {t('trading.form.haltedSubmit')}
        </Button>
      ) : !isAuthenticated ? (
        // Logged out: the CTA navigates to login instead of sitting dead-disabled.
        <Link
          to="/login"
          className={cn(
            'flex h-10 items-center justify-center rounded-md text-sm font-semibold transition-[filter,transform] hover:brightness-110 active:scale-[0.99] motion-reduce:transition-none motion-reduce:active:scale-none',
            side === 'buy'
              ? 'bg-up text-[oklch(0.16_0.05_158)]'
              : 'bg-down text-[oklch(0.985_0.002_250)]',
          )}
        >
          {t('trading.form.loginToTrade')}
        </Link>
      ) : (
        <Button
          type="submit"
          disabled={pending}
          className={cn(
            'h-10 text-sm font-semibold transition-[filter,transform] duration-150 hover:brightness-110 active:scale-[0.98] motion-reduce:transition-none motion-reduce:active:scale-none',
            side === 'buy'
              ? 'bg-up text-[oklch(0.16_0.05_158)]'
              : 'bg-down text-[oklch(0.985_0.002_250)]',
          )}
        >
          {pending && <Loader2 aria-hidden className="size-4 animate-spin" />}
          {t(`trading.form.submit_${side}`, { base: pair.baseAsset })}
        </Button>
      )}
    </form>
  )
}

function Field({
  label,
  error,
  children,
}: {
  label: string
  error: string | undefined
  children: React.ReactNode
}) {
  return (
    <label className="flex flex-col gap-1 text-xs">
      <span className="text-muted-foreground">{label}</span>
      <div className="relative">{children}</div>
      {error && (
        <span className="text-destructive" role="alert">
          {error}
        </span>
      )}
    </label>
  )
}

/** Quiet unit tag pinned inside the right edge of an input (no steppers). */
function UnitSuffix({ unit }: { unit: string }) {
  return (
    <span className="pointer-events-none absolute inset-y-0 right-2.5 z-10 flex items-center text-[10px] font-medium tracking-wide text-muted-foreground">
      {unit}
    </span>
  )
}

/** Unit label + tick steppers sharing the input's right edge. */
function StepButtons({
  onMinus,
  onPlus,
  disabled,
  unit,
  downLabel,
  upLabel,
}: {
  onMinus: () => void
  onPlus: () => void
  disabled: boolean
  unit: string
  downLabel: string
  upLabel: string
}) {
  return (
    <span className="absolute inset-y-0 right-1 z-10 flex items-center gap-0.5">
      <span className="pr-0.5 text-[10px] font-medium tracking-wide text-muted-foreground">
        {unit}
      </span>
      <span aria-hidden className="h-4 w-px bg-border" />
      <button
        type="button"
        aria-label={downLabel}
        disabled={disabled}
        onClick={onMinus}
        className="flex size-6 items-center justify-center rounded text-muted-foreground transition-colors hover:bg-accent hover:text-foreground disabled:pointer-events-none disabled:opacity-40 max-lg:size-7"
      >
        <Minus aria-hidden className="size-3" />
      </button>
      <button
        type="button"
        aria-label={upLabel}
        disabled={disabled}
        onClick={onPlus}
        className="flex size-6 items-center justify-center rounded text-muted-foreground transition-colors hover:bg-accent hover:text-foreground disabled:pointer-events-none disabled:opacity-40 max-lg:size-7"
      >
        <Plus aria-hidden className="size-3" />
      </button>
    </span>
  )
}

function t0(issue: { key: string; values?: Record<string, string | number> } | undefined, t: TFn) {
  if (!issue) return undefined
  return t(issue.key, issue.values)
}
