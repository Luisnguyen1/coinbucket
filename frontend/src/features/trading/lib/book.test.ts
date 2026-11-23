import { describe, expect, it } from 'vitest'

import { bookRows, hasSequenceGap, spreadOf } from './book'

describe('order book projections', () => {
  it('computes cumulative quantities and depth-bar shares best-first', () => {
    const rows = bookRows(
      [
        ['100.00', '1'],
        ['99.00', '2'],
        ['98.00', '3'],
      ],
      20,
    )

    expect(rows.map((r) => r.cumulative)).toEqual(['1', '3', '6'])
    // Bar width: cumulative / deepest cumulative (4dp share → rounded %).
    expect(rows.map((r) => r.share)).toEqual([0.1666, 0.5, 1])
  })

  it('truncates to the requested level count', () => {
    const levels = Array.from({ length: 25 }, (_, i) => [`1${i}.00`, '1'] as [string, string])
    expect(bookRows(levels, 20)).toHaveLength(20)
    expect(bookRows(levels, 5)).toHaveLength(5)
  })

  it('skips levels with unparseable quantities', () => {
    const rows = bookRows(
      [
        ['100.00', 'oops'],
        ['99.00', '2'],
      ],
      20,
    )
    expect(rows).toHaveLength(1)
    expect(rows[0]!.cumulative).toBe('2')
  })

  it('derives spread from best bid/ask', () => {
    expect(
      spreadOf({
        pair: 'BTCUSDT',
        lastSequence: 1,
        bids: [['99.00', '1']],
        asks: [['100.50', '2']],
      }),
    ).toEqual({
      bestBid: '99.00',
      bestAsk: '100.50',
      spread: '1.5',
    })
    expect(spreadOf(null)).toEqual({ bestBid: null, bestAsk: null, spread: null })
    expect(
      spreadOf({ pair: 'BTCUSDT', lastSequence: 1, bids: [], asks: [['100.50', '1']] }),
    ).toEqual({
      bestBid: null,
      bestAsk: null,
      spread: null,
    })
  })

  it('detects sequence gaps (> +1 ahead means REST resync)', () => {
    expect(hasSequenceGap(undefined, 5)).toBe(false) // first snapshot is never a gap
    expect(hasSequenceGap(5, 6)).toBe(false) // contiguous
    expect(hasSequenceGap(5, 5)).toBe(false) // duplicate/refresh
    expect(hasSequenceGap(5, 7)).toBe(true) // missed snapshot 6
  })
})
