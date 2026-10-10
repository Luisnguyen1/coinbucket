import { render, screen } from '@testing-library/react'
import { describe, expect, it } from 'vitest'

import { PriceChange } from './price-change'

describe('PriceChange', () => {
  it('shows positive change as up', () => {
    render(<PriceChange value={3.21} />)
    const el = screen.getByText('+3.21%')
    expect(el).toHaveAttribute('data-trend', 'up')
    expect(el).toHaveClass('text-up')
  })

  it('shows negative change as down', () => {
    render(<PriceChange value={-1.5} />)
    expect(screen.getByText('-1.50%')).toHaveAttribute('data-trend', 'down')
  })

  it('shows a dash when unknown', () => {
    render(<PriceChange value={null} />)
    expect(screen.getByText('—')).toHaveAttribute('data-trend', 'flat')
  })
})
