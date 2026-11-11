import { createFileRoute } from '@tanstack/react-router'
import { Search } from 'lucide-react'
import { useEffect, useState } from 'react'
import { useTranslation } from 'react-i18next'
import { z } from 'zod'

import { Card } from '@/components/ui/card'
import { Input } from '@/components/ui/input'
import { useAuth } from '@/features/auth/hooks/use-auth'
import { CoinTable } from '@/features/market/components/coin-table'
import { GlobalStatsBar } from '@/features/market/components/global-stats-bar'
import { Pagination } from '@/features/market/components/pagination'
import { useCoins } from '@/features/market/hooks/use-market-queries'
import { useWatchedSlugs } from '@/features/market/hooks/use-watchlist'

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
  component: MarketsPage,
})

function MarketsPage() {
  const { t } = useTranslation()
  const { page, sort, q } = Route.useSearch()
  const navigate = Route.useNavigate()
  const { isAuthenticated } = useAuth()
  const watchedSlugs = useWatchedSlugs()

  // Debounce the search box into the URL.
  const [searchText, setSearchText] = useState(q ?? '')
  useEffect(() => {
    const handle = setTimeout(() => {
      const next = searchText.trim() || undefined
      if (next !== q) void navigate({ search: (prev) => ({ ...prev, q: next, page: 1 }) })
    }, 300)
    return () => clearTimeout(handle)
  }, [searchText, q, navigate])

  const { data, isLoading, isError, error } = useCoins({
    page,
    pageSize: PAGE_SIZE,
    sort,
    search: q,
  })

  return (
    <div className="flex flex-col gap-6">
      <div className="flex flex-col gap-1">
        <h1 className="text-2xl font-semibold tracking-tight">{t('market.title')}</h1>
        <p className="text-sm text-muted-foreground">{t('market.subtitle')}</p>
      </div>

      <GlobalStatsBar />

      <Card className="gap-3 py-3">
        <div className="flex items-center justify-between gap-3 px-3">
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
        </div>

        {isError ? (
          <p className="px-3 py-10 text-center text-sm text-destructive">
            {t('market.loadError', { message: error.message })}
          </p>
        ) : (
          <CoinTable
            coins={data?.items ?? []}
            isLoading={isLoading}
            sort={sort}
            onSortChange={(next) =>
              void navigate({ search: (prev) => ({ ...prev, sort: next, page: 1 }) })
            }
            watchedSlugs={isAuthenticated ? watchedSlugs : undefined}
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
