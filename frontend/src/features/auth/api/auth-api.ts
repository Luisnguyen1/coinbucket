import { api, unwrap } from '@/lib/api/client'
import type {
  AuthResponse,
  LoginRequest,
  LoginResult,
  RegisterRequest,
  TwoFactorLoginRequest,
} from '@/lib/api/types'

export const authApi = {
  login: async (body: LoginRequest): Promise<LoginResult> =>
    (await unwrap(api.POST('/api/auth/login', { body }))) as LoginResult,
  loginTwoFactor: (body: TwoFactorLoginRequest) =>
    unwrap(api.POST('/api/auth/login-2fa', { body })),
  register: (body: RegisterRequest) => unwrap(api.POST('/api/auth/register', { body })),
  logout: () => unwrap(api.POST('/api/auth/logout')),
  me: () => unwrap(api.GET('/api/auth/me')),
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
