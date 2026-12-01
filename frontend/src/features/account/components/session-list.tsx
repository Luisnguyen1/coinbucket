import { useNavigate } from '@tanstack/react-router'
import { Monitor, Smartphone, Tablet } from 'lucide-react'
import { useTranslation } from 'react-i18next'
import { toast } from 'sonner'

import {
  AlertDialog,
  AlertDialogAction,
  AlertDialogCancel,
  AlertDialogContent,
  AlertDialogDescription,
  AlertDialogFooter,
  AlertDialogHeader,
  AlertDialogTitle,
  AlertDialogTrigger,
} from '@/components/ui/alert-dialog'
import { Badge } from '@/components/ui/badge'
import { Button } from '@/components/ui/button'
import { Card, CardContent } from '@/components/ui/card'
import { Skeleton } from '@/components/ui/skeleton'
import { useLogout } from '@/features/auth/hooks/use-auth'
import { useAuthStore } from '@/features/auth/store'
import { ApiError } from '@/lib/api/client'
import { useFormat } from '@/lib/format'
import type { Session } from '@/lib/api/types'

import { useRevokeAllSessions, useRevokeSession, useSessions } from '../hooks/use-sessions'
import { SecurityCardHeader } from './security-card-header'

function deviceIcon(deviceType: Session['deviceType']) {
  if (deviceType === 'Mobile') return Smartphone
  if (deviceType === 'Tablet') return Tablet
  return Monitor
}

export function SessionList() {
  const { t } = useTranslation()
  const { relativeTime } = useFormat()
  const sessions = useSessions()
  const revoke = useRevokeSession()
  const revokeAll = useRevokeAllSessions()
  const logout = useLogout()
  const navigate = useNavigate()
  const clearSession = useAuthStore((s) => s.clearSession)

  const handleCurrentSessionGone = () => {
    clearSession()
    void navigate({ to: '/login' })
  }

  const onRevokeOne = (id: string, isCurrent: boolean) => {
    revoke.mutate(id, {
      onSuccess: () => {
        if (isCurrent) {
          handleCurrentSessionGone()
        } else {
          toast.success(t('account.security.sessions.revokedToast'))
        }
      },
      onError: (error) =>
        toast.error(
          error instanceof ApiError ? error.message : t('account.security.sessions.revokeFailed'),
        ),
    })
  }

  return (
    <Card>
      <SecurityCardHeader
        icon={Monitor}
        title={t('account.security.sessions.title')}
        description={t('account.security.sessions.description')}
      >
        <div className="flex flex-wrap gap-2">
          <AlertDialog>
            <AlertDialogTrigger asChild>
              <Button
                variant="outline"
                size="sm"
                disabled={sessions.isLoading || (sessions.data?.length ?? 0) <= 1}
              >
                {t('account.security.sessions.revokeOthers')}
              </Button>
            </AlertDialogTrigger>
            <AlertDialogContent>
              <AlertDialogHeader>
                <AlertDialogTitle>
                  {t('account.security.sessions.revokeOthersTitle')}
                </AlertDialogTitle>
                <AlertDialogDescription>
                  {t('account.security.sessions.revokeOthersDescription')}
                </AlertDialogDescription>
              </AlertDialogHeader>
              <AlertDialogFooter>
                <AlertDialogCancel>{t('account.common.cancel')}</AlertDialogCancel>
                <AlertDialogAction
                  onClick={() =>
                    revokeAll.mutate(false, {
                      onSuccess: () =>
                        toast.success(t('account.security.sessions.othersRevokedToast')),
                      onError: () =>
                        toast.error(t('account.security.sessions.revokeFailed')),
                    })
                  }
                >
                  {t('account.security.sessions.revokeOthers')}
                </AlertDialogAction>
              </AlertDialogFooter>
            </AlertDialogContent>
          </AlertDialog>

          <AlertDialog>
            <AlertDialogTrigger asChild>
              <Button
                variant="outline"
                size="sm"
                disabled={sessions.isLoading || (sessions.data?.length ?? 0) === 0}
              >
                {t('account.security.sessions.revokeAll')}
              </Button>
            </AlertDialogTrigger>
            <AlertDialogContent>
              <AlertDialogHeader>
                <AlertDialogTitle>{t('account.security.sessions.revokeAllTitle')}</AlertDialogTitle>
                <AlertDialogDescription>
                  {t('account.security.sessions.revokeAllDescription')}
                </AlertDialogDescription>
              </AlertDialogHeader>
              <AlertDialogFooter>
                <AlertDialogCancel>{t('account.common.cancel')}</AlertDialogCancel>
                <AlertDialogAction
                  onClick={() =>
                    revokeAll.mutate(true, {
                      onSuccess: () => {
                        logout.mutate(undefined, {
                          onSettled: () => handleCurrentSessionGone(),
                        })
                        toast.success(t('account.security.sessions.allRevokedToast'))
                      },
                      onError: () => toast.error(t('account.security.sessions.revokeFailed')),
                    })
                  }
                >
                  {t('account.security.sessions.revokeAll')}
                </AlertDialogAction>
              </AlertDialogFooter>
            </AlertDialogContent>
          </AlertDialog>
        </div>
      </SecurityCardHeader>
      <CardContent>
        {sessions.isError ? (
          <p className="py-6 text-center text-sm text-destructive">
            {t('account.common.loadError', { message: sessions.error.message })}
          </p>
        ) : !sessions.data ? (
          <div className="flex flex-col gap-2">
            {[0, 1, 2].map((i) => (
              <Skeleton key={i} className="h-16 w-full" />
            ))}
          </div>
        ) : sessions.data.length === 0 ? (
          <p className="py-10 text-center text-sm text-muted-foreground">
            {t('account.security.sessions.empty')}
          </p>
        ) : (
          <div className="flex flex-col divide-y">
            {sessions.data.map((session) => {
              const Icon = deviceIcon(session.deviceType)
              return (
                <div key={session.id} className="flex items-start justify-between gap-4 py-4">
                  <div className="flex min-w-0 items-start gap-3">
                    <span
                      aria-hidden
                      className="mt-0.5 flex size-9 shrink-0 items-center justify-center rounded-full bg-muted"
                    >
                      <Icon className="size-4 text-muted-foreground" />
                    </span>
                    <div className="min-w-0">
                      <div className="flex flex-wrap items-center gap-2">
                        <p className="font-medium">
                          {session.deviceName ?? t('account.security.sessions.unknownDevice')}
                        </p>
                        {session.isCurrent && (
                          <Badge variant="secondary">
                            {t('account.security.sessions.current')}
                          </Badge>
                        )}
                      </div>
                      <p className="text-sm text-muted-foreground">
                        {[session.ipAddress, session.city, session.country].filter(Boolean).join(' · ') ||
                          '—'}
                      </p>
                      <p className="text-xs text-muted-foreground">
                        {t('account.security.sessions.lastUsed')}:{' '}
                        {relativeTime(session.lastSeenAt)}
                      </p>
                    </div>
                  </div>
                  <AlertDialog>
                    <AlertDialogTrigger asChild>
                      <Button
                        variant="ghost"
                        size="sm"
                        className="text-destructive hover:text-destructive"
                        disabled={revoke.isPending && revoke.variables === session.id}
                      >
                        {revoke.isPending && revoke.variables === session.id
                          ? t('account.common.working')
                          : t('account.security.sessions.revoke')}
                      </Button>
                    </AlertDialogTrigger>
                    <AlertDialogContent>
                      <AlertDialogHeader>
                        <AlertDialogTitle>
                          {t('account.security.sessions.revokeOneTitle')}
                        </AlertDialogTitle>
                        <AlertDialogDescription>
                          {t('account.security.sessions.revokeOneDescription', {
                            device:
                              session.deviceName ??
                              t('account.security.sessions.unknownDevice'),
                          })}
                        </AlertDialogDescription>
                      </AlertDialogHeader>
                      <AlertDialogFooter>
                        <AlertDialogCancel>{t('account.common.cancel')}</AlertDialogCancel>
                        <AlertDialogAction
                          onClick={() => onRevokeOne(session.id, session.isCurrent)}
                        >
                          {t('account.security.sessions.revoke')}
                        </AlertDialogAction>
                      </AlertDialogFooter>
                    </AlertDialogContent>
                  </AlertDialog>
                </div>
              )
            })}
          </div>
        )}
      </CardContent>
    </Card>
  )
}
