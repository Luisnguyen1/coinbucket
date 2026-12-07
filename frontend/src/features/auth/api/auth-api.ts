import { api, unwrap } from '@/lib/api/client'
import type {
  AuthResponse,
  ForgotPasswordRequest,
  LoginRequest,
  LoginResult,
  RegisterRequest,
  ResetPasswordRequest,
  TwoFactorLoginRequest,
  VerifyEmailRequest,
} from '@/lib/api/types'

export const authApi = {
  providers: () => unwrap(api.GET('/api/auth/providers')),
  login: async (body: LoginRequest): Promise<LoginResult> =>
    (await unwrap(api.POST('/api/auth/login', { body }))) as LoginResult,
  loginTwoFactor: (body: TwoFactorLoginRequest) =>
    unwrap(api.POST('/api/auth/login/2fa', { body })),
  register: (body: RegisterRequest) => unwrap(api.POST('/api/auth/register', { body })),
  logout: () => unwrap(api.POST('/api/auth/logout', {})),
  me: () => unwrap(api.GET('/api/auth/me')),
  verifyEmail: (body: VerifyEmailRequest) => unwrap(api.POST('/api/auth/verify-email', { body })),
  resendVerification: (email: string) =>
    unwrap(api.POST('/api/auth/resend-verification', { body: { email } })),
  forgotPassword: (body: ForgotPasswordRequest) =>
    unwrap(api.POST('/api/auth/forgot-password', { body })),
  resetPassword: (body: ResetPasswordRequest) =>
    unwrap(api.POST('/api/auth/reset-password', { body })),
  passkeyPasswordlessOptions: (email?: string | null) =>
    unwrap(api.POST('/api/auth/passkeys/passwordless/options', { body: { email: email ?? null } })),
  passkeyPasswordlessVerify: (assertionResponse: unknown) =>
    // eslint-disable-next-line @typescript-eslint/no-explicit-any -- WebAuthn JSON shape comes from browser API
    unwrap(api.POST('/api/auth/passkeys/passwordless/verify', { body: { assertionResponse: assertionResponse as any } })),
  passkeyLoginOptions: (ticket: string) =>
    unwrap(api.POST('/api/auth/passkeys/login/options', { body: { ticket } })),
  passkeyLoginVerify: (ticket: string, assertionResponse: unknown) =>
    // eslint-disable-next-line @typescript-eslint/no-explicit-any -- WebAuthn JSON shape comes from browser API
    unwrap(api.POST('/api/auth/passkeys/login/verify', { body: { ticket, assertionResponse: assertionResponse as any } })),
}

/**
 * Uses raw fetch (not the api client) so a failed refresh can never trigger another refresh.
 * Resolves to null when there is no valid session.
 */
export async function refreshSession(): Promise<AuthResponse | null> {
  try {
    const response = await fetch('/api/auth/refresh', { method: 'POST', credentials: 'include' })
    if (!response.ok) return null
    return (await response.json()) as AuthResponse
  } catch {
    return null
  }
}
