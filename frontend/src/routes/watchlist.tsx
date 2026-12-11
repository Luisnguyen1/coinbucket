import { createFileRoute, Link } from '@tanstack/react-router'
import { Briefcase, GitCompareArrows, LogIn, Sparkles, Star } from 'lucide-react'
import { useState } from 'react'
import { useTranslation } from 'react-i18next'

import { Button, buttonVariants } from '@/components/ui/button'
import { Card } from '@/components/ui/card'
import { useAiDrawer } from '@/features/analysis/use-ai-drawer'
import { useAuth } from '@/features/auth/hooks/use-auth'
import { CoinTable } from '@/features/market/components/coin-table'
import { PaperPortfolio } from '@/features/market/components/paper-portfolio'
import { useSparklines } from '@/features/market/hooks/use-market-queries'
import { useGuestWatchlist } from '@/features/market/lib/guest-watchlist'
import {
  useVisitorWatchedSlugs,
  useWatchedSlugs,
  useWatchlist,
} from '@/features/market/hooks/use-watchlist'
import { seoMeta } from '@/lib/seo'
import { useTickerSubscription } from '@/features/market/hooks/use-ticker-subscription'

export const Route = createFileRoute('/watchlist')({
  // Open to guests (WCH-002): anonymous visitors see their localStorage stars
  // read-only with a login-to-sync hint; the merge happens at login.
  // Private per-user data; never indexable.
  head: () =>
    seoMeta({
      title: 'Danh sách theo dõi | CoinBucket',
      description: 'Các đồng tiền mã hoá bạn đang theo dõi, với giá cập nhật liên tục.',
      noIndex: true,
    }),
  component: WatchlistPage,
})

function WatchlistPage() {
  const { t } = useTranslation()
  const { isAuthenticated } = useAuth()
  const watchedSet = useVisitorWatchedSlugs()
  const openAiDrawer = useAiDrawer((s) => s.openWith)
  const watchedSlugs = Array.from(watchedSet).slice(0, 4)
  const [paperOpen, setPaperOpen] = useState(false)

  return (
    <div className="flex flex-col gap-6">
      <div className="flex flex-wrap items-end justify-between gap-3">
        <div className="flex flex-col gap-1">
          <h1 className="text-2xl font-semibold tracking-tight">{t('watchlist.title')}</h1>
          <p className="text-sm text-muted-foreground">{t('watchlist.subtitle')}</p>
        </div>
        <div className="flex flex-wrap items-center gap-2">
          {watchedSet.size > 0 && (
            <Button
              type="button"
              variant={paperOpen ? 'default' : 'outline'}
              size="sm"
              aria-pressed={paperOpen}
              onClick={() => setPaperOpen((prev) => !prev)}
            >
              <Briefcase aria-hidden className="size-4" />
              {paperOpen ? t('watchlist.paper.toggleOn') : t('watchlist.paper.toggleOff')}
            </Button>
          )}
          {watchedSlugs.length >= 2 && (
            <Link
              to="/compare"
              search={{ coins: watchedSlugs.join(',') }}
              className={buttonVariants({ variant: 'outline', size: 'sm' })}
            >
              <GitCompareArrows aria-hidden className="size-4" />
              {t('market.hero.compareCta')}
            </Link>
          )}
          {watchedSlugs.length >= 1 && (
            <Button
              type="button"
              variant="outline"
              size="sm"
              onClick={() => openAiDrawer(watchedSlugs, 'comprehensive')}
            >
              <Sparkles aria-hidden className="size-4 text-link" />
              {t('market.hero.analystCta')}
            </Button>
          )}
          {!isAuthenticated && <GuestSyncHint />}
        </div>
      </div>

      {isAuthenticated ? (
        <ServerWatchlist paperOpen={paperOpen} />
      ) : (
        <GuestWatchlist paperOpen={paperOpen} />
      )}
    </div>
  )
}

/** Login CTA shown next to the guest stars (WCH-002). */
function GuestSyncHint() {
  const { t } = useTranslation()
  return (
    <Link
      to="/login"
      search={{ redirect: '/watchlist' }}
      className={buttonVariants({ variant: 'outline', size: 'sm' })}
    >
      <LogIn aria-hidden className="size-4" />
      {t('watchlist.guestLogin')}
    </Link>
  )
}

function ServerWatchlist({ paperOpen }: { paperOpen: boolean }) {
  const { t } = useTranslation()
  const { data, isLoading, isError, error } = useWatchlist()
  const watchedSlugs = useWatchedSlugs()
  const coins = data ?? []
  useTickerSubscription(coins.map((coin) => coin.slug))
  const sparklines = useSparklines(coins.map((coin) => coin.slug))

  return (
    <>
      {paperOpen && (isLoading || coins.length > 0) && (
        <PaperPortfolio coins={coins} isLoading={isLoading} />
      )}
      <Card className="enter-up py-3">
        {isError ? (
          <p className="py-10 text-center text-sm text-destructive">
            {t('watchlist.loadError', { message: error.message })}
          </p>
        ) : !isLoading && coins.length === 0 ? (
          <EmptyWatchlist
            title={t('watchlist.emptyTitle')}
            body={t('watchlist.empty')}
            primary={{ to: '/', label: t('watchlist.browse') }}
          />
        ) : (
          <CoinTable
            coins={coins}
            isLoading={isLoading}
            watchedSlugs={watchedSlugs}
            sparklines={sparklines.data ?? {}}
          />
        )}
      </Card>
    </>
  )
}

/** Guest view: read-only stars from localStorage + the sync hint. */
function GuestWatchlist({ paperOpen }: { paperOpen: boolean }) {
  const { t } = useTranslation()
  const guest = useGuestWatchlist()
  useTickerSubscription(guest.map((entry) => entry.slug))
  const guestSlugs = new Set(guest.map((entry) => entry.slug))
  const sparklines = useSparklines(guest.map((entry) => entry.slug))

  return (
    <>
      {paperOpen && guest.length > 0 && <PaperPortfolio coins={guest} />}
      <Card className="enter-up py-3">
        {guest.length === 0 ? (
          <EmptyWatchlist
            title={t('watchlist.emptyGuestTitle')}
            body={t('watchlist.empty')}
            primary={{ to: '/', label: t('watchlist.browse') }}
            secondary={{ to: '/login', label: t('watchlist.guestLogin') }}
          />
        ) : (
          <>
            <p className="flex items-center gap-2 border-b px-4 pb-3 text-sm text-muted-foreground">
              <Star aria-hidden className="size-4 fill-link text-link" />
              {t('watchlist.guestHint')}
            </p>
            <CoinTable
              coins={guest}
              watchedSlugs={guestSlugs}
              watchDisabled
              sparklines={sparklines.data ?? {}}
            />
          </>
        )}
      </Card>
    </>
  )
}

type EmptyWatchlistProps = {
  title: string
  body: string
  primary: { to: '/' | '/login'; label: string }
  secondary?: { to: '/' | '/login'; label: string }
}

/**
 * Designed empty state: a star composition (amber star on a soft disc, a quiet
 * echo star behind), a named heading and one clear action. Guest and signed-in
 * variants differ by heading and the second CTA (login-to-sync).
 */
function EmptyWatchlist({ title, body, primary, secondary }: EmptyWatchlistProps) {
  return (
    <div className="flex flex-col items-center gap-4 px-6 py-14 text-center">
      <span aria-hidden className="relative inline-flex">
        <Star className="absolute -top-1 -right-2 size-3.5 -rotate-12 text-muted-foreground/50" />
        <span className="flex size-14 items-center justify-center rounded-full bg-muted ring-1 ring-foreground/10 ring-inset">
          <Star className="size-6 fill-link text-link" />
        </span>
      </span>
      <div className="flex flex-col gap-1.5">
        <p className="text-base font-semibold">{title}</p>
        <p className="mx-auto max-w-sm text-sm leading-relaxed text-muted-foreground">{body}</p>
      </div>
      <div className="flex flex-wrap items-center justify-center gap-2.5">
        <Link to={primary.to} className={buttonVariants()}>
          {primary.label}
        </Link>
        {secondary &&
          (secondary.to === '/login' ? (
            <Link
              to="/login"
              search={{ redirect: '/watchlist' }}
              className={buttonVariants({ variant: 'outline' })}
            >
              {secondary.label}
            </Link>
          ) : (
            <Link to="/" className={buttonVariants({ variant: 'outline' })}>
              {secondary.label}
            </Link>
          ))}
      </div>
    </div>
  )
}
