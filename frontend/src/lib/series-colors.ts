/**
 * One coin, one colour, every chart. The performance line, the radar and the
 * picker chips all read the same index-keyed palette so ETH stays the same
 * colour across the page (CB4-9b). The hues deliberately avoid green/red:
 * those two carry price direction, not series identity.
 */
export type SeriesTheme = 'light' | 'dark'

const SERIES_COLORS: Record<SeriesTheme, readonly [string, string, string, string]> = {
  light: ['#b87900', '#2677b2', '#7347af', '#0e7490'],
  dark: ['#f0b21b', '#519fdd', '#9f75e1', '#22b8d4'],
}

export function seriesColor(theme: SeriesTheme, index: number): string {
  return SERIES_COLORS[theme][index % 4] ?? SERIES_COLORS[theme][0]
}
