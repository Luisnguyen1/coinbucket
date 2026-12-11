import { createFileRoute, Link } from '@tanstack/react-router'
import { ArrowRight, Search, TriangleAlert } from 'lucide-react'
import { useEffect, useState } from 'react'
import { useTranslation } from 'react-i18next'
import { z } from 'zod'

import { buttonVariants } from '@/components/ui/button'
import { Card } from '@/components/ui/card'
import { Input } from '@/components/ui/input'
import { CoinTable } from '@/features/market/components/coin-table'
import { GlobalStatsBar } from '@/features/market/components/global-stats-bar'
import { HubStatusBadge } from '@/features/market/components/hub-status-badge'
import { useTickerSubscription } from '@/features/market/hooks/use-ticker-subscription'
import { Pagination } from '@/features/market/components/pagination'
import { useCoins, useGlobalStats, useSparklines } from '@/features/market/hooks/use-market-queries'
import { useVisitorWatchedSlugs } from '@/features/market/hooks/use-watchlist'
import { StaleBadge } from '@/features/market/components/stale-badge'
import { useFormat } from '@/lib/format'
import { seoMeta } from '@/lib/seo'

const PAGE_SIZE = 50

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
})

export const Route = createFileRoute('/')({
  validateSearch: searchSchema,
  // The market index is the landing page: keyword-rich VI title/description.
  head: () =>
    seoMeta({
      title: 'Giá Bitcoin, Ethereum & tiền mã hoá hôm nay | CoinBucket',
      description:
        'Bảng giá tiền mã hoá theo thời gian thực: giá Bitcoin (BTC), Ethereum (ETH), vốn hóa thị trường, khối lượng 24h và biến động giá — cập nhật liên tục, giao diện tiếng Việt.',
    }),
  component: MarketsPage,
})

function MarketsPage() {
  const { t } = useTranslation()
  const { page, sort, q } = Route.useSearch()
  const navigate = Route.useNavigate()
  // Star column for everyone: server set signed in, localStorage guest set otherwise (WCH-002).
  const watchedSlugs = useVisitorWatchedSlugs()
  const { compactNumber, number } = useFormat()
  const globalStats = useGlobalStats()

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
  })

  // 7-day trend series for this page of coins (one batched call; absent series
  // render as em dashes — the column never invents data).
  const slugs = (data?.items ?? []).map((coin) => coin.slug)
  useTickerSubscription(slugs)
  const sparklines = useSparklines(slugs)

  return (
    <div className="flex flex-col gap-8">
      {/* Single ambient brand glow, page top, dark theme only (DESIGN.md elevation layer). */}
      <div aria-hidden className="ambient-glow" />

      {/* Hero moment (Persuade, this page only): the headline plus the live pulse.
          Right of the copy stays quiet — the search omnibox lives in the header. */}
      <section className="enter-up flex flex-col gap-5 pt-2 md:pt-6">
        <div className="flex max-w-3xl flex-col gap-2.5">
          <h1 className="text-3xl font-semibold tracking-tight text-balance md:text-5xl md:leading-[1.08]">
            {t('market.hero.title')}
          </h1>
          <p className="text-sm text-muted-foreground md:text-base">
            {globalStats.data
              ? t('market.hero.subtitleLive', {
                  marketCap: compactNumber(globalStats.data.totalMarketCap),
                  coins: number(globalStats.data.activeCoins),
                })
              : t('market.subtitle')}
          </p>
        </div>
        <div className="flex flex-wrap items-center gap-3">
          <Link to="/trade" className={buttonVariants({ size: 'lg' })}>
            {t('market.hero.startTrading')}
            <ArrowRight aria-hidden className="size-4" />
          </Link>
          <HubStatusBadge />
        </div>
      </section>

      <GlobalStatsBar className="enter-up enter-delay-1" />

      <Card className="enter-up enter-delay-2 gap-3 py-3">
        <div className="flex flex-wrap items-center justify-between gap-3 px-3">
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
          <StaleBadge/>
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
          />
        )}

        {data && data.totalCount > 0 && (
          <div className="px-3">
            <Pagination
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
    </div>
  )
}
