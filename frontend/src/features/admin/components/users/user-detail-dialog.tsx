import { useQuery } from '@tanstack/react-query'
import { useTranslation } from 'react-i18next'

import { Badge } from '@/components/ui/badge'
import { Dialog, DialogContent, DialogDescription, DialogTitle } from '@/components/ui/dialog'
import { Skeleton } from '@/components/ui/skeleton'
import { adminQueries, type AdminUserSummary } from '@/features/admin/api/admin-api'
import { useFormat } from '@/lib/format'
import { cn } from '@/lib/utils'

import { Monogram, nameInitials } from '../admin-states'
import { UserKycCard } from '../kyc/user-kyc-card'

/** Profile + security summary + roles for one account, over GET /api/auth/admin/users/{id}. */
export function UserDetailDialog({
  user,
  open,
  onOpenChange,
}: {
  user: AdminUserSummary
  open: boolean
  onOpenChange: (open: boolean) => void
}) {
  const { t } = useTranslation()
  const { dateTime } = useFormat()
  const detail = useQuery({ ...adminQueries.userDetail(user.id), enabled: open })

  return (
    <Dialog open={open} onOpenChange={onOpenChange}>
      <DialogContent>
        <DialogTitle>{t('admin.users.detail.title')}</DialogTitle>
        <DialogDescription className="sr-only">
          {user.displayName} · {user.email}
        </DialogDescription>

        {/* Identity strip: initials disc, real name, real email. */}
        <div className="flex items-center gap-3 border-b pb-4">
          <Monogram
            initials={nameInitials(user.displayName, user.email)}
            className="size-10 text-xs"
          />
          <div className="flex min-w-0 flex-col">
            <span className="truncate text-sm font-medium">{user.displayName}</span>
            <span className="truncate text-xs text-muted-foreground">{user.email}</span>
          </div>
        </div>

        {detail.isError ? (
          <p role="alert" className="text-sm text-destructive">
            {t('admin.common.loadError', {
              message: detail.error instanceof Error ? detail.error.message : '',
            })}
          </p>
        ) : detail.isLoading || !detail.data ? (
          <div className="flex flex-col gap-2">
            {Array.from({ length: 6 }, (_, row) => (
              <Skeleton key={row} className="h-5 w-full max-w-80" />
            ))}
          </div>
        ) : (
          <div className="flex flex-col gap-5">
            <Section title={t('admin.users.detail.profile')}>
              <Row label={t('admin.users.detail.email')}>{detail.data.email}</Row>
              <Row label={t('admin.users.detail.displayName')}>{detail.data.displayName}</Row>
              <Row label={t('admin.users.detail.createdAt')}>{dateTime(detail.data.createdAt)}</Row>
              <Row label={t('admin.users.detail.language')}>
                {detail.data.language.toUpperCase()}
              </Row>
              <Row label={t('admin.users.detail.currency')}>
                {detail.data.preferredCurrency.toUpperCase()}
              </Row>
              <Row label={t('admin.users.detail.timeZone')}>{detail.data.timeZone}</Row>
            </Section>

            <Section title={t('admin.users.detail.security')}>
              <Row label={t('admin.users.detail.emailConfirmed')}>
                <BooleanBadge
                  value={detail.data.emailConfirmed}
                  trueLabel={t('admin.users.detail.yes')}
                  falseLabel={t('admin.users.detail.no')}
                />
              </Row>
              <Row label={t('admin.users.detail.twoFactor')}>
                <BooleanBadge
                  value={detail.data.twoFactorEnabled}
                  trueLabel={t('admin.users.detail.yes')}
                  falseLabel={t('admin.users.detail.no')}
                />
              </Row>
              <Row label={t('admin.users.detail.lockedOut')}>
                <Badge variant={detail.data.lockedOut ? 'down' : 'outline'}>
                  {detail.data.lockedOut
                    ? t('admin.users.badges.locked')
                    : t('admin.users.detail.no')}
                </Badge>
              </Row>
              {detail.data.lockedOut && detail.data.lockoutEnd ? (
                <Row label={t('admin.users.detail.lockoutEnd')}>
                  {dateTime(detail.data.lockoutEnd)}
                </Row>
              ) : null}
              <Row label={t('admin.users.detail.activeSessions')}>
                <span className="tabular-nums">{detail.data.activeSessionCount}</span>
              </Row>
              <Row label={t('admin.users.detail.lastLogin')}>
                {detail.data.lastLoginAt
                  ? dateTime(detail.data.lastLoginAt)
                  : t('admin.users.detail.never')}
              </Row>
            </Section>

            <Section title={t('admin.users.detail.roles')}>
              {detail.data.roles.length > 0 ? (
                <div className="flex flex-wrap gap-1.5">
                  {detail.data.roles.map((role) => (
                    <Badge key={role} variant="secondary" className="font-mono text-xs">
                      {role}
                    </Badge>
                  ))}
                </div>
              ) : (
                <span className="text-sm text-muted-foreground">
                  {t('admin.users.detail.noRoles')}
                </span>
              )}
            </Section>

            <Section title={t('admin.kyc.userCard.title')}>
              <UserKycCard userId={user.id} />
            </Section>
          </div>
        )}
      </DialogContent>
    </Dialog>
  )
}

function Section({ title, children }: { title: string; children: React.ReactNode }) {
  return (
    <section className="flex flex-col gap-2">
      <h3 className="text-xs font-medium tracking-wide text-muted-foreground uppercase">{title}</h3>
      <div className="flex flex-col gap-1.5">{children}</div>
    </section>
  )
}

function Row({ label, children }: { label: string; children: React.ReactNode }) {
  return (
    <div className="flex items-center justify-between gap-4 text-sm">
      <span className="text-muted-foreground">{label}</span>
      <span className="text-right">{children}</span>
    </div>
  )
}

function BooleanBadge({
  value,
  trueLabel,
  falseLabel,
}: {
  value: boolean
  trueLabel: string
  falseLabel: string
}) {
  return (
    <Badge variant={value ? 'up' : 'outline'} className={cn(!value && 'text-muted-foreground')}>
      {value ? trueLabel : falseLabel}
    </Badge>
  )
}
