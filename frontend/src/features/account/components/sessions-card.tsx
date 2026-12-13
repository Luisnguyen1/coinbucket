import { useNavigate } from '@tanstack/react-router'
import { MonitorSmartphone } from 'lucide-react'
import { useMemo, useState } from 'react'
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
import {
  Table,
  TableBody,
  TableCell,
  TableHead,
  TableHeader,
  TableRow,
} from '@/components/ui/table'
import { useLogout } from '@/features/auth/hooks/use-auth'
import { ApiError } from '@/lib/api/client'
import { useFormat } from '@/lib/format'

import { useRevokeAllSessions, useRevokeSession, useSessions } from '../hooks/use-security'
import { sessionIpLabel, type Translate } from '../lib/session-label'
import { SecurityCardHeader } from './security-card-header'

/** Sessions shown before the "show more" button: this device plus the five most recent. */
const VISIBLE_SESSIONS = 6

/** Active sessions: device, IP, last used, current badge; revoke one or all. */
export function SessionsCard() {
  const { t } = useTranslation()
  const { dateTime } = useFormat()
  const sessions = useSessions()
  const revoke = useRevokeSession()
  const revokeAll = useRevokeAllSessions()
  const logout = useLogout()
  const navigate = useNavigate()
  const [expanded, setExpanded] = useState(false)

  // A test run can leave dozens of sessions behind: this device first, then newest.
  const rows = useMemo(() => {
    const all = [...(sessions.data ?? [])]
    return all.sort(
      (a, b) =>
        Number(b.isCurrent) - Number(a.isCurrent) ||
        Date.parse(b.lastSeenAt) - Date.parse(a.lastSeenAt),
    )
  }, [sessions.data])
  const visibleRows = expanded ? rows : rows.slice(0, VISIBLE_SESSIONS)
  const hiddenCount = rows.length - visibleRows.length
  const ipLabel = (ip: string | null, isCurrent: boolean) =>
    sessionIpLabel(t as unknown as Translate, ip, isCurrent)

  // Revoking the current session (alone or as part of "revoke all") also kills this browser's
  // refresh cookie, so the local session is dropped and the user is signed out here.
  const handleSessionGone = () => {
    logout.mutate(undefined, { onSettled: () => void navigate({ to: '/' }) })
    toast.success(t('account.security.sessions.allRevokedToast'))
  }

  const onRevokeOne = (id: string, isCurrent: boolean) => {
    revoke.mutate(id, {
      onSuccess: () => {
        if (isCurrent) {
          handleSessionGone()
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
        icon={MonitorSmartphone}
        title={t('account.security.sessions.title')}
      >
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
                    onSuccess: handleSessionGone,
                    onError: () => toast.error(t('account.security.sessions.revokeFailed')),
                  })
                }
              >
                {t('account.security.sessions.revokeAll')}
              </AlertDialogAction>
            </AlertDialogFooter>
          </AlertDialogContent>
        </AlertDialog>
      </SecurityCardHeader>
      <CardContent>
        {sessions.isError ? (
          <p className="py-6 text-center text-sm text-destructive">
            {t('account.common.loadError', { message: sessions.error.message })}
          </p>
        ) : !sessions.data ? (
          <div className="flex flex-col gap-2">
            {[0, 1, 2].map((i) => (
              <Skeleton key={i} className="h-11 w-full" />
            ))}
          </div>
        ) : sessions.data.length === 0 ? (
          <div className="flex flex-col items-center gap-3 py-10 text-center">
            <span
              aria-hidden
              className="flex size-11 items-center justify-center rounded-full bg-muted"
            >
              <MonitorSmartphone className="size-5 text-muted-foreground" />
            </span>
            <p className="max-w-sm text-sm leading-relaxed text-muted-foreground">
              {t('account.security.sessions.empty')}
            </p>
          </div>
        ) : (
          <>
            <Table className="hidden md:table">
              <TableHeader>
                <TableRow>
                  <TableHead>{t('account.security.sessions.device')}</TableHead>
                  <TableHead>{t('account.security.sessions.ip')}</TableHead>
                  <TableHead>{t('account.security.sessions.lastUsed')}</TableHead>
                  <TableHead className="text-right">{t('account.common.actions')}</TableHead>
                </TableRow>
              </TableHeader>
              <TableBody>
                {visibleRows.map((session) => (
                  <TableRow key={session.id}>
                    <TableCell>
                      <div className="flex flex-col">
                        <span className="font-medium">
                          {session.deviceName ?? t('account.security.sessions.unknownDevice')}
                          {session.isCurrent && (
                            <Badge variant="secondary" className="ml-2 align-middle">
                              {t('account.security.sessions.current')}
                            </Badge>
                          )}
                        </span>
                        <span className="text-xs text-muted-foreground">
                          {session.deviceType}
                        </span>
                      </div>
                    </TableCell>
                    <TableCell className="tabular-nums">
                      <div className="flex flex-col">
                        <span>{ipLabel(session.ipAddress, session.isCurrent)}</span>
                        {[session.city, session.country].filter(Boolean).length > 0 && (
                          <span className="text-xs text-muted-foreground">
                            {[session.city, session.country].filter(Boolean).join(', ')}
                          </span>
                        )}
                      </div>
                    </TableCell>
                    <TableCell className="text-muted-foreground tabular-nums">
                      {dateTime(session.lastSeenAt)}
                    </TableCell>
                    <TableCell className="text-right">
                      {/* Neutral until hovered: a wall of red "Đăng xuất" reads as an error state. */}
                      <Button
                        variant="ghost"
                        size="sm"
                        className="text-muted-foreground hover:text-destructive"
                        disabled={revoke.isPending && revoke.variables === session.id}
                        aria-label={t('account.security.sessions.revokeOne', {
                          device:
                            session.deviceName ?? t('account.security.sessions.unknownDevice'),
                        })}
                        onClick={() => onRevokeOne(session.id, session.isCurrent)}
                      >
                        {revoke.isPending && revoke.variables === session.id
                          ? t('account.common.working')
                          : t('account.security.sessions.revoke')}
                      </Button>
                    </TableCell>
                  </TableRow>
                ))}
              </TableBody>
            </Table>

            <div className="flex flex-col divide-y md:hidden">
              {visibleRows.map((session) => (
                <div key={session.id} className="flex flex-col gap-2 py-3">
                  <div className="flex flex-wrap items-center gap-2">
                    <span className="font-medium">
                      {session.deviceName ?? t('account.security.sessions.unknownDevice')}
                    </span>
                    {session.isCurrent && (
                      <Badge variant="secondary">
                        {t('account.security.sessions.current')}
                      </Badge>
                    )}
                  </div>
                  <div className="flex flex-wrap items-center gap-x-2 gap-y-1 text-xs text-muted-foreground">
                    <span className="tabular-nums">{ipLabel(session.ipAddress, session.isCurrent)}</span>
                    <span aria-hidden>/</span>
                    <span className="tabular-nums">{dateTime(session.lastSeenAt)}</span>
                  </div>
                  <Button
                    variant="outline"
                    size="sm"
                    className="w-fit text-muted-foreground hover:text-destructive"
                    disabled={revoke.isPending && revoke.variables === session.id}
                    onClick={() => onRevokeOne(session.id, session.isCurrent)}
                  >
                    {revoke.isPending && revoke.variables === session.id
                      ? t('account.common.working')
                      : t('account.security.sessions.revoke')}
                  </Button>
                </div>
              ))}
            </div>

            {(hiddenCount > 0 || expanded) && (
              <div className="mt-2 flex justify-center">
                <Button
                  variant="ghost"
                  size="sm"
                  onClick={() => setExpanded((prev) => !prev)}
                >
                  {expanded
                    ? t('account.security.sessions.showLess')
                    : t('account.security.sessions.showMore', { count: hiddenCount })}
                </Button>
              </div>
            )}
          </>
        )}
        <p className="mt-3 text-xs text-muted-foreground">{t('account.security.sessions.hint')}</p>
      </CardContent>
    </Card>
  )
}
