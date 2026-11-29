import { History } from 'lucide-react'
import { useState } from 'react'
import { useTranslation } from 'react-i18next'

import { Card, CardContent } from '@/components/ui/card'
import { Skeleton } from '@/components/ui/skeleton'
import { useFormat } from '@/lib/format'

import { LOGIN_HISTORY_PAGE_SIZE, useLoginHistory } from '../hooks/use-security'
import { useUserProfile } from '../hooks/use-profile'
import { LoginHistoryTable } from './login-history-table'
import { SecurityCardHeader } from './security-card-header'
import { Pagination } from '@/features/market/components/pagination'

/** Paged login history with success/failure badges. */
export function LoginHistoryCard() {
  const { t } = useTranslation()
  const [page, setPage] = useState(1)
  const history = useLoginHistory(page)
  const profile = useUserProfile()
  useFormat(profile.data?.timeZone)

  return (
    <Card>
      <SecurityCardHeader
        icon={History}
        title={t('account.security.loginHistory.title')}
        description={t('account.security.loginHistory.description')}
      />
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
            <span aria-hidden className="flex size-11 items-center justify-center rounded-full bg-muted">
              <History className="size-5 text-muted-foreground" />
            </span>
            <p className="max-w-sm text-sm leading-relaxed text-muted-foreground">
              {t('account.security.loginHistory.empty')}
            </p>
          </div>
        ) : (
          <>
            <LoginHistoryTable items={history.data.items} timeZone={profile.data?.timeZone} />
            <Pagination
              page={history.data.page}
              pageSize={history.data.pageSize || LOGIN_HISTORY_PAGE_SIZE}
              totalCount={history.data.totalCount}
              onPageChange={setPage}
            />
          </>
        )}
      </CardContent>
    </Card>
  )
}
