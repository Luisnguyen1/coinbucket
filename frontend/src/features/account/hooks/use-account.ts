import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query'

import type {
  AuthResponse,
  ChangePasswordRequest,
  Profile,
  UpdatePreferencesRequest,
  UpdateProfileRequest,
  UserPreferences,
} from '@/lib/api/types'
import { useThemeStore, type Theme } from '@/lib/theme'

import { useAuthStore } from '@/features/auth/store'

import { accountApi } from '../api/account-api'
import { applyPreferences } from '../preferences-store'

export const profileQueryKey = ['account', 'profile'] as const
export const externalLoginsQueryKey = ['account', 'external-logins'] as const

export function useProfile() {
  const status = useAuthStore((s) => s.status)
  return useQuery({
    queryKey: profileQueryKey,
    queryFn: accountApi.getProfile,
    enabled: status === 'authenticated',
  })
}

export function useUpdateProfile() {
  const queryClient = useQueryClient()
  return useMutation({
    mutationFn: (body: UpdateProfileRequest) => accountApi.updateProfile(body),
    onSuccess: (profile) => {
      queryClient.setQueryData(profileQueryKey, profile)
      // The header reads the cached user, so update it without a refetch.
      useAuthStore.getState().updateUser({
        id: profile.id,
        email: profile.email,
        displayName: profile.displayName,
        emailVerified: profile.emailVerified,
        preferences: profile.preferences,
      })
    },
  })
}

/** Applies server preferences to the local stores, so formatting and theme update at once. */
export function applyServerPreferences(preferences: UserPreferences) {
  applyPreferences({ currency: preferences.currency, timeZone: preferences.timeZone })
  const theme = preferences.theme
  if (theme === 'system' || theme === 'light' || theme === 'dark') {
    useThemeStore.getState().setTheme(theme as Theme)
  }
}

export function useUpdatePreferences() {
  const queryClient = useQueryClient()
  return useMutation({
    mutationFn: (body: UpdatePreferencesRequest) => accountApi.updatePreferences(body),
    onSuccess: (preferences) => {
      queryClient.setQueryData<Profile>(profileQueryKey, (profile) =>
        profile ? { ...profile, preferences } : profile,
      )
      applyServerPreferences(preferences)
    },
  })
}

export function useExternalLogins() {
  const status = useAuthStore((s) => s.status)
  return useQuery({
    queryKey: externalLoginsQueryKey,
    queryFn: accountApi.externalLogins,
    enabled: status === 'authenticated',
  })
}

/** Mints the one-time ticket the browser redirect needs to link Google. */
export function useCreateExternalLinkTicket() {
  return useMutation({ mutationFn: () => accountApi.createLinkTicket() })
}

export function useRemoveExternalLogin() {
  const queryClient = useQueryClient()
  return useMutation({
    mutationFn: () => accountApi.removeExternalLogin(),
    onSuccess: () => queryClient.invalidateQueries({ queryKey: externalLoginsQueryKey }),
  })
}

export function useChangePassword() {
  const setSession = useAuthStore((s) => s.setSession)
  return useMutation<AuthResponse, Error, ChangePasswordRequest>({
    mutationFn: (body) => accountApi.changePassword(body),
    onSuccess: setSession,
  })
}
