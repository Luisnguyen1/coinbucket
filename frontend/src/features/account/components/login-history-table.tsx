import { useTranslation } from 'react-i18next'

import { Badge } from '@/components/ui/badge'
import {
  Table,
  TableBody,
  TableCell,
  TableHead,
  TableHeader,
  TableRow,
} from '@/components/ui/table'
import { useFormat } from '@/lib/format'
import type { LoginAttempt } from '@/lib/api/types'

import { sessionIpLabel, type Translate } from '../lib/session-label'

type Props = {
  items: LoginAttempt[]
  timeZone?: string
}

function failureLabel(reason: string | null | undefined, t: Translate) {
  if (!reason) return t('account.security.loginHistory.failureReasons.unknown')
  const key = `account.security.loginHistory.failureReasons.${reason}`
  const translated = t(key)
  return translated === key ? reason : translated
}

function methodLabel(method: string, t: Translate) {
  const key = `account.security.loginHistory.methods.${method}`
  const translated = t(key)
  return translated === key ? method : translated
}

/** One result badge, reused by the table and the narrow-screen list. */
function ResultCell({ attempt, t }: { attempt: LoginAttempt; t: Translate }) {
  if (attempt.succeeded) {
    return <Badge variant="up">{t('account.security.loginHistory.success')}</Badge>
  }
  return (
    <span className="inline-flex flex-col items-end gap-0.5">
      <Badge variant="down">{t('account.security.loginHistory.failure')}</Badge>
      <span className="text-xs text-muted-foreground">
        {failureLabel(attempt.failureReason, t)}
      </span>
    </span>
  )
}

export function LoginHistoryTable({ items, timeZone }: Props) {
  const { t } = useTranslation()
  const tr = t as unknown as Translate
  const { dateTime } = useFormat(timeZone)

  return (
    <>
      <Table className="hidden md:table">
        <TableHeader>
          <TableRow>
            <TableHead>{t('account.security.loginHistory.time')}</TableHead>
            <TableHead>{t('account.security.loginHistory.device')}</TableHead>
            <TableHead>{t('account.security.loginHistory.ip')}</TableHead>
            <TableHead>{t('account.security.loginHistory.location')}</TableHead>
            <TableHead className="text-right">{t('account.security.loginHistory.result')}</TableHead>
          </TableRow>
        </TableHeader>
        <TableBody>
          {items.map((attempt, index) => {
            const location = [attempt.city, attempt.country].filter(Boolean).join(', ')
            return (
              <TableRow key={`${attempt.occurredAt}-${attempt.ipAddress ?? 'ip'}-${index}`}>
                <TableCell className="text-muted-foreground tabular-nums">
                  {dateTime(attempt.occurredAt)}
                </TableCell>
                <TableCell>
                  <div className="flex flex-col">
                    <span>{attempt.deviceName ?? t('account.security.sessions.unknownDevice')}</span>
                    <span className="text-xs text-muted-foreground">
                      {methodLabel(attempt.method, tr)}
                    </span>
                  </div>
                </TableCell>
                <TableCell className="tabular-nums">
                  {sessionIpLabel(tr, attempt.ipAddress, false)}
                </TableCell>
                <TableCell>{location || '—'}</TableCell>
                <TableCell className="text-right">
                  <ResultCell attempt={attempt} t={tr} />
                </TableCell>
              </TableRow>
            )
          })}
        </TableBody>
      </Table>

      {/* Narrow screens: two lines per attempt — time and result on top, device · address below. */}
      <div className="flex flex-col divide-y md:hidden">
        {items.map((attempt, index) => {
          const location = [attempt.city, attempt.country].filter(Boolean).join(', ')
          return (
            <div
              key={`${attempt.occurredAt}-${attempt.ipAddress ?? 'ip'}-${index}`}
              className="flex flex-col gap-1.5 py-3"
            >
              <div className="flex items-start justify-between gap-3">
                <span className="text-xs text-muted-foreground tabular-nums">
                  {dateTime(attempt.occurredAt)}
                </span>
                <ResultCell attempt={attempt} t={tr} />
              </div>
              <div className="flex flex-col text-sm">
                <span>{attempt.deviceName ?? t('account.security.sessions.unknownDevice')}</span>
                <span className="text-xs text-muted-foreground">
                  {[
                    methodLabel(attempt.method, tr),
                    sessionIpLabel(tr, attempt.ipAddress, false),
                    location,
                  ]
                    .filter(Boolean)
                    .join(' · ')}
                </span>
              </div>
            </div>
          )
        })}
      </div>
    </>
  )
}
