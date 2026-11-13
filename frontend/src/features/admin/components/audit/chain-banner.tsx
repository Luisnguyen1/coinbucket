import { ShieldAlert, ShieldCheck } from 'lucide-react'
import { useTranslation } from 'react-i18next'

import type { AuditChainVerification } from '@/features/admin/api/admin-api'
import { useAdminFormat } from '@/features/admin/lib/format'
import { useFormat } from '@/lib/format'
import { cn } from '@/lib/utils'

/** Integrity banner for the hash-chained audit log: quiet when valid, loud when broken. */
export function ChainBanner({
  verification,
  isLoading,
}: {
  verification: AuditChainVerification | undefined
  isLoading: boolean
}) {
  const { t } = useTranslation()
  const { number } = useFormat()
  const { hashPrefix, shortId } = useAdminFormat()

  if (isLoading || !verification) {
    return (
      <div
        aria-hidden
        className="skeleton-shimmer h-9 w-full max-w-md rounded-lg bg-muted"
      />
    )
  }

  if (!verification.isValid) {
    return (
      <div
        role="alert"
        className="flex flex-wrap items-center gap-x-3 gap-y-1 rounded-lg bg-down/10 px-3 py-2 text-sm text-down"
      >
        <ShieldAlert aria-hidden className="size-4 shrink-0" />
        <span className="font-semibold">{t('admin.audit.chainInvalid')}</span>
        {verification.firstBrokenEntryId ? (
          <span className="font-mono text-xs">
            {t('admin.audit.chainBrokenAt', { id: shortId(verification.firstBrokenEntryId) })}
          </span>
        ) : null}
      </div>
    )
  }

  return (
    <div
      className={cn(
        'flex flex-wrap items-center gap-x-3 gap-y-1 rounded-lg bg-up/10 px-3 py-2 text-sm text-up',
      )}
    >
      <ShieldCheck aria-hidden className="size-4 shrink-0" />
      <span className="font-semibold">{t('admin.audit.chainValid')}</span>
      <span className="text-[13px] tabular-nums text-muted-foreground">
        {t('admin.audit.chainEntries', { count: number(verification.entryCount) })}
      </span>
      <span className="flex items-center gap-1.5 text-xs text-muted-foreground">
        <span className="opacity-80">{t('admin.audit.chainHeadHash')}</span>
        <span className="font-mono" title={verification.headHash ?? undefined}>
          {hashPrefix(verification.headHash)}
        </span>
      </span>
    </div>
  )
}
