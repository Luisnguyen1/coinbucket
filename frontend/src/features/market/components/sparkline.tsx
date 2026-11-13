import { useId } from 'react'

import { cn } from '@/lib/utils'

type SparklineProps = {
  prices: number[]
  /** Logical viewBox size; the element scales to its className box. */
  width?: number
  height?: number
  className?: string
}

const LINE_WIDTH = 1.5
const PAD = 3

/**
 * Tiny inline trend chart for table rows: one stroked path over a soft gradient
 * area (the DESIGN.md "chart area gradient fill" vocabulary, scaled down).
 * Tinted by the 7-day direction — up green, down red. Purely decorative, so it
 * is aria-hidden; the numeric columns next to it carry the data.
 */
export function Sparkline({ prices, width = 120, height = 36, className }: SparklineProps) {
  const gradientId = useId()

  if (prices.length < 2) return null

  const first = prices[0] ?? 0
  const last = prices[prices.length - 1] ?? 0
  const up = last >= first
  const color = up ? 'var(--up)' : 'var(--down)'
  const min = Math.min(...prices)
  const max = Math.max(...prices)
  const span = max - min || 1
  const stepX = (width - PAD * 2) / (prices.length - 1)

  const points = prices.map((price, i) => {
    const x = PAD + i * stepX
    const y = height - PAD - ((price - min) / span) * (height - PAD * 2)
    return `${x.toFixed(2)},${y.toFixed(2)}`
  })

  return (
    <svg
      viewBox={`0 0 ${width} ${height}`}
      preserveAspectRatio="none"
      aria-hidden
      className={cn('h-9 w-[120px]', className)}
    >
      <defs>
        <linearGradient id={gradientId} x1="0" y1="0" x2="0" y2="1">
          {/* CSS variables keep the fill on the theme's up/down tokens. */}
          <stop offset="0%" style={{ stopColor: color }} stopOpacity="0.22" />
          <stop offset="100%" style={{ stopColor: color }} stopOpacity="0.02" />
        </linearGradient>
      </defs>
      <polygon
        points={`${PAD},${height - PAD} ${points.join(' ')} ${width - PAD},${height - PAD}`}
        fill={`url(#${gradientId})`}
        stroke="none"
      />
      <polyline
        points={points.join(' ')}
        fill="none"
        stroke={color}
        strokeWidth={LINE_WIDTH}
        strokeLinecap="round"
        strokeLinejoin="round"
        vectorEffect="non-scaling-stroke"
      />
    </svg>
  )
}
