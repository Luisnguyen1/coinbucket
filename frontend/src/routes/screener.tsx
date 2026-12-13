import { createFileRoute, Link } from '@tanstack/react-router'
import {
  Check,
  ChevronDown,
  GitCompareArrows,
  Minus,
  RefreshCw,
  RotateCcw,
  SearchX,
  SlidersHorizontal,
  Sparkles,
  TrendingDown,
  TrendingUp,
  TriangleAlert,
} from 'lucide-react'
import { useMemo, useState } from 'react'
import { useTranslation } from 'react-i18next'

import { Badge } from '@/components/ui/badge'
import { Button, buttonVariants } from '@/components/ui/button'
import { Card, CardContent } from '@/components/ui/card'
import { Skeleton } from '@/components/ui/skeleton'
import {
  Table,
  TableBody,
  TableCell,
  TableHead,
  TableHeader,
  TableRow,
} from '@/components/ui/table'
import { TrendSignalBadge } from '@/features/analysis/components/indicator-panel'
import type {
  ScreenerCoinDto,
  ScreenerLiquidityTier,
  ScreenerMacdState,
  ScreenerParams,
  ScreenerRsiZone,
  TrendSignal,
} from '@/features/analysis/types'
import { useAiDrawer } from '@/features/analysis/use-ai-drawer'
import { useCoinScreener } from '@/features/analysis/use-analysis-queries'
import { CoinIcon } from '@/features/market/components/coin-icon'
import { CompareTray, type CompareSelectionCoin } from '@/features/market/components/compare-tray'
import { PriceChange } from '@/features/market/components/price-change'
import { useCategories } from '@/features/market/hooks/use-market-queries'
import { EMPTY, formatPercent, useFormat, formatDecimal } from '@/lib/format'
import { seoMeta } from '@/lib/seo'
import { cn } from '@/lib/utils'

const MAX_COMPARE_COINS = 4
const MAX_AI_TOP_COINS = 4

export const Route = createFileRoute('/screener')({
  head: () =>
    seoMeta({
      title: 'Bộ lọc kỹ thuật và định lượng | CoinBucket',
      description:
        'Sàng lọc tiền mã hóa theo vùng RSI(14), trạng thái MACD, tín hiệu xu hướng, mức thanh khoản và nhóm ngành theo thời gian thực.',
    }),
  component: ScreenerPage,
})

type FilterOption<T extends string> = {
  value: T
  label: string
}

const pillClass = (active: boolean) =>
  cn(
    'inline-flex h-7 shrink-0 cursor-pointer items-center gap-1.5 rounded-full border px-3 text-xs font-medium transition-colors duration-150 focus-visible:ring-[3px] focus-visible:ring-ring/50 focus-visible:outline-none',
    active
      ? 'border-primary bg-primary text-primary-foreground'
      : 'border-border bg-card text-muted-foreground hover:border-foreground/25 hover:text-foreground',
  )

function FilterPillGroup<T extends string>({
  label,
  allLabel,
  value,
  options,
  onChange,
}: {
  label: string
  allLabel: string
  value: T | undefined
  options: ReadonlyArray<FilterOption<T>>
  onChange: (next: T | undefined) => void
}) {
  return (
    <div className="flex flex-col gap-1.5">
      <span className="text-xs font-medium text-muted-foreground">{label}</span>
      <div role="group" aria-label={label} className="flex flex-wrap items-center gap-1.5">
        <button
          type="button"
          aria-pressed={!value}
          onClick={() => onChange(undefined)}
          className={pillClass(!value)}
        >
          {allLabel}
        </button>
        {options.map((option) => {
          const active = value === option.value
          return (
            <button
              key={option.value}
              type="button"
              aria-pressed={active}
              onClick={() => onChange(active ? undefined : option.value)}
              className={pillClass(active)}
            >
              {option.label}
            </button>
          )
        })}
      </div>
    </div>
  )
}

function RsiBadge({ rsi14, rsiSignal }: { rsi14: number | null; rsiSignal: string | null }) {
  if (rsi14 == null || !Number.isFinite(rsi14)) {
    return <span className="text-[13px] text-muted-foreground tabular-nums">{EMPTY}</span>
  }
  const normalized = rsiSignal?.toLowerCase()
  const isOversold = rsi14 < 30 || normalized === 'oversold'
  const isOverbought = rsi14 > 70 || normalized === 'overbought'
  const variant = isOversold ? 'up' : isOverbought ? 'down' : 'secondary'

  return (
    <Badge variant={variant} className="tabular-nums">
      {formatDecimal(rsi14, 1)}
    </Badge>
  )
}

function MacdCell({ macdState }: { macdState: string | null }) {
  const { t } = useTranslation()
  const normalized = macdState?.toLowerCase()

  if (normalized === 'bullish') {
    return (
      <Badge variant="up">
        <TrendingUp aria-hidden className="size-3" />
        {t('screener.macdBullish')}
      </Badge>
    )
  }

  if (normalized === 'bearish') {
    return (
      <Badge variant="down">
        <TrendingDown aria-hidden className="size-3" />
        {t('screener.macdBearish')}
      </Badge>
    )
  }

  if (normalized === 'neutral') {
    return (
      <Badge variant="secondary">
        <Minus aria-hidden className="size-3" />
        {t('market.analysis.macdNeutral')}
      </Badge>
    )
  }

  return <span className="text-[13px] text-muted-foreground">{EMPTY}</span>
}

function LiquidityTierLabel(tier: string | null, t: (key: 'market.analysis.liquidityHigh' | 'market.analysis.liquidityModerate' | 'market.analysis.liquidityLow') => string) {
  const normalized = tier?.toLowerCase()
  if (normalized === 'high') return t('market.analysis.liquidityHigh')
  if (normalized === 'moderate') return t('market.analysis.liquidityModerate')
  if (normalized === 'low') return t('market.analysis.liquidityLow')
  return tier
}

function ScreenerPage() {
  const { t } = useTranslation()
  const { price, number } = useFormat()
  const openAiDrawer = useAiDrawer((s) => s.openWith)

  const [rsiZone, setRsiZone] = useState<ScreenerRsiZone | undefined>(undefined)
  const [macdState, setMacdState] = useState<ScreenerMacdState | undefined>(undefined)
  const [trend, setTrend] = useState<TrendSignal | undefined>(undefined)
  const [liquidityTier, setLiquidityTier] = useState<ScreenerLiquidityTier | undefined>(undefined)
  const [category, setCategory] = useState<string | undefined>(undefined)
  const [selectedCompare, setSelectedCompare] = useState<CompareSelectionCoin[]>([])
  const [filtersOpen, setFiltersOpen] = useState(false)

  const params: ScreenerParams = useMemo(
    () => ({
      rsiZone,
      macdState,
      trend,
      liquidityTier,
      category,
    }),
    [rsiZone, macdState, trend, liquidityTier, category],
  )

  const screenerQuery = useCoinScreener(params)
  const categoriesQuery = useCategories()

  const coins = useMemo(() => screenerQuery.data?.items ?? [], [screenerQuery.data?.items])
  const totalMatched = screenerQuery.data?.matchedCount ?? coins.length
  const hasActiveFilters = Boolean(rsiZone || macdState || trend || liquidityTier || category)
  const activeFilterCount = [rsiZone, macdState, trend, liquidityTier, category].filter(
    Boolean,
  ).length
  // A whole column of "—" is noise; hide it and say once why (CB4-9b).
  const hasRsiValues = coins.some((c) => c.rsi14 != null && Number.isFinite(c.rsi14))
  const hasMacdValues = coins.some((c) => c.macdState != null)

  const selectedCompareSlugs = useMemo(
    () => new Set(selectedCompare.map((c) => c.slug)),
    [selectedCompare],
  )

  const topSlugs = useMemo(
    () => coins.slice(0, MAX_AI_TOP_COINS).map((c) => c.slug),
    [coins],
  )

  const compareCoinsParam = useMemo(
    () => selectedCompare.map((c) => c.slug).join(','),
    [selectedCompare],
  )

  const resetFilters = () => {
    setRsiZone(undefined)
    setMacdState(undefined)
    setTrend(undefined)
    setLiquidityTier(undefined)
    setCategory(undefined)
  }

  const toggleCompareCoin = (coin: ScreenerCoinDto) => {
    setSelectedCompare((prev) => {
      const exists = prev.some((c) => c.slug === coin.slug)
      if (exists) return prev.filter((c) => c.slug !== coin.slug)
      if (prev.length >= MAX_COMPARE_COINS) return prev
      return [
        ...prev,
        {
          slug: coin.slug,
          symbol: coin.symbol,
          name: coin.name,
          imageUrl: coin.imageUrl,
        },
      ]
    })
  }

  const rsiOptions: ReadonlyArray<FilterOption<ScreenerRsiZone>> = [
    { value: 'oversold', label: t('screener.rsiOversold') },
    { value: 'neutral', label: t('screener.rsiNeutral') },
    { value: 'overbought', label: t('screener.rsiOverbought') },
  ]

  const macdOptions: ReadonlyArray<FilterOption<ScreenerMacdState>> = [
    { value: 'bullish', label: t('screener.macdBullish') },
    { value: 'bearish', label: t('screener.macdBearish') },
  ]

  const trendOptions: ReadonlyArray<FilterOption<TrendSignal>> = [
    { value: 'strong_bullish', label: t('screener.trendStrongBullish') },
    { value: 'bullish', label: t('screener.trendBullish') },
    { value: 'neutral', label: t('screener.trendNeutral') },
    { value: 'bearish', label: t('screener.trendBearish') },
    { value: 'strong_bearish', label: t('screener.trendStrongBearish') },
  ]

  const liquidityOptions: ReadonlyArray<FilterOption<ScreenerLiquidityTier>> = [
    { value: 'high', label: t('screener.liquidityHigh') },
    { value: 'moderate', label: t('screener.liquidityModerate') },
  ]

  return (
    <div className="flex flex-col gap-6 pb-16">
      {/* Page Header + Top Action Buttons */}
      <div className="enter-up flex flex-wrap items-start justify-between gap-4">
        <div className="flex max-w-2xl flex-col gap-1">
          <h1 className="text-2xl font-semibold tracking-tight">{t('screener.title')}</h1>
        </div>

        <div className="flex flex-wrap items-center gap-2">
          <Button
            type="button"
            size="sm"
            disabled={topSlugs.length === 0}
            onClick={() => openAiDrawer(topSlugs, 'technical')}
          >
            <Sparkles aria-hidden className="size-4" />
            {t('screener.askAiTop')}
          </Button>

          {selectedCompare.length >= 2 ? (
            <Link
              to={'/compare' as string}
              search={{ coins: compareCoinsParam } as Record<string, string>}
              className={cn(buttonVariants({ variant: 'outline', size: 'sm' }))}
            >
              <GitCompareArrows aria-hidden className="size-4" />
              {t('screener.compareSelected', { count: selectedCompare.length })}
            </Link>
          ) : (
            <Button
              type="button"
              variant="outline"
              size="sm"
              disabled
              title={t('compare.minTwoCoins')}
            >
              <GitCompareArrows aria-hidden className="size-4" />
              {t('screener.compareSelected', { count: selectedCompare.length })}
            </Button>
          )}
        </div>
      </div>

      {/* Filter Toolbar */}
      <Card className="enter-up enter-delay-1">
        <CardContent className="flex flex-col gap-4 pt-2 md:pt-5">
          {/* Phones start with one row; the panel opens on demand, every filter stays inside. */}
          <div className="flex items-center justify-between gap-2 md:hidden">
            <button
              type="button"
              aria-expanded={filtersOpen}
              aria-controls="screener-filters"
              onClick={() => setFiltersOpen((open) => !open)}
              className="flex min-w-0 flex-1 items-center gap-2 rounded-md py-1 text-sm font-medium outline-none focus-visible:ring-[3px] focus-visible:ring-ring/50"
            >
              <SlidersHorizontal aria-hidden className="size-4 shrink-0 text-link" />
              <span className="truncate">
                {t('screener.filtersToggle', { count: activeFilterCount })}
              </span>
              <span className="shrink-0 text-xs font-normal text-muted-foreground tabular-nums">
                {screenerQuery.isLoading && !screenerQuery.data
                  ? t('screener.loading')
                  : t('screener.matchedCount', { count: totalMatched })}
              </span>
              <ChevronDown
                aria-hidden
                className={cn(
                  'size-4 shrink-0 text-muted-foreground transition-transform',
                  filtersOpen && 'rotate-180',
                )}
              />
            </button>
            <Button
              type="button"
              variant="ghost"
              size="sm"
              disabled={!hasActiveFilters}
              onClick={resetFilters}
              aria-label={t('screener.resetFilters')}
              title={t('screener.resetFilters')}
              className="h-7 shrink-0 gap-1.5 px-2.5 text-xs max-sm:px-1.5"
            >
              <RotateCcw aria-hidden className="size-3.5" />
              <span className="hidden sm:inline">{t('screener.resetFilters')}</span>
            </Button>
          </div>

          <div
            id="screener-filters"
            className={cn('flex-col gap-4 md:flex', filtersOpen ? 'flex' : 'hidden')}
          >
          <div className="grid gap-4 lg:grid-cols-2">
            <FilterPillGroup
              label={t('screener.rsiFilter')}
              allLabel={t('screener.all')}
              value={rsiZone}
              options={rsiOptions}
              onChange={setRsiZone}
            />

            <div className="grid gap-4 sm:grid-cols-2">
              <FilterPillGroup
                label={t('screener.macdFilter')}
                allLabel={t('screener.all')}
                value={macdState}
                options={macdOptions}
                onChange={setMacdState}
              />

              <FilterPillGroup
                label={t('screener.liquidityFilter')}
                allLabel={t('screener.all')}
                value={liquidityTier}
                options={liquidityOptions}
                onChange={setLiquidityTier}
              />
            </div>
          </div>

          <FilterPillGroup
            label={t('screener.trendFilter')}
            allLabel={t('screener.all')}
            value={trend}
            options={trendOptions}
            onChange={setTrend}
          />

          {/* Category Filter Group */}
          <div className="flex flex-col gap-1.5">
            <span className="text-xs font-medium text-muted-foreground">
              {t('screener.categoryFilter')}
            </span>
            <div
              role="group"
              aria-label={t('screener.categoryFilter')}
              className="flex items-center gap-1.5 overflow-x-auto pr-6 pb-1 [mask-image:linear-gradient(to_right,black_calc(100%-2rem),transparent)]"
            >
              <button
                type="button"
                aria-pressed={!category}
                onClick={() => setCategory(undefined)}
                className={pillClass(!category)}
              >
                {t('screener.all')}
              </button>

              {categoriesQuery.isLoading
                ? Array.from({ length: 6 }, (_, i) => (
                    <Skeleton key={i} className="h-7 w-20 shrink-0 rounded-full" />
                  ))
                : (categoriesQuery.data ?? []).map((cat) => {
                    const active = category === cat.id
                    return (
                      <button
                        key={cat.id}
                        type="button"
                        aria-pressed={active}
                        onClick={() => setCategory(active ? undefined : cat.id)}
                        className={pillClass(active)}
                      >
                        <span>{cat.name}</span>
                        {cat.coinCount > 0 && (
                          <span
                            className={cn(
                              'text-[11px] tabular-nums',
                              active ? 'text-primary-foreground/80' : 'text-muted-foreground/75',
                            )}
                          >
                            {number(cat.coinCount)}
                          </span>
                        )}
                      </button>
                    )
                  })}
            </div>
          </div>

          {/* Toolbar Footer: Match Count + Reset */}
          <div className="hidden flex-wrap items-center justify-between gap-3 border-t pt-3 md:flex">
            <div className="flex items-center gap-2 text-xs text-muted-foreground">
              <SlidersHorizontal aria-hidden className="size-3.5 text-link" />
              <span className="font-medium tabular-nums">
                {screenerQuery.isLoading && !screenerQuery.data
                  ? t('screener.loading')
                  : t('screener.matchedCount', { count: totalMatched })}
              </span>
            </div>

            <Button
              type="button"
              variant="ghost"
              size="sm"
              disabled={!hasActiveFilters}
              onClick={resetFilters}
              className="h-7 gap-1.5 px-2.5 text-xs"
            >
              <RotateCcw aria-hidden className="size-3.5" />
              {t('screener.resetFilters')}
            </Button>
          </div>
          </div>
        </CardContent>
      </Card>

      {/* Error State */}
      {screenerQuery.isError && (
        <Card>
          <CardContent className="flex flex-wrap items-center justify-between gap-3 py-5 text-sm">
            <span className="flex items-center gap-2 text-destructive">
              <TriangleAlert aria-hidden className="size-4 shrink-0" />
              {t('market.loadError', { message: screenerQuery.error.message })}
            </span>
            <Button
              type="button"
              variant="outline"
              size="sm"
              onClick={() => void screenerQuery.refetch()}
            >
              <RefreshCw aria-hidden className="size-3.5" />
              {t('market.errorRetry')}
            </Button>
          </CardContent>
        </Card>
      )}

      {/* Quantitative Screener Table */}
      <div
        className="enter-up enter-delay-2 rounded-xl border bg-card"
        aria-busy={screenerQuery.isFetching}
      >
        {(!hasRsiValues || !hasMacdValues) && !screenerQuery.isLoading && (
          <p className="border-b px-4 py-2 text-[11px] text-muted-foreground">
            {t('screener.indicatorNoData')}
          </p>
        )}
        <Table className="max-sm:table-fixed [&_td]:px-2 [&_td:first-child]:pl-4 [&_td:last-child]:pr-4 [&_th]:px-2 [&_th:first-child]:pl-4 [&_th:last-child]:pr-4 max-sm:[&_td]:px-1 max-sm:[&_td:first-child]:pl-3 max-sm:[&_td:last-child]:pr-1 max-sm:[&_th]:px-1 max-sm:[&_th:first-child]:pl-3 max-sm:[&_th:last-child]:pr-1">
          <TableHeader>
            <TableRow className="hover:bg-transparent">
              <TableHead className="max-sm:sticky max-sm:left-0 max-sm:z-[1] max-sm:bg-card">
                {t('screener.columns.coin')}
              </TableHead>
              <TableHead className="text-right max-sm:w-[5.5rem]">
                {t('screener.columns.price')}
              </TableHead>
              <TableHead className="text-right max-sm:w-[3.75rem]">
                {t('screener.columns.change24h')}
              </TableHead>
              {hasRsiValues && (
                <TableHead className="hidden text-right sm:table-cell">
                  {t('screener.columns.rsi14')}
                </TableHead>
              )}
              {hasMacdValues && (
                <TableHead className="hidden md:table-cell">{t('screener.columns.macd')}</TableHead>
              )}
              <TableHead className="hidden text-right md:table-cell">
                {t('screener.columns.volatility')}
              </TableHead>
              <TableHead className="hidden text-right lg:table-cell">
                {t('screener.columns.liquidity')}
              </TableHead>
              <TableHead className="hidden text-right lg:table-cell">
                {t('screener.columns.athDrawdown')}
              </TableHead>
              <TableHead className="hidden md:table-cell">{t('screener.columns.score')}</TableHead>
              <TableHead className="hidden w-10 text-right md:table-cell">
                {t('market.compare.column')}
              </TableHead>
            </TableRow>
          </TableHeader>
          <TableBody>
            {screenerQuery.isLoading && !screenerQuery.data
              ? Array.from({ length: 8 }, (_, idx) => (
                  <TableRow key={idx} className="hover:bg-transparent">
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
                      <Skeleton className="ml-auto h-5 w-14 rounded-md" />
                    </TableCell>
                    <TableCell className="text-right">
                      <Skeleton className="ml-auto h-5 w-12 rounded-md" />
                    </TableCell>
                    <TableCell className="hidden md:table-cell">
                      <Skeleton className="h-5 w-20 rounded-md" />
                    </TableCell>
                    <TableCell className="hidden text-right md:table-cell">
                      <Skeleton className="ml-auto h-4 w-14" />
                    </TableCell>
                    <TableCell className="hidden text-right lg:table-cell">
                      <Skeleton className="ml-auto h-4 w-16" />
                    </TableCell>
                    <TableCell className="hidden text-right lg:table-cell">
                      <Skeleton className="ml-auto h-4 w-14" />
                    </TableCell>
                    <TableCell className="hidden md:table-cell">
                      <Skeleton className="h-5 w-28 rounded-md" />
                    </TableCell>
                    <TableCell className="hidden text-right md:table-cell">
                      <Skeleton className="ml-auto size-8 rounded-md" />
                    </TableCell>
                  </TableRow>
                ))
              : coins.map((coin) => {
                  const isCompareSelected = selectedCompareSlugs.has(coin.slug)
                  const isCompareDisabled =
                    !isCompareSelected && selectedCompare.length >= MAX_COMPARE_COINS

                  return (
                    <TableRow key={coin.slug} className="group">
                      <TableCell className="max-sm:sticky max-sm:left-0 max-sm:z-[1] max-sm:bg-card">
                        <div className="flex items-center gap-1.5">
                          <Link
                            to="/coins/$slug"
                            params={{ slug: coin.slug }}
                            className="flex min-w-0 items-center gap-2.5 max-sm:max-w-[7rem]"
                          >
                            <CoinIcon
                              src={coin.imageUrl}
                              symbol={coin.symbol}
                              slug={coin.slug}
                              className="size-7"
                            />
                            <span className="flex min-w-0 flex-col">
                              <span className="relative w-fit max-w-full truncate text-sm leading-tight font-medium text-foreground transition-colors duration-150 group-hover:text-link after:absolute after:-bottom-px after:left-0 after:h-px after:w-full after:origin-left after:scale-x-0 after:bg-current after:transition-transform after:duration-200 after:ease-out group-hover:after:scale-x-100">
                                {coin.name}
                              </span>
                              <span className="text-[11px] leading-tight text-muted-foreground">
                                {coin.symbol}
                              </span>
                            </span>
                          </Link>
                          {/* Below md the compare column would sit off-screen; keep the action here. */}
                          <Button
                            type="button"
                            variant={isCompareSelected ? 'default' : 'outline'}
                            size="sm"
                            disabled={isCompareDisabled}
                            aria-pressed={isCompareSelected}
                            aria-label={t(
                              isCompareSelected ? 'market.compare.remove' : 'market.compare.add',
                              { name: coin.name },
                            )}
                            title={
                              isCompareDisabled
                                ? t('market.compare.maxReached', { max: MAX_COMPARE_COINS })
                                : t('market.compare.column')
                            }
                            onClick={() => toggleCompareCoin(coin)}
                            // Visible 28 px, hit area ~44 px (mobile tap target).
                            className="relative size-7 shrink-0 p-0 after:absolute after:-inset-2 after:content-[''] max-sm:ml-auto md:hidden"
                          >
                            {isCompareSelected ? (
                              <Check aria-hidden className="size-3.5" />
                            ) : (
                              <GitCompareArrows aria-hidden className="size-3.5" />
                            )}
                          </Button>
                        </div>
                      </TableCell>

                      <TableCell className="text-right text-[12px] font-medium tabular-nums sm:text-[13px]">
                        {price(coin.price)}
                        {hasRsiValues &&
                          coin.rsi14 != null &&
                          Number.isFinite(coin.rsi14) && (
                            <span className="block text-[11px] font-normal text-muted-foreground sm:hidden">
                              RSI {formatDecimal(coin.rsi14, 1)}
                            </span>
                          )}
                      </TableCell>

                      <TableCell className="text-right">
                        <PriceChange value={coin.change24hPct} />
                      </TableCell>

                      {hasRsiValues && (
                        <TableCell className="hidden text-right sm:table-cell">
                          <RsiBadge rsi14={coin.rsi14} rsiSignal={coin.rsiSignal} />
                        </TableCell>
                      )}

                      {hasMacdValues && (
                        <TableCell className="hidden md:table-cell">
                          <MacdCell macdState={coin.macdState} />
                        </TableCell>
                      )}

                      <TableCell className="hidden text-right text-[13px] tabular-nums md:table-cell">
                        {coin.annualizedVolatilityPct != null &&
                        Number.isFinite(coin.annualizedVolatilityPct)
                          ? `${formatDecimal(coin.annualizedVolatilityPct, 1)}%`
                          : EMPTY}
                      </TableCell>

                      <TableCell className="hidden text-right text-[13px] tabular-nums lg:table-cell">
                        <div className="inline-flex items-center justify-end gap-1.5">
                          <span>
                            {coin.liquidityRatioPct != null &&
                            Number.isFinite(coin.liquidityRatioPct)
                              ? `${formatDecimal(coin.liquidityRatioPct, 2)}%`
                              : EMPTY}
                          </span>
                          {coin.liquidityTier && (
                            <span className="text-[11px] text-muted-foreground">
                              {LiquidityTierLabel(coin.liquidityTier, t)}
                            </span>
                          )}
                        </div>
                      </TableCell>

                      <TableCell
                        className="hidden text-right text-[13px] text-muted-foreground tabular-nums lg:table-cell"
                      >
                        {formatPercent(coin.athDrawdownPct, 2)}
                      </TableCell>

                      <TableCell className="hidden md:table-cell">
                        <div className="flex items-center gap-2">
                          <span className="w-9 text-right text-[13px] font-semibold text-foreground tabular-nums">
                            {coin.compositeScore > 0
                              ? `+${coin.compositeScore}`
                              : coin.compositeScore}
                          </span>
                          <TrendSignalBadge signal={coin.trendSignal} plain />
                        </div>
                      </TableCell>

                      <TableCell className="hidden w-9 text-right md:table-cell">
                        <Button
                          type="button"
                          variant={isCompareSelected ? 'default' : 'outline'}
                          size="sm"
                          disabled={isCompareDisabled}
                          aria-pressed={isCompareSelected}
                          aria-label={t(
                            isCompareSelected ? 'market.compare.remove' : 'market.compare.add',
                            { name: coin.name },
                          )}
                          title={
                            isCompareDisabled
                              ? t('market.compare.maxReached', { max: MAX_COMPARE_COINS })
                              : t('market.compare.column')
                          }
                          onClick={() => toggleCompareCoin(coin)}
                          className="relative size-8 p-0 after:absolute after:-inset-1 after:content-['']"
                        >
                          {isCompareSelected ? (
                            <Check aria-hidden className="size-3.5" />
                          ) : (
                            <GitCompareArrows aria-hidden className="size-3.5" />
                          )}
                        </Button>
                      </TableCell>
                    </TableRow>
                  )
                })}

            {!screenerQuery.isLoading && !screenerQuery.isError && coins.length === 0 && (
              <TableRow className="hover:bg-transparent">
                <TableCell colSpan={10} className="py-14">
                  <div className="flex flex-col items-center gap-3 text-center">
                    <span
                      aria-hidden
                      className="flex size-11 items-center justify-center rounded-full bg-muted"
                    >
                      <SearchX className="size-5 text-muted-foreground" />
                    </span>
                    <p className="max-w-md text-sm text-muted-foreground">{t('screener.empty')}</p>
                    {hasActiveFilters && (
                      <Button type="button" variant="outline" size="sm" onClick={resetFilters}>
                        <RotateCcw aria-hidden className="size-3.5" />
                        {t('screener.resetFilters')}
                      </Button>
                    )}
                  </div>
                </TableCell>
              </TableRow>
            )}
          </TableBody>
        </Table>
      </div>

      {/* Floating Comparison Tray */}
      <CompareTray
        selectedCoins={selectedCompare}
        maxCount={MAX_COMPARE_COINS}
        onRemove={(slug) => setSelectedCompare((prev) => prev.filter((c) => c.slug !== slug))}
        onClear={() => setSelectedCompare([])}
      />
    </div>
  )
}
