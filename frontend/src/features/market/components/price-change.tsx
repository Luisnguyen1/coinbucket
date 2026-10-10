import { ArrowDownRight, ArrowUpRight } from 'lucide-react'

import { formatPercent, trendOf } from '@/lib/format'
import { cn } from '@/lib/utils'

type PriceChangeProps = {
  value: number | null | undefined
  className?: string
}

/** 24h change rendered as "+2.35%" in green, "-1.20%" in red, or "—" when unknown. */
export function PriceChange({ value, className }: PriceChangeProps) {
  const trend = trendOf(value)
  const Icon = trend === 'up' ? ArrowUpRight : trend === 'down' ? ArrowDownRight : null

  return (
    <span
      data-trend={trend}
      className={cn(
        'inline-flex items-center gap-0.5 font-medium tabular-nums',
        trend === 'up' && 'text-up',
        trend === 'down' && 'text-down',
        trend === 'flat' && 'text-muted-foreground',
        className,
      )}
    >
      {Icon && <Icon aria-hidden className="size-3.5" />}
      {formatPercent(value)}
    </span>
  )
}
