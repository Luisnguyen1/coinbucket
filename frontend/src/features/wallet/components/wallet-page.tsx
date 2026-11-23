import { FlaskConical } from 'lucide-react'
import { useState } from 'react'
import { useTranslation } from 'react-i18next'

import { Badge } from '@/components/ui/badge'
import { Card, CardContent, CardHeader } from '@/components/ui/card'
import { Skeleton } from '@/components/ui/skeleton'
import {
  Select,
  SelectContent,
  SelectItem,
  SelectTrigger,
  SelectValue,
} from '@/components/ui/select'
import { useMyAssets } from '@/features/trading/hooks/use-trading-queries'
import { cn } from '@/lib/utils'

import { useWalletNetworks } from '../hooks/use-wallet-queries'
import { AssetList } from './asset-list'
import { BalanceHero } from './balance-hero'
import { DepositPanel } from './deposit-panel'
import { TransferHistory } from './transfer-history'
import { WithdrawForm } from './withdraw-form'

type Panel = 'deposit' | 'withdraw' | 'history'

const PANELS: { value: Panel; key: 'wallet.panel.deposit' | 'wallet.panel.withdraw' | 'wallet.panel.history' }[] = [
  { value: 'deposit', key: 'wallet.panel.deposit' },
  { value: 'withdraw', key: 'wallet.panel.withdraw' },
  { value: 'history', key: 'wallet.panel.history' },
]

/**
 * /wallet — balance hero with count-up, one operations card (segmented
 * Deposit/Withdraw/History + network select), balances and transfer history.
 * Honest "simulated environment" badge up top: this exchange runs simulated
 * custody, so no real funds move. The page's single ambient amber glow sits
 * behind the hero, dark theme only.
 */
export function WalletPage() {
  const { t } = useTranslation()
  const networks = useWalletNetworks()
  const assets = useMyAssets(true)
  const [activeNetwork, setActiveNetwork] = useState<string | null>(null)
  const [panel, setPanel] = useState<Panel>('deposit')
  const [balancesHidden, setBalancesHidden] = useState(false)

  if (networks.isError) {
    return (
      <p className="py-10 text-center text-sm text-destructive">
        {t('wallet.loadError', { message: networks.error.message })}
      </p>
    )
  }

  if (!networks.data) {
    return (
      <div className="flex flex-col gap-4">
        <Skeleton className="skeleton-shimmer h-8 w-64" />
        <Skeleton className="skeleton-shimmer h-9 w-full max-w-md" />
        <div className="grid gap-6 lg:grid-cols-2">
          <Skeleton className="skeleton-shimmer h-80" />
          <Skeleton className="skeleton-shimmer h-80" />
        </div>
      </div>
    )
  }

  const list = networks.data
  if (list.length === 0) {
    return (
      <div className="flex flex-col items-center gap-3 rounded-xl border bg-card px-6 py-14 text-center">
        <h2 className="text-base font-semibold">{t('wallet.emptyTitle')}</h2>
        <p className="max-w-md text-sm leading-relaxed text-muted-foreground">
          {t('wallet.emptyBody')}
        </p>
      </div>
    )
  }
  const first = list[0]
  if (!first) return null
  const current = list.find((n) => n.code === activeNetwork) ?? first

  return (
    <div className="flex flex-col gap-6">
      <div className="ambient-glow" aria-hidden />
      <div className="enter-up flex flex-wrap items-center justify-between gap-3">
        <div className="flex flex-col gap-1">
          <h1 className="text-2xl font-semibold tracking-tight">{t('wallet.title')}</h1>
          <p className="text-sm text-muted-foreground">{t('wallet.subtitle')}</p>
        </div>
        <Badge variant="secondary" className="gap-1.5 normal-case">
          <FlaskConical aria-hidden className="size-3.5" />
          {t('wallet.simulatedBadge')}
        </Badge>
      </div>

      <BalanceHero
        assets={assets.data}
        isLoading={assets.isLoading}
        hidden={balancesHidden}
        onToggleHidden={() => setBalancesHidden((v) => !v)}
      />

      <Card className="enter-up enter-delay-1">
        <CardHeader className="flex-col gap-3 sm:flex-row sm:items-center sm:justify-between">
          <div
            role="group"
            aria-label={t('wallet.panel.label')}
            className="flex w-fit gap-1 rounded-lg bg-muted p-1"
          >
            {PANELS.map(({ value, key }) => (
              <button
                key={value}
                type="button"
                aria-pressed={panel === value}
                onClick={() => setPanel(value)}
                className={cn(
                  'inline-flex h-8 items-center rounded-md px-3 text-sm font-medium transition-colors outline-none focus-visible:ring-[3px] focus-visible:ring-ring/50',
                  panel === value
                    ? 'bg-background text-foreground'
                    : 'text-muted-foreground hover:text-foreground',
                )}
              >
                {t(key)}
              </button>
            ))}
          </div>
          <div className="flex items-center gap-2">
            <span id="wallet-network-label" className="text-xs text-muted-foreground">
              {t('wallet.panel.networkLabel')}
            </span>
            <Select value={current.code} onValueChange={(code) => setActiveNetwork(code)}>
              <SelectTrigger
                className="w-44"
                aria-label={t('wallet.panel.networkLabel')}
              >
                <SelectValue />
              </SelectTrigger>
              <SelectContent>
                {list.map((network) => (
                  <SelectItem key={network.code} value={network.code}>
                    {network.name}
                  </SelectItem>
                ))}
              </SelectContent>
            </Select>
          </div>
        </CardHeader>
        <CardContent>
          {panel === 'deposit' && <DepositPanel network={current} />}
          {panel === 'withdraw' && (
            <WithdrawForm network={current} balances={assets.data?.balances} />
          )}
          {panel === 'history' && <TransferHistory />}
        </CardContent>
      </Card>

      <div className="enter-up enter-delay-2">
        <AssetList assets={assets.data} isLoading={assets.isLoading} hidden={balancesHidden} />
      </div>
    </div>
  )
}
