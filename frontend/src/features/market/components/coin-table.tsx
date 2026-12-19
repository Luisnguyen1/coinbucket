import { Link } from '@tanstack/react-router'
import { ArrowDown, ArrowUp, ArrowUpDown, Check, GitCompareArrows, SearchX, Star } from 'lucide-react'
import { useTranslation } from 'react-i18next'
import type { ReactNode } from 'react'

import { Button } from '@/components/ui/button'
import { Skeleton } from '@/components/ui/skeleton'
import {
  Table,
  TableBody,
  TableCell,
  TableHead,
  TableHeader,
  TableRow,
} from '@/components/ui/table'
import type { CoinSort, CoinSummary } from '@/lib/api/types'
import { EMPTY, useFormat } from '@/lib/format'
import { cn } from '@/lib/utils'

import { CoinIcon } from './coin-icon'
import { LivePrice } from './live-price'
import { PriceChange } from './price-change'
import { Sparkline } from './sparkline'
import { WatchButton } from './watch-button'

type SortableColumn = 'rank' | 'price' | 'change' | 'marketCap' | 'volume'

/** Clicking a header cycles to this sort; price/change toggle between desc and asc. */
function nextSort(column: SortableColumn, current: CoinSort): CoinSort {
  switch (column) {
    case 'rank':
      return 'rank'
    case 'price':
      return current === 'price_desc' ? 'price_asc' : 'price_desc'
    case 'change':
      return current === 'change_desc' ? 'change_asc' : 'change_desc'
    case 'marketCap':
      return 'market_cap_desc'
    case 'volume':
      return 'volume_desc'
  }
}

function sortDirection(column: SortableColumn, sort: CoinSort): 'asc' | 'desc' | null {
  const map: Record<SortableColumn, Partial<Record<CoinSort, 'asc' | 'desc'>>> = {
    rank: { rank: 'asc' },
    price: { price_desc: 'desc', price_asc: 'asc' },
    change: { change_desc: 'desc', change_asc: 'asc' },
    marketCap: { market_cap_desc: 'desc' },
    volume: { volume_desc: 'desc' },
  }
  return map[column][sort] ?? null
}

type CoinTableProps = {
  coins: CoinSummary[]
  isLoading?: boolean
  /** Omit to render static (non-sortable) headers, e.g. on the watchlist page. */
  sort?: CoinSort
  onSortChange?: (sort: CoinSort) => void
  /** When provided, a star column is shown (logged in OR guest with local stars). */
  watchedSlugs?: Set<string>
  /** Render the stars as static marks instead of toggles (guest read-only view, WCH-002). */
  watchDisabled?: boolean
  /**
   * 7-day close series by slug (see `useSparklines`). When provided, a quiet
   * trend column is rendered after the numeric columns; coins without a usable
   * series simply show an em dash.
   */
  sparklines?: Record<string, number[]>
  /** When both are provided, renders a quick-compare toggle column (max 4 coins by default). */
  selectedCompareSlugs?: Set<string>
  onToggleCompare?: (slug: string) => void
  maxCompare?: number
  /** Number of rows before current page, e.g. (page - 1) * pageSize. */
  rowOffset?: number
  /** Pin the header under the app bar — only for tables that scroll with the page. */
  stickyHeader?: boolean
}

export function CoinTable({
  coins,
  isLoading,
  sort,
  onSortChange,
  watchedSlugs,
  watchDisabled,
  sparklines,
  selectedCompareSlugs,
  onToggleCompare,
  maxCompare = 4,
  rowOffset = 0,
  stickyHeader = false,
}: CoinTableProps) {
  const { t } = useTranslation()
  const { compactCurrency } = useFormat()
  const showWatch = watchedSlugs !== undefined
  const showSpark = sparklines !== undefined
  const showCompare = selectedCompareSlugs !== undefined && onToggleCompare !== undefined
  const columnCount = (showWatch ? 1 : 0) + 6 + (showSpark ? 1 : 0) + (showCompare ? 1 : 0)

  const header = (column: SortableColumn, label: ReactNode, className?: string) => {
    if (!sort || !onSortChange) return <TableHead className={className}>{label}</TableHead>
    const direction = sortDirection(column, sort)
    const Icon = direction === 'asc' ? ArrowUp : direction === 'desc' ? ArrowDown : ArrowUpDown
    return (
      <TableHead
        className={className}
        aria-sort={direction === 'asc' ? 'ascending' : direction === 'desc' ? 'descending' : 'none'}
      >
        <button
          type="button"
          onClick={() => onSortChange(nextSort(column, sort))}
          className={cn(
            'inline-flex items-center gap-1 transition-colors duration-150 hover:text-foreground',
            direction && 'text-foreground',
          )}
        >
          {label}
          <Icon aria-hidden className={cn('size-3', !direction && 'opacity-40')} />
        </button>
      </TableHead>
    )
  }

  /**
   * One compare button, rendered twice: inside the name cell below `md` (where a
   * 5th column would overflow 390px) and in its own column from `md` up. Never hidden.
   */
  const compareButton = (
    coin: CoinSummary,
    selected: boolean,
    disabled: boolean,
    className?: string,
  ) => (
    <Button
      type="button"
      variant={selected ? 'default' : 'outline'}
      size="sm"
      disabled={disabled}
      aria-pressed={selected}
      aria-label={t(selected ? 'market.compare.remove' : 'market.compare.add', { name: coin.name })}
      title={
        disabled
          ? t('market.compare.maxReached', { max: maxCompare })
          : t('market.compare.column')
      }
      onClick={(e) => {
        e.stopPropagation()
        onToggleCompare?.(coin.slug)
      }}
      // The visible control stays 28 px, but the hit area reaches ~44 px (mobile tap target).
      className={cn(
        'relative size-7 shrink-0 p-0 after:absolute after:-inset-2 after:content-[\'\'] md:size-8 md:after:-inset-1',
        className,
      )}
    >
      {selected ? (
        <Check aria-hidden className="size-3.5" />
      ) : (
        <GitCompareArrows aria-hidden className="size-3.5" />
      )}
    </Button>
  )

  return (
    <Table
      className="max-sm:table-fixed"
      containerClassName={stickyHeader ? 'overflow-x-clip' : undefined}
    >
      <TableHeader className={stickyHeader ? 'sticky top-14 z-10 bg-card' : undefined}>
        <TableRow className="hover:bg-transparent">
          {showWatch && (
            <TableHead className="w-9 pl-2 pr-0 sm:w-10 sm:px-3" aria-label={t('market.table.watchColumn')} />
          )}
          {header('rank', '#', 'hidden w-12 sm:table-cell')}
          <TableHead>{t('market.columns.name')}</TableHead>
          {header('price', t('market.columns.price'), 'text-right max-sm:w-24 [&>button]:ml-auto')}
          {header(
            'change',
            <>
              <span className="sm:hidden">24h</span>
              <span className="hidden sm:inline">{t('market.columns.change24h')}</span>
            </>,
            'text-right max-sm:w-16 [&>button]:ml-auto',
          )}
          {header(
            'marketCap',
            t('market.columns.marketCap'),
            'hidden text-right md:table-cell [&>button]:ml-auto',
          )}
          {header(
            'volume',
            t('market.columns.volume24h'),
            'hidden text-right lg:table-cell [&>button]:ml-auto',
          )}
          {showSpark && (
            <TableHead
              aria-label={t('market.columns.sparkline')}
              className="hidden w-[136px] lg:table-cell"
            />
          )}
          {showCompare && (
            <TableHead className="hidden w-10 md:table-cell" aria-label={t('market.compare.column')} />
          )}
        </TableRow>
      </TableHeader>
      <TableBody>
        {isLoading && coins.length === 0
          ? Array.from({ length: 10 }, (_, i) => (
              <TableRow key={i} className="hover:bg-transparent">
                {showWatch && (
                  <TableCell className="pl-2 pr-0 sm:px-3">
                    <Skeleton className="size-5 rounded-full" />
                  </TableCell>
                )}
                <TableCell className="hidden sm:table-cell">
                  <Skeleton className="h-4 w-6" />
                </TableCell>
                <TableCell>
                  <div className="flex items-center gap-3">
                    <Skeleton className="size-7 rounded-full" />
                    <div className="flex flex-col gap-1">
                      <Skeleton className="h-4 w-24" />
                      <Skeleton className="h-3 w-10" />
                    </div>
                  </div>
                </TableCell>
                <TableCell className="text-right">
                  <Skeleton className="ml-auto h-4 w-20" />
                </TableCell>
                <TableCell className="text-right">
                  <Skeleton className="ml-auto h-5 w-16 rounded-full" />
                </TableCell>
                <TableCell className="hidden text-right md:table-cell">
                  <Skeleton className="ml-auto h-4 w-14" />
                </TableCell>
                <TableCell className="hidden text-right lg:table-cell">
                  <Skeleton className="ml-auto h-4 w-14" />
                </TableCell>
                {showSpark && (
                  <TableCell className="hidden lg:table-cell">
                    <Skeleton className="h-8 w-[120px]" />
                  </TableCell>
                )}
                {showCompare && (
                  <TableCell className="hidden text-right md:table-cell">
                    <Skeleton className="ml-auto size-8 rounded-md" />
                  </TableCell>
                )}
              </TableRow>
            ))
          : coins.map((coin, index) => {
              const series = sparklines?.[coin.slug]
              const isCompareSelected = selectedCompareSlugs?.has(coin.slug) ?? false
              const isCompareDisabled =
                !isCompareSelected && (selectedCompareSlugs?.size ?? 0) >= maxCompare
              return (
                <TableRow key={coin.id} className="group">
                  {showWatch && (
                    <TableCell className="pl-2 pr-0 sm:px-3">
                      {watchDisabled ? (
                        <span
                          className="inline-flex size-7 items-center justify-center"
                          aria-hidden
                        >
                          <StarMark watched={watchedSlugs.has(coin.slug)} />
                        </span>
                      ) : (
                        <WatchButton coin={coin} watched={watchedSlugs.has(coin.slug)} />
                      )}
                    </TableCell>
                  )}
                  <TableCell className="hidden text-[13px] text-muted-foreground tabular-nums sm:table-cell">
                    {rowOffset + index + 1}
                  </TableCell>
                  <TableCell className="max-sm:pr-0">
                    <div className="flex items-center gap-1.5">
                      <Link
                        to="/coins/$slug"
                        params={{ slug: coin.slug }}
                        className="flex min-w-0 items-center gap-2 sm:flex-1 sm:gap-3"
                      >
                        <CoinIcon
                          src={coin.imageUrl}
                          symbol={coin.symbol}
                          slug={coin.slug}
                          className="size-7"
                        />
                        <span className="flex min-w-0 flex-col">
                          <span className="relative min-w-0 truncate text-sm leading-tight font-medium text-foreground transition-colors duration-150 group-hover:text-link after:absolute after:-bottom-px after:left-0 after:h-px after:w-full after:origin-left after:scale-x-0 after:bg-current after:transition-transform after:duration-200 after:ease-out group-hover:after:scale-x-100">
                            {coin.name}
                          </span>
                          <span className="text-[11px] leading-tight text-muted-foreground">
                            {coin.symbol}
                          </span>
                        </span>
                      </Link>
                      {showCompare &&
                        compareButton(coin, isCompareSelected, isCompareDisabled, 'ml-auto md:hidden')}
                    </div>
                  </TableCell>
                  <TableCell className="text-right max-sm:px-0">
                    <LivePrice
                      valueUsd={coin.price}
                      className="text-[12px] max-sm:px-0 sm:text-[13px]"
                    />
                  </TableCell>
                  <TableCell className="text-right max-sm:px-0.5">
                    <PriceChange value={coin.change24hPct} />
                  </TableCell>
                  <TableCell className="hidden text-right text-[13px] tabular-nums md:table-cell">
                    {compactCurrency(coin.marketCap)}
                  </TableCell>
                  <TableCell className="hidden text-right text-[13px] tabular-nums lg:table-cell">
                    {compactCurrency(coin.volume24h)}
                  </TableCell>
                  {showSpark && (
                    <TableCell className="hidden lg:table-cell">
                      {series ? (
                        <Sparkline prices={series} className="ml-auto h-8 w-[120px]" />
                      ) : (
                        <span className="text-muted-foreground/50">{EMPTY}</span>
                      )}
                    </TableCell>
                  )}
                  {showCompare && (
                    <TableCell className="hidden w-10 text-right md:table-cell">
                      {compareButton(
                        coin,
                        isCompareSelected,
                        isCompareDisabled,
                        !isCompareSelected
                          ? '[@media(hover:hover)]:opacity-0 [@media(hover:hover)]:group-focus-within:opacity-100 [@media(hover:hover)]:group-hover:opacity-100 [@media(hover:hover)]:focus-visible:opacity-100'
                          : undefined,
                      )}
                    </TableCell>
                  )}
                </TableRow>
              )
            })}
        {!isLoading && coins.length === 0 && (
          <TableRow className="hover:bg-transparent">
            <TableCell colSpan={columnCount} className="py-14">
              <div className="flex flex-col items-center gap-3 text-center">
                <span
                  aria-hidden
                  className="flex size-11 items-center justify-center rounded-full bg-muted"
                >
                  <SearchX className="size-5 text-muted-foreground" />
                </span>
                <p className="text-sm text-muted-foreground">{t('market.table.empty')}</p>
              </div>
            </TableCell>
          </TableRow>
        )}
      </TableBody>
    </Table>
  )
}

function StarMark({ watched }: { watched: boolean }) {
  return (
    <Star
      aria-hidden
      className={cn('size-4', watched ? 'fill-link text-link' : 'text-muted-foreground/40')}
    />
  )
}
