import { History } from 'lucide-react'
import { useState } from 'react'
import { useTranslation } from 'react-i18next'

import { Badge } from '@/components/ui/badge'
import { Button } from '@/components/ui/button'
import { Card, CardContent, CardDescription, CardHeader, CardTitle } from '@/components/ui/card'
import { Skeleton } from '@/components/ui/skeleton'
import {
  Table,
  TableBody,
  TableCell,
  TableHead,
  TableHeader,
  TableRow,
} from '@/components/ui/table'
import { useFormat } from '@/lib/format'

import { LOGIN_HISTORY_PAGE_SIZE, useLoginHistory } from '../hooks/use-security'

/** Paged login history with success/failure badges. */
export function LoginHistoryCard() {
  const { t } = useTranslation()
  const { dateTime } = useFormat()
  const [page, setPage] = useState(1)
  const history = useLoginHistory(page)

  const totalPages = Math.max(
    1,
    Math.ceil((history.data?.totalCount ?? 0) / LOGIN_HISTORY_PAGE_SIZE),
  )

  return (
    <Card>
      <CardHeader>
        <CardTitle>{t('account.security.loginHistory.title')}</CardTitle>
        <CardDescription>{t('account.security.loginHistory.description')}</CardDescription>
      </CardHeader>
      <CardContent className="flex flex-col gap-3">
        {history.isError ? (
          <p className="py-6 text-center text-sm text-destructive">
            {t('account.common.loadError', { message: history.error.message })}
          </p>
        ) : !history.data ? (
          <div className="flex flex-col gap-2">
            {[0, 1, 2, 3].map((i) => (
              <Skeleton key={i} className="h-11 w-full" />
            ))}
          </div>
        ) : history.data.items.length === 0 ? (
          <div className="flex flex-col items-center gap-3 py-10 text-center">
            <span
              aria-hidden
              className="flex size-11 items-center justify-center rounded-full bg-muted"
            >
              <History className="size-5 text-muted-foreground" />
            </span>
            <p className="max-w-sm text-sm leading-relaxed text-muted-foreground">
              {t('account.security.loginHistory.empty')}
            </p>
          </div>
        ) : (
          <>
            <Table>
              <TableHeader>
                <TableRow>
                  <TableHead>{t('account.security.loginHistory.time')}</TableHead>
                  <TableHead>{t('account.security.loginHistory.device')}</TableHead>
                  <TableHead>{t('account.security.loginHistory.ip')}</TableHead>
                  <TableHead className="text-right">
                    {t('account.security.loginHistory.result')}
                  </TableHead>
                </TableRow>
              </TableHeader>
              <TableBody>
                {history.data.items.map((attempt) => (
                  <TableRow key={attempt.id}>
                    <TableCell className="text-muted-foreground tabular-nums">
                      {dateTime(attempt.at)}
                    </TableCell>
                    <TableCell>
                      <div className="flex flex-col">
                        <span>
                          {attempt.deviceName ?? t('account.security.sessions.unknownDevice')}
                        </span>
                        <span className="text-xs text-muted-foreground">
                          {[attempt.browser, attempt.os].filter(Boolean).join(' · ') || '—'}
                        </span>
                      </div>
                    </TableCell>
                    <TableCell className="tabular-nums">{attempt.ip ?? '—'}</TableCell>
                    <TableCell className="text-right">
                      {attempt.success ? (
                        <Badge variant="up">{t('account.security.loginHistory.success')}</Badge>
                      ) : (
                        <span className="inline-flex flex-col items-end gap-0.5">
                          <Badge variant="down">{t('account.security.loginHistory.failure')}</Badge>
                          {attempt.failureReason && (
                            <span className="text-xs text-muted-foreground">
                              {attempt.failureReason}
                            </span>
                          )}
                        </span>
                      )}
                    </TableCell>
                  </TableRow>
                ))}
              </TableBody>
            </Table>
            <div className="flex items-center justify-between gap-4 text-sm text-muted-foreground">
              <span className="tabular-nums">
                {t('account.common.pageOf', { page, total: totalPages })}
              </span>
              <div className="flex items-center gap-2">
                <Button
                  variant="outline"
                  size="sm"
                  disabled={page <= 1 || history.isFetching}
                  onClick={() => setPage((p) => Math.max(1, p - 1))}
                >
                  {t('account.common.prevPage')}
                </Button>
                <Button
                  variant="outline"
                  size="sm"
                  disabled={page >= totalPages || history.isFetching}
                  onClick={() => setPage((p) => p + 1)}
                >
                  {t('account.common.nextPage')}
                </Button>
              </div>
            </div>
          </>
        )}
      </CardContent>
    </Card>
  )
}
