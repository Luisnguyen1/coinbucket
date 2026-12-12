import { createFileRoute, Link } from '@tanstack/react-router'
import {
  GitCompareArrows,
  Search,
  ShieldCheck,
  Sparkles,
  TrendingDown,
  TrendingUp,
  TriangleAlert,
} from 'lucide-react'
import { useEffect, useMemo, useState } from 'react'
import { useTranslation } from 'react-i18next'
import { z } from 'zod'

import { Button, buttonVariants } from '@/components/ui/button'
import { Card } from '@/components/ui/card'
import { Input } from '@/components/ui/input'
import {
  Select,
  SelectContent,
  SelectItem,
  SelectTrigger,
  SelectValue,
} from '@/components/ui/select'
import { CategoryPills } from '@/features/market/components/category-pills'
import { CoinTable } from '@/features/market/components/coin-table'
import {
  CompareTray,
  type CompareSelectionCoin,
} from '@/features/market/components/compare-tray'
import { GlobalStatsBar } from '@/features/market/components/global-stats-bar'
import { Pagination } from '@/features/market/components/pagination'
import { TickerMarquee } from '@/features/market/components/ticker-marquee'
import { useCoins, useSparklines } from '@/features/market/hooks/use-market-queries'
import { useTickerSubscription } from '@/features/market/hooks/use-ticker-subscription'
import { useVisitorWatchedSlugs } from '@/features/market/hooks/use-watchlist'
import type { CoinSort } from '@/lib/api/types'
import { useFormat } from '@/lib/format'
import { seoMeta } from '@/lib/seo'
import { cn } from '@/lib/utils'

const PAGE_SIZE = 50
const MAX_COMPARE = 4

// `.default()` makes params optional for <Link to="/">; `.catch()` repairs hand-edited URLs.
const searchSchema = z.object({
  page: z.number().int().min(1).default(1).catch(1),
  sort: z
    .enum([
      'rank',
      'price_desc',
      'price_asc',
      'change_desc',
      'change_asc',
      'volume_desc',
      'market_cap_desc',
    ])
    .default('rank')
    .catch('rank'),
  q: z.string().optional().catch(undefined),
  category: z.string().optional().catch(undefined),
})

export const Route = createFileRoute('/')({
  validateSearch: searchSchema,
  // The market index is the landing page: keyword-rich VI title/description.
  head: () =>
    seoMeta({
      title: 'Tra cứu Giá Bitcoin, Ethereum & Phân tích Tiền mã hóa | CoinBucket',
      description:
        'Nền tảng tra cứu dữ liệu, so sánh tiền mã hóa, theo dõi danh sách và phân tích cùng trợ lý AI — cập nhật theo thời gian thực, phi lưu ký, giao diện tiếng Việt.',
    }),
  component: MarketsPage,
})

function MarketsPage() {
  const { t } = useTranslation()
  const { page, sort, q, category } = Route.useSearch()
  const navigate = Route.useNavigate()
  // Star column for everyone: server set signed in, localStorage guest set otherwise (WCH-002).
  const watchedSlugs = useVisitorWatchedSlugs()
  const { number, time } = useFormat()

  // Debounce the search box into the URL.
  const [searchText, setSearchText] = useState(q ?? '')
  useEffect(() => {
    const handle = setTimeout(() => {
      const next = searchText.trim() || undefined
      if (next !== q) void navigate({ search: (prev) => ({ ...prev, q: next, page: 1 }) })
    }, 300)
    return () => clearTimeout(handle)
  }, [searchText, q, navigate])

  const { data, isLoading, isError, error, refetch } = useCoins({
    page,
    pageSize: PAGE_SIZE,
    sort,
    search: q,
    category,
  })

  // Quick-compare selection (up to 4 coins), retaining chip metadata across page/filter changes.
  const [compareSelection, setCompareSelection] = useState<CompareSelectionCoin[]>([])
  const selectedCompareSlugs = useMemo(
    () => new Set(compareSelection.map((c) => c.slug)),
    [compareSelection],
  )

  const handleToggleCompare = (slug: string) => {
    setCompareSelection((prev) => {
      if (prev.some((c) => c.slug === slug)) {
        return prev.filter((c) => c.slug !== slug)
      }
      if (prev.length >= MAX_COMPARE) return prev
      const match = data?.items.find((c) => c.slug === slug)
      if (!match) return prev
      return [
        ...prev,
        {
          slug: match.slug,
          symbol: match.symbol,
          name: match.name,
          imageUrl: match.imageUrl,
        },
      ]
    })
  }

  // 7-day trend series for this page of coins (one batched call; absent series
  // render as em dashes — the column never invents data).
  const slugs = (data?.items ?? []).map((coin) => coin.slug)
  useTickerSubscription(slugs)
  const sparklines = useSparklines(slugs)

  // One freshness stamp for the whole table (never per row): the newest ticker time on this page.
  const lastUpdated = useMemo(() => {
    const stamps = (data?.items ?? [])
      .map((coin) => Date.parse(coin.lastUpdatedAt))
      .filter((stamp) => Number.isFinite(stamp))
    return stamps.length > 0 ? new Date(Math.max(...stamps)) : null
  }, [data?.items])

  return (
    <div className={cn('flex flex-col gap-6', compareSelection.length > 0 && 'pb-16')}>
      {/* Single ambient brand glow, page top, dark theme only (DESIGN.md elevation layer). */}
      <div aria-hidden className="ambient-glow" />

      {/* Hero moment (Persuade, this page only): the headline plus research CTAs. */}
      <section className="enter-up flex flex-col gap-3 pt-0 md:gap-4 md:pt-4">
        <div className="flex max-w-3xl flex-col gap-2">
          <h1 className="text-2xl font-semibold tracking-tight text-balance md:text-4xl md:leading-[1.1]">
            {t('market.hero.title')}
          </h1>
          {/* One plain sentence, no dot-run meta: the numbers live in the KPI strip below. */}
          <p className="hidden text-sm text-muted-foreground md:block md:text-base">
            {t('market.subtitle')}
          </p>
        </div>
        <div className="flex flex-wrap items-center gap-3">
          <Link to={'/compare' as string} className={buttonVariants({ size: 'lg' })}>
            <GitCompareArrows aria-hidden className="size-4" />
            {t('market.hero.compareCta')}
          </Link>
          <Link
            to={'/analyst' as string}
            className={buttonVariants({ variant: 'outline', size: 'lg' })}
          >
            <Sparkles aria-hidden className="size-4 text-link" />
            {t('market.hero.analystCta')}
          </Link>
        </div>
      </section>

      <TickerMarquee coins={data?.items ?? []} isLoading={isLoading} />

      <GlobalStatsBar className="enter-up enter-delay-1" />

      <Card className="enter-up enter-delay-2 gap-3 py-3">
        <div className="flex flex-col gap-3 px-3">
          <div className="flex flex-wrap items-center gap-2">
            <div className="relative w-full max-w-xs">
              <Search
                aria-hidden
                className="pointer-events-none absolute top-1/2 left-2.5 size-4 -translate-y-1/2 text-muted-foreground"
              />
              <Input
                value={searchText}
                onChange={(e) => setSearchText(e.target.value)}
                placeholder={t('market.search.placeholder')}
                aria-label={t('market.search.label')}
                className="pl-8"
              />
            </div>
            {data && data.totalCount > 0 && (
              <span className="text-xs text-muted-foreground tabular-nums">
                {t('market.coinCount', { total: number(data.totalCount) })}
              </span>
            )}
            <div className="ml-auto flex w-full items-center gap-2 sm:w-auto">
              <Select
                value={sort}
                onValueChange={(next) =>
                  void navigate({
                    search: (prev) => ({ ...prev, sort: next as CoinSort, page: 1 }),
                  })
                }
              >
                <SelectTrigger
                  aria-label={t('market.sort.label')}
                  className="h-9 min-w-0 flex-1 text-xs sm:w-[11rem] sm:flex-none"
                >
                  <SelectValue />
                </SelectTrigger>
                <SelectContent>
                  <SelectItem value="rank">{t('market.sort.rank')}</SelectItem>
                  <SelectItem value="market_cap_desc">{t('market.sort.market_cap_desc')}</SelectItem>
                  <SelectItem value="volume_desc">{t('market.sort.volume_desc')}</SelectItem>
                  <SelectItem value="price_desc">{t('market.sort.price_desc')}</SelectItem>
                  <SelectItem value="price_asc">{t('market.sort.price_asc')}</SelectItem>
                  <SelectItem value="change_desc">{t('market.sort.change_desc')}</SelectItem>
                  <SelectItem value="change_asc">{t('market.sort.change_asc')}</SelectItem>
                </SelectContent>
              </Select>
              {/* One row on a phone: sort + two icon toggles (labels stay for screen readers). */}
              <Button
                type="button"
                variant={sort === 'change_desc' ? 'secondary' : 'outline'}
                size="sm"
                aria-pressed={sort === 'change_desc'}
                aria-label={t('market.topGainers')}
                title={t('market.topGainers')}
                className="shrink-0 px-2 sm:px-3"
                onClick={() =>
                  void navigate({ search: (prev) => ({ ...prev, sort: 'change_desc', page: 1 }) })
                }
              >
                <TrendingUp aria-hidden className="size-3.5 text-up" />
                <span className="hidden sm:inline">{t('market.topGainers')}</span>
              </Button>
              <Button
                type="button"
                variant={sort === 'change_asc' ? 'secondary' : 'outline'}
                size="sm"
                aria-pressed={sort === 'change_asc'}
                aria-label={t('market.topLosers')}
                title={t('market.topLosers')}
                className="shrink-0 px-2 sm:px-3"
                onClick={() =>
                  void navigate({ search: (prev) => ({ ...prev, sort: 'change_asc', page: 1 }) })
                }
              >
                <TrendingDown aria-hidden className="size-3.5 text-down" />
                <span className="hidden sm:inline">{t('market.topLosers')}</span>
              </Button>
            </div>
          </div>
          <CategoryPills
            selectedCategory={category}
            onSelectCategory={(nextCategory) =>
              void navigate({ search: (prev) => ({ ...prev, category: nextCategory, page: 1 }) })
            }
          />
        </div>

        {isError ? (
          <div className="flex flex-col items-center gap-3 px-3 py-14 text-center">
            <span
              aria-hidden
              className="flex size-11 items-center justify-center rounded-full bg-destructive/10"
            >
              <TriangleAlert className="size-5 text-destructive" />
            </span>
            <p className="max-w-md text-sm text-destructive">
              {t('market.loadError', { message: error.message })}
            </p>
            <button
              type="button"
              onClick={() => void refetch()}
              className={buttonVariants({ variant: 'outline', size: 'sm' })}
            >
              {t('market.errorRetry')}
            </button>
          </div>
        ) : (
          <CoinTable
            coins={data?.items ?? []}
            isLoading={isLoading}
            sort={sort}
            onSortChange={(next) =>
              void navigate({ search: (prev) => ({ ...prev, sort: next, page: 1 }) })
            }
            watchedSlugs={watchedSlugs}
            sparklines={sparklines.data ?? {}}
            selectedCompareSlugs={selectedCompareSlugs}
            onToggleCompare={handleToggleCompare}
            maxCompare={MAX_COMPARE}
            stickyHeader
          />
        )}

        {!isError && (
          <div className="flex flex-wrap items-center justify-between gap-2 px-3 pt-1 text-xs text-muted-foreground">
            <span className="inline-flex items-center gap-1.5">
              <ShieldCheck aria-hidden className="size-3.5 text-link" />
              {t('market.hero.complianceBadge')}
            </span>
            <span className="tabular-nums">
              {lastUpdated ? t('market.updatedAt', { time: time(lastUpdated) }) : t('common.none')}
            </span>
          </div>
        )}

        {data && data.totalCount > 0 && (
          <div className="px-3">
            <Pagination
              compact
              page={data.page}
              pageSize={data.pageSize}
              totalCount={data.totalCount}
              onPageChange={(next) =>
                void navigate({ search: (prev) => ({ ...prev, page: next }) })
              }
            />
          </div>
        )}
      </Card>

      <CompareTray
        selectedCoins={compareSelection}
        maxCount={MAX_COMPARE}
        onRemove={(slug) => setCompareSelection((prev) => prev.filter((c) => c.slug !== slug))}
        onClear={() => setCompareSelection([])}
      />
    </div>
  )
}
