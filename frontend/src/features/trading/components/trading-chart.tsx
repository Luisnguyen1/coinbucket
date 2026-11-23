import {
  CandlestickSeries,
  ColorType,
  HistogramSeries,
  createChart,
  type IChartApi,
  type ISeriesApi,
  type UTCTimestamp,
} from 'lightweight-charts'
import { Maximize2, Minimize2 } from 'lucide-react'
import { useEffect, useMemo, useRef, useState } from 'react'
import { useTranslation } from 'react-i18next'

import { Button } from '@/components/ui/button'
import { Tooltip, TooltipContent, TooltipProvider, TooltipTrigger } from '@/components/ui/tooltip'
import { useThemeStore, type Theme } from '@/lib/theme'
import { cn } from '@/lib/utils'

import type { PublicTrade, TradingCandle, TradingInterval, TradingPair } from '../api/types'
import {
  TRADING_INTERVALS,
  candleSeconds,
  mergeTradeIntoCandles,
  toChartCandles,
} from '../lib/candles'
import { decimalsOfIncrement } from '../lib/math'
import { useTerminalFormat } from '../lib/format'

// Concrete colors: lightweight-charts cannot read CSS variables/oklch.
// Hex mirrors of the --up/--down/muted-foreground tokens (see market/candle-chart.tsx).
const UP = '#0ECB81'
const DOWN = '#F6465D'
const UP_VOLUME = 'rgba(14,203,129,0.45)'
const DOWN_VOLUME = 'rgba(246,70,93,0.45)'
const PALETTE: Record<Theme, { text: string; grid: string }> = {
  dark: { text: '#848E9C', grid: 'rgba(255,255,255,0.06)' },
  light: { text: '#52525b', grid: 'rgba(0,0,0,0.06)' },
}

type Legend = { time: number; candle: TradingCandle } | null

/**
 * Terminal chart: candlesticks + volume histogram pane, interval switcher,
 * crosshair OHLCV legend and a live last-candle merge from the trades feed.
 */
export function TradingChart({
  pair,
  candles,
  interval,
  onIntervalChange,
  lastTrade,
}: {
  pair: TradingPair
  candles: TradingCandle[] | undefined
  interval: TradingInterval
  onIntervalChange: (interval: TradingInterval) => void
  lastTrade: PublicTrade | null
}) {
  const { t } = useTranslation()
  const fmt = useTerminalFormat()
  const theme = useThemeStore((s) => s.theme)

  const containerRef = useRef<HTMLDivElement>(null)
  const chartRef = useRef<IChartApi | null>(null)
  const candleSeriesRef = useRef<ISeriesApi<'Candlestick'> | null>(null)
  const volumeSeriesRef = useRef<ISeriesApi<'Histogram'> | null>(null)

  /** Authoritative candle list (REST seed + live trades merged). */
  const candlesRef = useRef<TradingCandle[]>([])
  const [volumeVisible, setVolumeVisible] = useState(true)
  const [legend, setLegend] = useState<Legend>(null)

  // Native fullscreen (top layer — immune to ancestor transforms); a no-op when
  // the browser lacks element fullscreen, where the button simply doesn't show.
  const wrapRef = useRef<HTMLDivElement>(null)
  const [fullscreen, setFullscreen] = useState(false)
  // Document-level capability check (stable for the lifetime of the page).
  const [fullscreenSupported] = useState(
    () => typeof document !== 'undefined' && document.fullscreenEnabled === true,
  )
  useEffect(() => {
    const onFullscreenChange = () => setFullscreen(document.fullscreenElement === wrapRef.current)
    document.addEventListener('fullscreenchange', onFullscreenChange)
    return () => document.removeEventListener('fullscreenchange', onFullscreenChange)
  }, [])

  function toggleFullscreen() {
    const element = wrapRef.current
    if (!element) return
    if (document.fullscreenElement) {
      void document.exitFullscreen().catch(() => undefined)
    } else {
      void element.requestFullscreen().catch(() => undefined)
    }
  }

  const priceDecimals = decimalsOfIncrement(pair.tickSize)

  // Create the chart once (candles pane 0, volume pane 1).
  useEffect(() => {
    const container = containerRef.current
    if (!container) return

    const chart = createChart(container, {
      autoSize: true,
      layout: {
        background: { type: ColorType.Solid, color: 'transparent' },
        attributionLogo: false,
      },
      rightPriceScale: { borderVisible: false, scaleMargins: { top: 0.08, bottom: 0.08 } },
      timeScale: { borderVisible: false, timeVisible: true, secondsVisible: false, rightOffset: 4 },
      crosshair: { mode: 0 },
    })
    const candles = chart.addSeries(CandlestickSeries, {
      upColor: UP,
      downColor: DOWN,
      borderVisible: false,
      wickUpColor: UP,
      wickDownColor: DOWN,
    })
    const volume = chart.addSeries(
      HistogramSeries,
      { priceScaleId: 'volume', priceFormat: { type: 'volume' } },
      1,
    )
    volume.priceScale().applyOptions({ scaleMargins: { top: 0.7, bottom: 0 } })
    chart.panes()[0]?.setStretchFactor(4)
    chart.panes()[1]?.setStretchFactor(1)

    chart.subscribeCrosshairMove((param) => {
      const point = param.seriesData.get(candles) as
        { open: number; high: number; low: number; close: number } | undefined
      if (!param.time || !point) {
        setLegend(null)
        return
      }
      // Volume lives on another series; read it from the volume pane map.
      const volumePoint = param.seriesData.get(volume) as { value: number } | undefined
      setLegend({
        time: Number(param.time),
        candle: {
          // Chart times are unix seconds; CandleDto.openTime is unix ms.
          openTime: Number(param.time) * 1000,
          open: String(point.open),
          high: String(point.high),
          low: String(point.low),
          close: String(point.close),
          volumeBase: volumePoint ? String(volumePoint.value) : '0',
        },
      })
    })

    chartRef.current = chart
    candleSeriesRef.current = candles
    volumeSeriesRef.current = volume

    return () => {
      chart.remove()
      chartRef.current = null
      candleSeriesRef.current = null
      volumeSeriesRef.current = null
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

  // Pair change: precision + fresh data set.
  useEffect(() => {
    candleSeriesRef.current?.applyOptions({
      priceFormat: { type: 'price', precision: priceDecimals, minMove: Number(pair.tickSize) },
    })
  }, [pair.tickSize, priceDecimals])

  // REST candles changed (interval switch, refetch): full reload.
  useEffect(() => {
    if (!candles || candles.length === 0) return
    candlesRef.current = candles
    candleSeriesRef.current?.setData(toChartCandles(candles))
    volumeSeriesRef.current?.setData(
      candles.map((c) => ({
        time: candleSeconds(c) as UTCTimestamp,
        value: Number(c.volumeBase),
        color: Number(c.close) >= Number(c.open) ? UP_VOLUME : DOWN_VOLUME,
      })),
    )
    chartRef.current?.timeScale().fitContent()
  }, [candles])

  // Live trades: merge into the current bucket and push only the last candle.
  useEffect(() => {
    if (!lastTrade || candlesRef.current.length === 0) return
    const merged = mergeTradeIntoCandles(candlesRef.current, lastTrade, interval)
    if (merged === candlesRef.current) return
    candlesRef.current = merged
    const last = merged[merged.length - 1]!
    candleSeriesRef.current?.update({
      time: candleSeconds(last) as UTCTimestamp,
      open: Number(last.open),
      high: Number(last.high),
      low: Number(last.low),
      close: Number(last.close),
    })
    volumeSeriesRef.current?.update({
      time: candleSeconds(last) as UTCTimestamp,
      value: Number(last.volumeBase),
      color: Number(last.close) >= Number(last.open) ? UP_VOLUME : DOWN_VOLUME,
    })
  }, [lastTrade, interval])

  // Volume pane toggle hides the series and releases its pane space visually.
  useEffect(() => {
    volumeSeriesRef.current?.applyOptions({ visible: volumeVisible })
    chartRef.current?.panes()[1]?.setStretchFactor(volumeVisible ? 1 : 0.001)
  }, [volumeVisible])

  // Legend fallback: the latest candle derived from props (REST candles + the
  // live trade), never from refs during render.
  const shown = useMemo(() => {
    if (legend) return legend.candle
    const base = candles ?? []
    const merged = lastTrade ? mergeTradeIntoCandles(base, lastTrade, interval) : base
    return merged[merged.length - 1] ?? null
  }, [legend, candles, lastTrade, interval])

  return (
    <div
      ref={wrapRef}
      className={cn('flex min-h-0 flex-1 flex-col', fullscreen && 'bg-background')}
    >
      <div className="flex h-8 items-center gap-1 border-b px-2">
        <div
          className="flex items-center gap-0.5 rounded-md bg-muted p-0.5"
          role="group"
          aria-label={t('trading.chart.intervalLabel')}
        >
          {TRADING_INTERVALS.map((i) => (
            <Button
              key={i}
              size="sm"
              variant="ghost"
              className={cn(
                'h-6 rounded px-1.5 text-[11px] font-medium max-lg:h-8',
                i === interval
                  ? 'bg-background text-foreground shadow-xs'
                  : 'text-muted-foreground hover:text-foreground',
              )}
              aria-pressed={i === interval}
              onClick={() => onIntervalChange(i)}
            >
              {i}
            </Button>
          ))}
        </div>
        <div className="ml-auto flex items-center gap-1">
          <Button
            size="sm"
            variant={volumeVisible ? 'secondary' : 'ghost'}
            className={cn(
              'h-6 px-2 text-[11px] max-lg:h-8',
              volumeVisible ? 'font-medium' : 'text-muted-foreground hover:text-foreground',
            )}
            aria-pressed={volumeVisible}
            onClick={() => setVolumeVisible((v) => !v)}
          >
            {t('trading.chart.volume')}
          </Button>
          {fullscreenSupported && (
            <TooltipProvider delayDuration={200}>
              <Tooltip>
                <TooltipTrigger asChild>
                  <Button
                    size="sm"
                    variant="ghost"
                    className="size-6 p-0 text-muted-foreground hover:text-foreground max-lg:size-8"
                    aria-pressed={fullscreen}
                    aria-label={t(
                      fullscreen ? 'trading.chart.exitFullscreen' : 'trading.chart.fullscreen',
                    )}
                    onClick={toggleFullscreen}
                  >
                    {fullscreen ? (
                      <Minimize2 aria-hidden className="size-3.5" />
                    ) : (
                      <Maximize2 aria-hidden className="size-3.5" />
                    )}
                  </Button>
                </TooltipTrigger>
                <TooltipContent side="bottom" className="text-xs">
                  {t(fullscreen ? 'trading.chart.exitFullscreen' : 'trading.chart.fullscreen')}
                </TooltipContent>
              </Tooltip>
            </TooltipProvider>
          )}
        </div>
      </div>

      {/* Crosshair OHLCV legend (falls back to the latest candle). */}
      <div className="flex flex-wrap items-baseline gap-x-3 gap-y-0.5 px-3 py-1 text-[11px] text-muted-foreground">
        {(['open', 'high', 'low', 'close'] as const).map((key) => (
          <span key={key} className="tabular-nums">
            {t(`trading.chart.${key}`)}{' '}
            <span className="text-foreground">
              {shown ? fmt.amount(shown[key], priceDecimals) : '—'}
            </span>
          </span>
        ))}
        <span className="tabular-nums">
          {t('trading.chart.volume')}{' '}
          <span className="text-foreground">{shown ? fmt.compact(shown.volumeBase) : '—'}</span>
        </span>
      </div>

      <div
        ref={containerRef}
        className={cn('min-h-0 w-full flex-1', !volumeVisible && '[&_.pane:last-child]:h-0')}
      />
    </div>
  )
}
