import { screen } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import { beforeEach, describe, expect, it, vi } from 'vitest'

import { useAuthStore } from '@/features/auth/store'
import type * as authStore from '@/features/auth/store'
import { ApiError } from '@/lib/api/client'
import { renderWithProviders } from '@/test/render'
import type * as accountApi from '../api/account-api'

import { twoFactorApi } from '../api/account-api'
import { TwoFactorCard } from './two-factor-card'

vi.mock('../api/account-api', async (importOriginal) => {
  const actual = (await importOriginal()) as typeof accountApi
  return {
    ...actual,
    twoFactorApi: {
      status: vi.fn(),
      setup: vi.fn(),
      enable: vi.fn(),
      disable: vi.fn(),
      regenerateRecoveryCodes: vi.fn(),
    },
  }
})

vi.mock('@/features/auth/store', async (importOriginal) => {
  const actual = await importOriginal<typeof authStore>()
  return { ...actual, tryRefresh: vi.fn(async () => 'access-token') }
})

const RECOVERY_CODES = Array.from(
  { length: 10 },
  (_, i) => `CBK-XXXX-${String(i).padStart(2, '0')}`,
)

const setupResponse = {
  authenticatorUri:
    'otpauth://totp/CoinBucket:test%40cb.vnm?secret=ABC&issuer=CoinBucket&digits=6&period=30',
  sharedKey: 'ABCD EFGH',
}

describe('TwoFactorCard', () => {
  beforeEach(() => {
    for (const fn of Object.values(twoFactorApi)) vi.mocked(fn).mockReset()
    vi.mocked(twoFactorApi.status).mockResolvedValue({ enabled: false, recoveryCodesLeft: 10 })
    useAuthStore.setState({
      status: 'authenticated',
      user: null,
      accessToken: 't',
      twoFactorEnabled: false,
    })
  })

  it('runs the enable happy path: password → QR → code → acknowledged recovery codes', async () => {
    vi.mocked(twoFactorApi.setup).mockResolvedValue(setupResponse)
    vi.mocked(twoFactorApi.enable).mockImplementation(async () => {
      vi.mocked(twoFactorApi.status).mockResolvedValue({ enabled: true, recoveryCodesLeft: 10 })
      return { recoveryCodes: RECOVERY_CODES }
    })
    const user = userEvent.setup()
    renderWithProviders(<TwoFactorCard />)

    await user.click(await screen.findByRole('button', { name: 'Enable 2FA' }))
    await user.type(await screen.findByLabelText('Password'), 'correct horse battery')
    await user.click(screen.getByRole('button', { name: 'Continue' }))

    expect(await screen.findByRole('img', { name: /QR code/i })).toBeInTheDocument()
    expect(screen.getByText('ABCD EFGH')).toBeInTheDocument()
    await user.click(screen.getByRole('button', { name: 'Continue' }))

    await user.type(await screen.findByLabelText(/authentication code/i), '123456')
    await user.click(screen.getByRole('button', { name: 'Verify code' }))

    for (const code of RECOVERY_CODES) {
      expect(await screen.findByText(code)).toBeInTheDocument()
    }
    expect(screen.getByRole('button', { name: /copy all/i })).toBeInTheDocument()
    expect(screen.getByRole('button', { name: /download/i })).toBeInTheDocument()
    expect(twoFactorApi.enable).toHaveBeenCalledWith('123456')

    // The wizard cannot be dismissed before the acknowledgement is ticked.
    expect(screen.getByRole('button', { name: 'Done' })).toBeDisabled()
    await user.keyboard('{Escape}')
    expect(screen.getByText('CBK-XXXX-00')).toBeInTheDocument()

    await user.click(screen.getByRole('checkbox', { name: /I've saved these codes/i }))
    await user.click(screen.getByRole('button', { name: 'Done' }))
    expect(await screen.findByText('On')).toBeInTheDocument()
    expect(screen.queryByText('CBK-XXXX-00')).not.toBeInTheDocument()
  })

  it('shows the enabled state with regeneration and disable actions', async () => {
    vi.mocked(twoFactorApi.status).mockResolvedValue({ enabled: true, recoveryCodesLeft: 9 })
    renderWithProviders(<TwoFactorCard />)

    expect(await screen.findByText('On')).toBeInTheDocument()
    expect(screen.getByText(/9 recovery codes left/i)).toBeInTheDocument()
    expect(screen.getByRole('button', { name: 'Regenerate codes' })).toBeInTheDocument()
    expect(screen.getByRole('button', { name: 'Disable 2FA' })).toBeInTheDocument()
    expect(screen.queryByRole('button', { name: 'Enable 2FA' })).not.toBeInTheDocument()
  })

  it('warns when fewer than four recovery codes remain', async () => {
    vi.mocked(twoFactorApi.status).mockResolvedValue({ enabled: true, recoveryCodesLeft: 3 })
    renderWithProviders(<TwoFactorCard />)

    expect(await screen.findByText(/recovery codes running low/i)).toBeInTheDocument()
  })

  it('shows a field error when disabling with a wrong code', async () => {
    vi.mocked(twoFactorApi.status).mockResolvedValue({ enabled: true, recoveryCodesLeft: 10 })
    vi.mocked(twoFactorApi.disable).mockRejectedValue(
      new ApiError(400, { title: 'Bad request', errors: { code: ['The code is invalid.'] } }),
    )
    const user = userEvent.setup()
    renderWithProviders(<TwoFactorCard />)

    await user.click(await screen.findByRole('button', { name: 'Disable 2FA' }))
    await user.type(await screen.findByLabelText('Password'), 'pw')
    await user.type(screen.getByLabelText(/code or recovery code/i), '000000')
    await user.click(screen.getByRole('button', { name: 'Disable 2FA' }))

    expect(await screen.findByText('The code is invalid.')).toBeInTheDocument()
  })

  it('adopts the server truth when setup is rejected with 409 (already enabled)', async () => {
    vi.mocked(twoFactorApi.setup).mockRejectedValueOnce(new ApiError(409, { title: 'Conflict' }))
    vi.mocked(twoFactorApi.status).mockResolvedValueOnce({ enabled: false, recoveryCodesLeft: 10 })
    vi.mocked(twoFactorApi.status).mockResolvedValue({ enabled: true, recoveryCodesLeft: 10 })
    const user = userEvent.setup()
    renderWithProviders(<TwoFactorCard />)

    await user.click(await screen.findByRole('button', { name: 'Enable 2FA' }))
    await user.type(await screen.findByLabelText('Password'), 'pw')
    await user.click(screen.getByRole('button', { name: 'Continue' }))

    expect(await screen.findByText('On')).toBeInTheDocument()
  })
})
