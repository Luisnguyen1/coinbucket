import { Link } from '@tanstack/react-router'
import { Briefcase, Info, Sparkles, Trash2 } from 'lucide-react'
import { useMemo, useSyncExternalStore } from 'react'
import { useTranslation } from 'react-i18next'

import { Button } from '@/components/ui/button'
import { Card, CardContent, CardDescription, CardHeader, CardTitle } from '@/components/ui/card'
import { Input } from '@/components/ui/input'
import { Skeleton } from '@/components/ui/skeleton'
import {
  Table,
  TableBody,
  TableCell,
  TableHead,
  TableHeader,
  TableRow,
} from '@/components/ui/table'
import { useAiDrawer } from '@/features/analysis/use-ai-drawer'
import type { CoinSummary } from '@/lib/api/types'
import { useFormat, formatDecimal } from '@/lib/format'

import { CoinIcon } from './coin-icon'
import { LivePrice } from './live-price'
import { PriceChange } from './price-change'

const PAPER_HOLDINGS_KEY = 'cb:paper-holdings'

const ALLOCATION_COLORS = ['#F0B90B', '#0ECB81', '#3B82F6', '#F97316', '#94A3B8'] as const

type HoldingsMap = Record<string, number>

const listeners = new Set<() => void>()
let cachedHoldings: HoldingsMap = {}
let cachedRaw: string | null = null

function notify() {
  listeners.forEach((cb) => cb())
}

function parseHoldings(raw: string | null): HoldingsMap {
  if (!raw) return {}
  try {
    const parsed: unknown = JSON.parse(raw)
    if (typeof parsed !== 'object' || parsed === null || Array.isArray(parsed)) return {}
    const out: HoldingsMap = {}
    for (const [slug, val] of Object.entries(parsed)) {
      if (typeof val === 'number' && Number.isFinite(val) && val > 0) {
        out[slug] = val
      }
    }
    return out
  } catch {
    return {}
  }
}

function readPaperHoldings(): HoldingsMap {
  const raw = (() => {
    try {
      return localStorage.getItem(PAPER_HOLDINGS_KEY)
    } catch {
      return null
    }
  })()
  if (cachedRaw !== raw) {
    cachedHoldings = parseHoldings(raw)
    cachedRaw = raw
  }
  return cachedHoldings
}

function writeHoldings(next: HoldingsMap) {
  try {
    const raw = JSON.stringify(next)
    localStorage.setItem(PAPER_HOLDINGS_KEY, raw)
    cachedHoldings = next
    cachedRaw = raw
  } catch {
    // Private mode / quota: keep best-effort in-memory state.
    cachedHoldings = next
  }
  notify()
}

function setPaperHolding(slug: string, quantity: number) {
  const current = readPaperHoldings()
  const next: HoldingsMap = { ...current }
  if (!Number.isFinite(quantity) || quantity <= 0) {
    delete next[slug]
  } else {
    next[slug] = quantity
  }
  writeHoldings(next)
}

function clearPaperHoldings() {
  writeHoldings({})
}

function subscribeHoldings(listener: () => void): () => void {
  listeners.add(listener)
  return () => {
    listeners.delete(listener)
  }
}

function usePaperHoldings(): HoldingsMap {
  return useSyncExternalStore(subscribeHoldings, readPaperHoldings, () => ({}))
}

type PaperPortfolioProps = {
  coins: CoinSummary[]
  isLoading?: boolean
}

/**
 * Non-custodial client-side Paper Portfolio Tracker persisted in localStorage (`cb:paper-holdings`).
 * Lets users enter simulated quantities for watched coins, inspect total value & allocation
 * weights, and launch the AI Research Analyst on their top holdings.
 */
export function PaperPortfolio({ coins, isLoading }: PaperPortfolioProps) {
  const { t } = useTranslation()
  const { price } = useFormat()
  const holdings = usePaperHoldings()
  const openAiDrawer = useAiDrawer((s) => s.openWith)

  const rows = useMemo(() => {
    const computed = coins.map((coin) => {
      const qty = holdings[coin.slug] ?? 0
      const valueUsd = qty * coin.price
      return { coin, qty, valueUsd }
    })
    const totalValueUsd = computed.reduce((sum, r) => sum + r.valueUsd, 0)

    let weightedChange24h: number | null = null
    if (totalValueUsd > 0) {
      let weightedSum = 0
      let weightWithChange = 0
      for (const row of computed) {
        if (row.valueUsd > 0 && row.coin.change24hPct != null) {
          weightedSum += row.valueUsd * row.coin.change24hPct
          weightWithChange += row.valueUsd
        }
      }
      weightedChange24h = weightWithChange > 0 ? weightedSum / weightWithChange : null
    }

    const withAlloc = computed.map((r) => ({
      ...r,
      allocationPct: totalValueUsd > 0 ? (r.valueUsd / totalValueUsd) * 100 : 0,
    }))

    return { rows: withAlloc, totalValueUsd, weightedChange24h }
  }, [coins, holdings])

  const hasAnyHolding = rows.rows.some((r) => r.qty > 0)

  const handleAskAi = () => {
    const prioritized = [...rows.rows]
      .sort((a, b) => b.valueUsd - a.valueUsd)
      .slice(0, 4)
      .map((r) => r.coin.slug)
    if (prioritized.length > 0) {
      openAiDrawer(prioritized, 'comprehensive')
    }
  }

  return (
    <Card className="enter-up">
      <CardHeader className="flex-row flex-wrap items-start justify-between gap-4 border-b pb-4">
        <div className="flex flex-col gap-1">
          <CardTitle className="flex items-center gap-2 text-base">
            <Briefcase aria-hidden className="size-4 text-primary" />
            {t('watchlist.paper.title')}
          </CardTitle>
          <CardDescription>{t('watchlist.paper.subtitle')}</CardDescription>
        </div>

        <div className="flex flex-wrap items-center gap-2">
          <Button
            type="button"
            variant="outline"
            size="sm"
            disabled={!hasAnyHolding}
            onClick={clearPaperHoldings}
          >
            <Trash2 aria-hidden className="size-3.5" />
            {t('watchlist.paper.clearHoldings')}
          </Button>
          <Button
            type="button"
            size="sm"
            disabled={coins.length === 0}
            onClick={handleAskAi}
          >
            <Sparkles aria-hidden className="size-3.5" />
            {t('watchlist.paper.askAiPortfolio')}
          </Button>
        </div>
      </CardHeader>

      <CardContent className="flex flex-col gap-5">
        {isLoading ? (
          <div className="flex flex-col gap-3">
            <Skeleton className="h-16 w-full rounded-lg" />
            <Skeleton className="h-36 w-full rounded-lg" />
          </div>
        ) : (
          <>
            {/* Portfolio summary metrics + allocation stacked bar */}
            <div className="grid gap-3 rounded-lg border bg-muted/25 p-4 sm:grid-cols-2">
              <div className="flex flex-col gap-1">
                <span className="text-xs text-muted-foreground">
                  {t('watchlist.paper.totalValue')}
                </span>
                <span className="text-2xl font-semibold tracking-tight tabular-nums">
                  {price(rows.totalValueUsd)}
                </span>
              </div>
              <div className="flex flex-col gap-1 sm:items-end">
                <span className="text-xs text-muted-foreground">
                  {t('watchlist.paper.weightedChange24h')}
                </span>
                <div>
                  <PriceChange value={rows.weightedChange24h} />
                </div>
              </div>

              {rows.totalValueUsd > 0 && (
                <div className="col-span-full flex flex-col gap-2 pt-1">
                  <div className="flex h-2.5 w-full overflow-hidden rounded-full bg-muted">
                    {rows.rows
                      .filter((r) => r.allocationPct > 0)
                      .sort((a, b) => b.allocationPct - a.allocationPct)
                      .map((r, idx) => (
                        <div
                          key={r.coin.slug}
                          title={`${r.coin.symbol.toUpperCase()} ${formatDecimal(r.allocationPct, 1)}%`}
                          style={{
                            width: `${r.allocationPct}%`,
                            backgroundColor:
                              ALLOCATION_COLORS[idx % ALLOCATION_COLORS.length],
                          }}
                          className="h-full transition-colors duration-300"
                        />
                      ))}
                  </div>
                  <div className="flex flex-wrap items-center gap-x-4 gap-y-1 text-xs text-muted-foreground">
                    {rows.rows
                      .filter((r) => r.allocationPct > 0)
                      .sort((a, b) => b.allocationPct - a.allocationPct)
                      .map((r, idx) => (
                        <span key={r.coin.slug} className="inline-flex items-center gap-1.5">
                          <span
                            aria-hidden
                            className="size-2 rounded-full"
                            style={{
                              backgroundColor:
                                ALLOCATION_COLORS[idx % ALLOCATION_COLORS.length],
                            }}
                          />
                          <span className="font-medium text-foreground">
                            {r.coin.symbol}
                          </span>
                          <span className="tabular-nums">{formatDecimal(r.allocationPct, 1)}%</span>
                        </span>
                      ))}
                  </div>
                </div>
              )}
            </div>

            {/* Holdings input table */}
            <div className="overflow-x-auto">
              <Table>
                <TableHeader>
                  <TableRow>
                    <TableHead>{t('market.columns.name')}</TableHead>
                    <TableHead className="text-right">{t('market.columns.price')}</TableHead>
                    <TableHead className="text-right">{t('market.columns.change24h')}</TableHead>
                    <TableHead className="w-40 text-right">
                      {t('watchlist.paper.quantityLabel')}
                    </TableHead>
                    <TableHead className="text-right">{t('watchlist.paper.valueCol')}</TableHead>
                    <TableHead className="w-36 text-right">
                      {t('watchlist.paper.allocationCol')}
                    </TableHead>
                  </TableRow>
                </TableHeader>
                <TableBody>
                  {rows.rows.map(({ coin, qty, valueUsd, allocationPct }) => (
                    <TableRow key={coin.slug}>
                      <TableCell>
                        <Link
                          to="/coins/$slug"
                          params={{ slug: coin.slug }}
                          className="flex items-center gap-2.5 font-medium hover:text-primary"
                        >
                          <CoinIcon
                            src={coin.imageUrl}
                            symbol={coin.symbol}
                            slug={coin.slug}
                          />
                          <span className="truncate">{coin.name}</span>
                          <span className="text-xs text-muted-foreground">
                            {coin.symbol}
                          </span>
                        </Link>
                      </TableCell>
                      <TableCell className="text-right">
                        <LivePrice valueUsd={coin.price} />
                      </TableCell>
                      <TableCell className="text-right">
                        <PriceChange value={coin.change24hPct} />
                      </TableCell>
                      <TableCell className="text-right">
                        <Input
                          type="number"
                          inputMode="decimal"
                          min="0"
                          step="any"
                          aria-label={`${t('watchlist.paper.quantityLabel')} ${coin.symbol.toUpperCase()}`}
                          placeholder="0"
                          value={qty > 0 ? String(qty) : ''}
                          onChange={(e) => {
                            const val = e.target.value.trim()
                            setPaperHolding(coin.slug, val === '' ? 0 : Number(val))
                          }}
                          className="ml-auto h-8 w-32 text-right tabular-nums"
                        />
                      </TableCell>
                      <TableCell className="text-right font-medium tabular-nums">
                        {qty > 0 ? price(valueUsd) : '—'}
                      </TableCell>
                      <TableCell className="text-right">
                        <div className="flex items-center justify-end gap-2">
                          <div className="hidden h-1.5 w-16 overflow-hidden rounded-full bg-muted sm:block">
                            <div
                              className="h-full rounded-full bg-primary transition-colors duration-300"
                              style={{ width: `${Math.min(100, allocationPct)}%` }}
                            />
                          </div>
                          <span className="w-12 text-xs font-medium tabular-nums">
                            {allocationPct > 0 ? `${formatDecimal(allocationPct, 1)}%` : '—'}
                          </span>
                        </div>
                      </TableCell>
                    </TableRow>
                  ))}
                </TableBody>
              </Table>
            </div>
          </>
        )}

        <p className="flex items-start gap-2 text-xs leading-relaxed text-muted-foreground">
          <Info aria-hidden className="mt-0.5 size-3.5 shrink-0 text-primary" />
          <span>{t('watchlist.paper.disclaimer')}</span>
        </p>
      </CardContent>
    </Card>
  )
}
