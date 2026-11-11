import {
  CandlestickSeries,
  ColorType,
  createChart,
  type IChartApi,
  type ISeriesApi,
  type UTCTimestamp,
} from 'lightweight-charts'
import { useEffect, useRef } from 'react'

import type { Candle } from '@/lib/api/types'
import { useThemeStore, type Theme } from '@/lib/theme'

// lightweight-charts needs concrete colors (it cannot read CSS variables / oklch).
// Hex mirrors of the --up/--down/muted-foreground tokens (Binance-anchored palette, DESIGN.md).
const UP = '#0ECB81'
const DOWN = '#F6465D'
const PALETTE: Record<Theme, { text: string; grid: string }> = {
  dark: { text: '#848E9C', grid: 'rgba(255,255,255,0.06)' },
  light: { text: '#52525b', grid: 'rgba(0,0,0,0.06)' },
}

export function CandleChart({ candles, height = 380 }: { candles: Candle[]; height?: number }) {
  const containerRef = useRef<HTMLDivElement>(null)
  const chartRef = useRef<IChartApi | null>(null)
  const seriesRef = useRef<ISeriesApi<'Candlestick'> | null>(null)
  const theme = useThemeStore((s) => s.theme)

  // Create the chart once.
  useEffect(() => {
    const container = containerRef.current
    if (!container) return

    const chart = createChart(container, {
      autoSize: true,
      layout: {
        background: { type: ColorType.Solid, color: 'transparent' },
        attributionLogo: false,
      },
      rightPriceScale: { borderVisible: false },
      timeScale: { borderVisible: false, timeVisible: true, secondsVisible: false },
      crosshair: { mode: 0 },
    })
    seriesRef.current = chart.addSeries(CandlestickSeries, {
      upColor: UP,
      downColor: DOWN,
      borderVisible: false,
      wickUpColor: UP,
      wickDownColor: DOWN,
    })
    chartRef.current = chart

    return () => {
      chart.remove()
      chartRef.current = null
      seriesRef.current = null
    }
  }, [])

  // Re-theme without recreating.
  useEffect(() => {
    const colors = PALETTE[theme]
    chartRef.current?.applyOptions({
      layout: { textColor: colors.text },
      grid: { vertLines: { color: colors.grid }, horzLines: { color: colors.grid } },
    })
  }, [theme])

  // Push data.
  useEffect(() => {
    seriesRef.current?.setData(
      candles.map((c) => ({
        time: c.time as UTCTimestamp,
        open: c.open,
        high: c.high,
        low: c.low,
        close: c.close,
      })),
    )
    chartRef.current?.timeScale().fitContent()
  }, [candles])

  return <div ref={containerRef} style={{ height }} className="w-full" />
}
