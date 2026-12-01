import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query'
import { useNavigate } from '@tanstack/react-router'

import { tryRefresh } from '@/features/auth/store'

import { accountKeys, twoFactorApi } from '../api/account-api'

/** Single source of truth for the 2FA state and the remaining recovery-code count. */
export function useTwoFactorStatus() {
  return useQuery({
    queryKey: accountKeys.twoFactor(),
    queryFn: () => twoFactorApi.status(),
  })
}

/**
 * After enabling or disabling 2FA the server may revoke every existing session. Refresh to pick up
 * the new `twoFactorEnabled` claim; if the refresh cookie is gone, drop cached account data and
 * send the user back to sign-in.
 */
function useRefreshAfterTwoFactorChange() {
  const queryClient = useQueryClient()
  const navigate = useNavigate()

  return async () => {
    await queryClient.invalidateQueries({ queryKey: accountKeys.twoFactor() })
    if (!(await tryRefresh())) {
      queryClient.removeQueries({ queryKey: accountKeys.all })
      await navigate({ to: '/login' })
    }
  }
}

/** Step 1 of setup: password check → QR + otpauth URI (server stores an unconfirmed secret). */
export function useTwoFactorSetup() {
  return useMutation({ mutationFn: (password: string) => twoFactorApi.setup(password) })
}

/** Step 2: verify a TOTP code → 2FA on + ten recovery codes shown exactly once. */
export function useTwoFactorEnable() {
  const refresh = useRefreshAfterTwoFactorChange()
  return useMutation({
    mutationFn: (code: string) => twoFactorApi.enable(code),
    onSuccess: refresh,
  })
}

/** Turn 2FA off with a password plus a current TOTP or recovery code. */
export function useTwoFactorDisable() {
  const refresh = useRefreshAfterTwoFactorChange()
  return useMutation({
    mutationFn: ({ password, code }: { password: string; code: string }) =>
      twoFactorApi.disable(password, code),
    onSuccess: refresh,
  })
}

/** Replaces all recovery codes; the new set is shown once by the caller. */
export function useRegenerateRecoveryCodes() {
  const refresh = useRefreshAfterTwoFactorChange()
  return useMutation({
    mutationFn: ({ password, code }: { password: string; code: string }) =>
      twoFactorApi.regenerateRecoveryCodes(password, code),
    onSuccess: refresh,
  })
}
