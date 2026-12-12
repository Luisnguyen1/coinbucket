import { useQuery } from '@tanstack/react-query'
import { createFileRoute, Link, useNavigate } from '@tanstack/react-router'
import {
  Activity,
  ArrowUpRight,
  BarChart3,
  Droplets,
  Gauge,
  Layers,
  RefreshCw,
  ShieldCheck,
  Sparkles,
  TriangleAlert,
} from 'lucide-react'
import type { Client } from 'openapi-fetch'
import { useTranslation } from 'react-i18next'

import { Badge } from '@/components/ui/badge'
import { Button } from '@/components/ui/button'
import { Card, CardContent, CardDescription, CardHeader, CardTitle } from '@/components/ui/card'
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
import { CoinIcon } from '@/features/market/components/coin-icon'
import { PriceChange } from '@/features/market/components/price-change'
import { api, unwrap } from '@/lib/api/client'
import type { paths } from '@/lib/api/schema'
import { useFormat } from '@/lib/format'
import { seoMeta } from '@/lib/seo'
import { cn } from '@/lib/utils'

export type SentimentRegime =
  | 'extreme_fear'
  | 'fear'
  | 'neutral'
  | 'greed'
  | 'extreme_greed'

type RawComponentEntry = {
  key?: string
  name?: string
  score?: number
  value?: number
}

type RawIntelligence = {
  sentimentIndex?: number
  sentimentScore?: number
  fearGreedScore?: number
  score?: number
  regime?: string
  sentimentRegime?: string
  sentiment?: {
    score?: number
    index?: number
    regime?: string
    components?: Record<string, number> | RawComponentEntry[]
  }
  breakdown?: Record<string, number> | RawComponentEntry[]
  components?: Record<string, number> | RawComponentEntry[]
  subScores?: Record<string, number>
  breadth?: {
    advancers?: number
    decliners?: number
    unchanged?: number
    gainers?: number
    losers?: number
    flat?: number
    advancersCount?: number
    declinersCount?: number
    unchangedCount?: number
    weightedChange24hPct?: number | null
    marketCapWeightedChange24hPct?: number | null
  }
  advancers?: number
  decliners?: number
  unchanged?: number
  weightedChange24hPct?: number | null
  liquidityLeaders?: RawLiquidityLeader[]
  topLiquidity?: RawLiquidityLeader[]
  sectors?: RawSector[]
  categories?: RawSector[]
  computedAt?: string
}

type RawLiquidityLeader = {
  slug: string
  symbol: string
  name: string
  imageUrl?: string | null
  price?: number
  priceUsd?: number
  change24hPct?: number | null
  marketCap?: number | null
  marketCapUsd?: number | null
  volume24h?: number | null
  volume24hUsd?: number | null
  liquidityRatioPct?: number | null
  turnoverPct?: number | null
}

type RawSector = {
  id: string
  name: string
  coinCount?: number
  marketCap?: number
  marketCapUsd?: number
  volume24h?: number
  volume24hUsd?: number
  change24hPct?: number | null
  weightedChange24hPct?: number | null
}

type NormalizedIntelligence = {
  score: number
  regime: SentimentRegime
  components: {
    breadth: number
    momentum: number
    volatility: number
    liquidity: number
  }
  breadth: {
    advancers: number
    decliners: number
    unchanged: number
    weightedChange24hPct: number | null
  }
  liquidityLeaders: Array<{
    slug: string
    symbol: string
    name: string
    imageUrl: string | null
    price: number
    change24hPct: number | null
    marketCap: number | null
    volume24h: number | null
    liquidityRatioPct: number | null
  }>
  sectors: Array<{
    id: string
    name: string
    coinCount: number
    marketCap: number
    volume24h: number
    change24hPct: number | null
  }>
  computedAt: string | null
}

type IntelligencePinnedPaths = {
  '/api/market/intelligence': {
    get: {
      parameters: { query?: { currency?: string } }
      responses: { 200: { content: { 'application/json': RawIntelligence } } }
    }
  }
}

const intelligenceClient = api as unknown as Client<paths & IntelligencePinnedPaths>

function clampScore(value: number | undefined | null): number {
  if (typeof value !== 'number' || !Number.isFinite(value)) return 50
  return Math.max(0, Math.min(100, Math.round(value)))
}

function deriveRegime(score: number, rawRegime?: string): SentimentRegime {
  const normalized = rawRegime?.trim().toLowerCase().replaceAll('-', '_')
  if (
    normalized === 'extreme_fear' ||
    normalized === 'fear' ||
    normalized === 'neutral' ||
    normalized === 'greed' ||
    normalized === 'extreme_greed'
  ) {
    return normalized
  }
  if (score < 25) return 'extreme_fear'
  if (score < 45) return 'fear'
  if (score <= 55) return 'neutral'
  if (score < 75) return 'greed'
  return 'extreme_greed'
}

function extractComponent(
  source: Record<string, number> | RawComponentEntry[] | undefined,
  keys: string[],
): number | undefined {
  if (!source) return undefined
  if (Array.isArray(source)) {
    const found = source.find((entry) => {
      const k = (entry.key ?? entry.name ?? '').toLowerCase()
      return keys.some((candidate) => k.includes(candidate.toLowerCase()))
    })
    return found?.score ?? found?.value
  }
  for (const key of keys) {
    if (typeof source[key] === 'number' && Number.isFinite(source[key])) {
      return source[key]
    }
  }
  return undefined
}

function normalizeIntelligence(raw: RawIntelligence): NormalizedIntelligence {
  const rawScore =
    raw.sentimentIndex ??
    raw.sentimentScore ??
    raw.fearGreedScore ??
    raw.score ??
    raw.sentiment?.score ??
    raw.sentiment?.index

  const score = clampScore(rawScore)
  const regime = deriveRegime(
    score,
    raw.regime ?? raw.sentimentRegime ?? raw.sentiment?.regime,
  )

  const compSource =
    raw.breakdown ?? raw.components ?? raw.sentiment?.components ?? raw.subScores
  const components = {
    breadth: clampScore(
      extractComponent(compSource, ['breadth', 'breadthScore', 'marketBreadth']),
    ),
    momentum: clampScore(
      extractComponent(compSource, ['momentum', 'btcMomentum', 'momentumScore', 'btc']),
    ),
    volatility: clampScore(
      extractComponent(compSource, [
        'stability',
        'volatility',
        'stabilityScore',
        'volatilityStability',
        'volatilityScore',
      ]),
    ),
    liquidity: clampScore(
      extractComponent(compSource, ['liquidity', 'liquidityScore']),
    ),
  }

  const advancers =
    raw.breadth?.advancers ??
    raw.breadth?.gainers ??
    raw.breadth?.advancersCount ??
    raw.advancers ??
    0
  const decliners =
    raw.breadth?.decliners ??
    raw.breadth?.losers ??
    raw.breadth?.declinersCount ??
    raw.decliners ??
    0
  const unchanged =
    raw.breadth?.unchanged ??
    raw.breadth?.flat ??
    raw.breadth?.unchangedCount ??
    raw.unchanged ??
    0
  const weightedChange24hPct =
    raw.breadth?.weightedChange24hPct ??
    raw.breadth?.marketCapWeightedChange24hPct ??
    raw.weightedChange24hPct ??
    null

  const rawLeaders = raw.liquidityLeaders ?? raw.topLiquidity ?? []
  const liquidityLeaders = rawLeaders.map((item) => {
    const marketCap = item.marketCap ?? item.marketCapUsd ?? null
    const volume24h = item.volume24h ?? item.volume24hUsd ?? null
    const computedRatio =
      marketCap != null && marketCap > 0 && volume24h != null
        ? (volume24h / marketCap) * 100
        : null
    return {
      slug: item.slug,
      symbol: item.symbol,
      name: item.name,
      imageUrl: item.imageUrl ?? null,
      price: item.price ?? item.priceUsd ?? 0,
      change24hPct: item.change24hPct ?? null,
      marketCap,
      volume24h,
      liquidityRatioPct:
        item.liquidityRatioPct ?? item.turnoverPct ?? computedRatio,
    }
  })

  const rawSectors = raw.sectors ?? raw.categories ?? []
  const sectors = rawSectors.map((sector) => ({
    id: sector.id,
    name: sector.name,
    coinCount: sector.coinCount ?? 0,
    marketCap: sector.marketCap ?? sector.marketCapUsd ?? 0,
    volume24h: sector.volume24h ?? sector.volume24hUsd ?? 0,
    change24hPct: sector.change24hPct ?? sector.weightedChange24hPct ?? null,
  }))

  return {
    score,
    regime,
    components,
    breadth: { advancers, decliners, unchanged, weightedChange24hPct },
    liquidityLeaders,
    sectors,
    computedAt: raw.computedAt ?? null,
  }
}

export const Route = createFileRoute('/insights')({
  head: () =>
    seoMeta({
      title: 'Tổng quan & Tín hiệu Thị trường | CoinBucket',
      description:
        'Chỉ số tâm lý thị trường, độ rộng tăng giảm, thanh khoản dẫn đầu và hiệu suất nhóm ngành tiền mã hóa trực tiếp trên CoinBucket.',
    }),
  component: InsightsPage,
})

function regimeStyle(regime: SentimentRegime): {
  badgeClass: string
  accentColor: string
} {
  switch (regime) {
    case 'extreme_fear':
      return {
        badgeClass: 'border-down/30 bg-down/10 text-down',
        accentColor: '#F6465D',
      }
    case 'fear':
      return {
        badgeClass: 'border-orange-500/30 bg-orange-500/10 text-orange-400',
        accentColor: '#F97316',
      }
    case 'neutral':
      return {
        badgeClass: 'border-primary/35 bg-primary/10 text-link',
        accentColor: '#F0B90B',
      }
    case 'greed':
      return {
        badgeClass: 'border-up/30 bg-up/10 text-up',
        accentColor: '#4ADE80',
      }
    case 'extreme_greed':
      return {
        badgeClass: 'border-up/40 bg-up/15 text-up',
        accentColor: '#0ECB81',
      }
  }
}

function subScoreBarClass(score: number): string {
  if (score >= 65) return 'bg-up'
  if (score >= 40) return 'bg-primary'
  return 'bg-down'
}

/**
 * Semi-circular SVG gauge (0–100) with semantic zone track and needle indicator.
 * Built without external chart dependencies for crisp, predictable dark-mode rendering.
 */
function SentimentGauge({
  score,
  regime,
}: {
  score: number
  regime: SentimentRegime
}) {
  const { t } = useTranslation()
  const { badgeClass, accentColor } = regimeStyle(regime)

  // Map 0..100 across 180deg..0deg on a circle centered at (120, 118), radius 92.
  const cx = 120
  const cy = 118
  const r = 92
  const angleRad = Math.PI * (1 - score / 100)
  const indicatorX = cx + r * Math.cos(angleRad)
  const indicatorY = cy - r * Math.sin(angleRad)

  // Arc length of the semi-circle = PI * r ≈ 289.03
  const semiCircumference = Math.PI * r
  const activeLength = (score / 100) * semiCircumference

  return (
    <div className="flex flex-col items-center gap-2">
      <div className="relative flex w-full max-w-[260px] flex-col items-center">
        <svg
          viewBox="0 0 240 138"
          className="w-full overflow-visible"
          role="img"
          aria-label={`${t('insights.sentimentScore')}: ${score}/100`}
        >
          {/* Base muted arc track */}
          <path
            d={`M ${cx - r} ${cy} A ${r} ${r} 0 0 1 ${cx + r} ${cy}`}
            fill="none"
            stroke="currentColor"
            strokeWidth="14"
            strokeLinecap="round"
            className="text-muted"
          />
          {/* Active score arc */}
          <path
            d={`M ${cx - r} ${cy} A ${r} ${r} 0 0 1 ${cx + r} ${cy}`}
            fill="none"
            stroke={accentColor}
            strokeWidth="14"
            strokeLinecap="round"
            strokeDasharray={`${activeLength} ${semiCircumference}`}
          />
          {/* Needle marker dot */}
          <circle
            cx={indicatorX}
            cy={indicatorY}
            r="7"
            fill="#0B0E11"
            stroke={accentColor}
            strokeWidth="3.5"
          />
          {/* Scale labels */}
          <text
            x="24"
            y="135"
            textAnchor="middle"
            className="fill-muted-foreground text-[10px] tabular-nums"
          >
            0
          </text>
          <text
            x="120"
            y="16"
            textAnchor="middle"
            className="fill-muted-foreground text-[10px] tabular-nums"
          >
            50
          </text>
          <text
            x="216"
            y="135"
            textAnchor="middle"
            className="fill-muted-foreground text-[10px] tabular-nums"
          >
            100
          </text>
        </svg>

        <div className="-mt-12 flex flex-col items-center gap-1.5 text-center">
          <span className="text-4xl font-semibold tracking-tight tabular-nums">
            {score}
          </span>
          <Badge variant="outline" className={cn('text-xs font-medium', badgeClass)}>
            {t(`insights.regime_${regime}`)}
          </Badge>
        </div>
      </div>
    </div>
  )
}

function InsightsPage() {
  const { t } = useTranslation()
  const navigate = useNavigate()
  const { price, compactCurrency, number } = useFormat()
  const openAiDrawer = useAiDrawer((s) => s.openWith)

  const intelligence = useQuery({
    queryKey: ['market', 'intelligence', 'USD'] as const,
    queryFn: async () => {
      const raw = await unwrap(
        intelligenceClient.GET('/api/market/intelligence', {
          params: { query: { currency: 'USD' } },
        }),
      )
      return normalizeIntelligence(raw)
    },
    staleTime: 60_000,
    refetchInterval: 60_000,
  })

  const data = intelligence.data

  const breadthTotal = data
    ? data.breadth.advancers + data.breadth.unchanged + data.breadth.decliners
    : 0
  const pctOf = (count: number) =>
    breadthTotal > 0 ? (count / breadthTotal) * 100 : 0

  const subScoreRows = data
    ? [
        { key: 'breadth', label: t('insights.compBreadth'), value: data.components.breadth },
        { key: 'momentum', label: t('insights.compMomentum'), value: data.components.momentum },
        { key: 'volatility', label: t('insights.compVolatility'), value: data.components.volatility },
        { key: 'liquidity', label: t('insights.compLiquidity'), value: data.components.liquidity },
      ]
    : []

  return (
    <div className="flex flex-col gap-6">
      {/* Header + Compliance Badge + AI CTA */}
      <div className="enter-up flex flex-wrap items-start justify-between gap-4">
        <div className="flex max-w-2xl flex-col gap-2">
          <div className="inline-flex w-fit items-center gap-1.5 rounded-full border border-primary/30 bg-primary/10 px-2.5 py-0.5 text-[11px] font-medium text-link">
            <ShieldCheck aria-hidden className="size-3.5" />
            <span>{t('market.hero.complianceBadge')}</span>
          </div>
          <h1 className="text-2xl font-semibold tracking-tight md:text-3xl">
            {t('insights.title')}
          </h1>
          <p className="text-sm text-muted-foreground">{t('insights.subtitle')}</p>
        </div>

        <Button
          type="button"
          size="sm"
          onClick={() => openAiDrawer(['bitcoin', 'ethereum', 'solana'], 'comprehensive')}
          className="shrink-0"
        >
          <Sparkles aria-hidden className="size-4" />
          {t('insights.askAiMarket')}
        </Button>
      </div>

      {intelligence.isError && (
        <Card>
          <CardContent className="flex flex-wrap items-center justify-between gap-3 py-5 text-sm">
            <span className="flex items-center gap-2 text-destructive">
              <TriangleAlert aria-hidden className="size-4 shrink-0" />
              {t('market.loadError', { message: intelligence.error.message })}
            </span>
            <Button
              type="button"
              variant="outline"
              size="sm"
              onClick={() => void intelligence.refetch()}
            >
              <RefreshCw aria-hidden className="size-3.5" />
              {t('market.errorRetry')}
            </Button>
          </CardContent>
        </Card>
      )}

      {/* Row 1: Market Sentiment Gauge + 4 Sub-scores & Market Breadth */}
      <div className="grid gap-6 lg:grid-cols-12">
        <Card className="enter-up lg:col-span-7">
          <CardHeader>
            <CardTitle className="flex items-center gap-2 text-base">
              <Gauge aria-hidden className="size-4 text-primary" />
              {t('insights.sentimentTitle')}
            </CardTitle>
            <CardDescription>{t('insights.sentimentSubtitle')}</CardDescription>
          </CardHeader>
          <CardContent>
            {intelligence.isLoading || !data ? (
              <div className="grid items-center gap-6 md:grid-cols-[240px_1fr]">
                <Skeleton className="mx-auto h-40 w-56 rounded-xl" />
                <div className="flex flex-col gap-3">
                  {Array.from({ length: 4 }, (_, i) => (
                    <Skeleton key={i} className="h-7 w-full" />
                  ))}
                </div>
              </div>
            ) : (
              <div className="grid items-center gap-6 md:grid-cols-[240px_1fr]">
                <SentimentGauge score={data.score} regime={data.regime} />

                <div className="flex flex-col gap-3.5">
                  <p className="text-xs font-medium text-muted-foreground">
                    {t('insights.componentsTitle')}
                  </p>
                  {subScoreRows.map((sub) => (
                    <div key={sub.key} className="flex flex-col gap-1.5">
                      <div className="flex items-center justify-between text-xs">
                        <span className="text-muted-foreground">{sub.label}</span>
                        <span className="font-semibold tabular-nums">{sub.value}</span>
                      </div>
                      <div className="h-2 w-full overflow-hidden rounded-full bg-muted">
                        <div
                          className={cn(
                            'h-full rounded-full transition-colors duration-300',
                            subScoreBarClass(sub.value),
                          )}
                          style={{ width: `${sub.value}%` }}
                        />
                      </div>
                    </div>
                  ))}
                </div>
              </div>
            )}
          </CardContent>
        </Card>

        <Card className="enter-up enter-delay-1 lg:col-span-5">
          <CardHeader>
            <CardTitle className="flex items-center gap-2 text-base">
              <Activity aria-hidden className="size-4 text-primary" />
              {t('insights.breadthTitle')}
            </CardTitle>
          </CardHeader>
          <CardContent className="flex flex-1 flex-col justify-between gap-5">
            {intelligence.isLoading || !data ? (
              <div className="flex flex-col gap-4">
                <Skeleton className="h-4 w-full rounded-full" />
                <div className="grid grid-cols-3 gap-2">
                  <Skeleton className="h-16 rounded-lg" />
                  <Skeleton className="h-16 rounded-lg" />
                  <Skeleton className="h-16 rounded-lg" />
                </div>
                <Skeleton className="h-12 rounded-lg" />
              </div>
            ) : (
              <>
                <div className="flex flex-col gap-3">
                  {/* Multi-segment visual bar */}
                  <div
                    className="flex h-3.5 w-full overflow-hidden rounded-full bg-muted"
                    role="img"
                    aria-label={t('insights.breadthTitle')}
                  >
                    <div
                      className="h-full bg-up transition-colors duration-300"
                      style={{ width: `${pctOf(data.breadth.advancers)}%` }}
                    />
                    <div
                      className="h-full bg-muted-foreground/35 transition-colors duration-300"
                      style={{ width: `${pctOf(data.breadth.unchanged)}%` }}
                    />
                    <div
                      className="h-full bg-down transition-colors duration-300"
                      style={{ width: `${pctOf(data.breadth.decliners)}%` }}
                    />
                  </div>

                  {/* Breakdown tiles */}
                  <div className="grid grid-cols-3 gap-px overflow-hidden rounded-lg border bg-border">
                    <div className="flex flex-col gap-1 bg-card px-3 py-2.5">
                      <span className="flex items-center gap-1.5 text-xs text-muted-foreground">
                        <span aria-hidden className="size-2 rounded-full bg-up" />
                        {t('insights.advancers')}
                      </span>
                      <span className="text-base font-semibold text-up tabular-nums">
                        {number(data.breadth.advancers)}
                      </span>
                      <span className="text-[11px] text-muted-foreground tabular-nums">
                        {pctOf(data.breadth.advancers).toFixed(1)}%
                      </span>
                    </div>

                    <div className="flex flex-col gap-1 bg-card px-3 py-2.5">
                      <span className="flex items-center gap-1.5 text-xs text-muted-foreground">
                        <span
                          aria-hidden
                          className="size-2 rounded-full bg-muted-foreground/50"
                        />
                        {t('insights.unchanged')}
                      </span>
                      <span className="text-base font-semibold tabular-nums">
                        {number(data.breadth.unchanged)}
                      </span>
                      <span className="text-[11px] text-muted-foreground tabular-nums">
                        {pctOf(data.breadth.unchanged).toFixed(1)}%
                      </span>
                    </div>

                    <div className="flex flex-col gap-1 bg-card px-3 py-2.5">
                      <span className="flex items-center gap-1.5 text-xs text-muted-foreground">
                        <span aria-hidden className="size-2 rounded-full bg-down" />
                        {t('insights.decliners')}
                      </span>
                      <span className="text-base font-semibold text-down tabular-nums">
                        {number(data.breadth.decliners)}
                      </span>
                      <span className="text-[11px] text-muted-foreground tabular-nums">
                        {pctOf(data.breadth.decliners).toFixed(1)}%
                      </span>
                    </div>
                  </div>
                </div>

                {/* Market-cap weighted 24h change */}
                <div className="flex items-center justify-between rounded-lg border bg-muted/25 px-4 py-3">
                  <span className="flex items-center gap-2 text-sm text-muted-foreground">
                    <BarChart3 aria-hidden className="size-4 text-primary" />
                    {t('insights.weightedChange')}
                  </span>
                  <PriceChange value={data.breadth.weightedChange24hPct} />
                </div>
              </>
            )}
          </CardContent>
        </Card>
      </div>

      {/* Row 2: Top Liquidity Leaders */}
      <Card className="enter-up enter-delay-2">
        <CardHeader>
          <CardTitle className="flex items-center gap-2 text-base">
            <Droplets aria-hidden className="size-4 text-primary" />
            {t('insights.liquidityLeadersTitle')}
          </CardTitle>
          <CardDescription>{t('insights.liquidityLeadersDesc')}</CardDescription>
        </CardHeader>
        <CardContent className="px-0 sm:px-5">
          {intelligence.isLoading ? (
            <div className="flex flex-col gap-2 px-5 sm:px-0">
              {Array.from({ length: 5 }, (_, i) => (
                <Skeleton key={i} className="h-11 w-full" />
              ))}
            </div>
          ) : (
            <div>
              <Table className="[&_td]:px-1.5 [&_th]:px-1.5 [&_th]:max-sm:whitespace-normal sm:[&_td]:px-3 sm:[&_th]:px-3">
                <TableHeader>
                  <TableRow>
                    <TableHead className="hidden w-10 text-center sm:table-cell">#</TableHead>
                    <TableHead>{t('market.columns.name')}</TableHead>
                    <TableHead className="hidden text-right sm:table-cell">
                      {t('market.columns.price')}
                    </TableHead>
                    <TableHead className="text-right">{t('market.columns.change24h')}</TableHead>
                    <TableHead className="hidden text-right md:table-cell">
                      {t('market.columns.marketCap')}
                    </TableHead>
                    <TableHead className="hidden text-right sm:table-cell">
                      {t('market.columns.volume24h')}
                    </TableHead>
                    <TableHead className="text-right">{t('insights.liquidityCol')}</TableHead>
                  </TableRow>
                </TableHeader>
                <TableBody>
                  {(data?.liquidityLeaders ?? []).map((coin, index) => (
                    <TableRow
                      key={coin.slug}
                      className="cursor-pointer transition-colors hover:bg-muted/40"
                      onClick={() =>
                        void navigate({ to: '/coins/$slug', params: { slug: coin.slug } })
                      }
                    >
                      <TableCell className="hidden text-center text-xs text-muted-foreground tabular-nums sm:table-cell">
                        {index + 1}
                      </TableCell>
                      <TableCell>
                        <Link
                          to="/coins/$slug"
                          params={{ slug: coin.slug }}
                          onClick={(e) => e.stopPropagation()}
                          className="flex items-center gap-2.5 font-medium hover:text-primary"
                        >
                          <CoinIcon
                            src={coin.imageUrl}
                            symbol={coin.symbol}
                            slug={coin.slug}
                          />
                          <span className="max-sm:max-w-[6.5rem] max-sm:truncate">{coin.name}</span>
                          <span className="hidden text-xs text-muted-foreground sm:inline">
                            {coin.symbol}
                          </span>
                        </Link>
                      </TableCell>
                      <TableCell className="hidden text-right font-medium tabular-nums sm:table-cell">
                        {price(coin.price)}
                      </TableCell>
                      <TableCell className="text-right">
                        <PriceChange value={coin.change24hPct} />
                      </TableCell>
                      <TableCell className="hidden text-right text-muted-foreground tabular-nums md:table-cell">
                        {compactCurrency(coin.marketCap)}
                      </TableCell>
                      <TableCell className="hidden text-right text-muted-foreground tabular-nums sm:table-cell">
                        {compactCurrency(coin.volume24h)}
                      </TableCell>
                      <TableCell className="text-right">
                        <span className="inline-flex items-center justify-end gap-2 font-semibold text-link tabular-nums">
                          {coin.liquidityRatioPct != null
                            ? `${coin.liquidityRatioPct.toFixed(2)}%`
                            : '—'}
                        </span>
                      </TableCell>
                    </TableRow>
                  ))}
                  {(!data || data.liquidityLeaders.length === 0) && (
                    <TableRow>
                      <TableCell
                        colSpan={7}
                        className="py-8 text-center text-sm text-muted-foreground"
                      >
                        {t('market.table.empty')}
                      </TableCell>
                    </TableRow>
                  )}
                </TableBody>
              </Table>
            </div>
          )}
        </CardContent>
      </Card>

      {/* Row 3: Sector / Category Performance Leaderboard */}
      <Card className="enter-up enter-delay-2">
        <CardHeader>
          <CardTitle className="flex items-center gap-2 text-base">
            <Layers aria-hidden className="size-4 text-primary" />
            {t('insights.sectorsTitle')}
          </CardTitle>
          <CardDescription>{t('insights.sectorsDesc')}</CardDescription>
        </CardHeader>
        <CardContent className="px-0 sm:px-5">
          {intelligence.isLoading ? (
            <div className="flex flex-col gap-2 px-5 sm:px-0">
              {Array.from({ length: 5 }, (_, i) => (
                <Skeleton key={i} className="h-11 w-full" />
              ))}
            </div>
          ) : (
            <div>
              <Table className="[&_td]:px-1.5 [&_th]:px-1.5 [&_th]:max-sm:whitespace-normal sm:[&_td]:px-3 sm:[&_th]:px-3">
                <TableHeader>
                  <TableRow>
                    <TableHead className="hidden w-10 text-center sm:table-cell">#</TableHead>
                    <TableHead>{t('market.columns.name')}</TableHead>
                    <TableHead className="text-right">{t('insights.coinCount')}</TableHead>
                    <TableHead className="text-right">{t('market.columns.marketCap')}</TableHead>
                    <TableHead className="hidden text-right sm:table-cell">
                      {t('market.columns.volume24h')}
                    </TableHead>
                    <TableHead className="text-right">{t('market.columns.change24h')}</TableHead>
                    <TableHead className="w-8 max-sm:hidden" />
                  </TableRow>
                </TableHeader>
                <TableBody>
                  {(data?.sectors ?? []).map((sector, index) => (
                    <TableRow
                      key={sector.id}
                      className="group cursor-pointer transition-colors hover:bg-muted/40"
                      onClick={() =>
                        void navigate({
                          to: '/',
                          search: { category: sector.id, page: 1, sort: 'rank' },
                        })
                      }
                    >
                      <TableCell className="hidden text-center text-xs text-muted-foreground tabular-nums sm:table-cell">
                        {index + 1}
                      </TableCell>
                      <TableCell className="font-medium">
                        <Link
                          to="/"
                          search={{ category: sector.id, page: 1, sort: 'rank' }}
                          onClick={(e) => e.stopPropagation()}
                          className="max-sm:block max-sm:max-w-[5.5rem] max-sm:truncate hover:text-primary"
                        >
                          {sector.name}
                        </Link>
                      </TableCell>
                      <TableCell className="text-right text-muted-foreground tabular-nums">
                        {number(sector.coinCount)}
                      </TableCell>
                      <TableCell className="text-right font-medium tabular-nums">
                        {compactCurrency(sector.marketCap)}
                      </TableCell>
                      <TableCell className="hidden text-right text-muted-foreground tabular-nums sm:table-cell">
                        {compactCurrency(sector.volume24h)}
                      </TableCell>
                      <TableCell className="text-right">
                        <PriceChange value={sector.change24hPct} />
                      </TableCell>
                      <TableCell className="text-right max-sm:hidden">
                        <ArrowUpRight
                          aria-hidden
                          className="ml-auto size-4 text-muted-foreground transition-transform group-hover:translate-x-0.5 group-hover:-translate-y-0.5 group-hover:text-foreground"
                        />
                      </TableCell>
                    </TableRow>
                  ))}
                  {(!data || data.sectors.length === 0) && (
                    <TableRow>
                      <TableCell
                        colSpan={7}
                        className="py-8 text-center text-sm text-muted-foreground"
                      >
                        {t('market.table.empty')}
                      </TableCell>
                    </TableRow>
                  )}
                </TableBody>
              </Table>
            </div>
          )}
        </CardContent>
      </Card>
    </div>
  )
}



