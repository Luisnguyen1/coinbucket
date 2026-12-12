import { useQuery } from '@tanstack/react-query'
import { useTranslation } from 'react-i18next'

import { Badge } from '@/components/ui/badge'
import { Skeleton } from '@/components/ui/skeleton'
import { adminQueries } from '@/features/admin/api/admin-api'
import { useFormat } from '@/lib/format'

export function UserKycCard({ userId }: { userId: string }) {
  const { t } = useTranslation()
  const { dateTime } = useFormat()
  const kyc = useQuery(adminQueries.userKyc(userId))

  if (kyc.isLoading) return <Skeleton className="h-20 w-full" />
  if (kyc.isError || !kyc.data) return <p className="text-sm text-muted-foreground">{t('admin.kyc.userCard.unavailable')}</p>

  const d = kyc.data
  return (
    <div className="space-y-3 text-sm">
      <div className="flex items-center justify-between gap-4">
        <span className="text-muted-foreground">{t('admin.kyc.userCard.tier')}</span>
        <span>{d.tier}</span>
      </div>
      <div className="flex items-center justify-between gap-4">
        <span className="text-muted-foreground">{t('admin.kyc.userCard.emailVerified')}</span>
        <Badge variant={d.emailVerified ? 'up' : 'outline'}>{d.emailVerified ? t('admin.users.detail.yes') : t('admin.users.detail.no')}</Badge>
      </div>
      <div className="flex items-center justify-between gap-4">
        <span className="text-muted-foreground">{t('admin.kyc.userCard.tierExpiresAt')}</span>
        <span>{d.tierExpiresAt ? dateTime(d.tierExpiresAt) : '—'}</span>
      </div>
      <div className="space-y-2">
        <p className="text-muted-foreground">{t('admin.kyc.userCard.verifications')}</p>
        {d.verifications.length === 0 ? <p className="text-muted-foreground">Chưa có</p> : (
          <ul className="space-y-1">
            {d.verifications.slice(0, 5).map((v) => (
              <li key={v.id} className="flex items-center justify-between gap-2 rounded border px-2 py-1">
                <span>{v.targetTier}</span>
                <Badge variant="secondary">{v.status}</Badge>
                <span className="text-muted-foreground">{v.submittedAt ? dateTime(v.submittedAt) : '—'}</span>
              </li>
            ))}
          </ul>
        )}
      </div>
    </div>
  )
}
