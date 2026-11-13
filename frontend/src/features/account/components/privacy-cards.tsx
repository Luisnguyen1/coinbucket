import { useNavigate } from '@tanstack/react-router'
import { Download, FileJson, TriangleAlert } from 'lucide-react'
import { useState } from 'react'
import { useTranslation } from 'react-i18next'
import { toast } from 'sonner'

import { Alert, AlertDescription, AlertTitle } from '@/components/ui/alert'
import { Button } from '@/components/ui/button'
import { Card, CardContent, CardDescription, CardHeader, CardTitle } from '@/components/ui/card'
import { Input } from '@/components/ui/input'
import { Label } from '@/components/ui/label'
import { Separator } from '@/components/ui/separator'
import { useLogout } from '@/features/auth/hooks/use-auth'
import { ApiError } from '@/lib/api/client'

import { useCloseAccount, useDataExport } from '../hooks/use-privacy'

/** The exact confirmation phrase the backend requires (AuditErrors.ConfirmationText). */
const CONFIRMATION_TEXT = 'CLOSE MY ACCOUNT'

/** Privacy controls: data export download and the account-closure danger zone. */
export function PrivacyCards() {
  const { t } = useTranslation()
  const exportData = useDataExport()
  const closeAccount = useCloseAccount()
  const logout = useLogout()
  const navigate = useNavigate()
  const [confirmation, setConfirmation] = useState('')
  const [password, setPassword] = useState('')
  const [serverError, setServerError] = useState<string | null>(null)

  const onClose = async () => {
    setServerError(null)
    try {
      await closeAccount.mutateAsync({ password, confirmation })
      toast.success(t('account.privacy.close.closedToast'))
      logout.mutate(undefined, { onSettled: () => void navigate({ to: '/' }) })
    } catch (error) {
      setServerError(error instanceof ApiError ? error.message : t('account.privacy.close.failed'))
    }
  }

  const confirmationMatches =
    confirmation.trim().localeCompare(CONFIRMATION_TEXT, undefined, { sensitivity: 'case' }) === 0

  return (
    <div className="flex flex-col gap-6">
      <Card>
        <CardHeader className="flex-row items-start gap-3">
          <span
            aria-hidden
            className="mt-0.5 flex size-9 shrink-0 items-center justify-center rounded-lg bg-muted text-muted-foreground"
          >
            <FileJson className="size-4.5" />
          </span>
          <div className="flex min-w-0 flex-col gap-1">
            <CardTitle>{t('account.privacy.export.title')}</CardTitle>
            <CardDescription>{t('account.privacy.export.description')}</CardDescription>
          </div>
        </CardHeader>
        <CardContent className="flex flex-wrap items-center gap-4">
          <Button
            variant="outline"
            disabled={exportData.isPending}
            onClick={() =>
              exportData.mutate(undefined, {
                onSuccess: () => toast.success(t('account.privacy.export.doneToast')),
                onError: (error) =>
                  toast.error(
                    error instanceof ApiError
                      ? error.message
                      : t('account.privacy.export.failedToast'),
                  ),
              })
            }
          >
            {exportData.isPending ? (
              t('account.common.working')
            ) : (
              <>
                <Download aria-hidden className="size-4" />
                {t('account.privacy.export.action')}
              </>
            )}
          </Button>
          <p className="flex items-center gap-2 text-xs text-muted-foreground">
            <FileJson aria-hidden className="size-4" />
            {t('account.privacy.export.format')}
          </p>
        </CardContent>
      </Card>

      <Card className="border-destructive/40">
        <CardHeader>
          <CardTitle className="text-destructive">{t('account.privacy.close.title')}</CardTitle>
          <CardDescription>{t('account.privacy.close.description')}</CardDescription>
        </CardHeader>
        <CardContent className="flex flex-col gap-4">
          <Alert variant="destructive">
            <TriangleAlert aria-hidden />
            <AlertTitle>{t('account.privacy.close.warningTitle')}</AlertTitle>
            <AlertDescription>
              <p>{t('account.privacy.close.warningBody1')}</p>
              <p>{t('account.privacy.close.warningBody2')}</p>
            </AlertDescription>
          </Alert>
          <Separator />
          <div className="grid max-w-md gap-4">
            <div className="grid gap-2">
              <Label htmlFor="close-confirmation">
                {t('account.privacy.close.confirmLabel', { text: CONFIRMATION_TEXT })}
              </Label>
              <Input
                id="close-confirmation"
                value={confirmation}
                autoComplete="off"
                spellCheck={false}
                placeholder={CONFIRMATION_TEXT}
                onChange={(event) => setConfirmation(event.target.value)}
                aria-invalid={confirmation.length > 0 && !confirmationMatches ? true : undefined}
              />
              <p className="text-xs text-muted-foreground">
                {t('account.privacy.close.confirmHint')}
              </p>
            </div>
            <div className="grid gap-2">
              <Label htmlFor="close-password">{t('auth.fields.password')}</Label>
              <Input
                id="close-password"
                type="password"
                autoComplete="current-password"
                value={password}
                onChange={(event) => setPassword(event.target.value)}
              />
            </div>
            {serverError && (
              <p role="alert" className="text-sm text-destructive">
                {serverError}
              </p>
            )}
            <div>
              <Button
                variant="destructive"
                disabled={!confirmationMatches || password.length === 0 || closeAccount.isPending}
                onClick={() => void onClose()}
              >
                {closeAccount.isPending
                  ? t('account.common.working')
                  : t('account.privacy.close.action')}
              </Button>
            </div>
          </div>
        </CardContent>
      </Card>
    </div>
  )
}
