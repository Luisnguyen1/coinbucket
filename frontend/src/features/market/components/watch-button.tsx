import { Star } from 'lucide-react'

import { Button } from '@/components/ui/button'
import type { CoinSummary } from '@/lib/api/types'
import { cn } from '@/lib/utils'

import { useToggleWatchlist } from '../hooks/use-watchlist'

export function WatchButton({ coin, watched }: { coin: CoinSummary; watched: boolean }) {
  const toggle = useToggleWatchlist()

  return (
    <Button
      variant="ghost"
      size="icon"
      className="size-7"
      aria-pressed={watched}
      aria-label={watched ? `Remove ${coin.name} from watchlist` : `Add ${coin.name} to watchlist`}
      onClick={(e) => {
        e.preventDefault()
        e.stopPropagation()
        toggle.mutate({ coin, watched })
      }}
    >
      <Star
        className={cn('size-4', watched ? 'fill-primary text-primary' : 'text-muted-foreground')}
      />
    </Button>
  )
}
