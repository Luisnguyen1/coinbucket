import { screen } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import { beforeEach, describe, expect, it, vi } from 'vitest'

import { useAuthStore } from '@/features/auth/store'
import { ApiError } from '@/lib/api/client'
import type * as accountApi from '../api/account-api'
import { renderWithProviders } from '@/test/render'

import { twoFactorApi } from '../api/account-api'
import { TwoFactorCard } from './two-factor-card'

vi.mock('../api/account-api', async (importOriginal) => {
  const actual = (await importOriginal()) as typeof accountApi
  return {
    ...actual,
    twoFactorApi: { setup: vi.fn(), enable: vi.fn(), disable: vi.fn() },
  }
})

const RECOVERY_CODES = Array.from(
  { length: 10 },
  (_, i) => `CBK-XXXX-${String(i).padStart(2, '0')}`,
)

const setupResponse = {
  otpauthUri: 'otpauth://totp/CoinBucket:test%40cb.vnm?secret=ABC',
  qrCodePngBase64: 'aGVsbG8=',
}

describe('TwoFactorCard', () => {
  beforeEach(() => {
    vi.mocked(twoFactorApi.setup).mockReset()
    vi.mocked(twoFactorApi.enable).mockReset()
    useAuthStore.setState({
      status: 'authenticated',
      user: null,
      accessToken: 't',
      twoFactorEnabled: false,
    })
  })

  it('runs the enable happy path: password → QR → code → recovery codes shown once', async () => {
    vi.mocked(twoFactorApi.setup).mockResolvedValue(setupResponse)
    vi.mocked(twoFactorApi.enable).mockResolvedValue({ recoveryCodes: RECOVERY_CODES })
    const user = userEvent.setup()
    renderWithProviders(<TwoFactorCard />)

    // Step 1: password.
    await user.click(await screen.findByRole('button', { name: 'Enable 2FA' }))
    await user.type(await screen.findByLabelText(/password/i), 'correct horse battery')
    await user.click(screen.getByRole('button', { name: 'Continue' }))

    // Step 2: QR + manual otpauth URI (visible for manual entry, copyable).
    const image = await screen.findByRole('img', { name: /QR code/i })
    expect(image).toHaveAttribute('src', `data:image/png;base64,${setupResponse.qrCodePngBase64}`)
    expect(
      screen.getByRole('button', { name: /copy can't scan\? enter the setup key manually:/i }),
    ).toBeInTheDocument()
    expect(screen.getByText(/otpauth:\/\//i)).toBeInTheDocument()
    await user.click(screen.getByRole('button', { name: 'Continue' }))

    // Step 3: verify code.
    await user.type(await screen.findByLabelText(/authentication code/i), '123456')
    await user.click(screen.getByRole('button', { name: 'Verify code' }))

    // Step 4: all ten recovery codes, once, with copy + download actions.
    for (const code of RECOVERY_CODES) {
      expect(await screen.findByText(code)).toBeInTheDocument()
    }
    expect(screen.getByRole('button', { name: /copy all/i })).toBeInTheDocument()
    expect(screen.getByRole('button', { name: /download/i })).toBeInTheDocument()
    expect(twoFactorApi.enable).toHaveBeenCalledWith('correct horse battery', '123456')

    // Acknowledging storage closes the wizard and flips the status badge to On.
    await user.click(screen.getByRole('button', { name: /I've saved these codes/i }))
    expect(screen.getByText('On')).toBeInTheDocument()
    expect(screen.queryByText('CBK-XXXX-00')).not.toBeInTheDocument()
  })

  it('shows the disabled state with a disable action when 2FA is already on', async () => {
    useAuthStore.setState({ twoFactorEnabled: true })
    renderWithProviders(<TwoFactorCard />)

    expect(await screen.findByText('On')).toBeInTheDocument()
    expect(screen.getByRole('button', { name: 'Disable 2FA' })).toBeInTheDocument()
    expect(screen.queryByRole('button', { name: 'Enable 2FA' })).not.toBeInTheDocument()
  })

  it('adopts the server truth when setup is rejected with 409 (already enabled)', async () => {
    vi.mocked(twoFactorApi.setup).mockRejectedValue(new ApiError(409, { title: 'Conflict' }))
    const user = userEvent.setup()
    renderWithProviders(<TwoFactorCard />)

    await user.click(await screen.findByRole('button', { name: 'Enable 2FA' }))
    await user.type(await screen.findByLabelText(/password/i), 'pw')
    await user.click(screen.getByRole('button', { name: 'Continue' }))

    // The unknown-flag edge self-corrects to the enabled state.
    expect(await screen.findByText('On')).toBeInTheDocument()
    expect(useAuthStore.getState().twoFactorEnabled).toBe(true)
  })
})
