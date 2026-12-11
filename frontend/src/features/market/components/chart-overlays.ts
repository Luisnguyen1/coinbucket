export const OVERLAY_COLORS = {
  sma7: '#F0B90B', // amber
  sma25: '#3B82F6', // blue
  ema12: '#06B6D4', // cyan
  bollinger: '#94A3B8', // slate
} as const

export type CandleChartOverlays = {
  sma7?: boolean
  sma25?: boolean
  ema12?: boolean
  bollinger?: boolean
}
