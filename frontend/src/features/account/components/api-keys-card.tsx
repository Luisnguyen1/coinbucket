import { zodResolver } from '@hookform/resolvers/zod'
import { Link } from '@tanstack/react-router'
import { Copy, Eye, EyeOff, KeyRound, Pencil, Plus, ShieldAlert } from 'lucide-react'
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
import { Button, buttonVariants } from '@/components/ui/button'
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
import {
  Table,
  TableBody,
  TableCell,
  TableHead,
  TableHeader,
  TableRow,
} from '@/components/ui/table'
import { ApiError, isProblemCode } from '@/lib/api/client'
import { errorText } from '@/lib/errors'
import { applyServerErrors } from '@/lib/forms'
import { useFormat } from '@/lib/format'
import type { ApiKey, ApiKeyCreated, ApiKeyScope } from '@/lib/api/types'

import { useApiKeys, useCreateApiKey, useRevokeApiKey, useUpdateApiKey } from '../hooks/use-api-keys'
import { useTwoFactorStatus } from '../hooks/use-two-factor'
import { ApiKeySigningGuide } from './api-key-signing-guide'
import { CopyButton } from './copy-button'

const SCOPES = [
  { value: 'read', key: 'account.apiKeys.scopes.read' },
  { value: 'trade', key: 'account.apiKeys.scopes.trade' },
  { value: 'withdraw', key: 'account.apiKeys.scopes.withdraw' },
] as const satisfies { value: ApiKeyScope; key: string }[]

function parseIps(text: string): string[] {
  return text
    .split('\n')
    .map((line) => line.trim())
    .filter((line) => line.length > 0)
}

function isValidIpOrCidr(value: string): boolean {
  const ipv4 = /^((25[0-5]|2[0-4]\d|1?\d?\d)\.){3}(25[0-5]|2[0-4]\d|1?\d?\d)(\/([0-9]|[12]\d|3[0-2]))?$/
  if (ipv4.test(value)) return true
  const cidrIdx = value.indexOf('/')
  const ip = cidrIdx >= 0 ? value.slice(0, cidrIdx) : value
  const prefix = cidrIdx >= 0 ? value.slice(cidrIdx + 1) : null
  if (prefix !== null && !/^\d{1,3}$/.test(prefix)) return false
  if (prefix !== null) {
    const p = Number(prefix)
    if (p < 0 || p > 128) return false
  }
  if (!ip.includes(':')) return false
  const parts = ip.split('::')
  if (parts.length > 2) return false
  const side = parts.map((part) => (part ? part.split(':') : []))
  const count = side.reduce((n, s) => n + s.length, 0)
  if (parts.length === 1 && count !== 8) return false
  if (parts.length === 2 && count > 7) return false
  return side.flat().every((seg) => /^[0-9a-fA-F]{1,4}$/.test(seg))
}

function validateIps(text: string, t: TFunction): string | undefined {
  const ips = parseIps(text)
  if (ips.some((ip) => !isValidIpOrCidr(ip))) return t('account.apiKeys.create.ipInvalid')
  return undefined
}

function mapApiKeyError(error: unknown, t: TFunction): string {
  if (isProblemCode(error, 'Identity.WithdrawScopeRequiresIpWhitelist'))
    return t('account.apiKeys.errors.withdrawNeedsIp')
  if (isProblemCode(error, 'Identity.InvalidIpWhitelist'))
    return t('account.apiKeys.errors.invalidIpWhitelist')
  if (isProblemCode(error, 'Identity.ApiKeyLimitReached'))
    return t('account.apiKeys.errors.limitReached')
  if (isProblemCode(error, 'Identity.TwoFactorRequired'))
    return t('account.apiKeys.errors.twoFactorRequired')
  if (error instanceof ApiError) return error.message
  return t('account.apiKeys.errors.generic')
}

const makeCreateSchema = (t: TFunction) =>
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
      twoFactorCode: z.string().trim().min(6, t('account.apiKeys.create.twoFactorCodeHint')),
    })
    .superRefine((values, ctx) => {
      const ipError = validateIps(values.ipWhitelist, t)
      if (ipError) ctx.addIssue({ code: 'custom', path: ['ipWhitelist'], message: ipError })
      if (values.scopes.includes('withdraw') && parseIps(values.ipWhitelist).length === 0) {
        ctx.addIssue({
          code: 'custom',
          path: ['ipWhitelist'],
          message: t('account.apiKeys.create.withdrawNeedsIp'),
        })
      }
    })

const makeEditSchema = (t: TFunction) =>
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
      twoFactorCode: z.string().trim().min(6, t('account.apiKeys.create.twoFactorCodeHint')),
    })
    .superRefine((values, ctx) => {
      const ipError = validateIps(values.ipWhitelist, t)
      if (ipError) ctx.addIssue({ code: 'custom', path: ['ipWhitelist'], message: ipError })
      if (values.scopes.includes('withdraw') && parseIps(values.ipWhitelist).length === 0) {
        ctx.addIssue({
          code: 'custom',
          path: ['ipWhitelist'],
          message: t('account.apiKeys.create.withdrawNeedsIp'),
        })
      }
    })

type CreateValues = z.infer<ReturnType<typeof makeCreateSchema>>
type EditValues = z.infer<ReturnType<typeof makeEditSchema>>

function scopeSet(scopes: ApiKeyScope[]): ApiKeyScope[] {
  return ['read', ...scopes.filter((s): s is ApiKeyScope => s !== 'read' && ['trade', 'withdraw'].includes(s))]
}

export function ApiKeysCard() {
  const { t } = useTranslation()
  const { date, dateTime } = useFormat()
  const keys = useApiKeys()
  const create = useCreateApiKey()
  const update = useUpdateApiKey()
  const revoke = useRevokeApiKey()
  const twoFactor = useTwoFactorStatus()
  const twoFactorEnabled = twoFactor.data?.enabled === true

  const [createOpen, setCreateOpen] = useState(false)
  const [editKey, setEditKey] = useState<ApiKey | null>(null)
  const [created, setCreated] = useState<ApiKeyCreated | null>(null)
  const [secretAcknowledged, setSecretAcknowledged] = useState(false)
  const [secretRevealed, setSecretRevealed] = useState(false)
  const [copiedApiKeyId, setCopiedApiKeyId] = useState<string | null>(null)
  const [nowMs] = useState(() => Date.now())

  const createSchema = useMemo(() => makeCreateSchema(t), [t])
  const editSchema = useMemo(() => makeEditSchema(t), [t])

  const createForm = useForm<CreateValues>({
    resolver: zodResolver(createSchema),
    defaultValues: { label: '', scopes: ['read'], ipWhitelist: '', twoFactorCode: '' },
  })
  const editForm = useForm<EditValues>({
    resolver: zodResolver(editSchema),
    defaultValues: { label: '', scopes: ['read'], ipWhitelist: '', twoFactorCode: '' },
  })

  const selectedCreateScopes = useWatch({ control: createForm.control, name: 'scopes' }) ?? ['read']
  const createWhitelist = useWatch({ control: createForm.control, name: 'ipWhitelist' }) ?? ''
  const selectedEditScopes = useWatch({ control: editForm.control, name: 'scopes' }) ?? ['read']
  const editWhitelist = useWatch({ control: editForm.control, name: 'ipWhitelist' }) ?? ''

  const openEdit = (key: ApiKey) => {
    setEditKey(key)
    editForm.reset({
      label: key.label,
      scopes: scopeSet(key.scopes as ApiKeyScope[]),
      ipWhitelist: key.ipWhitelist.join('\n'),
      twoFactorCode: '',
    })
  }

  const onCreate = createForm.handleSubmit(async (values) => {
    const ips = parseIps(values.ipWhitelist)
    try {
      const result = await create.mutateAsync({
        label: values.label.trim(),
        scopes: scopeSet(values.scopes),
        ipWhitelist: ips,
        twoFactorCode: values.twoFactorCode.trim(),
      })
      createForm.reset({ label: '', scopes: ['read'], ipWhitelist: '', twoFactorCode: '' })
      setCreateOpen(false)
      setSecretAcknowledged(false)
      setSecretRevealed(false)
      setCreated(result)
    } catch (error) {
      applyServerErrors(error, createForm.setError, ['label', 'scopes', 'ipWhitelist', 'twoFactorCode'], mapApiKeyError(error, t))
    }
  })

  const onEdit = editForm.handleSubmit(async (values) => {
    if (!editKey) return
    const ips = parseIps(values.ipWhitelist)
    try {
      await update.mutateAsync({
        id: editKey.id,
        body: {
          label: values.label.trim(),
          scopes: scopeSet(values.scopes),
          ipWhitelist: ips,
          twoFactorCode: values.twoFactorCode.trim(),
        },
      })
      toast.success(t('account.apiKeys.editDialog.savedToast'))
      setEditKey(null)
    } catch (error) {
      applyServerErrors(error, editForm.setError, ['label', 'scopes', 'ipWhitelist', 'twoFactorCode'], mapApiKeyError(error, t))
    }
  })

  const copyApiKey = async (id: string, value: string) => {
    await navigator.clipboard.writeText(value)
    setCopiedApiKeyId(id)
    setTimeout(() => setCopiedApiKeyId((current) => (current === id ? null : current)), 1500)
  }

  const renderScopes = (
    selected: ApiKeyScope[],
    setScopes: (next: ApiKeyScope[]) => void,
    whitelist: string,
  ) => {
    const hasWhitelist = parseIps(whitelist).length > 0
    return (
      <fieldset className="grid gap-2">
        <legend className="text-sm font-medium">{t('account.apiKeys.create.scopesLabel')}</legend>
        <p className="text-xs text-muted-foreground">{t('account.apiKeys.create.readAlwaysOn')}</p>
        {SCOPES.map(({ value, key }) => {
          const checked = selected.includes(value)
          const withdrawLocked = value === 'withdraw' && !hasWhitelist && !checked
          return (
            <label key={value} className="flex items-start gap-2.5 text-sm">
              <Checkbox
                checked={checked}
                disabled={value === 'read' || withdrawLocked}
                onCheckedChange={(nextChecked) => {
                  if (value === 'read') return
                  if (nextChecked) {
                    if (value === 'withdraw' && !hasWhitelist) return
                    setScopes(scopeSet([...selected, value]))
                  } else {
                    setScopes(scopeSet(selected.filter((s) => s !== value)))
                  }
                }}
                className="mt-0.5"
              />
              <span>
                {t(key)}
                {value === 'withdraw' && (
                  <span className="block text-xs text-muted-foreground">
                    {withdrawLocked
                      ? t('account.apiKeys.create.withdrawLocked')
                      : t('account.apiKeys.create.withdrawRisk')}
                  </span>
                )}
              </span>
            </label>
          )
        })}
      </fieldset>
    )
  }

  if (twoFactor.isError) {
    return (
      <Alert variant="destructive">
        <AlertTitle>{t('auth.errors.generic')}</AlertTitle>
        <AlertDescription>{errorText(twoFactor.error, t)}</AlertDescription>
      </Alert>
    )
  }

  if (!twoFactor.data) {
    return <Skeleton className="h-40 w-full" />
  }

  if (!twoFactorEnabled) {
    return (
      <Card>
        <CardHeader>
          <CardTitle className="flex items-center gap-2">
            <ShieldAlert aria-hidden className="size-5 text-warning" />
            {t('account.apiKeys.twoFactorRequiredTitle')}
          </CardTitle>
          <CardDescription>{t('account.apiKeys.twoFactorRequiredBody')}</CardDescription>
        </CardHeader>
        <CardContent>
          <Link to="/account/security" className={buttonVariants()}>{t('account.apiKeys.enableTwoFactor')}</Link>
        </CardContent>
      </Card>
    )
  }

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
              {t('account.common.loadError', { message: errorText(keys.error, t) })}
            </p>
          ) : !keys.data ? (
            <div className="flex flex-col gap-2">
              {[0, 1].map((i) => (
                <Skeleton key={i} className="h-11 w-full" />
              ))}
            </div>
          ) : keys.data.length === 0 ? (
            <div className="flex flex-col items-center gap-3 py-10 text-center">
              <span aria-hidden className="flex size-11 items-center justify-center rounded-full bg-muted">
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
                  <TableHead>{t('account.apiKeys.columns.ipWhitelist')}</TableHead>
                  <TableHead>{t('account.apiKeys.columns.created')}</TableHead>
                  <TableHead>{t('account.apiKeys.columns.lastUsed')}</TableHead>
                  <TableHead>{t('account.apiKeys.columns.expires')}</TableHead>
                  <TableHead className="text-right">{t('account.common.actions')}</TableHead>
                </TableRow>
              </TableHeader>
              <TableBody>
                {keys.data.map((key) => {
                  const expiresAt = key.expiresAt ? new Date(key.expiresAt) : null
                  const daysLeft = expiresAt ? Math.ceil((expiresAt.getTime() - nowMs) / 86400000) : null
                  const expired = daysLeft !== null && daysLeft <= 0
                  const expiresSoon = daysLeft !== null && daysLeft > 0 && daysLeft < 7
                  return (
                    <TableRow key={key.id}>
                      <TableCell>
                        <div className="flex flex-col gap-1">
                          <span className="font-medium">{key.label}</span>
                          <div className="flex items-center gap-1">
                            <code className="font-mono text-xs text-muted-foreground">{key.apiKey}</code>
                            <Button
                              type="button"
                              variant="ghost"
                              size="icon"
                              className="size-6"
                              aria-label={t('account.apiKeys.copyApiKey')}
                              onClick={() => void copyApiKey(key.id, key.apiKey)}
                            >
                              <Copy aria-hidden className="size-3.5" />
                            </Button>
                            {copiedApiKeyId === key.id && (
                              <span className="text-xs text-muted-foreground">{t('account.apiKeys.copied')}</span>
                            )}
                          </div>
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
                      <TableCell className="max-w-48 text-xs text-muted-foreground">
                        {key.ipWhitelist.length > 0 ? key.ipWhitelist.join(', ') : '—'}
                      </TableCell>
                      <TableCell className="text-muted-foreground tabular-nums">{date(key.createdAt)}</TableCell>
                      <TableCell className="text-muted-foreground tabular-nums">
                        {key.lastUsedAt ? dateTime(key.lastUsedAt) : t('account.apiKeys.neverUsed')}
                      </TableCell>
                      <TableCell>
                        {expiresAt ? (
                          <div className="flex flex-col gap-1">
                            <span className="text-muted-foreground tabular-nums">{date(expiresAt.toISOString())}</span>
                            {expired ? <Badge variant="down">{t('account.apiKeys.expired')}</Badge> : null}
                            {expiresSoon ? (
                              <Badge variant="warning">{t('account.apiKeys.expiresSoon', { days: daysLeft })}</Badge>
                            ) : null}
                          </div>
                        ) : (
                          <span className="text-muted-foreground">{t('account.apiKeys.neverExpires')}</span>
                        )}
                      </TableCell>
                      <TableCell className="text-right">
                        <div className="flex justify-end gap-1">
                          <Button variant="ghost" size="sm" onClick={() => openEdit(key)}>
                            <Pencil aria-hidden className="size-4" />
                            {t('account.apiKeys.edit')}
                          </Button>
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
                                <AlertDialogTitle>{t('account.apiKeys.revokeTitle', { label: key.label })}</AlertDialogTitle>
                                <AlertDialogDescription>{t('account.apiKeys.revokeDescription')}</AlertDialogDescription>
                              </AlertDialogHeader>
                              <AlertDialogFooter>
                                <AlertDialogCancel>{t('account.common.cancel')}</AlertDialogCancel>
                                <AlertDialogAction
                                  className="bg-destructive text-white hover:bg-destructive/90"
                                  onClick={() =>
                                    revoke.mutate(key.id, {
                                      onSuccess: () => toast.success(t('account.apiKeys.revokedToast')),
                                      onError: (error) => toast.error(mapApiKeyError(error, t)),
                                    })
                                  }
                                >
                                  {t('account.apiKeys.revoke')}
                                </AlertDialogAction>
                              </AlertDialogFooter>
                            </AlertDialogContent>
                          </AlertDialog>
                        </div>
                      </TableCell>
                    </TableRow>
                  )
                })}
              </TableBody>
            </Table>
          )}
        </CardContent>
      </Card>

      <ApiKeySigningGuide />

      <Dialog open={createOpen} onOpenChange={setCreateOpen}>
        <DialogContent>
          <DialogHeader>
            <DialogTitle>{t('account.apiKeys.create.title')}</DialogTitle>
            <DialogDescription>{t('account.apiKeys.create.description')}</DialogDescription>
          </DialogHeader>
          <form onSubmit={onCreate} className="grid gap-4" noValidate>
            <div className="grid gap-2">
              <Label htmlFor="api-key-label">{t('account.apiKeys.create.labelLabel')}</Label>
              <Input id="api-key-label" autoComplete="off" aria-invalid={!!createForm.formState.errors.label} {...createForm.register('label')} />
              {createForm.formState.errors.label && <p role="alert" className="text-sm text-destructive">{createForm.formState.errors.label.message}</p>}
            </div>
            {renderScopes(selectedCreateScopes, (next) => createForm.setValue('scopes', next, { shouldValidate: true }), createWhitelist)}
            {createForm.formState.errors.scopes && <p role="alert" className="text-sm text-destructive">{createForm.formState.errors.scopes.message}</p>}
            <div className="grid gap-2">
              <Label htmlFor="api-key-ips">{t('account.apiKeys.create.ipLabel')}</Label>
              <textarea
                id="api-key-ips"
                rows={3}
                spellCheck={false}
                className="flex w-full rounded-md border border-input bg-transparent px-3 py-2 font-mono text-sm shadow-xs transition-[color,box-shadow] outline-none placeholder:text-muted-foreground focus-visible:border-ring focus-visible:ring-[3px] focus-visible:ring-ring/50 disabled:cursor-not-allowed disabled:opacity-50 aria-invalid:border-destructive aria-invalid:ring-destructive/20"
                placeholder="203.0.113.5\n2001:db8::/32"
                aria-invalid={!!createForm.formState.errors.ipWhitelist}
                {...createForm.register('ipWhitelist', {
                  onChange: () => {
                    const ips = parseIps(createForm.getValues('ipWhitelist'))
                    if (ips.length === 0) createForm.setValue('scopes', scopeSet(selectedCreateScopes.filter((s) => s !== 'withdraw')), { shouldValidate: true })
                  },
                })}
              />
              {createForm.formState.errors.ipWhitelist ? (
                <p role="alert" className="text-sm text-destructive">{createForm.formState.errors.ipWhitelist.message}</p>
              ) : (
                <p className="text-xs text-muted-foreground">{t('account.apiKeys.create.ipHint')}</p>
              )}
            </div>
            <div className="grid gap-2">
              <Label htmlFor="api-key-2fa">{t('account.apiKeys.create.twoFactorCode')}</Label>
              <Input id="api-key-2fa" inputMode="numeric" autoComplete="one-time-code" aria-invalid={!!createForm.formState.errors.twoFactorCode} {...createForm.register('twoFactorCode')} />
              {createForm.formState.errors.twoFactorCode ? (
                <p role="alert" className="text-sm text-destructive">{createForm.formState.errors.twoFactorCode.message}</p>
              ) : (
                <p className="text-xs text-muted-foreground">{t('account.apiKeys.create.twoFactorCodeHint')}</p>
              )}
            </div>
            {createForm.formState.errors.root?.server && <p role="alert" className="text-sm text-destructive">{createForm.formState.errors.root.server.message}</p>}
            <DialogFooter>
              <Button type="button" variant="outline" onClick={() => setCreateOpen(false)}>{t('account.common.cancel')}</Button>
              <Button type="submit" disabled={create.isPending}>{create.isPending ? t('account.common.creating') : t('account.apiKeys.create.submit')}</Button>
            </DialogFooter>
          </form>
        </DialogContent>
      </Dialog>

      <Dialog open={editKey !== null} onOpenChange={(open) => !open && setEditKey(null)}>
        <DialogContent>
          <DialogHeader>
            <DialogTitle>{t('account.apiKeys.editDialog.title')}</DialogTitle>
            <DialogDescription>{t('account.apiKeys.editDialog.description')}</DialogDescription>
          </DialogHeader>
          <form onSubmit={onEdit} className="grid gap-4" noValidate>
            <div className="grid gap-2">
              <Label htmlFor="edit-api-key-label">{t('account.apiKeys.create.labelLabel')}</Label>
              <Input id="edit-api-key-label" autoComplete="off" aria-invalid={!!editForm.formState.errors.label} {...editForm.register('label')} />
              {editForm.formState.errors.label && <p role="alert" className="text-sm text-destructive">{editForm.formState.errors.label.message}</p>}
            </div>
            {renderScopes(selectedEditScopes, (next) => editForm.setValue('scopes', next, { shouldValidate: true }), editWhitelist)}
            {editForm.formState.errors.scopes && <p role="alert" className="text-sm text-destructive">{editForm.formState.errors.scopes.message}</p>}
            <div className="grid gap-2">
              <Label htmlFor="edit-api-key-ips">{t('account.apiKeys.create.ipLabel')}</Label>
              <textarea
                id="edit-api-key-ips"
                rows={3}
                spellCheck={false}
                className="flex w-full rounded-md border border-input bg-transparent px-3 py-2 font-mono text-sm shadow-xs transition-[color,box-shadow] outline-none placeholder:text-muted-foreground focus-visible:border-ring focus-visible:ring-[3px] focus-visible:ring-ring/50 disabled:cursor-not-allowed disabled:opacity-50 aria-invalid:border-destructive aria-invalid:ring-destructive/20"
                aria-invalid={!!editForm.formState.errors.ipWhitelist}
                {...editForm.register('ipWhitelist', {
                  onChange: () => {
                    const ips = parseIps(editForm.getValues('ipWhitelist'))
                    if (ips.length === 0) editForm.setValue('scopes', scopeSet(selectedEditScopes.filter((s) => s !== 'withdraw')), { shouldValidate: true })
                  },
                })}
              />
              {editForm.formState.errors.ipWhitelist ? (
                <p role="alert" className="text-sm text-destructive">{editForm.formState.errors.ipWhitelist.message}</p>
              ) : (
                <p className="text-xs text-muted-foreground">{t('account.apiKeys.create.ipHint')}</p>
              )}
            </div>
            <div className="grid gap-2">
              <Label htmlFor="edit-api-key-2fa">{t('account.apiKeys.create.twoFactorCode')}</Label>
              <Input id="edit-api-key-2fa" inputMode="numeric" autoComplete="one-time-code" aria-invalid={!!editForm.formState.errors.twoFactorCode} {...editForm.register('twoFactorCode')} />
              {editForm.formState.errors.twoFactorCode ? (
                <p role="alert" className="text-sm text-destructive">{editForm.formState.errors.twoFactorCode.message}</p>
              ) : (
                <p className="text-xs text-muted-foreground">{t('account.apiKeys.create.twoFactorCodeHint')}</p>
              )}
            </div>
            {editForm.formState.errors.root?.server && <p role="alert" className="text-sm text-destructive">{editForm.formState.errors.root.server.message}</p>}
            <DialogFooter>
              <Button type="button" variant="outline" onClick={() => setEditKey(null)}>{t('account.common.cancel')}</Button>
              <Button type="submit" disabled={update.isPending}>{update.isPending ? t('account.common.working') : t('account.apiKeys.editDialog.submit')}</Button>
            </DialogFooter>
          </form>
        </DialogContent>
      </Dialog>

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
                <AlertDescription><p>{t('account.apiKeys.secret.warningBody')}</p></AlertDescription>
              </Alert>
              <div className="grid gap-2">
                <span className="text-sm font-medium">{t('account.apiKeys.secret.keyId')}</span>
                <div className="flex items-center justify-between gap-2 rounded-lg border px-3 py-2">
                  <code className="overflow-x-auto font-mono text-sm">{created.apiKey}</code>
                  <CopyButton size="sm" variant="ghost" value={created.apiKey} label={t('account.apiKeys.secret.keyId')}>{t('account.common.copy')}</CopyButton>
                </div>
              </div>
              <div className="grid gap-2">
                <span className="text-sm font-medium">{t('account.apiKeys.secret.secret')}</span>
                <div className="flex items-center justify-between gap-2 rounded-lg border px-3 py-2">
                  {secretRevealed ? (
                    <code className="overflow-x-auto font-mono text-sm break-all">{created.secret}</code>
                  ) : (
                    <code aria-label={t('account.apiKeys.secret.hiddenAria')} className="select-none font-mono text-sm tracking-widest">••••••••••••••••</code>
                  )}
                  <div className="flex shrink-0 items-center gap-1">
                    <Button type="button" variant="ghost" size="sm" aria-label={secretRevealed ? t('account.apiKeys.secret.hide') : t('account.apiKeys.secret.reveal')} aria-pressed={secretRevealed} onClick={() => setSecretRevealed((v) => !v)}>
                      {secretRevealed ? <EyeOff aria-hidden className="size-4" /> : <Eye aria-hidden className="size-4" />}
                    </Button>
                    <CopyButton size="sm" variant="ghost" value={created.secret} label={t('account.apiKeys.secret.secret')}>{t('account.common.copy')}</CopyButton>
                  </div>
                </div>
              </div>
              <label className="flex items-start gap-2.5 text-sm">
                <Checkbox checked={secretAcknowledged} onCheckedChange={(v) => setSecretAcknowledged(v === true)} className="mt-0.5" />
                {t('account.apiKeys.secret.acknowledge')}
              </label>
              <DialogFooter>
                <Button disabled={!secretAcknowledged} onClick={() => setCreated(null)}>{t('account.apiKeys.secret.done')}</Button>
              </DialogFooter>
            </div>
          )}
        </DialogContent>
      </Dialog>
    </div>
  )
}
