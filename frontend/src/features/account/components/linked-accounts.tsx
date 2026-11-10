import { useState } from 'react'

import { Button } from '@/components/ui/button'
import { ApiError, isProblemCode } from '@/lib/api/client'
import type { ExternalLogin } from '@/lib/api/types'
import { redirectTo } from '@/lib/navigation'

import { GoogleIcon } from '@/features/auth/components/google-button'
import { googleAuthHref } from '@/features/auth/external-link'
import { useGoogleEnabled } from '@/features/auth/hooks/use-auth'

import {
  useCreateExternalLinkTicket,
  useExternalLogins,
  useRemoveExternalLogin,
} from '../hooks/use-account'

const LAST_METHOD_MESSAGE =
  'Set a password or link another sign-in method before removing this one.'

function providerName(login: ExternalLogin): string {
  return login.displayName || login.provider
}

/**
 * Provider links for the signed-in account. Linking is a browser redirect, so the SPA first
 * exchanges its Bearer session for a one-time ticket.
 */
export function LinkedAccounts() {
  const googleEnabled = useGoogleEnabled()
  const { data: logins, isLoading, isError, error } = useExternalLogins()
  const createTicket = useCreateExternalLinkTicket()
  const removeLogin = useRemoveExternalLogin()
  const [confirming, setConfirming] = useState(false)
  const [status, setStatus] = useState<string | null>(null)
  const [failure, setFailure] = useState<string | null>(null)

  const google = logins?.find((login) => login.provider.toLowerCase() === 'google')

  const onLink = async () => {
    setFailure(null)
    setStatus(null)
    try {
      const ticket = await createTicket.mutateAsync()
      redirectTo(googleAuthHref('link', '/settings/profile', ticket.ticket))
    } catch (caught) {
      setFailure(caught instanceof Error ? caught.message : 'Could not start linking Google.')
    }
  }

  const onUnlink = async () => {
    setFailure(null)
    setStatus(null)
    try {
      await removeLogin.mutateAsync()
      setConfirming(false)
      setStatus('Google sign-in was removed.')
    } catch (caught) {
      setConfirming(false)
      if (isProblemCode(caught, 'Identity.CannotRemoveLastLoginMethod')) {
        setFailure(LAST_METHOD_MESSAGE)
        return
      }
      setFailure(
        caught instanceof ApiError
          ? caught.message
          : caught instanceof Error
            ? caught.message
            : 'Could not unlink Google.',
      )
    }
  }

  return (
    <div className="grid gap-4">
      {isError ? (
        <p role="alert" className="text-sm text-destructive">
          Could not load your linked accounts: {error.message}
        </p>
      ) : isLoading || !logins ? (
        <p className="text-sm text-muted-foreground">Loading linked accounts…</p>
      ) : logins.length === 0 ? (
        <p className="text-sm text-muted-foreground">No linked accounts.</p>
      ) : (
        <ul className="grid gap-2">
          {logins.map((login) => (
            <li
              key={`${login.provider}-${login.displayName}`}
              className="flex items-center justify-between gap-3 rounded-md border px-3 py-2"
            >
              <span className="flex items-center gap-2 text-sm">
                {login.provider.toLowerCase() === 'google' && <GoogleIcon />}
                {providerName(login)}
              </span>
              {login.provider.toLowerCase() === 'google' && !confirming && (
                <Button variant="ghost" size="sm" onClick={() => setConfirming(true)}>
                  Unlink
                </Button>
              )}
            </li>
          ))}
        </ul>
      )}

      {confirming && (
        <div role="alert" className="grid gap-2 rounded-md bg-destructive/10 px-3 py-2 text-sm">
          <p>Unlinking Google means you can no longer sign in with it. Continue?</p>
          <div className="flex gap-2">
            <Button
              variant="destructive"
              size="sm"
              onClick={onUnlink}
              disabled={removeLogin.isPending}
            >
              {removeLogin.isPending ? 'Unlinking…' : 'Unlink Google'}
            </Button>
            <Button variant="ghost" size="sm" onClick={() => setConfirming(false)}>
              Cancel
            </Button>
          </div>
        </div>
      )}

      {googleEnabled && !google && (
        <div>
          <Button
            variant="outline"
            size="sm"
            onClick={onLink}
            disabled={createTicket.isPending}
            data-testid="link-google"
          >
            <GoogleIcon />
            {createTicket.isPending ? 'Starting…' : 'Link Google'}
          </Button>
        </div>
      )}

      {status && (
        <p role="status" className="text-sm text-up">
          {status}
        </p>
      )}
      {failure && (
        <p role="alert" className="text-sm text-destructive">
          {failure}
        </p>
      )}
    </div>
  )
}
