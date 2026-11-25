import { Download } from 'lucide-react'
import { useTranslation } from 'react-i18next'

import { Alert, AlertDescription, AlertTitle } from '@/components/ui/alert'
import { Button } from '@/components/ui/button'
import { Checkbox } from '@/components/ui/checkbox'
import { Label } from '@/components/ui/label'

import { CopyButton } from './copy-button'

type RecoveryCodesProps = {
  codes: string[]
  /** Controlled by the parent so the dialog can refuse to close until the codes are saved. */
  saved: boolean
  onSavedChange: (saved: boolean) => void
  onDone: () => void
}

/** One-time display of the ten recovery codes, with copy/download and a required acknowledgement. */
export function RecoveryCodes({ codes, saved, onSavedChange, onDone }: RecoveryCodesProps) {
  const { t } = useTranslation()

  const download = () => {
    const blob = new Blob([codes.join('\n')], { type: 'text/plain' })
    const url = URL.createObjectURL(blob)
    const anchor = document.createElement('a')
    anchor.href = url
    anchor.download = 'coinbucket-recovery-codes.txt'
    document.body.append(anchor)
    anchor.click()
    anchor.remove()
    URL.revokeObjectURL(url)
  }

  return (
    <div className="grid gap-4">
      <Alert variant="warning">
        <Download aria-hidden />
        <AlertTitle>{t('account.security.twoFactor.recoveryTitle')}</AlertTitle>
        <AlertDescription>{t('account.security.twoFactor.recoveryWarning')}</AlertDescription>
      </Alert>

      <ul className="grid grid-cols-2 gap-x-6 gap-y-1.5 rounded-lg border p-4 font-mono text-sm sm:grid-cols-2">
        {codes.map((code) => (
          <li key={code} className="tabular-nums">
            {code}
          </li>
        ))}
      </ul>

      <div className="flex flex-wrap gap-2">
        <CopyButton value={codes.join('\n')} label={t('account.security.twoFactor.recoveryTitle')}>
          {t('account.security.twoFactor.copyAllCodes')}
        </CopyButton>
        <Button type="button" variant="outline" onClick={download}>
          <Download aria-hidden className="size-4" />
          {t('account.security.twoFactor.downloadCodes')}
        </Button>
      </div>

      <div className="flex items-center gap-2">
        <Checkbox
          id="recovery-codes-saved"
          checked={saved}
          onCheckedChange={(checked) => onSavedChange(checked === true)}
        />
        <Label htmlFor="recovery-codes-saved" className="text-sm font-normal">
          {t('account.security.twoFactor.savedCodes')}
        </Label>
      </div>

      <Button type="button" disabled={!saved} onClick={onDone}>
        {t('account.common.done')}
      </Button>
    </div>
  )
}
