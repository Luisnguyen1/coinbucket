/** Minimal translator shape so this helper works with i18next's literal-key typing. */
export type Translate = (key: string) => string

/**
 * Address label shared by every session/login list. A loopback address is the browser
 * itself, so only the current session may say "this machine"; other loopback rows are
 * another tab/window on the same computer and say "local network" instead.
 */
export function sessionIpLabel(
  t: Translate,
  ip: string | null | undefined,
  isCurrent: boolean,
): string {
  if (!ip) return '—'
  if (ip === '::1' || ip === '127.0.0.1') {
    return isCurrent
      ? t('account.security.sessions.thisMachine')
      : t('account.security.sessions.localNetwork')
  }
  return ip
}
