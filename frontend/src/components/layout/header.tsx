import { Link } from '@tanstack/react-router'
import { Coins } from 'lucide-react'

import { UserMenu } from '@/features/auth/components/user-menu'
import type { HubStatus } from '@/features/market/hooks/use-market-hub'
import { cn } from '@/lib/utils'

import { ThemeToggle } from './theme-toggle'

const HUB_LABEL: Record<HubStatus, string> = {
  connecting: 'Connecting',
  live: 'Live',
  reconnecting: 'Reconnecting',
  offline: 'Offline',
}

function LiveIndicator({ status }: { status: HubStatus }) {
  return (
    <span
      className="hidden items-center gap-1.5 text-xs text-muted-foreground sm:inline-flex"
      title="Real-time price feed"
    >
      <span
        className={cn(
          'size-2 rounded-full',
          status === 'live' && 'animate-pulse bg-up',
          (status === 'connecting' || status === 'reconnecting') && 'bg-primary',
          status === 'offline' && 'bg-down',
        )}
      />
      {HUB_LABEL[status]}
    </span>
  )
}

const navLinkClass =
  'text-sm text-muted-foreground transition-colors hover:text-foreground [&.active]:font-medium [&.active]:text-foreground'

export function Header({ hubStatus }: { hubStatus: HubStatus }) {
  return (
    <header className="sticky top-0 z-40 border-b bg-background/80 backdrop-blur">
      <div className="mx-auto flex h-14 max-w-7xl items-center gap-6 px-4">
        <Link to="/" className="flex items-center gap-2 font-semibold">
          <Coins className="size-5 text-primary" />
          CoinBucket
        </Link>
        <nav className="flex items-center gap-4">
          <Link to="/" className={navLinkClass} activeOptions={{ exact: true }}>
            Markets
          </Link>
          <Link to="/watchlist" className={navLinkClass}>
            Watchlist
          </Link>
        </nav>
        <div className="ml-auto flex items-center gap-2">
          <LiveIndicator status={hubStatus} />
          <ThemeToggle />
          <UserMenu />
        </div>
      </div>
    </header>
  )
}
