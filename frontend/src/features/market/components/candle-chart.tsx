import {
  CandlestickSeries,
  ColorType,
  CrosshairMode,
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

export function CandleChart({ candles, height = 380 }: { candles: Candle[]; height?: number }) {
  const containerRef = useRef<HTMLDivElement>(null)
  const chartRef = useRef<IChartApi | null>(null)
  const seriesRef = useRef<ISeriesApi<'Candlestick'> | null>(null)
  const theme = useThemeStore((s) => s.theme)

  // Create the chart once.
  useEffect(() => {
    const container = containerRef.current
    if (!container) return

    const colors = PALETTE[theme]
    const chart = createChart(container, {
      autoSize: true,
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
    })
    chartRef.current = chart

    return () => {
      chart.remove()
      chartRef.current = null
      seriesRef.current = null
    }
  }, [theme])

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
