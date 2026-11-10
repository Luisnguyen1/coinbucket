import { screen } from '@testing-library/react'
import { describe, expect, it } from 'vitest'

import { renderWithProviders } from '@/test/render'

import { googleAuthHref } from '../external-link'

import { GoogleButton } from './google-button'

describe('googleAuthHref', () => {
  it('builds a login URL with an encoded return path', () => {
    expect(googleAuthHref('login', '/settings/profile')).toBe(
      '/api/auth/external/google?mode=login&returnUrl=%2Fsettings%2Fprofile',
    )
  })

  it('adds the link ticket when given', () => {
    expect(googleAuthHref('link', '/settings/profile', 'abc-123')).toBe(
      '/api/auth/external/google?mode=link&returnUrl=%2Fsettings%2Fprofile&ticket=abc-123',
    )
  })

  it('defaults to the home page', () => {
    expect(googleAuthHref('login')).toBe('/api/auth/external/google?mode=login&returnUrl=%2F')
  })
})

describe('GoogleButton', () => {
  it('renders an anchor that starts the provider flow', async () => {
    renderWithProviders(<GoogleButton returnUrl="/watchlist" />)

    const link = await screen.findByTestId('google-login')
    expect(link.tagName).toBe('A')
    expect(link).toHaveAttribute(
      'href',
      '/api/auth/external/google?mode=login&returnUrl=%2Fwatchlist',
    )
    expect(link).toHaveTextContent('Continue with Google')
  })
})
