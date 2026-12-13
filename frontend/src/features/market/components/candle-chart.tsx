import {
  CandlestickSeries,
  ColorType,
  CrosshairMode,
  LineSeries,
  LineStyle,
  createChart,
  type IChartApi,
  type ISeriesApi,
  type LineData,
  type UTCTimestamp,
} from 'lightweight-charts'
import { useEffect, useMemo, useRef } from 'react'
import { useTranslation } from 'react-i18next'

import type { Candle } from '@/lib/api/types'
import { localeOf } from '@/lib/i18n'
import { useThemeStore, type Theme } from '@/lib/theme'

import { OVERLAY_COLORS, type CandleChartOverlays } from './chart-overlays'

// lightweight-charts needs concrete colors (it cannot read CSS variables / oklch).
// Hex mirrors of the --up/--down/muted-foreground tokens (Binance-anchored palette, DESIGN.md).
const UP = '#0ECB81'
const DOWN = '#F6465D'

/**
 * A short candle history (the seeded database can hold only a handful of buckets)
 * would otherwise be stretched across the whole chart, one body filling half the
 * canvas. Past this many bars the regular fit-to-width zoom is fine.
 */
const SPARSE_BARS = 40
/** Readable bar width used instead of fitContent while the history is sparse. */
const SPARSE_BAR_SPACING = 12

/**
 * Axis labels follow the page locale, not the browser: 65.095,75 in Vietnamese,
 * 65,095.75 in English. Lightweight-charts prints raw numbers otherwise.
 */
function axisPriceFormatter(locale: string): (value: number) => string {
  const formatter = new Intl.NumberFormat(locale, {
    maximumFractionDigits: 2,
    minimumFractionDigits: 2,
  })
  const precise = new Intl.NumberFormat(locale, {
    maximumSignificantDigits: 4,
    minimumSignificantDigits: 2,
  })
  return (value) => (Math.abs(value) >= 1 ? formatter : precise).format(value)
}

const PALETTE: Record<
  Theme,
  { text: string; grid: string; crosshair: string; vertGrid: string; labelBg: string }
> = {
  dark: {
    text: '#848E9C',
    grid: 'rgba(255,255,255,0.06)',
    vertGrid: 'rgba(255,255,255,0.03)',
    crosshair: 'rgba(132,142,156,0.5)',
    labelBg: '#2B3139',
  },
  light: {
    text: '#52525b',
    grid: 'rgba(0,0,0,0.06)',
    vertGrid: 'rgba(0,0,0,0.03)',
    crosshair: 'rgba(82,82,91,0.4)',
    labelBg: '#ECEEF2',
  },
}

function computeSma(candles: Candle[], period: number): LineData<UTCTimestamp>[] {
  if (candles.length < period) return []
  const result: LineData<UTCTimestamp>[] = []
  let sum = 0
  for (let i = 0; i < candles.length; i++) {
    const current = candles[i]
    if (!current) continue
    sum += current.close
    if (i >= period) {
      const old = candles[i - period]
      if (old) sum -= old.close
    }
    if (i >= period - 1) {
      result.push({ time: current.time as UTCTimestamp, value: sum / period })
    }
  }
  return result
}

function computeEma(candles: Candle[], period: number): LineData<UTCTimestamp>[] {
  if (candles.length < period) return []
  const result: LineData<UTCTimestamp>[] = []
  const k = 2 / (period + 1)
  let sum = 0
  for (let i = 0; i < period; i++) {
    const item = candles[i]
    if (item) sum += item.close
  }
  const seedCandle = candles[period - 1]
  if (!seedCandle) return []
  let ema = sum / period
  result.push({ time: seedCandle.time as UTCTimestamp, value: ema })

  for (let i = period; i < candles.length; i++) {
    const current = candles[i]
    if (!current) continue
    ema = current.close * k + ema * (1 - k)
    result.push({ time: current.time as UTCTimestamp, value: ema })
  }
  return result
}

function computeBollinger(
  candles: Candle[],
  period = 20,
  multiplier = 2,
): {
  upper: LineData<UTCTimestamp>[]
  middle: LineData<UTCTimestamp>[]
  lower: LineData<UTCTimestamp>[]
} {
  if (candles.length < period) return { upper: [], middle: [], lower: [] }
  const upper: LineData<UTCTimestamp>[] = []
  const middle: LineData<UTCTimestamp>[] = []
  const lower: LineData<UTCTimestamp>[] = []

  for (let i = period - 1; i < candles.length; i++) {
    const current = candles[i]
    if (!current) continue
    let sum = 0
    for (let j = i - period + 1; j <= i; j++) {
      const item = candles[j]
      if (item) sum += item.close
    }
    const mean = sum / period
    let sqDiff = 0
    for (let j = i - period + 1; j <= i; j++) {
      const item = candles[j]
      if (!item) continue
      const diff = item.close - mean
      sqDiff += diff * diff
    }
    const stdDev = Math.sqrt(sqDiff / period)
    const time = current.time as UTCTimestamp
    middle.push({ time, value: mean })
    upper.push({ time, value: mean + multiplier * stdDev })
    lower.push({ time, value: mean - multiplier * stdDev })
  }

  return { upper, middle, lower }
}

type LineRef = { current: ISeriesApi<'Line'> | null }

function syncOverlaySeries(
  chart: IChartApi,
  ref: LineRef,
  enabled: boolean,
  data: LineData<UTCTimestamp>[],
  options: { color: string; lineWidth?: 1 | 2; lineStyle?: LineStyle },
) {
  if (!enabled || data.length === 0) {
    if (ref.current) {
      chart.removeSeries(ref.current)
      ref.current = null
    }
    return
  }

  if (!ref.current) {
    ref.current = chart.addSeries(LineSeries, {
      color: options.color,
      lineWidth: options.lineWidth ?? 1,
      lineStyle: options.lineStyle ?? LineStyle.Solid,
      priceLineVisible: false,
      lastValueVisible: false,
      crosshairMarkerVisible: false,
    })
  }
  ref.current.setData(data)
}

export function CandleChart({
  candles,
  height = 380,
  overlays,
}: {
  candles: Candle[]
  height?: number
  overlays?: CandleChartOverlays
}) {
  const containerRef = useRef<HTMLDivElement>(null)
  const chartRef = useRef<IChartApi | null>(null)
  const seriesRef = useRef<ISeriesApi<'Candlestick'> | null>(null)
  const sma7Ref = useRef<ISeriesApi<'Line'> | null>(null)
  const sma25Ref = useRef<ISeriesApi<'Line'> | null>(null)
  const ema12Ref = useRef<ISeriesApi<'Line'> | null>(null)
  const bbUpperRef = useRef<ISeriesApi<'Line'> | null>(null)
  const bbMiddleRef = useRef<ISeriesApi<'Line'> | null>(null)
  const bbLowerRef = useRef<ISeriesApi<'Line'> | null>(null)
  const theme = useThemeStore((s) => s.theme)
  const { i18n } = useTranslation()
  const locale = localeOf(i18n.language)

  const sortedCandles = useMemo(
    () => [...candles].sort((a, b) => a.time - b.time),
    [candles],
  )

  // Create the chart once per theme init.
  useEffect(() => {
    const container = containerRef.current
    if (!container) return

    const colors = PALETTE[theme]
    const chart = createChart(container, {
      autoSize: true,
      localization: { locale, priceFormatter: axisPriceFormatter(locale) },
      layout: {
        background: { type: ColorType.Solid, color: 'transparent' },
        attributionLogo: false,
        textColor: colors.text,
      },
      rightPriceScale: { borderVisible: false, scaleMargins: { top: 0.12, bottom: 0.12 } },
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
    seriesRef.current = chart.addSeries(CandlestickSeries, {
      upColor: UP,
      downColor: DOWN,
      borderVisible: false,
      wickUpColor: UP,
      wickDownColor: DOWN,
      // The header already shows the live price; hiding this badge keeps the right
      // scale from stacking two prices on top of each other on narrow screens.
      lastValueVisible: false,
    })
    chartRef.current = chart

    return () => {
      chart.remove()
      chartRef.current = null
      seriesRef.current = null
      sma7Ref.current = null
      sma25Ref.current = null
      ema12Ref.current = null
      bbUpperRef.current = null
      bbMiddleRef.current = null
      bbLowerRef.current = null
    }
  }, [theme, locale])

  // Re-theme without recreating.
  useEffect(() => {
    const colors = PALETTE[theme]
    chartRef.current?.applyOptions({
      layout: { textColor: colors.text },
      grid: { vertLines: { color: colors.vertGrid }, horzLines: { color: colors.grid } },
      crosshair: {
        mode: CrosshairMode.Normal,
        vertLine: { color: colors.crosshair, labelBackgroundColor: colors.labelBg },
        horzLine: { color: colors.crosshair, labelBackgroundColor: colors.labelBg },
      },
    })
  }, [theme])

  // Push candlestick data. `theme` is a dependency because switching the theme
  // recreates the chart instance above (and the series with it).
  useEffect(() => {
    const chart = chartRef.current
    seriesRef.current?.setData(
      sortedCandles.map((c) => ({
        time: c.time as UTCTimestamp,
        open: c.open,
        high: c.high,
        low: c.low,
        close: c.close,
      })),
    )
    chart?.timeScale().fitContent()
    if (chart && sortedCandles.length > 0 && sortedCandles.length < SPARSE_BARS) {
      chart.timeScale().applyOptions({ barSpacing: SPARSE_BAR_SPACING })
    }
  }, [sortedCandles, theme])

  // Push / toggle technical overlays cleanly.
  useEffect(() => {
    const chart = chartRef.current
    if (!chart) return

    const sma7Data = overlays?.sma7 ? computeSma(sortedCandles, 7) : []
    const sma25Data = overlays?.sma25 ? computeSma(sortedCandles, 25) : []
    const ema12Data = overlays?.ema12 ? computeEma(sortedCandles, 12) : []
    const bbData = overlays?.bollinger
      ? computeBollinger(sortedCandles, 20, 2)
      : { upper: [], middle: [], lower: [] }

    syncOverlaySeries(chart, sma7Ref, Boolean(overlays?.sma7), sma7Data, {
      color: OVERLAY_COLORS.sma7,
      lineWidth: 2,
    })
    syncOverlaySeries(chart, sma25Ref, Boolean(overlays?.sma25), sma25Data, {
      color: OVERLAY_COLORS.sma25,
      lineWidth: 2,
    })
    syncOverlaySeries(chart, ema12Ref, Boolean(overlays?.ema12), ema12Data, {
      color: OVERLAY_COLORS.ema12,
      lineWidth: 1,
    })
    syncOverlaySeries(chart, bbUpperRef, Boolean(overlays?.bollinger), bbData.upper, {
      color: OVERLAY_COLORS.bollinger,
      lineWidth: 1,
    })
    syncOverlaySeries(chart, bbMiddleRef, Boolean(overlays?.bollinger), bbData.middle, {
      color: OVERLAY_COLORS.bollinger,
      lineWidth: 1,
      lineStyle: LineStyle.Dashed,
    })
    syncOverlaySeries(chart, bbLowerRef, Boolean(overlays?.bollinger), bbData.lower, {
      color: OVERLAY_COLORS.bollinger,
      lineWidth: 1,
    })
  }, [sortedCandles, overlays, theme])

  return <div ref={containerRef} style={{ height }} className="w-full min-w-0" />
}
