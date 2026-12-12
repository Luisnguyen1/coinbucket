import { History } from 'lucide-react'
import { useState } from 'react'
import { useTranslation } from 'react-i18next'

import { Button } from '@/components/ui/button'
import { Card, CardContent } from '@/components/ui/card'
import { Skeleton } from '@/components/ui/skeleton'
import { useFormat } from '@/lib/format'

import { useLoginHistory } from '../hooks/use-security'
import { useUserProfile } from '../hooks/use-profile'
import { LoginHistoryTable } from './login-history-table'
import { SecurityCardHeader } from './security-card-header'

/** Ten rows at a time; "show more" widens the page (the API caps a page at 50). */
const PAGE_STEP = 10
const PAGE_MAX = 50

/** Paged login history with success/failure badges. */
export function LoginHistoryCard() {
  const { t } = useTranslation()
  const [pageSize, setPageSize] = useState(PAGE_STEP)
  const history = useLoginHistory(1, pageSize)
  const profile = useUserProfile()
  useFormat(profile.data?.timeZone)

  const total = history.data?.totalCount ?? 0
  const shown = history.data?.items.length ?? 0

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
            {total > shown && pageSize < PAGE_MAX && (
              <div className="flex justify-center">
                <Button
                  variant="ghost"
                  size="sm"
                  onClick={() => setPageSize((prev) => Math.min(prev + PAGE_STEP, PAGE_MAX))}
                >
                  {t('account.common.showMore', { count: Math.min(total - shown, PAGE_MAX - pageSize) })}
                </Button>
              </div>
            )}
            {total > PAGE_MAX && pageSize >= PAGE_MAX && (
              <p className="text-center text-xs text-muted-foreground">
                {t('account.security.loginHistory.latestOnly', { count: PAGE_MAX })}
              </p>
            )}
          </>
        )}
      </CardContent>
    </Card>
  )
}
