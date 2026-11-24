export type ExternalAuthMode = 'login' | 'link'

/** The API owns the redirect; the SPA only builds the start URL. */
export function googleAuthHref(mode: ExternalAuthMode, returnUrl = '/', ticket?: string): string {
  const params = new URLSearchParams({ mode, returnUrl })
  if (ticket) params.set('ticket', ticket)
  return `/api/auth/external/google?${params.toString()}`
}
