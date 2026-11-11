import { Link } from '@tanstack/react-router'
import { ArrowDown, ArrowUp, ArrowUpDown } from 'lucide-react'
import { useTranslation } from 'react-i18next'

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
import { useFormat } from '@/lib/format'
import { cn } from '@/lib/utils'

import { CoinIcon } from './coin-icon'
import { LivePrice } from './live-price'
import { PriceChange } from './price-change'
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
  /** When provided, a star column is shown (user is logged in). */
  watchedSlugs?: Set<string>
}

export function CoinTable({ coins, isLoading, sort, onSortChange, watchedSlugs }: CoinTableProps) {
  const { t } = useTranslation()
  const { compactCurrency } = useFormat()
  const showWatch = watchedSlugs !== undefined

  const header = (column: SortableColumn, label: string, className?: string) => {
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
            'inline-flex items-center gap-1 hover:text-foreground',
            direction && 'text-foreground',
          )}
        >
          {label}
          <Icon aria-hidden className={cn('size-3', !direction && 'opacity-40')} />
        </button>
      </TableHead>
    )
  }

  return (
    <Table>
      <TableHeader>
        <TableRow className="hover:bg-transparent">
          {showWatch && <TableHead className="w-10" aria-label={t('market.table.watchColumn')} />}
          {header('rank', '#', 'w-12')}
          <TableHead>{t('market.columns.name')}</TableHead>
          {header('price', t('market.columns.price'), 'text-right [&>button]:ml-auto')}
          {header('change', t('market.columns.change24h'), 'text-right [&>button]:ml-auto')}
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
        </TableRow>
      </TableHeader>
      <TableBody>
        {isLoading && coins.length === 0
          ? Array.from({ length: 10 }, (_, i) => (
              <TableRow key={i}>
                <TableCell colSpan={showWatch ? 7 : 6}>
                  <Skeleton className="h-6 w-full" />
                </TableCell>
              </TableRow>
            ))
          : coins.map((coin) => (
              <TableRow key={coin.id} className="group">
                {showWatch && (
                  <TableCell className="px-1">
                    <WatchButton coin={coin} watched={watchedSlugs.has(coin.slug)} />
                  </TableCell>
                )}
                <TableCell className="text-muted-foreground tabular-nums">
                  {coin.rank ?? '—'}
                </TableCell>
                <TableCell>
                  <Link
                    to="/coins/$slug"
                    params={{ slug: coin.slug }}
                    className="flex items-center gap-2 font-medium group-hover:text-link"
                  >
                    <CoinIcon src={coin.imageUrl} symbol={coin.symbol} />
                    <span>{coin.name}</span>
                    <span className="text-xs text-muted-foreground uppercase">{coin.symbol}</span>
                  </Link>
                </TableCell>
                <TableCell className="text-right">
                  <LivePrice valueUsd={coin.price} />
                </TableCell>
                <TableCell className="text-right">
                  <PriceChange value={coin.change24hPct} />
                </TableCell>
                <TableCell className="hidden text-right tabular-nums md:table-cell">
                  {compactCurrency(coin.marketCap)}
                </TableCell>
                <TableCell className="hidden text-right tabular-nums lg:table-cell">
                  {compactCurrency(coin.volume24h)}
                </TableCell>
              </TableRow>
            ))}
        {!isLoading && coins.length === 0 && (
          <TableRow className="hover:bg-transparent">
            <TableCell
              colSpan={showWatch ? 7 : 6}
              className="py-10 text-center text-muted-foreground"
            >
              {t('market.table.empty')}
            </TableCell>
          </TableRow>
        )}
      </TableBody>
    </Table>
  )
}
