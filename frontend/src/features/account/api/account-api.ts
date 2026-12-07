import { api, unwrap } from '@/lib/api/client'
import type { components } from '@/lib/api/schema'
import type {
  ApiKey,
  ApiKeyCreated,
  ApiKeyCreateRequest,
  ApiKeyUpdateRequest,
  AppNotification,
  AuthResponse,
  ChangePasswordRequest,
  ClosedAccountResponse,
  ExternalLinkTicket,
  ExternalLogin,
  KycProfile,
  LoginAttempt,
  Passkey,
  NotificationPreferences,
  NotificationPreferenceItem,
  PagedResult,
  Session,
  SecuritySummary,
  TwoFactorEnabledResponse,
  TwoFactorSetupResponse,
  UserProfile,
  UpdateProfileRequest,
  UserDataExport,
} from '@/lib/api/types'

type Schemas = components['schemas']

/**
 * Account area API. All endpoints live under /api/auth, /api/kyc, /api/notifications and
 * /api/account and require an authenticated session (the typed client attaches the bearer).
 */

/** TanStack Query key factory — every account query and mutation invalidates through these. */
export const accountKeys = {
  all: ['account'] as const,
  profile: () => [...accountKeys.all, 'profile'] as const,
  twoFactor: () => [...accountKeys.all, '2fa'] as const,
  sessions: () => [...accountKeys.all, 'sessions'] as const,
  security: () => [...accountKeys.all, 'security'] as const,
  loginHistory: (page: number, pageSize: number) =>
    [...accountKeys.all, 'login-history', page, pageSize] as const,
  apiKeys: () => [...accountKeys.all, 'api-keys'] as const,
  passkeys: () => [...accountKeys.all, 'passkeys'] as const,
  kyc: () => [...accountKeys.all, 'kyc'] as const,
  notifications: {
    all: () => [...accountKeys.all, 'notifications'] as const,
    list: (page: number, pageSize: number, unreadFirst: boolean) =>
      [...accountKeys.notifications.all(), 'list', page, pageSize, unreadFirst] as const,
    unreadCount: () => [...accountKeys.notifications.all(), 'unread-count'] as const,
    preferences: () => [...accountKeys.notifications.all(), 'preferences'] as const,
  },
}

export const twoFactorApi = {
  status: () =>
    unwrap(api.GET('/api/account/2fa')) as Promise<{ enabled: boolean; recoveryCodesLeft: number }>,
  setup: (password: string) =>
    unwrap(
      api.POST('/api/account/2fa/setup', { body: { password } }),
    ) as Promise<TwoFactorSetupResponse>,
  enable: (code: string) =>
    unwrap(
      api.POST('/api/account/2fa/enable', { body: { code } }),
    ) as Promise<TwoFactorEnabledResponse>,
  disable: (password: string, code: string) =>
    unwrap(api.POST('/api/account/2fa/disable', { body: { password, code } })),
  regenerateRecoveryCodes: (password: string, code: string) =>
    unwrap(
      api.POST('/api/account/2fa/recovery-codes', { body: { password, code } }),
    ) as Promise<TwoFactorEnabledResponse>,
}

export const securityApi = {
  sessions: () => unwrap(api.GET('/api/account/sessions')) as Promise<Session[]>,
  revokeSession: (id: string) =>
    unwrap(api.DELETE('/api/account/sessions/{sessionId}', { params: { path: { sessionId: id } } })),
  revokeAllSessions: (includeCurrent: boolean) =>
    unwrap(
      api.POST('/api/account/sessions/revoke-all', { body: { includeCurrent } }),
    ),
  loginHistory: (page: number, pageSize: number) =>
    unwrap(
      api.GET('/api/account/login-history', { params: { query: { page, pageSize } } }),
    ) as Promise<PagedResult<LoginAttempt>>,
  reportUnrecognizedLogin: (token: string) =>
    unwrap(api.POST('/api/auth/not-me', { body: { token } })),
  securitySummary: () =>
    unwrap(api.GET('/api/account/security')) as Promise<SecuritySummary>,
  setAntiPhishingCode: (code: string, password: string, twoFactorCode?: string) =>
    unwrap(
      api.PUT('/api/account/security/anti-phishing-code', {
        body: { code, password, twoFactorCode: twoFactorCode ?? null },
      }) as never,
    ),
  removeAntiPhishingCode: (password: string, twoFactorCode?: string) =>
    unwrap(api.DELETE('/api/account/security/anti-phishing-code', { body: { password, twoFactorCode } } as never)),
}

export const apiKeysApi = {
  list: () => unwrap(api.GET('/api/account/api-keys')) as Promise<ApiKey[]>,
  create: (body: ApiKeyCreateRequest) =>
    unwrap(api.POST('/api/account/api-keys', { body })) as Promise<ApiKeyCreated>,
  update: (id: string, body: ApiKeyUpdateRequest) =>
    unwrap(api.PATCH('/api/account/api-keys/{id}', { params: { path: { id } }, body })) as Promise<ApiKey>,
  revoke: (id: string) =>
    unwrap(api.DELETE('/api/account/api-keys/{id}', { params: { path: { id } } })),
}

export const passkeysApi = {
  list: () => unwrap(api.GET('/api/auth/passkeys')) as Promise<Passkey[]>,
  createOptions: (label?: string) =>
    unwrap(
      api.POST('/api/auth/passkeys/register/options', { body: { label: label ?? null } }),
    ) as Promise<Schemas['PasskeyCreationOptionsDto']>,
  verify: (attestationResponse: unknown) =>
    unwrap(
      // eslint-disable-next-line @typescript-eslint/no-explicit-any -- WebAuthn JSON shape comes from browser API
      api.POST('/api/auth/passkeys/register/verify', { body: { attestationResponse: attestationResponse as any } }),
    ) as Promise<Schemas['PasskeyRegisteredDto']>,
  remove: (id: string) =>
    unwrap(api.DELETE('/api/auth/passkeys/{id}', { params: { path: { id } } })),
}

export const kycApi = {
  profile: () => unwrap(api.GET('/api/kyc/me')) as Promise<KycProfile>,
  submit: (tier: number) =>
    unwrap(api.POST('/api/kyc/submit', { body: { tier } })) as Promise<KycProfile>,
}

export const notificationsApi = {
  list: (page: number, pageSize: number, unreadFirst: boolean) =>
    unwrap(
      api.GET('/api/notifications', {
        params: { query: { page, pageSize, unreadFirst } },
      }),
    ) as Promise<PagedResult<AppNotification>>,
  unreadCount: () =>
    unwrap(api.GET('/api/notifications/unread-count')) as Promise<{ count: number }>,
  markRead: (id: string) =>
    unwrap(api.POST('/api/notifications/{id}/read', { params: { path: { id } } })),
  markAllRead: () => unwrap(api.POST('/api/notifications/read-all')),
  preferences: () =>
    unwrap(api.GET('/api/notifications/preferences')) as Promise<NotificationPreferences>,
  updatePreferences: (items: NotificationPreferenceItem[]) =>
    unwrap(
      api.PUT('/api/notifications/preferences', { body: { items } }),
    ) as Promise<NotificationPreferences>,
}

export const profileApi = {
  get: () => unwrap(api.GET('/api/auth/profile')) as Promise<UserProfile>,
  update: (body: UpdateProfileRequest) =>
    unwrap(api.PUT('/api/auth/profile', { body })) as Promise<UserProfile>,
}

export const privacyApi = {
  /** Returns the export DTO so the caller can download it as a JSON file. */
  exportData: () => unwrap(api.GET('/api/account/data-export')) as Promise<UserDataExport>,
  closeAccount: (password: string, confirmation: string) =>
    unwrap(
      api.POST('/api/account/close', { body: { password, confirmation } }),
    ) as Promise<ClosedAccountResponse>,
}

export const emailVerificationApi = {
  resend: (email: string) =>
    unwrap(api.POST('/api/auth/resend-verification', { body: { email } })) as Promise<{ message: string }>,
}

/** Password change and external (Google) sign-in links, both used from the account area. */
export const accountApi = {
  changePassword: (body: ChangePasswordRequest) =>
    unwrap(api.POST('/api/account/password', { body })) as Promise<AuthResponse>,
  externalLogins: () => unwrap(api.GET('/api/account/external-logins')) as Promise<ExternalLogin[]>,
  createLinkTicket: () =>
    unwrap(
      api.POST('/api/account/external-logins/google/link-ticket'),
    ) as Promise<ExternalLinkTicket>,
  removeExternalLogin: () => unwrap(api.DELETE('/api/account/external-logins/google')),
}
