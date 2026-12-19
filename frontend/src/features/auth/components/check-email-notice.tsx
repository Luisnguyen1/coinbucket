import { Link } from '@tanstack/react-router'
import { MailCheck } from 'lucide-react'
import { useTranslation } from 'react-i18next'

import { buttonVariants } from '@/components/ui/button'
import { Card, CardContent, CardDescription, CardHeader, CardTitle } from '@/components/ui/card'

export function CheckEmailNotice({ email }: { email: string }) {
  const { t } = useTranslation()

  return (
    <Card className="w-full">
      <CardHeader>
        <MailCheck className="size-8 text-up" />
        <CardTitle className="text-xl">{t('auth.checkEmail.title')}</CardTitle>
        <CardDescription>{t('auth.checkEmail.sentTo')}</CardDescription>
      </CardHeader>
      <CardContent className="grid gap-3">
        <p className="text-sm font-medium break-all text-foreground">{email}</p>
        <p className="text-sm text-muted-foreground">{t('auth.checkEmail.expires')}</p>
        <Link to="/login" className={buttonVariants({ variant: 'outline' })}>
          {t('auth.forgot.backToLogin')}
        </Link>
      </CardContent>
    </Card>
  )
}
