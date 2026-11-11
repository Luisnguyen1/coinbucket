import { Star } from 'lucide-react'
import { useTranslation } from 'react-i18next'

import { Button } from '@/components/ui/button'
import type { CoinSummary } from '@/lib/api/types'
import { cn } from '@/lib/utils'

import { useToggleWatchlist } from '../hooks/use-watchlist'

export function WatchButton({ coin, watched }: { coin: CoinSummary; watched: boolean }) {
  const { t } = useTranslation()
  const toggle = useToggleWatchlist()

  return (
    <Button
      variant="ghost"
      size="icon"
      className="size-7"
      aria-pressed={watched}
      aria-label={t(watched ? 'market.watch.remove' : 'market.watch.add', { name: coin.name })}
      onClick={(e) => {
        e.preventDefault()
        e.stopPropagation()
        toggle.mutate({ coin, watched })
      }}
    >
      <Star
        aria-hidden
        className={cn('size-4', watched ? 'fill-link text-link' : 'text-muted-foreground')}
      />
    </Button>
  )
}
