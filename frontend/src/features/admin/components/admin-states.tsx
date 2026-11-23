import type { ReactNode } from 'react'
import { Link } from '@tanstack/react-router'
import { RotateCw, ShieldAlert, UserRound } from 'lucide-react'
import { useTranslation } from 'react-i18next'

import { buttonVariants } from '@/components/ui/button'
import { Card } from '@/components/ui/card'
import { Table } from '@/components/ui/table'
import { isForbidden } from '@/features/admin/api/admin-api'
import { cn } from '@/lib/utils'

/** Page header: title over subtitle, actions pinned right — space above the heading wins. */
export function AdminPageHeader({
  title,
  subtitle,
  actions,
}: {
  title: string
  subtitle?: string
  actions?: ReactNode
}) {
  return (
    <div className="flex flex-wrap items-end justify-between gap-3">
      <div className="flex flex-col gap-1">
        <h1 className="text-2xl font-semibold tracking-tight">{title}</h1>
        {subtitle ? <p className="text-sm text-muted-foreground">{subtitle}</p> : null}
      </div>
      {actions ? <div className="flex items-center gap-2">{actions}</div> : null}
    </div>
  )
}

/** First letters of the first two words of a display name, falling back to an id/email slice. */
export function nameInitials(name: string | null | undefined, fallback: string): string {
  const words = (name ?? '').trim().split(/\s+/).filter(Boolean)
  if (words.length > 0) {
    return words
      .slice(0, 2)
      .map((word) => word.charAt(0))
      .join('')
      .toUpperCase()
  }
  return fallback.slice(0, 2).toUpperCase()
}

/** Neutral initials disc for real people (users, reviewers). */
export function Monogram({
  initials,
  className,
}: {
  initials: string
  className?: string
}) {
  return (
    <span
      aria-hidden
      className={cn(
        'inline-flex size-8 shrink-0 items-center justify-center rounded-full bg-secondary text-[10px] font-semibold tracking-wide text-secondary-foreground ring-1 ring-foreground/10 ring-inset',
        className,
      )}
    >
      {initials}
    </span>
  )
}

/** Anonymous person glyph for rows that only carry a raw id (KYC applicants). */
export function PersonAvatar({ className }: { className?: string }) {
  return (
    <span
      aria-hidden
      className={cn(
        'inline-flex size-8 shrink-0 items-center justify-center rounded-full bg-secondary text-muted-foreground ring-1 ring-foreground/10 ring-inset',
        className,
      )}
    >
      <UserRound className="size-4" />
    </span>
  )
}

/** Full no-permission state: the portal's answer to any 403. */
export function NoPermission() {
  const { t } = useTranslation()

  return (
    <div className="flex flex-col items-center gap-4 py-16 text-center">
      <span
        aria-hidden
        className="flex size-12 items-center justify-center rounded-full bg-down/10"
      >
        <ShieldAlert className="size-6 text-down" />
      </span>
      <div className="flex max-w-md flex-col gap-1.5">
        <h2 className="text-lg font-semibold">{t('admin.common.noPermissionTitle')}</h2>
        <p className="text-sm leading-relaxed text-muted-foreground">
          {t('admin.common.noPermissionBody')}
        </p>
      </div>
      <Link to="/" className={buttonVariants({ variant: 'outline', size: 'sm' })}>
        {t('admin.nav.backToApp')}
      </Link>
    </div>
  )
}

/** Query error view: a 403 becomes the no-permission page, anything else a named error. */
export function AdminErrorState({ error, onRetry }: { error: unknown; onRetry?: () => void }) {
  const { t } = useTranslation()

  if (isForbidden(error)) return <NoPermission />

  return (
    <div className="flex flex-col items-center gap-4 py-12 text-center">
      <p className="text-sm text-destructive">
        {t('admin.common.loadError', { message: error instanceof Error ? error.message : '' })}
      </p>
      {onRetry ? (
        <button
          type="button"
          className={buttonVariants({ variant: 'outline', size: 'sm' })}
          onClick={onRetry}
        >
          <RotateCw aria-hidden className="size-4" />
          {t('admin.common.retry')}
        </button>
      ) : null}
    </div>
  )
}

/** Designed, copy-driven empty state. */
export function AdminEmptyState({
  icon,
  title,
  body,
  children,
}: {
  icon?: ReactNode
  title: string
  body?: string
  children?: ReactNode
}) {
  return (
    <div className="flex flex-col items-center gap-3 px-6 py-12 text-center">
      {icon ? (
        <span
          aria-hidden
          className="flex size-11 items-center justify-center rounded-full bg-muted"
        >
          {icon}
        </span>
      ) : null}
      <p className="text-sm font-medium">{title}</p>
      {body ? (
        <p className="max-w-md text-sm leading-relaxed text-muted-foreground">{body}</p>
      ) : null}
      {children}
    </div>
  )
}

/**
 * Bordered data panel with the admin density: 13px data text, compact cells, and a
 * sticky header inside a vertically scrolling container.
 */
export function AdminDataTable({
  children,
  className,
  maxHeight = 'max-h-[calc(100svh-22rem)]',
}: {
  children: ReactNode
  className?: string
  maxHeight?: string
}) {
  return (
    <Card className={cn('gap-0 overflow-hidden py-0', className)}>
      {/* The scrollport lives on the shared table-container so sticky headers engage. */}
      <div className={cn('[&>[data-slot=table-container]]:overflow-y-auto', maxHeight)}>
        <Table className="text-[13px] [&_td]:px-3 [&_td]:py-2 [&_th]:h-9 [&_th]:bg-card [&_th]:px-3 [&_thead]:sticky [&_thead]:top-0 [&_thead]:z-10">
          {children}
        </Table>
      </div>
    </Card>
  )
}
