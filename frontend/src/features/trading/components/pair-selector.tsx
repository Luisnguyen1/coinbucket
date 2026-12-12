import { Link, useNavigate } from '@tanstack/react-router'
import { ChevronDown, Search, Star } from 'lucide-react'
import { useMemo, useState } from 'react'
import { useTranslation } from 'react-i18next'

import { Button } from '@/components/ui/button'
import {
  Command,
  CommandEmpty,
  CommandInput,
  CommandItem,
  CommandList,
} from '@/components/ui/command'
import { Dialog, DialogContent, DialogDescription, DialogTitle } from '@/components/ui/dialog'
import type { PairTicker, TradingPair } from '../api/types'
import { decimalsOfIncrement, percentOf } from '../lib/math'
import { useAllPairTickers, useTradingPairs } from '../hooks/use-trading-queries'
import { useFavoritePairs } from '../hooks/use-favorite-pairs'
import { formatDecimal } from '@/lib/format'
import { cn } from '@/lib/utils'
import { AssetIcon } from './asset-icon'

/** Change cell: green/red by sign, dot-decimals both languages (house convention). */
function ChangeCell({ changePercent }: { changePercent: number | null }) {
  // Wire value is already on the percent scale ("1.5" = +1.5%) — no ×100 here.
  if (changePercent === null) return <span className="text-muted-foreground">Chưa có</span>
  return (
    <span
      className={cn(
        'tabular-nums',
        changePercent > 0 ? 'text-up' : changePercent < 0 ? 'text-down' : null,
      )}
    >
      {changePercent > 0 ? '+' : ''}
      {formatDecimal(changePercent, 2)}%
    </span>
  )
}

function matchKey(pair: TradingPair) {
  return `${pair.symbol} ${pair.baseAsset} ${pair.quoteAsset}`.toLowerCase()
}

/** Favorites first (in star order), then the rest — stable for equal ranks. */
function withFavoritesFirst(
  rows: { pair: TradingPair; ticker: PairTicker | undefined }[],
  favorites: string[],
) {
  if (favorites.length === 0) return rows
  const rank = new Map(favorites.map((symbol, index) => [symbol, index]))
  return [...rows].sort(
    (a, b) =>
      (rank.get(a.pair.symbol) ?? Number.MAX_SAFE_INTEGER) -
      (rank.get(b.pair.symbol) ?? Number.MAX_SAFE_INTEGER),
  )
}

/**
 * Pair picker in two layouts sharing one list: the ≥xl sidebar (search + rows)
 * and the <xl ticker-bar dropdown (command palette dialog). Rows show live
 * lastPrice + 24h change from the all-pairs ticker query (patched by the hub).
 */
export function PairSelector({
  activePair,
  variant,
}: {
  activePair: string
  variant: 'sidebar' | 'dropdown'
}) {
  const { t } = useTranslation()
  const pairsQuery = useTradingPairs()
  const tickersQuery = useAllPairTickers()
  const tickers = tickersQuery.data

  const rows = useMemo(() => {
    const pairs = pairsQuery.data ?? []
    return pairs.map((pair) => ({ pair, ticker: tickers?.[pair.symbol] }))
  }, [pairsQuery.data, tickers])

  if (variant === 'dropdown') {
    return <PairDropdown activePair={activePair} rows={rows} />
  }

  return (
    <div className="flex min-h-0 flex-col" aria-label={t('trading.pairs.label')}>
      <SidebarList activePair={activePair} rows={rows} />
    </div>
  )
}

/** Sidebar variant: searchable list, starred pairs pinned to the top. */
function SidebarList({
  activePair,
  rows,
}: {
  activePair: string
  rows: { pair: TradingPair; ticker: PairTicker | undefined }[]
}) {
  const { t } = useTranslation()
  const { favorites } = useFavoritePairs()
  const [query, setQuery] = useState('')
  const filtered = useMemo(() => {
    const q = query.trim().toLowerCase()
    const base = q ? rows.filter(({ pair }) => matchKey(pair).includes(q)) : rows
    return withFavoritesFirst(base, favorites)
  }, [rows, query, favorites])

  return (
    <>
      <div className="flex items-center gap-2 border-b px-3 py-2">
        <Search aria-hidden className="size-4 shrink-0 text-muted-foreground" />
        <input
          type="search"
          value={query}
          onChange={(event) => setQuery(event.target.value)}
          placeholder={t('trading.pairs.search')}
          aria-label={t('trading.pairs.search')}
          className="w-full bg-transparent text-sm outline-hidden placeholder:text-muted-foreground"
        />
      </div>
      <nav className="min-h-0 flex-1 overflow-y-auto py-1" aria-label={t('trading.pairs.label')}>
        {filtered.length === 0 ? (
          <p className="px-3 py-6 text-center text-xs text-muted-foreground">
            {t('trading.pairs.empty')}
          </p>
        ) : (
          filtered.map(({ pair, ticker }) => (
            <PairRow
              key={pair.symbol}
              pair={pair}
              ticker={ticker}
              active={pair.symbol === activePair}
            />
          ))
        )}
      </nav>
    </>
  )
}

function PairRow({
  pair,
  ticker,
  active,
}: {
  pair: TradingPair
  ticker: PairTicker | undefined
  active: boolean
}) {
  const { t } = useTranslation()
  const { favorites, toggleFavorite } = useFavoritePairs()
  const favorite = favorites.includes(pair.symbol)
  const priceDecimals = decimalsOfIncrement(pair.tickSize)
  const price = ticker?.lastPrice ? Number(ticker.lastPrice).toFixed(priceDecimals) : null

  return (
    <div
      className={cn(
        'group relative flex items-center gap-2 px-3 py-1.5 pr-1 text-xs transition-colors hover:bg-accent',
        active && 'bg-accent',
      )}
    >
      <AssetIcon asset={pair.baseAsset} className="size-4" />
      <span className="flex min-w-0 flex-1 items-baseline gap-1 truncate">
        <span className="font-medium">{pair.baseAsset}</span>
        <span className="text-muted-foreground">/{pair.quoteAsset}</span>
        {pair.status === 'halted' && (
          <span className="ml-1 shrink-0 rounded bg-warning/15 px-1 py-px text-[10px] text-warning">
            {t('trading.pair.haltedTag')}
          </span>
        )}
      </span>
      <span className="flex shrink-0 items-baseline gap-2">
        <span className="tabular-nums">{price ?? '—'}</span>
        <ChangeCell changePercent={ticker ? percentOf(ticker.changePercent) : null} />
      </span>
      <button
        type="button"
        aria-pressed={favorite}
        aria-label={t(
          favorite ? 'trading.pairs.favoriteRemove' : 'trading.pairs.favoriteAdd',
        )}
        onClick={() => toggleFavorite(pair.symbol)}
        className={cn(
          'relative z-20 flex size-6 shrink-0 items-center justify-center rounded text-muted-foreground transition-[opacity,color] duration-150 hover:text-link focus-visible:opacity-100 focus-visible:outline-none group-hover:opacity-100',
          favorite ? 'text-link opacity-100' : 'opacity-0',
        )}
      >
        <Star aria-hidden className={cn('size-3.5', favorite && 'fill-current')} />
      </button>
      {/* Stretched link: the whole row navigates, the star stays clickable above it. */}
      <Link
        to="/trade/$pair"
        params={{ pair: pair.symbol }}
        aria-current={active ? 'page' : undefined}
        className="absolute inset-0 z-10 rounded-sm focus-visible:outline-none focus-visible:ring-[3px] focus-visible:ring-ring/50"
      >
        <span className="sr-only">
          {pair.baseAsset}/{pair.quoteAsset}
        </span>
      </Link>
    </div>
  )
}

/** Dropdown variant: button opens a searchable command palette (dialog). */
function PairDropdown({
  activePair,
  rows,
}: {
  activePair: string
  rows: { pair: TradingPair; ticker: PairTicker | undefined }[]
}) {
  const { t } = useTranslation()
  const navigate = useNavigate()
  const { favorites } = useFavoritePairs()
  const [open, setOpen] = useState(false)
  const active = rows.find((row) => row.pair.symbol === activePair)?.pair
  const sorted = useMemo(() => withFavoritesFirst(rows, favorites), [rows, favorites])

  return (
    <>
      <Button
        variant="ghost"
        size="sm"
        className="gap-1.5 px-2 font-semibold"
        aria-label={t('trading.pairs.select')}
        onClick={() => setOpen(true)}
      >
        {active && <AssetIcon asset={active.baseAsset} className="size-4" />}
        {active ? `${active.baseAsset}/${active.quoteAsset}` : activePair.toUpperCase()}
        <ChevronDown aria-hidden className="size-4 text-muted-foreground" />
      </Button>

      <Dialog open={open} onOpenChange={setOpen}>
        <DialogContent className="max-w-md gap-0 overflow-hidden p-0">
          <DialogTitle className="sr-only">{t('trading.pairs.select')}</DialogTitle>
          <DialogDescription className="sr-only">{t('trading.pairs.selectHint')}</DialogDescription>
          <Command label={t('trading.pairs.select')}>
            <CommandInput placeholder={t('trading.pairs.search')} />
            <CommandList>
              <CommandEmpty>{t('trading.pairs.empty')}</CommandEmpty>
              {sorted.map(({ pair, ticker }) => (
                <CommandItem
                  key={pair.symbol}
                  value={matchKey(pair)}
                  onSelect={() => {
                    setOpen(false)
                    void navigate({ to: '/trade/$pair', params: { pair: pair.symbol } })
                  }}
                >
                  <span className="flex w-full items-center gap-2">
                    <AssetIcon asset={pair.baseAsset} className="size-4" />
                    <span className="flex items-baseline gap-1">
                      <span className="font-medium">{pair.baseAsset}</span>
                      <span className="text-muted-foreground">/{pair.quoteAsset}</span>
                    </span>
                    {favorites.includes(pair.symbol) && (
                      <Star aria-hidden className="size-3 fill-link text-link" />
                    )}
                    <span className="ml-auto flex items-baseline gap-2">
                      <span className="text-xs tabular-nums">
                        {ticker?.lastPrice
                          ? Number(ticker.lastPrice).toFixed(decimalsOfIncrement(pair.tickSize))
                          : '—'}
                      </span>
                      <ChangeCell changePercent={ticker ? percentOf(ticker.changePercent) : null} />
                    </span>
                  </span>
                </CommandItem>
              ))}
            </CommandList>
          </Command>
        </DialogContent>
      </Dialog>
    </>
  )
}
