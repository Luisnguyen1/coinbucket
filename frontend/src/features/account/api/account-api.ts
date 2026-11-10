import { api, unwrap } from '@/lib/api/client'
import type {
  ChangePasswordRequest,
  UpdatePreferencesRequest,
  UpdateProfileRequest,
} from '@/lib/api/types'

export const accountApi = {
  getProfile: () => unwrap(api.GET('/api/account/profile')),
  updateProfile: (body: UpdateProfileRequest) => unwrap(api.PUT('/api/account/profile', { body })),
  updatePreferences: (body: UpdatePreferencesRequest) =>
    unwrap(api.PUT('/api/account/preferences', { body })),
  changePassword: (body: ChangePasswordRequest) =>
    unwrap(api.POST('/api/account/password', { body })),
  externalLogins: () => unwrap(api.GET('/api/account/external-logins')),
  createLinkTicket: () => unwrap(api.POST('/api/account/external-logins/google/link-ticket')),
  removeExternalLogin: () => unwrap(api.DELETE('/api/account/external-logins/google')),
}
