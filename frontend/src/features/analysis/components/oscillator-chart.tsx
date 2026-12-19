import {
  ColorType,
  CrosshairMode,
  HistogramSeries,
  LineSeries,
  LineStyle,
  createChart,
  type AutoscaleInfo,
  type HistogramData,
  type IChartApi,
  type ISeriesApi,
  type LineData,
  type UTCTimestamp,
} from 'lightweight-charts'
import { useEffect, useMemo, useRef, useState } from 'react'
import { useTranslation } from 'react-i18next'

import { EMPTY, formatDecimal } from '@/lib/format'
import { useThemeStore, type Theme } from '@/lib/theme'
import { cn } from '@/lib/utils'

import type { IndicatorSeriesPointDto } from '../types'

type OscillatorTab = 'rsi' | 'macd'

// Concrete hex values required by lightweight-charts (cannot read CSS oklch variables).
const AMBER = '#F0B90B'
const BLUE = '#3B82F6'
const UP = '#0ECB81'
const DOWN = '#F6465D'
const HIST_UP = 'rgba(14, 203, 129, 0.7)'
const HIST_DOWN = 'rgba(246, 70, 93, 0.7)'

const PALETTE: Record<
  Theme,
  { text: string; grid: string; vertGrid: string; crosshair: string; labelBg: string; zeroLine: string }
> = {
  dark: {
    text: '#848E9C',
    grid: 'rgba(255,255,255,0.06)',
    vertGrid: 'rgba(255,255,255,0.03)',
    crosshair: 'rgba(132,142,156,0.5)',
    labelBg: '#2B3139',
    zeroLine: 'rgba(132,142,156,0.35)',
  },
  light: {
    text: '#52525b',
    grid: 'rgba(0,0,0,0.06)',
    vertGrid: 'rgba(0,0,0,0.03)',
    crosshair: 'rgba(82,82,91,0.4)',
    labelBg: '#ECEEF2',
    zeroLine: 'rgba(82,82,91,0.3)',
  },
}

function toUnixSeconds(time: number | string): UTCTimestamp {
  if (typeof time === 'number') {
    const normalized = time > 1e12 ? Math.floor(time / 1000) : Math.floor(time)
    return normalized as UTCTimestamp
  }
  const ms = Date.parse(time)
  return Math.floor((Number.isFinite(ms) ? ms : Date.now()) / 1000) as UTCTimestamp
}

function formatMacd(value: number | null | undefined): string {
  if (value == null || !Number.isFinite(value)) return EMPTY
  const abs = Math.abs(value)
  if (abs >= 100) return formatDecimal(value, 2)
  if (abs >= 1) return formatDecimal(value, 3)
  return formatDecimal(value, 5)
}

/**
 * Interactive RSI(14) & MACD(12, 26, 9) oscillator sub-chart rendered via lightweight-charts.
 */
export function OscillatorChart({
  series,
  height = 190,
}: {
  series?: IndicatorSeriesPointDto[]
  height?: number
}) {
  const { t } = useTranslation()
  const theme = useThemeStore((s) => s.theme)
  const [tab, setTab] = useState<OscillatorTab>('rsi')

  const containerRef = useRef<HTMLDivElement>(null)
  const chartRef = useRef<IChartApi | null>(null)
  const seriesRefs = useRef<Array<ISeriesApi<'Line'> | ISeriesApi<'Histogram'>>>([])

  const sortedPoints = useMemo(() => {
    if (!series || series.length === 0) return []
    const byTime = new Map<number, IndicatorSeriesPointDto & { ts: UTCTimestamp }>()
    for (const pt of series) {
      const ts = toUnixSeconds(pt.time)
      byTime.set(ts, { ...pt, ts })
    }
    return Array.from(byTime.values()).sort((a, b) => a.ts - b.ts)
  }, [series])

  const rsiData = useMemo<LineData<UTCTimestamp>[]>(() => {
    const out: LineData<UTCTimestamp>[] = []
    for (const pt of sortedPoints) {
      if (pt.rsi14 != null && Number.isFinite(pt.rsi14)) {
        out.push({ time: pt.ts, value: pt.rsi14 })
      }
    }
    return out
  }, [sortedPoints])

  const macdLineData = useMemo<LineData<UTCTimestamp>[]>(() => {
    const out: LineData<UTCTimestamp>[] = []
    for (const pt of sortedPoints) {
      if (pt.macdLine != null && Number.isFinite(pt.macdLine)) {
        out.push({ time: pt.ts, value: pt.macdLine })
      }
    }
    return out
  }, [sortedPoints])

  const macdSignalData = useMemo<LineData<UTCTimestamp>[]>(() => {
    const out: LineData<UTCTimestamp>[] = []
    for (const pt of sortedPoints) {
      if (pt.macdSignal != null && Number.isFinite(pt.macdSignal)) {
        out.push({ time: pt.ts, value: pt.macdSignal })
      }
    }
    return out
  }, [sortedPoints])

  const macdHistogramData = useMemo<HistogramData<UTCTimestamp>[]>(() => {
    const out: HistogramData<UTCTimestamp>[] = []
    for (const pt of sortedPoints) {
      if (pt.macdHistogram != null && Number.isFinite(pt.macdHistogram)) {
        out.push({
          time: pt.ts,
          value: pt.macdHistogram,
          color: pt.macdHistogram >= 0 ? HIST_UP : HIST_DOWN,
        })
      }
    }
    return out
  }, [sortedPoints])

  const hasDataForTab =
    tab === 'rsi' ? rsiData.length > 0 : macdLineData.length > 0 || macdHistogramData.length > 0

  useEffect(() => {
    const container = containerRef.current
    if (!container || !hasDataForTab) return

    const colors = PALETTE[theme]
    const chart = createChart(container, {
      autoSize: true,
      layout: {
        background: { type: ColorType.Solid, color: 'transparent' },
        attributionLogo: false,
        textColor: colors.text,
      },
      rightPriceScale: { borderVisible: false, scaleMargins: { top: 0.1, bottom: 0.1 } },
      timeScale: { borderVisible: false, timeVisible: true, secondsVisible: false },
      grid: {
        vertLines: { color: colors.vertGrid },
        horzLines: { color: colors.grid },
      },
      crosshair: {
        mode: CrosshairMode.Normal,
        vertLine: { color: colors.crosshair, labelBackgroundColor: colors.labelBg },
        horzLine: { color: colors.crosshair, labelBackgroundColor: colors.labelBg },
      },
    })
    chartRef.current = chart

    return () => {
      chart.remove()
      chartRef.current = null
      seriesRefs.current = []
    }
  }, [theme, hasDataForTab])

  useEffect(() => {
    const chart = chartRef.current
    if (!chart || !hasDataForTab) return

    for (const existing of seriesRefs.current) {
      chart.removeSeries(existing)
    }
    seriesRefs.current = []

    const colors = PALETTE[theme]

    if (tab === 'rsi') {
      const rsiSeries = chart.addSeries(LineSeries, {
        color: AMBER,
        lineWidth: 2,
        priceFormat: { type: 'price', precision: 1, minMove: 0.1 },
        autoscaleInfoProvider: (original: () => AutoscaleInfo | null) => {
          const res = original()
          if (!res || !res.priceRange) {
            return { priceRange: { minValue: 20, maxValue: 80 } }
          }
          return {
            ...res,
            priceRange: {
              minValue: Math.min(res.priceRange.minValue, 25),
              maxValue: Math.max(res.priceRange.maxValue, 75),
            },
          }
        },
      })
      rsiSeries.setData(rsiData)
      rsiSeries.createPriceLine({
        price: 70,
        color: DOWN,
        lineWidth: 1,
        lineStyle: LineStyle.Dashed,
        axisLabelVisible: true,
        title: t('market.analysis.rsiOverbought'),
      })
      rsiSeries.createPriceLine({
        price: 30,
        color: UP,
        lineWidth: 1,
        lineStyle: LineStyle.Dashed,
        axisLabelVisible: true,
        title: t('market.analysis.rsiOversold'),
      })
      seriesRefs.current.push(rsiSeries)
    } else {
      const histSeries = chart.addSeries(HistogramSeries, {
        priceLineVisible: false,
        lastValueVisible: false,
        priceFormat: { type: 'price', precision: 4, minMove: 0.0001 },
      })
      histSeries.setData(macdHistogramData)

      const macdSeries = chart.addSeries(LineSeries, {
        color: AMBER,
        lineWidth: 2,
        priceFormat: { type: 'price', precision: 4, minMove: 0.0001 },
      })
      macdSeries.setData(macdLineData)
      macdSeries.createPriceLine({
        price: 0,
        color: colors.zeroLine,
        lineWidth: 1,
        lineStyle: LineStyle.Dashed,
        axisLabelVisible: false,
      })

      const signalSeries = chart.addSeries(LineSeries, {
        color: BLUE,
        lineWidth: 2,
        priceLineVisible: false,
        priceFormat: { type: 'price', precision: 4, minMove: 0.0001 },
      })
      signalSeries.setData(macdSignalData)

      seriesRefs.current.push(histSeries, macdSeries, signalSeries)
    }

    chart.timeScale().fitContent()
  }, [tab, theme, hasDataForTab, rsiData, macdLineData, macdSignalData, macdHistogramData, t])

  const latestRsi = rsiData[rsiData.length - 1]?.value ?? null
  const latestMacd = macdLineData[macdLineData.length - 1]?.value ?? null
  const latestSignal = macdSignalData[macdSignalData.length - 1]?.value ?? null
  const latestHist = macdHistogramData[macdHistogramData.length - 1]?.value ?? null

  // Nothing to plot yet: one quiet line, no empty 190px canvas and no dead tabs.
  if (!hasDataForTab) {
    return (
      <div className="mt-3 flex flex-wrap items-baseline gap-x-2 border-t pt-3 text-xs text-muted-foreground">
        <span className="font-semibold">{t('market.oscillator.title')}</span>
        <span>{t('market.oscillator.insufficient')}</span>
      </div>
    )
  }

  return (
    <div className="mt-4 flex flex-col gap-3 border-t pt-4">
      <div className="flex flex-wrap items-center justify-between gap-2">
        <div className="flex flex-wrap items-center gap-3">
          <span className="text-xs font-semibold text-muted-foreground">
            {t('market.oscillator.title')}
          </span>
          {hasDataForTab && (tab === 'rsi' ? (
            <div className="flex items-center gap-2 text-xs tabular-nums">
              <span className="inline-flex items-center gap-1.5">
                <span aria-hidden className="h-0.5 w-3 rounded-full" style={{ backgroundColor: AMBER }} />
                <span className="text-muted-foreground">RSI(14):</span>
                <span
                  className={cn(
                    'font-semibold',
                    latestRsi != null && latestRsi >= 70
                      ? 'text-down'
                      : latestRsi != null && latestRsi <= 30
                        ? 'text-up'
                        : 'text-foreground',
                  )}
                >
                  {latestRsi != null ? formatDecimal(latestRsi, 1) : EMPTY}
                </span>
              </span>
            </div>
          ) : (
            <div className="flex flex-wrap items-center gap-3 text-xs tabular-nums">
              <span className="inline-flex items-center gap-1.5">
                <span aria-hidden className="h-0.5 w-3 rounded-full" style={{ backgroundColor: AMBER }} />
                <span className="text-muted-foreground">MACD:</span>
                <span className="font-medium text-foreground">{formatMacd(latestMacd)}</span>
              </span>
              <span className="inline-flex items-center gap-1.5">
                <span aria-hidden className="h-0.5 w-3 rounded-full" style={{ backgroundColor: BLUE }} />
                <span className="text-muted-foreground">Signal:</span>
                <span className="font-medium text-foreground">{formatMacd(latestSignal)}</span>
              </span>
              <span className="inline-flex items-center gap-1.5">
                <span
                  aria-hidden
                  className="size-2 rounded-xs"
                  style={{ backgroundColor: (latestHist ?? 0) >= 0 ? UP : DOWN }}
                />
                <span className="text-muted-foreground">Hist:</span>
                <span
                  className={cn(
                    'font-medium',
                    (latestHist ?? 0) > 0 ? 'text-up' : (latestHist ?? 0) < 0 ? 'text-down' : 'text-foreground',
                  )}
                >
                  {formatMacd(latestHist)}
                </span>
              </span>
            </div>
          ))}
        </div>

        <div
          className="flex gap-0.5 rounded-lg border bg-muted/40 p-0.5"
          role="tablist"
          aria-label={t('market.oscillator.title')}
        >
          <button
            type="button"
            role="tab"
            aria-selected={tab === 'rsi'}
            onClick={() => setTab('rsi')}
            className={cn(
              'h-7 rounded-md px-2.5 text-xs font-medium transition-colors focus-visible:ring-[3px] focus-visible:ring-ring/50 focus-visible:outline-none',
              tab === 'rsi' ? 'bg-card text-foreground' : 'text-muted-foreground hover:text-foreground',
            )}
          >
            {t('market.oscillator.rsiTab')}
          </button>
          <button
            type="button"
            role="tab"
            aria-selected={tab === 'macd'}
            onClick={() => setTab('macd')}
            className={cn(
              'h-7 rounded-md px-2.5 text-xs font-medium transition-colors focus-visible:ring-[3px] focus-visible:ring-ring/50 focus-visible:outline-none',
              tab === 'macd' ? 'bg-card text-foreground' : 'text-muted-foreground hover:text-foreground',
            )}
          >
            {t('market.oscillator.macdTab')}
          </button>
        </div>
      </div>

      <div ref={containerRef} style={{ height }} className="w-full min-w-0" />
    </div>
  )
}
