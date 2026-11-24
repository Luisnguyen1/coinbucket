const MESSAGES: Record<string, string> = {
  'Identity.ExternalAccountNotLinked':
    'This email already has a CoinBucket account. Log in with your password, then link Google from Settings.',
  'Identity.ExternalLoginAlreadyLinked':
    'That Google account is already linked to another CoinBucket account.',
  'Identity.ExternalEmailNotVerified':
    'Google has not verified this email address, so we cannot create an account with it.',
  'Identity.InvalidLinkTicket':
    'The link request expired. Start linking Google again from Settings.',
  'Identity.ExternalLoginDisabled': 'Google sign-in is not available right now.',
  'Identity.ExternalLoginFailed':
    'We could not complete the sign-in with Google. Please try again.',
  'Identity.LockedOut':
    'This account is temporarily locked after too many failed attempts. Try again in 15 minutes.',
}

const FALLBACK = 'We could not complete the sign-in with Google. Please try again.'

/** Human-readable copy for the `error` query value the API puts on the callback redirect. */
export function describeExternalError(code: string): string {
  return MESSAGES[code] ?? FALLBACK
}
