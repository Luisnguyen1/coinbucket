import type { ReactNode } from 'react'
import { Activity, ArrowLeftRight, ReceiptText, Wallet, type LucideIcon } from 'lucide-react'
import { useTranslation } from 'react-i18next'

import { Card } from '@/components/ui/card'
import { useFormat } from '@/lib/format'
import type { ExchangeOpsOverview } from '@/lib/api/types'
import { cn } from '@/lib/utils'

/** Bốn chỉ số gom nhanh từ overview: engine, khối lượng 24h, lệnh mở, quyết toán. */
export function OpsStatCards({ overview }: { overview: ExchangeOpsOverview }) {
  const { t } = useTranslation()
  const { compactNumber, number } = useFormat()

  const quoteVolume = overview.pairs.reduce((sum, pair) => sum + Number(pair.quoteVolume24h), 0)
  const openOrderCount = overview.pairs.reduce(
    (sum, pair) => sum + pair.openOrders.bidCount + pair.openOrders.askCount,
    0,
  )
  const openNotional = overview.pairs.reduce(
    (sum, pair) => sum + Number(pair.openOrders.bidNotional) + Number(pair.openOrders.askNotional),
    0,
  )

  return (
    <div className="grid gap-4 sm:grid-cols-2 xl:grid-cols-4">
      <StatCard
        icon={Activity}
        tint={overview.engineEnabled ? 'bg-up/10 text-up' : 'bg-down/10 text-down'}
        label={t('admin.ops.cards.engine')}
        value={overview.engineEnabled ? t('admin.ops.engineOn') : t('admin.ops.engineOff')}
        hint={t('admin.ops.cards.pairs', { count: overview.pairs.length })}
      />
      <StatCard
        icon={ArrowLeftRight}
        tint="bg-primary/10 text-primary"
        label={t('admin.ops.cards.volume24h')}
        value={`${compactNumber(quoteVolume)} USDT`}
        hint={t('admin.ops.cards.volumeHint')}
      />
      <StatCard
        icon={Wallet}
        tint="bg-info/10 text-info"
        label={t('admin.ops.cards.openOrders')}
        value={number(openOrderCount)}
        hint={`${compactNumber(openNotional)} USDT`}
      />
      <StatCard
        icon={ReceiptText}
        tint={
          overview.settlement.failed > 0
            ? 'bg-down/10 text-down'
            : 'bg-secondary text-secondary-foreground'
        }
        label={t('admin.ops.cards.settlement')}
        value={number(overview.settlement.pending)}
        hint={
          <span className={cn(overview.settlement.failed > 0 && 'text-down')}>
            {t('admin.ops.cards.failed', { count: overview.settlement.failed })}
          </span>
        }
      />
    </div>
  )
}

function StatCard({
  icon: Icon,
  tint,
  label,
  value,
  hint,
}: {
  icon: LucideIcon
  tint: string
  label: string
  value: string
  hint: ReactNode
}) {
  return (
    <Card className="gap-3 py-4">
      <div className="flex items-start justify-between gap-2 px-4">
        <span
          aria-hidden
          className={cn('flex size-8 items-center justify-center rounded-lg', tint)}
        >
          <Icon className="size-4" />
        </span>
      </div>
      <div className="flex flex-col gap-0.5 px-4">
        <span className="text-2xl leading-tight font-semibold tabular-nums">{value}</span>
        <span className="text-xs text-muted-foreground">{label}</span>
        <span className="text-xs text-muted-foreground">{hint}</span>
      </div>
    </Card>
  )
}
