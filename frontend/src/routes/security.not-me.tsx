import { createFileRoute, useNavigate } from '@tanstack/react-router'
import { ShieldAlert } from 'lucide-react'
import { useState } from 'react'
import { useTranslation } from 'react-i18next'
import { z } from 'zod'

import { Button } from '@/components/ui/button'
import { Card, CardContent, CardDescription, CardHeader, CardTitle } from '@/components/ui/card'
import { useReportUnrecognizedLogin } from '@/features/account/hooks/use-security'
import { useAuthStore } from '@/features/auth/store'
import { seoMeta } from '@/lib/seo'

export const Route = createFileRoute('/security/not-me')({
  validateSearch: z.object({ token: z.string().min(1) }),
  head: () =>
    seoMeta({
      title: 'Bảo vệ tài khoản | CoinBucket',
      description: 'Xác nhận đăng nhập không phải bạn và khoá tài khoản.',
      noIndex: true,
    }),
  component: NotMePage,
})

function NotMePage() {
  const { t } = useTranslation()
  const { token } = Route.useSearch()
  const navigate = useNavigate()
  const report = useReportUnrecognizedLogin()
  const clearSession = useAuthStore((s) => s.clearSession)
  const isAuthenticated = useAuthStore((s) => s.status === 'authenticated')
  const [done, setDone] = useState(false)

  const onConfirm = async () => {
    await report.mutateAsync(token)
    setDone(true)
    if (isAuthenticated) {
      clearSession(true)
      await navigate({ to: '/login', search: { reset: 1 } })
    }
  }

  return (
    <div className="mx-auto flex w-full max-w-xl py-10">
      <Card className="w-full">
        <CardHeader>
          <div className="mb-2 flex size-11 items-center justify-center rounded-full bg-destructive/10 text-destructive">
            <ShieldAlert className="size-5" />
          </div>
          <CardTitle>{t('auth.notMe.title')}</CardTitle>
          <CardDescription>{t('auth.notMe.description')}</CardDescription>
        </CardHeader>
        <CardContent className="flex flex-col gap-4">
          {done ? (
            <div className="rounded-md border border-border bg-muted/30 p-4 text-sm">
              {t('auth.notMe.done')}
            </div>
          ) : (
            <>
              <p className="text-sm text-muted-foreground">{t('auth.notMe.warning')}</p>
              <Button
                variant="destructive"
                onClick={() => void onConfirm()}
                disabled={report.isPending}
              >
                {report.isPending ? t('account.common.working') : t('auth.notMe.confirm')}
              </Button>
              {report.isError ? (
                <p role="alert" className="text-sm text-destructive">
                  {t('auth.notMe.error')}
                </p>
              ) : null}
            </>
          )}
        </CardContent>
      </Card>
    </div>
  )
}
