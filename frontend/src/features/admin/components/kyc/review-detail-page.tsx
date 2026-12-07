import { useState } from 'react'
import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query'
import { Link } from '@tanstack/react-router'
import { ExternalLink } from 'lucide-react'
import { useTranslation } from 'react-i18next'
import { toast } from 'sonner'

import { Alert, AlertDescription, AlertTitle } from '@/components/ui/alert'
import { Badge } from '@/components/ui/badge'
import { Button } from '@/components/ui/button'
import { Card, CardContent, CardHeader, CardTitle } from '@/components/ui/card'
import { Dialog, DialogContent, DialogDescription, DialogFooter, DialogHeader, DialogTitle } from '@/components/ui/dialog'
import { Input } from '@/components/ui/input'
import { Label } from '@/components/ui/label'
import { Skeleton } from '@/components/ui/skeleton'
// no textarea component; use native textarea
import { adminApi, adminKeys, adminQueries, errorCode } from '@/features/admin/api/admin-api'
import { useFormat } from '@/lib/format'

import { AdminErrorState, AdminPageHeader } from '../admin-states'

export function ReviewDetailPage({ verificationId }: { verificationId: string }) {
  const { t } = useTranslation()
  const { dateTime } = useFormat()
  const queryClient = useQueryClient()
  const detail = useQuery(adminQueries.reviewDetail(verificationId))
  const [note, setNote] = useState('')
  const [decision, setDecision] = useState<'approve' | 'reject' | null>(null)

  const addNote = useMutation({
    mutationFn: () => adminApi.addReviewNote({ verificationId, note: note.trim() }),
    onSuccess: async () => {
      setNote('')
      await queryClient.invalidateQueries({ queryKey: adminKeys.kyc.reviewDetail(verificationId) })
    },
  })

  if (detail.isLoading) return <Skeleton className="h-64 w-full" />
  if (detail.isError || !detail.data) return <AdminErrorState error={detail.error} onRetry={() => void detail.refetch()} />

  const d = detail.data
  return (
    <div className="flex flex-col gap-6">
      <AdminPageHeader
        title={t('admin.kyc.detail.title')}
        subtitle={t('admin.kyc.detail.subtitle', { id: d.verificationId.slice(0, 8) })}
        actions={
          <Link className="text-sm text-primary underline-offset-4 hover:underline" to="/admin/kyc" search={{ status: 'InReview', assignedToMe: false, page: 1 }}>{t('admin.kyc.detail.back')}</Link>
        }
      />

      <div className="grid gap-4 lg:grid-cols-2">
        <Card>
          <CardHeader><CardTitle>{t('admin.kyc.detail.applicant')}</CardTitle></CardHeader>
          <CardContent className="space-y-2 text-sm">
            <Row label={t('admin.kyc.detail.userId')} value={<Link className="font-mono text-primary underline-offset-4 hover:underline" to="/admin/users" search={{ search: d.userId, page: 1 }}>{d.userId}</Link>} />
            <Row label={t('admin.kyc.detail.currentTier')} value={d.applicantTier} />
            <Row label={t('admin.kyc.detail.targetTier')} value={d.targetTier} />
            <Row label={t('admin.kyc.detail.status')} value={<Badge variant="secondary">{d.status}</Badge>} />
            <Row label={t('admin.kyc.detail.submittedAt')} value={d.submittedAt ? dateTime(d.submittedAt) : '—'} />
            <Row label={t('admin.kyc.detail.assigned')} value={d.assignedReviewerId ?? '—'} />
          </CardContent>
        </Card>

        <Card>
          <CardHeader><CardTitle>{t('admin.kyc.detail.provider')}</CardTitle></CardHeader>
          <CardContent className="space-y-2 text-sm">
            <Row label={t('admin.kyc.detail.reviewAnswer')} value={d.providerReview?.reviewAnswer ?? '—'} />
            <Row label={t('admin.kyc.detail.rejectLabels')} value={d.rejectLabels.length ? d.rejectLabels.join(', ') : '—'} />
            <Row label={t('admin.kyc.detail.comment')} value={d.providerComment ?? d.providerReview?.clientComment ?? '—'} />
            {d.providerDashboardUrl ? (
              <a className="inline-flex items-center gap-1 text-primary underline-offset-4 hover:underline" href={d.providerDashboardUrl} target="_blank" rel="noopener noreferrer">
                {t('admin.kyc.detail.openSumsub')} <ExternalLink className="size-3.5" />
              </a>
            ) : null}
          </CardContent>
        </Card>
      </div>

      <Card>
        <CardHeader><CardTitle>{t('admin.kyc.detail.notes')}</CardTitle></CardHeader>
        <CardContent className="space-y-4">
          {d.notes.length === 0 ? <p className="text-sm text-muted-foreground">{t('admin.kyc.detail.noNotes')}</p> : (
            <ul className="space-y-3">
              {d.notes.map((n) => (
                <li key={n.id} className="rounded-md border p-3 text-sm">
                  <div className="flex items-center justify-between gap-2 text-muted-foreground">
                    <span className="font-mono text-xs">{n.authorId}</span>
                    <span>{dateTime(n.createdAt)}</span>
                  </div>
                  <p className="mt-2 whitespace-pre-wrap">{n.note}</p>
                </li>
              ))}
            </ul>
          )}
          <div className="space-y-2">
            <Label htmlFor="review-note">{t('admin.kyc.detail.addNote')}</Label>
            <textarea id="review-note" className="min-h-24 w-full rounded-md border bg-background px-3 py-2 text-sm" value={note} onChange={(e) => setNote(e.target.value)} maxLength={2000} />
            <Button type="button" variant="outline" disabled={!note.trim() || addNote.isPending} onClick={() => addNote.mutate()}>
              {addNote.isPending ? t('admin.common.retry') : t('admin.kyc.detail.saveNote')}
            </Button>
          </div>
        </CardContent>
      </Card>

      <div className="flex gap-2">
        <Button onClick={() => setDecision('approve')}>{t('admin.kyc.decision.approve')}</Button>
        <Button variant="destructive" onClick={() => setDecision('reject')}>{t('admin.kyc.decision.reject')}</Button>
      </div>

      {decision ? (
        <DecisionDialog
          verificationId={verificationId}
          mode={decision}
          open
          onOpenChange={(open) => { if (!open) setDecision(null) }}
          onDone={async () => {
            setDecision(null)
            await queryClient.invalidateQueries({ queryKey: adminKeys.kyc.reviews() })
            await queryClient.invalidateQueries({ queryKey: adminKeys.kyc.reviewDetail(verificationId) })
          }}
        />
      ) : null}
    </div>
  )
}

function Row({ label, value }: { label: string; value: React.ReactNode }) {
  return <div className="flex gap-3"><span className="w-32 shrink-0 text-muted-foreground">{label}</span><span className="min-w-0 break-words">{value}</span></div>
}

function DecisionDialog({
  verificationId,
  mode,
  open,
  onOpenChange,
  onDone,
}: {
  verificationId: string
  mode: 'approve' | 'reject'
  open: boolean
  onOpenChange: (open: boolean) => void
  onDone: () => Promise<void>
}) {
  const { t } = useTranslation()
  const [reason, setReason] = useState('')
  const [note, setNote] = useState('')
  const [allowResubmission, setAllowResubmission] = useState(true)
  const [serverError, setServerError] = useState<string | null>(null)
  const mutation = useMutation({
    mutationFn: () =>
      mode === 'approve'
        ? adminApi.approveReview({ verificationId, reason: reason.trim(), note: note.trim() || undefined })
        : adminApi.rejectReview({ verificationId, reason: reason.trim(), allowResubmission, note: note.trim() || undefined }),
    onSuccess: async () => {
      toast.success(t('admin.kyc.decision.success'))
      await onDone()
    },
    onError: (error) => {
      const code = errorCode(error)
      if (code === 'Kyc.ReviewAlreadyClaimed' || code === 'Kyc.ConcurrentUpdate' || code === 'Kyc.InvalidStatusTransition') {
        setServerError(code)
        return
      }
      setServerError('fallback')
    },
  })

  const reasonError = reason.trim().length > 0 && reason.trim().length < 10 ? t('admin.kyc.decision.reasonMin') : null
  const canSubmit = reason.trim().length >= 10 && !mutation.isPending

  return (
    <Dialog open={open} onOpenChange={onOpenChange}>
      <DialogContent>
        <DialogHeader>
          <DialogTitle>{mode === 'approve' ? t('admin.kyc.decision.approve') : t('admin.kyc.decision.reject')}</DialogTitle>
          <DialogDescription>{t('admin.kyc.decision.reasonHint')}</DialogDescription>
        </DialogHeader>
        <div className="space-y-3">
          <div className="space-y-2">
            <Label htmlFor="decision-reason">{t('admin.kyc.decision.reason')}</Label>
            <textarea id="decision-reason" className="min-h-24 w-full rounded-md border bg-background px-3 py-2 text-sm" value={reason} onChange={(e) => setReason(e.target.value)} />
            {reasonError ? <p className="text-sm text-destructive">{reasonError}</p> : null}
          </div>
          <div className="space-y-2">
            <Label htmlFor="decision-note">{t('admin.kyc.detail.addNote')}</Label>
            <Input id="decision-note" value={note} onChange={(e) => setNote(e.target.value)} />
          </div>
          {mode === 'reject' ? (
            <label className="flex items-center gap-2 text-sm">
              <input type="checkbox" checked={allowResubmission} onChange={(e) => setAllowResubmission(e.target.checked)} />
              {t('admin.kyc.decision.allowResubmission')}
            </label>
          ) : null}
          {serverError ? (
            <Alert variant="destructive"><AlertTitle>{t('admin.kyc.decision.failed')}</AlertTitle><AlertDescription>{serverError}</AlertDescription></Alert>
          ) : null}
        </div>
        <DialogFooter>
          <Button variant="outline" onClick={() => onOpenChange(false)}>{t('admin.kyc.decision.confirm').replace('Confirm','Cancel').replace('Xác nhận','Hủy')}</Button>
          <Button disabled={!canSubmit} variant={mode === 'reject' ? 'destructive' : 'default'} onClick={() => mutation.mutate()}>
            {mutation.isPending ? t('admin.kyc.decision.submitting') : t('admin.kyc.decision.confirm')}
          </Button>
        </DialogFooter>
      </DialogContent>
    </Dialog>
  )
}
