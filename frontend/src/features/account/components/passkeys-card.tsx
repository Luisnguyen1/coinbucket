import { Fingerprint } from 'lucide-react'
import { useState } from 'react'
import { useTranslation } from 'react-i18next'
import { toast } from 'sonner'

import { Button } from '@/components/ui/button'
import { Card, CardContent } from '@/components/ui/card'
import { Dialog, DialogContent, DialogFooter, DialogHeader, DialogTitle, DialogTrigger } from '@/components/ui/dialog'
import { Input } from '@/components/ui/input'
import { browserSupportsWebAuthn } from '@/features/auth/lib/webauthn'
import { usePasskeys, useCreatePasskey, useDeletePasskey } from '../hooks/use-passkeys'
import { SecurityCardHeader } from './security-card-header'

export function PasskeysCard() {
  const { t, i18n } = useTranslation()
  const supported = browserSupportsWebAuthn()
  const passkeys = usePasskeys()
  const createPasskey = useCreatePasskey()
  const deletePasskey = useDeletePasskey()
  const [name, setName] = useState('Passkey')
  const [open, setOpen] = useState(false)

  if (!supported) return null

  const formatDate = (value: string) =>
    new Date(value).toLocaleDateString(i18n.language || 'vi')

  const onAdd = async () => {
    try {
      const result = await createPasskey.mutateAsync(name.trim() || 'Passkey')
      if (result === null) return
      toast.success(t('account.passkeys.added'))
      setOpen(false)
    } catch (error) {
      toast.error(
        error instanceof Error ? error.message : t('account.passkeys.addFailed'),
      )
    }
  }

  return (
    <Card>
      <SecurityCardHeader
        icon={Fingerprint}
        title={t('account.passkeys.title')}
        description={t('account.passkeys.description')}
      />
      <CardContent className="flex flex-col gap-3">
        {passkeys.data?.length ? (
          <ul className="flex flex-col gap-2">
            {passkeys.data.map((pk) => (
              <li key={pk.id} className="flex items-center justify-between rounded border p-2 text-sm">
                <div className="flex flex-col">
                  <span className="font-medium">{pk.label}</span>
                  <span className="text-xs text-muted-foreground">
                    {t('account.passkeys.created', { date: formatDate(pk.createdAt) })}
                  </span>
                  {pk.lastUsedAt ? (
                    <span className="text-xs text-muted-foreground">
                      {t('account.passkeys.lastUsed', { date: formatDate(pk.lastUsedAt) })}
                    </span>
                  ) : null}
                </div>
                <Button
                  size="sm"
                  variant="destructive"
                  onClick={async () => {
                    try {
                      await deletePasskey.mutateAsync(pk.id)
                      toast.success(t('account.passkeys.removed'))
                    } catch (error) {
                      toast.error(
                        error instanceof Error ? error.message : t('account.passkeys.removeFailed'),
                      )
                    }
                  }}
                >
                  {t('account.passkeys.remove')}
                </Button>
              </li>
            ))}
          </ul>
        ) : (
          <p className="py-4 text-center text-sm text-muted-foreground">
            {t('account.passkeys.empty')}
          </p>
        )}
        <Dialog open={open} onOpenChange={setOpen}>
          <DialogTrigger asChild>
            <Button>{t('account.passkeys.add')}</Button>
          </DialogTrigger>
          <DialogContent>
            <DialogHeader>
              <DialogTitle>{t('account.passkeys.addTitle')}</DialogTitle>
            </DialogHeader>
            <Input
              value={name}
              onChange={(e) => setName(e.target.value)}
              placeholder={t('account.passkeys.nameLabel')}
            />
            <DialogFooter>
              <Button onClick={onAdd} disabled={createPasskey.isPending}>
                {createPasskey.isPending
                  ? t('account.passkeys.working')
                  : t('account.passkeys.continue')}
              </Button>
            </DialogFooter>
          </DialogContent>
        </Dialog>
      </CardContent>
    </Card>
  )
}
