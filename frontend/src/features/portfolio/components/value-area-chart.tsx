import {
  AreaSeries,
  ColorType,
  createChart,
  LineStyle,
  type IChartApi,
  type ISeriesApi,
  type UTCTimestamp,
} from 'lightweight-charts'
import { useEffect, useRef } from 'react'

import { useThemeStore, type Theme } from '@/lib/theme'

import type { PortfolioHistoryPoint } from '../api/types'

// Concrete colors: lightweight-charts cannot read CSS variables/oklch.
// Amber = brand accent (the portfolio line is the brand's own metric, not an up/down move).
const LINE = '#F0B90B'
const FILL_TOP = 'rgba(240,185,11,0.25)'
const FILL_BOTTOM = 'rgba(240,185,11,0.02)'
const CROSSHAIR_LABEL_BG = '#2B3139'
const PALETTE: Record<Theme, { text: string; grid: string; crosshair: string }> = {
  dark: { text: '#848E9C', grid: 'rgba(255,255,255,0.06)', crosshair: 'rgba(255,255,255,0.24)' },
  light: { text: '#52525b', grid: 'rgba(0,0,0,0.06)', crosshair: 'rgba(0,0,0,0.24)' },
}

/**
 * Portfolio value over time — an amber area series over the snapshot history
 * (same chart engine as the candle charts; floats only at the chart boundary).
 * Crosshair and axes are themed for both light and dark.
 */
export function ValueAreaChart({
  points,
  height = 280,
}: {
  points: PortfolioHistoryPoint[]
  height?: number
}) {
  const containerRef = useRef<HTMLDivElement>(null)
  const chartRef = useRef<IChartApi | null>(null)
  const seriesRef = useRef<ISeriesApi<'Area'> | null>(null)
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
      rightPriceScale: { borderVisible: false, scaleMargins: { top: 0.1, bottom: 0.05 } },
      timeScale: { borderVisible: false, timeVisible: false, secondsVisible: false },
      crosshair: {
        mode: 0,
        vertLine: {
          width: 1,
          style: LineStyle.Dashed,
          labelBackgroundColor: CROSSHAIR_LABEL_BG,
        },
        horzLine: {
          width: 1,
          style: LineStyle.Dashed,
          labelBackgroundColor: CROSSHAIR_LABEL_BG,
        },
      },
    })
    seriesRef.current = chart.addSeries(AreaSeries, {
      lineColor: LINE,
      lineWidth: 2,
      topColor: FILL_TOP,
      bottomColor: FILL_BOTTOM,
      priceFormat: { type: 'price', precision: 2, minMove: 0.01 },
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
      crosshair: {
        vertLine: { color: colors.crosshair, labelBackgroundColor: CROSSHAIR_LABEL_BG },
        horzLine: { color: colors.crosshair, labelBackgroundColor: CROSSHAIR_LABEL_BG },
      },
    })
  }, [theme])

  // Push data. One point per UTC day; time = unix seconds of the snapshot date.
  useEffect(() => {
    seriesRef.current?.setData(
      points.map((p) => ({
        time: (Math.floor(new Date(p.takenAt).getTime() / 86_400_000) * 86_400) as UTCTimestamp,
        value: Number(p.totalUsd),
      })),
    )
    chartRef.current?.timeScale().fitContent()
  }, [points])

  return <div ref={containerRef} style={{ height }} className="w-full" />
}
