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

type Props = {
  items: LoginAttempt[]
  timeZone?: string
}

type Translate = (key: string) => string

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

export function LoginHistoryTable({ items, timeZone }: Props) {
  const { t } = useTranslation()
  const tr = t as unknown as Translate
  const { dateTime } = useFormat(timeZone)

  return (
    <Table>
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
                  <span className="text-xs text-muted-foreground">{methodLabel(attempt.method, tr)}</span>
                </div>
              </TableCell>
              <TableCell className="tabular-nums">{attempt.ipAddress ?? '—'}</TableCell>
              <TableCell>{location || '—'}</TableCell>
              <TableCell className="text-right">
                {attempt.succeeded ? (
                  <Badge variant="up">{t('account.security.loginHistory.success')}</Badge>
                ) : (
                  <span className="inline-flex flex-col items-end gap-0.5">
                    <Badge variant="down">{t('account.security.loginHistory.failure')}</Badge>
                    <span className="text-xs text-muted-foreground">
                      {failureLabel(attempt.failureReason, tr)}
                    </span>
                  </span>
                )}
              </TableCell>
            </TableRow>
          )
        })}
      </TableBody>
    </Table>
  )
}
