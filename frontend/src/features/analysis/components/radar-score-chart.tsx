import { useMemo, useState } from 'react'
import { useTranslation } from 'react-i18next'

import { seriesColor } from '@/lib/series-colors'
import { useThemeStore } from '@/lib/theme'
import { cn } from '@/lib/utils'

import type { CoinAnalysisDto } from '../types'

type RadarDimensionKey =
  | 'compare.dimMomentum'
  | 'compare.dimTrend'
  | 'compare.dimLiquidity'
  | 'compare.dimStability'
  | 'compare.dimScarcity'

type RadarCoinProfile = {
  slug: string
  symbol: string
  name: string
  color: string
  scores: [number, number, number, number, number]
}

const AXES: Array<{ key: RadarDimensionKey; short: string }> = [
  { key: 'compare.dimMomentum', short: 'MOM' },
  { key: 'compare.dimTrend', short: 'TRD' },
  { key: 'compare.dimLiquidity', short: 'LIQ' },
  { key: 'compare.dimStability', short: 'STB' },
  { key: 'compare.dimScarcity', short: 'SCR' },
]

const GRID_LEVELS = [20, 40, 60, 80, 100] as const

function clampScore(value: number): number {
  if (!Number.isFinite(value)) return 50
  return Math.max(0, Math.min(100, Math.round(value)))
}

function computeMomentumScore(coin: CoinAnalysisDto): number {
  const rsi = coin.technical.rsi14
  const chg = coin.change24hPct
  const hasRsi = rsi != null && Number.isFinite(rsi)
  const hasChg = chg != null && Number.isFinite(chg)

  if (hasRsi && hasChg) {
    const rsiPart = clampScore(rsi)
    const chgPart = clampScore(50 + chg * 3)
    return clampScore(rsiPart * 0.6 + chgPart * 0.4)
  }
  if (hasRsi) return clampScore(rsi)
  if (hasChg) return clampScore(50 + chg * 3)
  return 50
}

function computeTrendScore(coin: CoinAnalysisDto): number {
  return clampScore((coin.compositeScore + 100) / 2)
}

function computeLiquidityScore(coin: CoinAnalysisDto): number {
  const liq = coin.fundamental.liquidityRatioPct
  if (liq == null || !Number.isFinite(liq) || liq <= 0) return 15
  // Log-scaled 0..25% volume/mcap ratio into 0..100 for readable visual spread across tiers.
  return clampScore((Math.log10(1 + liq) / Math.log10(26)) * 100)
}

function computeStabilityScore(coin: CoinAnalysisDto): number {
  const vol = coin.quantitative.annualizedVolatilityPct
  const dd = coin.quantitative.maxDrawdownPct
  const parts: number[] = []
  if (vol != null && Number.isFinite(vol)) {
    parts.push(Math.max(5, Math.min(100, 100 - Math.abs(vol) * 0.65)))
  }
  if (dd != null && Number.isFinite(dd)) {
    parts.push(Math.max(5, Math.min(100, 100 - Math.abs(dd) * 1.4)))
  }
  if (parts.length === 0) return 50
  return clampScore(parts.reduce((acc, v) => acc + v, 0) / parts.length)
}

function computeScarcityScore(coin: CoinAnalysisDto): number {
  const pct = coin.fundamental.circulatingSupplyPct
  if (pct == null || !Number.isFinite(pct)) return 35
  return clampScore(pct)
}

function polarPoint(cx: number, cy: number, radius: number, axisIndex: number, totalAxes: number) {
  const angleRad = ((-90 + (axisIndex * 360) / totalAxes) * Math.PI) / 180
  return {
    x: cx + radius * Math.cos(angleRad),
    y: cy + radius * Math.sin(angleRad),
  }
}

function polygonPoints(cx: number, cy: number, maxRadius: number, values: number[]): string {
  return values
    .map((val, idx) => {
      const r = (Math.max(0, Math.min(100, val)) / 100) * maxRadius
      const pt = polarPoint(cx, cy, r, idx, values.length)
      return `${pt.x.toFixed(1)},${pt.y.toFixed(1)}`
    })
    .join(' ')
}

/**
 * Pure-SVG 5-axis quantitative radar chart comparing up to 4 coins across
 * Momentum, Trend, Liquidity, Stability, and Scarcity (normalized 0–100).
 */
export function RadarScoreChart({
  coins,
  compact = false,
}: {
  coins: CoinAnalysisDto[]
  compact?: boolean
}) {
  const { t } = useTranslation()
  const theme = useThemeStore((s) => s.theme)
  const [hoveredSlug, setHoveredSlug] = useState<string | null>(null)

  const profiles = useMemo<RadarCoinProfile[]>(() => {
    return coins.slice(0, 4).map((coin, idx) => ({
      slug: coin.slug,
      symbol: coin.symbol.toUpperCase(),
      name: coin.name,
      color: seriesColor(theme, idx),
      scores: [
        computeMomentumScore(coin),
        computeTrendScore(coin),
        computeLiquidityScore(coin),
        computeStabilityScore(coin),
        computeScarcityScore(coin),
      ],
    }))
  }, [coins, theme])

  if (profiles.length === 0) return null

  const activeProfile =
    profiles.find((p) => p.slug === hoveredSlug) ?? profiles[0]

  const width = 380
  const height = 290
  const cx = width / 2
  const cy = 150
  const maxR = 96

  return (
    <div
      className={cn(
        'flex gap-4',
        compact ? 'flex-col sm:flex-row sm:items-center' : 'flex-col lg:flex-row lg:items-center',
      )}
    >
      <div className={cn('relative flex justify-center', compact ? 'sm:w-[260px] shrink-0' : 'lg:w-[380px] shrink-0')}>
        <svg
          viewBox={`0 0 ${width} ${height}`}
          role="img"
          aria-label={t('compare.radarTitle')}
          className={cn('w-full overflow-visible select-none', compact ? 'max-w-[260px]' : 'max-w-[380px]')}
        >
          {/* Concentric grid pentagons */}
          {GRID_LEVELS.map((level) => {
            const pts = polygonPoints(cx, cy, maxR, [level, level, level, level, level])
            return (
              <polygon
                key={level}
                points={pts}
                fill="none"
                stroke="currentColor"
                className="text-border"
                strokeWidth={level === 100 ? 1.2 : 0.8}
                strokeDasharray={level === 100 ? undefined : '3 3'}
              />
            )
          })}

          {/* Radial spokes */}
          {AXES.map((axis, idx) => {
            const outer = polarPoint(cx, cy, maxR, idx, AXES.length)
            return (
              <line
                key={axis.key}
                x1={cx}
                y1={cy}
                x2={outer.x}
                y2={outer.y}
                stroke="currentColor"
                className="text-border"
                strokeWidth={0.9}
              />
            )
          })}

          {/* Scale ticks along top spoke */}
          {GRID_LEVELS.map((level) => {
            const y = cy - (level / 100) * maxR
            return (
              <text
                key={level}
                x={cx + 4}
                y={y + 3}
                className="fill-muted-foreground text-[9px] tabular-nums"
              >
                {level}
              </text>
            )
          })}

          {/* Coin polygons */}
          {profiles.map((profile) => {
            const isHovered = hoveredSlug === profile.slug
            const isDimmed = hoveredSlug != null && !isHovered
            const pts = polygonPoints(cx, cy, maxR, profile.scores)

            return (
              <g
                key={profile.slug}
                onMouseEnter={() => setHoveredSlug(profile.slug)}
                onMouseLeave={() => setHoveredSlug(null)}
                className="cursor-pointer transition-opacity duration-150"
              >
                <polygon
                  points={pts}
                  fill={profile.color}
                  fillOpacity={isHovered ? 0.28 : isDimmed ? 0.05 : 0.14}
                  stroke={profile.color}
                  strokeWidth={isHovered ? 2.5 : 1.75}
                  strokeOpacity={isDimmed ? 0.35 : 0.95}
                  strokeLinejoin="round"
                />
                {profile.scores.map((score, axisIdx) => {
                  const axis = AXES[axisIdx]
                  if (!axis) return null
                  const r = (score / 100) * maxR
                  const pt = polarPoint(cx, cy, r, axisIdx, AXES.length)
                  return (
                    <circle
                      key={axis.key}
                      cx={pt.x}
                      cy={pt.y}
                      r={isHovered ? 4 : 2.75}
                      fill={profile.color}
                      fillOpacity={isDimmed ? 0.35 : 1}
                    >
                      <title>{`${profile.symbol}: ${t(axis.key)} ${score}/100`}</title>
                    </circle>
                  )
                })}
              </g>
            )
          })}

          {/* Axis labels */}
          {AXES.map((axis, idx) => {
            const labelPt = polarPoint(cx, cy, maxR + 22, idx, AXES.length)
            const anchor =
              Math.abs(labelPt.x - cx) < 10
                ? 'middle'
                : labelPt.x > cx
                  ? 'start'
                  : 'end'
            const dy = idx === 0 ? -2 : idx === 2 || idx === 3 ? 6 : 2

            return (
              <text
                key={axis.key}
                x={labelPt.x}
                y={labelPt.y + dy}
                textAnchor={anchor}
                className="fill-muted-foreground text-[11px] font-medium"
              >
                {t(axis.key)}
              </text>
            )
          })}
        </svg>
      </div>

      {/* Interactive legend & dimension score breakdown */}
      <div className="flex min-w-0 flex-1 flex-col gap-3">
        <div className="flex flex-wrap gap-1.5">
          {profiles.map((profile) => {
            const isSelected = activeProfile?.slug === profile.slug
            return (
              <button
                key={profile.slug}
                type="button"
                onMouseEnter={() => setHoveredSlug(profile.slug)}
                onMouseLeave={() => setHoveredSlug(null)}
                onFocus={() => setHoveredSlug(profile.slug)}
                onBlur={() => setHoveredSlug(null)}
                onClick={() =>
                  setHoveredSlug((curr) => (curr === profile.slug ? null : profile.slug))
                }
                className={cn(
                  'inline-flex items-center gap-1.5 rounded-md border px-2.5 py-1 text-xs font-medium transition-colors',
                  isSelected
                    ? 'border-foreground/25 bg-secondary text-foreground'
                    : 'border-border bg-background/60 text-muted-foreground hover:text-foreground',
                )}
              >
                <span
                  aria-hidden
                  className="size-2 shrink-0 rounded-full"
                  style={{ backgroundColor: profile.color }}
                />
                <span>{profile.symbol}</span>
                <span className="text-[11px] text-muted-foreground tabular-nums">
                  {Math.round(profile.scores.reduce((a, b) => a + b, 0) / profile.scores.length)}
                </span>
              </button>
            )
          })}
        </div>

        {/* Dimension comparison rows */}
        <div className="grid gap-1.5 rounded-lg border bg-background/50 p-3 text-xs tabular-nums">
          {AXES.map((axis, idx) => (
            <div key={axis.key} className="flex items-center justify-between gap-3">
              <span className="truncate text-muted-foreground">{t(axis.key)}</span>
              <div className="flex items-center gap-3">
                {profiles.map((profile) => {
                  const score = profile.scores[idx]
                  const isActive = activeProfile?.slug === profile.slug
                  return (
                    <span
                      key={profile.slug}
                      className={cn(
                        'inline-flex min-w-[44px] items-center justify-end gap-1',
                        isActive ? 'font-semibold text-foreground' : 'text-muted-foreground',
                      )}
                    >
                      <span
                        aria-hidden
                        className="size-1.5 rounded-full"
                        style={{ backgroundColor: profile.color }}
                      />
                      {score}
                    </span>
                  )
                })}
              </div>
            </div>
          ))}
        </div>
      </div>
    </div>
  )
}
