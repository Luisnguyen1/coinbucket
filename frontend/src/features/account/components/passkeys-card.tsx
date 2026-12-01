import { Fingerprint } from 'lucide-react'
import { useState } from 'react'
import { toast } from 'sonner'

import { Button } from '@/components/ui/button'
import { Card, CardContent } from '@/components/ui/card'
import { Dialog, DialogContent, DialogFooter, DialogHeader, DialogTitle, DialogTrigger } from '@/components/ui/dialog'
import { Input } from '@/components/ui/input'
import { browserSupportsWebAuthn } from '@/features/auth/lib/webauthn'
import { usePasskeys, useCreatePasskey, useDeletePasskey } from '../hooks/use-passkeys'
import { SecurityCardHeader } from './security-card-header'

export function PasskeysCard() {
  const supported = browserSupportsWebAuthn()
  const passkeys = usePasskeys()
  const createPasskey = useCreatePasskey()
  const deletePasskey = useDeletePasskey()
  const [name, setName] = useState('Passkey')
  const [open, setOpen] = useState(false)

  if (!supported) return null

  const onAdd = async () => {
    try {
      const result = await createPasskey.mutateAsync(name.trim() || 'Passkey')
      if (result === null) return
      toast.success('Passkey added.')
      setOpen(false)
    } catch (error) {
      toast.error(error instanceof Error ? error.message : 'Failed to add passkey.')
    }
  }

  return (
    <Card>
      <SecurityCardHeader
        icon={Fingerprint}
        title="Passkeys"
        description="Sign in with a device-bound credential. Passkeys are phishing-resistant."
      />
      <CardContent className="flex flex-col gap-3">
        {passkeys.data?.length ? (
          <ul className="flex flex-col gap-2">
            {passkeys.data.map((pk) => (
              <li key={pk.id} className="flex items-center justify-between rounded border p-2 text-sm">
                <div className="flex flex-col">
                  <span className="font-medium">{pk.label}</span>
                  <span className="text-xs text-muted-foreground">
                    Created {new Date(pk.createdAt).toLocaleDateString()}
                    {pk.lastUsedAt ? ` · Last used ${new Date(pk.lastUsedAt).toLocaleDateString()}` : ''}
                  </span>
                </div>
                <Button
                  size="sm"
                  variant="destructive"
                  onClick={async () => {
                    try {
                      await deletePasskey.mutateAsync(pk.id)
                      toast.success('Passkey removed.')
                    } catch (error) {
                      toast.error(error instanceof Error ? error.message : 'Failed to remove passkey.')
                    }
                  }}
                >
                  Remove
                </Button>
              </li>
            ))}
          </ul>
        ) : (
          <p className="py-4 text-center text-sm text-muted-foreground">No passkeys yet.</p>
        )}
        <Dialog open={open} onOpenChange={setOpen}>
          <DialogTrigger asChild>
            <Button>Add passkey</Button>
          </DialogTrigger>
          <DialogContent>
            <DialogHeader>
              <DialogTitle>Add a passkey</DialogTitle>
            </DialogHeader>
            <Input value={name} onChange={(e) => setName(e.target.value)} placeholder="Passkey name" />
            <DialogFooter>
              <Button onClick={onAdd} disabled={createPasskey.isPending}>
                {createPasskey.isPending ? 'Working…' : 'Continue'}
              </Button>
            </DialogFooter>
          </DialogContent>
        </Dialog>
      </CardContent>
    </Card>
  )
}