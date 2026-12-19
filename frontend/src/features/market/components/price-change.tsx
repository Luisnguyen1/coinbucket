import { ArrowDownRight, ArrowUpRight } from 'lucide-react'

import { formatPercent, trendOf } from '@/lib/format'
import { cn } from '@/lib/utils'

type PriceChangeProps = {
  value: number | null | undefined
  className?: string
}

/** 24h change as a soft-tinted chip: "+2.35%" green, "-1.20%" red, "—" when unknown. */
export function PriceChange({ value, className }: PriceChangeProps) {
  const trend = trendOf(value)
  const Icon = trend === 'up' ? ArrowUpRight : trend === 'down' ? ArrowDownRight : null

  return (
    <span
      data-trend={trend}
      className={cn(
        'inline-flex items-center justify-end gap-0.5 rounded-md px-1.5 py-0.5 text-[12px] font-medium tabular-nums sm:text-[13px]',
        // G3: on a phone the tinted chip + arrow eats the 24h column; plain coloured text fits.
        'max-sm:bg-transparent max-sm:px-0 max-sm:py-0',
        trend === 'up' && 'bg-up/10 text-up',
        trend === 'down' && 'bg-down/10 text-down',
        trend === 'flat' && 'text-muted-foreground',
        className,
      )}
    >
      {Icon && <Icon aria-hidden className="size-3.5 max-sm:hidden" />}
      {formatPercent(value)}
    </span>
  )
}
