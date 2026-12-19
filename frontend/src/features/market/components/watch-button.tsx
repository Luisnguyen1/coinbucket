import { Star } from 'lucide-react'
import { useTranslation } from 'react-i18next'

import { Button } from '@/components/ui/button'
import { useAuth } from '@/features/auth/hooks/use-auth'
import type { CoinSummary } from '@/lib/api/types'
import { cn } from '@/lib/utils'

import { toggleGuestWatch } from '../lib/guest-watchlist'
import { useToggleWatchlist } from '../hooks/use-watchlist'

/**
 * Star toggle: optimistic on the server watchlist when signed in; for anonymous
 * visitors it stars into the localStorage guest set (WCH-002) — merged into the
 * account automatically at the next login. The star pops (quick zoom) when the
 * state flips; disabled under prefers-reduced-motion.
 */
export function WatchButton({ coin, watched }: { coin: CoinSummary; watched: boolean }) {
  const { t } = useTranslation()
  const { isAuthenticated } = useAuth()
  const toggle = useToggleWatchlist()

  return (
    <Button
      variant="ghost"
      size="icon"
      className="relative size-7 rounded-full before:absolute before:-inset-1.5 before:content-[''] hover:bg-accent"
      aria-pressed={watched}
      aria-label={t(watched ? 'market.watch.remove' : 'market.watch.add', { name: coin.name })}
      onClick={(e) => {
        e.preventDefault()
        e.stopPropagation()
        if (isAuthenticated) {
          toggle.mutate({ coin, watched })
        } else {
          toggleGuestWatch(coin)
        }
      }}
    >
      <Star
        key={watched ? 'on' : 'off'}
        aria-hidden
        className={cn(
          'size-4 animate-in duration-150 zoom-in-50',
          'motion-reduce:animate-none',
          watched ? 'fill-link text-link' : 'text-muted-foreground',
        )}
      />
    </Button>
  )
}
