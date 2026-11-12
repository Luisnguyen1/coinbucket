import { useState } from 'react'
import { useTranslation } from 'react-i18next'
import { FlaskConical } from 'lucide-react'

import { Badge } from '@/components/ui/badge'
import { Skeleton } from '@/components/ui/skeleton'
import { Tabs, TabsContent, TabsList, TabsTrigger } from '@/components/ui/tabs'
import { useMyAssets } from '@/features/trading/hooks/use-trading-queries'

import { useWalletNetworks } from '../hooks/use-wallet-queries'
import { DepositPanel } from './deposit-panel'
import { TransferHistory } from './transfer-history'
import { WithdrawForm } from './withdraw-form'

/**
 * /wallet — deposit/withdraw overview with per-network tabs (BTC/ETH/BSC/TRON
 * from the networks registry). Honest "simulated environment" badge up top:
 * this exchange runs simulated custody, so no real funds move.
 */
export function WalletPage() {
  const { t } = useTranslation()
  const networks = useWalletNetworks()
  const assets = useMyAssets(true)
  const [activeNetwork, setActiveNetwork] = useState<string | null>(null)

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
        <Skeleton className="h-8 w-64" />
        <Skeleton className="h-9 w-full max-w-md" />
        <div className="grid gap-6 lg:grid-cols-2">
          <Skeleton className="h-80" />
          <Skeleton className="h-80" />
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
      <div className="flex flex-wrap items-center gap-3">
        <div className="flex flex-col gap-1">
          <h1 className="text-2xl font-semibold tracking-tight">{t('wallet.title')}</h1>
          <p className="text-sm text-muted-foreground">{t('wallet.subtitle')}</p>
        </div>
        <Badge variant="secondary" className="gap-1.5 normal-case">
          <FlaskConical aria-hidden className="size-3.5" />
          {t('wallet.simulatedBadge')}
        </Badge>
      </div>

      <Tabs
        value={current.code}
        onValueChange={(code) => setActiveNetwork(code)}
      >
        <TabsList className="flex-wrap">
          {list.map((network) => (
            <TabsTrigger key={network.code} value={network.code}>
              {network.name}
            </TabsTrigger>
          ))}
        </TabsList>

        {list.map((network) => (
          <TabsContent key={network.code} value={network.code} className="mt-4">
            {network.code === current.code && (
              <div className="grid items-start gap-6 lg:grid-cols-2">
                <DepositPanel network={network} />
                <WithdrawForm network={network} balances={assets.data?.balances} />
              </div>
            )}
          </TabsContent>
        ))}
      </Tabs>

      <TransferHistory />
    </div>
  )
}
