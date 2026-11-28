import { zodResolver } from '@hookform/resolvers/zod'
import { Eye, EyeOff, KeyRound, Plus } from 'lucide-react'
import type { TFunction } from 'i18next'
import { useMemo, useState } from 'react'
import { useForm, useWatch } from 'react-hook-form'
import { useTranslation } from 'react-i18next'
import { toast } from 'sonner'
import { z } from 'zod'

import {
  AlertDialog,
  AlertDialogAction,
  AlertDialogCancel,
  AlertDialogContent,
  AlertDialogDescription,
  AlertDialogFooter,
  AlertDialogHeader,
  AlertDialogTitle,
  AlertDialogTrigger,
} from '@/components/ui/alert-dialog'
import { Alert, AlertDescription, AlertTitle } from '@/components/ui/alert'
import { Badge } from '@/components/ui/badge'
import { Button } from '@/components/ui/button'
import { Card, CardContent, CardDescription, CardHeader, CardTitle } from '@/components/ui/card'
import { Checkbox } from '@/components/ui/checkbox'
import {
  Dialog,
  DialogContent,
  DialogDescription,
  DialogFooter,
  DialogHeader,
  DialogTitle,
} from '@/components/ui/dialog'
import { Input } from '@/components/ui/input'
import { Label } from '@/components/ui/label'
import { Skeleton } from '@/components/ui/skeleton'
import { Switch } from '@/components/ui/switch'
import {
  Table,
  TableBody,
  TableCell,
  TableHead,
  TableHeader,
  TableRow,
} from '@/components/ui/table'
import type { ApiKeyCreated, ApiKeyScope } from '@/lib/api/types'
import { ApiError } from '@/lib/api/client'
import { applyServerErrors } from '@/lib/forms'
import { useFormat } from '@/lib/format'

import { useApiKeys, useCreateApiKey, useRevokeApiKey } from '../hooks/use-api-keys'
import { ApiKeySigningGuide } from './api-key-signing-guide'
import { CopyButton } from './copy-button'

const SCOPES = [
  { value: 'read', key: 'account.apiKeys.scopes.read' },
  { value: 'trade', key: 'account.apiKeys.scopes.trade' },
  { value: 'withdraw', key: 'account.apiKeys.scopes.withdraw' },
] as const satisfies { value: ApiKeyScope; key: string }[]

const makeSchema = (t: TFunction) =>
  z
    .object({
      label: z
        .string()
        .trim()
        .min(2, t('account.apiKeys.create.labelMin'))
        .max(50, t('account.apiKeys.create.labelMax')),
      scopes: z
        .array(z.enum(['read', 'trade', 'withdraw']))
        .min(1, t('account.apiKeys.create.scopeRequired')),
      ipWhitelist: z.string(),
      requires2Fa: z.boolean(),
    })
    .refine(
      (values) => !values.scopes.includes('withdraw') || parseIps(values.ipWhitelist).length > 0,
      { message: t('account.apiKeys.create.withdrawNeedsIp'), path: ['ipWhitelist'] },
    )

/** One IPv4/IPv6 per line; blank lines ignored. */
function parseIps(text: string): string[] {
  return text
    .split('\n')
    .map((line) => line.trim())
    .filter((line) => line.length > 0)
}

type CreateValues = z.infer<ReturnType<typeof makeSchema>>

/** API key management: list, create (secret shown once), revoke, signing guide. */
export function ApiKeysCard() {
  const { t } = useTranslation()
  const { date, dateTime } = useFormat()
  const keys = useApiKeys()
  const create = useCreateApiKey()
  const revoke = useRevokeApiKey()

  const [createOpen, setCreateOpen] = useState(false)
  const [created, setCreated] = useState<ApiKeyCreated | null>(null)
  const [secretAcknowledged, setSecretAcknowledged] = useState(false)
  const [secretRevealed, setSecretRevealed] = useState(false)

  const schema = useMemo(() => makeSchema(t), [t])
  const form = useForm<CreateValues>({
    resolver: zodResolver(schema),
    defaultValues: { label: '', scopes: ['read'], ipWhitelist: '', requires2Fa: false },
  })

  const onCreate = form.handleSubmit(async (values) => {
    try {
      const result = await create.mutateAsync({
        label: values.label.trim(),
        scopes: values.scopes,
        ipWhitelist: parseIps(values.ipWhitelist),
        requires2Fa: values.requires2Fa,
      })
      form.reset()
      setCreateOpen(false)
      setSecretAcknowledged(false)
      setSecretRevealed(false)
      setCreated(result)
    } catch (error) {
      applyServerErrors(
        error,
        form.setError,
        ['label', 'scopes', 'ipWhitelist'],
        t('auth.errors.network'),
      )
    }
  })

  const selectedScopes = useWatch({ control: form.control, name: 'scopes' })
  const requires2FaValue = useWatch({ control: form.control, name: 'requires2Fa' })

  return (
    <div className="flex flex-col gap-6">
      <Card>
        <CardHeader className="flex-row flex-wrap items-start justify-between gap-3">
          <div className="flex flex-col gap-1.5">
            <CardTitle>{t('account.apiKeys.title')}</CardTitle>
            <CardDescription>{t('account.apiKeys.description')}</CardDescription>
          </div>
          <Button size="sm" onClick={() => setCreateOpen(true)}>
            <Plus aria-hidden className="size-4" />
            {t('account.apiKeys.create.title')}
          </Button>
        </CardHeader>
        <CardContent>
          {keys.isError ? (
            <p className="py-6 text-center text-sm text-destructive">
              {t('account.common.loadError', { message: keys.error.message })}
            </p>
          ) : !keys.data ? (
            <div className="flex flex-col gap-2">
              {[0, 1].map((i) => (
                <Skeleton key={i} className="h-11 w-full" />
              ))}
            </div>
          ) : keys.data.length === 0 ? (
            <div className="flex flex-col items-center gap-3 py-10 text-center">
              <span
                aria-hidden
                className="flex size-11 items-center justify-center rounded-full bg-muted"
              >
                <KeyRound className="size-5 text-muted-foreground" />
              </span>
              <p className="max-w-sm text-sm leading-relaxed text-muted-foreground">
                {t('account.apiKeys.empty')}
              </p>
              <Button variant="outline" onClick={() => setCreateOpen(true)}>
                {t('account.apiKeys.create.title')}
              </Button>
            </div>
          ) : (
            <Table>
              <TableHeader>
                <TableRow>
                  <TableHead>{t('account.apiKeys.columns.label')}</TableHead>
                  <TableHead>{t('account.apiKeys.columns.scopes')}</TableHead>
                  <TableHead>{t('account.apiKeys.columns.created')}</TableHead>
                  <TableHead>{t('account.apiKeys.columns.lastUsed')}</TableHead>
                  <TableHead className="text-right">
                    {t('account.apiKeys.columns.status')}
                  </TableHead>
                  <TableHead className="text-right">{t('account.common.actions')}</TableHead>
                </TableRow>
              </TableHeader>
              <TableBody>
                {keys.data.map((key) => (
                  <TableRow key={key.id} className={key.revokedAt ? 'opacity-60' : undefined}>
                    <TableCell>
                      <div className="flex flex-col">
                        <span className="font-medium">{key.label}</span>
                        <span className="font-mono text-xs text-muted-foreground">{key.keyId}</span>
                        {key.requires2Fa && (
                          <Badge variant="secondary" className="mt-1 w-fit">
                            {t('account.apiKeys.requires2Fa')}
                          </Badge>
                        )}
                      </div>
                    </TableCell>
                    <TableCell>
                      <span className="flex flex-wrap gap-1">
                        {key.scopes.map((scope) => (
                          <Badge key={scope} variant="outline">
                            {scope}
                          </Badge>
                        ))}
                      </span>
                    </TableCell>
                    <TableCell className="text-muted-foreground tabular-nums">
                      {date(key.createdAt)}
                    </TableCell>
                    <TableCell className="text-muted-foreground tabular-nums">
                      {key.lastUsedAt ? dateTime(key.lastUsedAt) : t('account.apiKeys.neverUsed')}
                    </TableCell>
                    <TableCell className="text-right">
                      {key.revokedAt ? (
                        <Badge variant="down">{t('account.apiKeys.statusRevoked')}</Badge>
                      ) : (
                        <Badge variant="up">{t('account.apiKeys.statusActive')}</Badge>
                      )}
                    </TableCell>
                    <TableCell className="text-right">
                      {key.revokedAt ? null : (
                        <AlertDialog>
                          <AlertDialogTrigger asChild>
                            <Button
                              variant="ghost"
                              size="sm"
                              className="text-destructive hover:text-destructive"
                              disabled={revoke.isPending && revoke.variables === key.id}
                            >
                              {revoke.isPending && revoke.variables === key.id
                                ? t('account.common.working')
                                : t('account.apiKeys.revoke')}
                            </Button>
                          </AlertDialogTrigger>
                          <AlertDialogContent>
                            <AlertDialogHeader>
                              <AlertDialogTitle>
                                {t('account.apiKeys.revokeTitle', { label: key.label })}
                              </AlertDialogTitle>
                              <AlertDialogDescription>
                                {t('account.apiKeys.revokeDescription')}
                              </AlertDialogDescription>
                            </AlertDialogHeader>
                            <AlertDialogFooter>
                              <AlertDialogCancel>{t('account.common.cancel')}</AlertDialogCancel>
                              <AlertDialogAction
                                className="bg-destructive text-white hover:bg-destructive/90"
                                onClick={() =>
                                  revoke.mutate(key.id, {
                                    onSuccess: () =>
                                      toast.success(t('account.apiKeys.revokedToast')),
                                    onError: (error) =>
                                      toast.error(
                                        error instanceof ApiError
                                          ? error.message
                                          : t('account.apiKeys.revokeFailed'),
                                      ),
                                  })
                                }
                              >
                                {t('account.apiKeys.revoke')}
                              </AlertDialogAction>
                            </AlertDialogFooter>
                          </AlertDialogContent>
                        </AlertDialog>
                      )}
                    </TableCell>
                  </TableRow>
                ))}
              </TableBody>
            </Table>
          )}
        </CardContent>
      </Card>

      <ApiKeySigningGuide />

      {/* Create dialog */}
      <Dialog open={createOpen} onOpenChange={setCreateOpen}>
        <DialogContent>
          <DialogHeader>
            <DialogTitle>{t('account.apiKeys.create.title')}</DialogTitle>
            <DialogDescription>{t('account.apiKeys.create.description')}</DialogDescription>
          </DialogHeader>
          <form onSubmit={onCreate} className="grid gap-4" noValidate>
            <div className="grid gap-2">
              <Label htmlFor="api-key-label">{t('account.apiKeys.create.labelLabel')}</Label>
              <Input
                id="api-key-label"
                autoComplete="off"
                aria-invalid={form.formState.errors.label ? true : undefined}
                {...form.register('label')}
              />
              {form.formState.errors.label && (
                <p role="alert" className="text-sm text-destructive">
                  {form.formState.errors.label.message}
                </p>
              )}
            </div>

            <fieldset className="grid gap-2">
              <legend className="text-sm font-medium">
                {t('account.apiKeys.create.scopesLabel')}
              </legend>
              {SCOPES.map(({ value, key }) => (
                <label key={value} className="flex items-start gap-2.5 text-sm">
                  <Checkbox
                    value={value}
                    checked={selectedScopes.includes(value)}
                    onCheckedChange={(checked) =>
                      form.setValue(
                        'scopes',
                        checked
                          ? [...selectedScopes, value]
                          : selectedScopes.filter((s) => s !== value),
                        { shouldValidate: true },
                      )
                    }
                    className="mt-0.5"
                  />
                  <span>
                    {t(key)}
                    {value === 'withdraw' && (
                      <span className="block text-xs text-muted-foreground">
                        {t('account.apiKeys.create.withdrawHint')}
                      </span>
                    )}
                  </span>
                </label>
              ))}
              {form.formState.errors.scopes && (
                <p role="alert" className="text-sm text-destructive">
                  {form.formState.errors.scopes.message}
                </p>
              )}
            </fieldset>

            <div className="grid gap-2">
              <Label htmlFor="api-key-ips">{t('account.apiKeys.create.ipLabel')}</Label>
              <textarea
                id="api-key-ips"
                rows={3}
                spellCheck={false}
                className="flex w-full rounded-md border border-input bg-transparent px-3 py-2 font-mono text-sm shadow-xs transition-[color,box-shadow] outline-none placeholder:text-muted-foreground focus-visible:border-ring focus-visible:ring-[3px] focus-visible:ring-ring/50 disabled:cursor-not-allowed disabled:opacity-50 aria-invalid:border-destructive aria-invalid:ring-destructive/20"
                placeholder="203.0.113.5"
                aria-invalid={form.formState.errors.ipWhitelist ? true : undefined}
                {...form.register('ipWhitelist')}
              />
              {form.formState.errors.ipWhitelist ? (
                <p role="alert" className="text-sm text-destructive">
                  {form.formState.errors.ipWhitelist.message}
                </p>
              ) : (
                <p className="text-xs text-muted-foreground">
                  {t('account.apiKeys.create.ipHint')}
                </p>
              )}
            </div>

            <label className="flex items-center justify-between gap-3 rounded-lg border px-3 py-2.5 text-sm">
              <span>{t('account.apiKeys.create.requires2FaLabel')}</span>
              <Switch
                checked={requires2FaValue ?? false}
                onCheckedChange={(v) => form.setValue('requires2Fa', v)}
              />
            </label>

            {form.formState.errors.root?.server && (
              <p role="alert" className="text-sm text-destructive">
                {form.formState.errors.root.server.message}
              </p>
            )}
            <DialogFooter>
              <Button type="button" variant="outline" onClick={() => setCreateOpen(false)}>
                {t('account.common.cancel')}
              </Button>
              <Button type="submit" disabled={create.isPending}>
                {create.isPending
                  ? t('account.common.creating')
                  : t('account.apiKeys.create.submit')}
              </Button>
            </DialogFooter>
          </form>
        </DialogContent>
      </Dialog>

      {/* Secret shown ONCE */}
      <Dialog open={created !== null} onOpenChange={(open) => !open && setCreated(null)}>
        <DialogContent>
          <DialogHeader>
            <DialogTitle>{t('account.apiKeys.secret.title')}</DialogTitle>
            <DialogDescription>{t('account.apiKeys.secret.description')}</DialogDescription>
          </DialogHeader>
          {created && (
            <div className="grid gap-4">
              <Alert variant="warning">
                <AlertTitle>{t('account.apiKeys.secret.warningTitle')}</AlertTitle>
                <AlertDescription>
                  <p>{t('account.apiKeys.secret.warningBody')}</p>
                </AlertDescription>
              </Alert>
              <div className="grid gap-2">
                <span className="text-sm font-medium">{t('account.apiKeys.secret.keyId')}</span>
                <div className="flex items-center justify-between gap-2 rounded-lg border px-3 py-2">
                  <code className="overflow-x-auto font-mono text-sm">{created.keyId}</code>
                  <CopyButton
                    size="sm"
                    variant="ghost"
                    value={created.keyId}
                    label={t('account.apiKeys.secret.keyId')}
                  >
                    {t('account.common.copy')}
                  </CopyButton>
                </div>
              </div>
              <div className="grid gap-2">
                <span className="text-sm font-medium">{t('account.apiKeys.secret.secret')}</span>
                <div className="flex items-center justify-between gap-2 rounded-lg border px-3 py-2">
                  {secretRevealed ? (
                    <code className="overflow-x-auto font-mono text-sm break-all">
                      {created.secret}
                    </code>
                  ) : (
                    <code
                      aria-label={t('account.apiKeys.secret.hiddenAria')}
                      className="font-mono text-sm tracking-widest select-none"
                    >
                      ••••••••••••••••
                    </code>
                  )}
                  <div className="flex shrink-0 items-center gap-1">
                    <Button
                      type="button"
                      variant="ghost"
                      size="sm"
                      aria-label={
                        secretRevealed
                          ? t('account.apiKeys.secret.hide')
                          : t('account.apiKeys.secret.reveal')
                      }
                      aria-pressed={secretRevealed}
                      onClick={() => setSecretRevealed((v) => !v)}
                    >
                      {secretRevealed ? (
                        <EyeOff aria-hidden className="size-4" />
                      ) : (
                        <Eye aria-hidden className="size-4" />
                      )}
                    </Button>
                    <CopyButton
                      size="sm"
                      variant="ghost"
                      value={created.secret}
                      label={t('account.apiKeys.secret.secret')}
                    >
                      {t('account.common.copy')}
                    </CopyButton>
                  </div>
                </div>
              </div>
              <label className="flex items-start gap-2.5 text-sm">
                <Checkbox
                  checked={secretAcknowledged}
                  onCheckedChange={(v) => setSecretAcknowledged(v === true)}
                  className="mt-0.5"
                />
                {t('account.apiKeys.secret.acknowledge')}
              </label>
              <DialogFooter>
                <Button disabled={!secretAcknowledged} onClick={() => setCreated(null)}>
                  {t('account.apiKeys.secret.done')}
                </Button>
              </DialogFooter>
            </div>
          )}
        </DialogContent>
      </Dialog>
    </div>
  )
}
