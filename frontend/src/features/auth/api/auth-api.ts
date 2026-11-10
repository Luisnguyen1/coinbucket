import { api, unwrap } from '@/lib/api/client'
import type {
  AuthResponse,
  ForgotPasswordRequest,
  LoginRequest,
  RegisterRequest,
  ResetPasswordRequest,
  VerifyEmailRequest,
} from '@/lib/api/types'

export const authApi = {
  providers: () => unwrap(api.GET('/api/auth/providers')),
  login: (body: LoginRequest) => unwrap(api.POST('/api/auth/login', { body })),
  register: (body: RegisterRequest) => unwrap(api.POST('/api/auth/register', { body })),
  logout: () => unwrap(api.POST('/api/auth/logout')),
  me: () => unwrap(api.GET('/api/auth/me')),
  verifyEmail: (body: VerifyEmailRequest) => unwrap(api.POST('/api/auth/verify-email', { body })),
  resendVerification: () => unwrap(api.POST('/api/auth/verify-email/resend')),
  forgotPassword: (body: ForgotPasswordRequest) =>
    unwrap(api.POST('/api/auth/forgot-password', { body })),
  resetPassword: (body: ResetPasswordRequest) =>
    unwrap(api.POST('/api/auth/reset-password', { body })),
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
