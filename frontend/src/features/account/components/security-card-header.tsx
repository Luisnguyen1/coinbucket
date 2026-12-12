import type { LucideIcon } from 'lucide-react'

import { CardDescription, CardHeader, CardTitle } from '@/components/ui/card'
import { cn } from '@/lib/utils'

type HeaderTone = 'ok' | 'attention' | 'neutral'

const TONE_CLASS: Record<HeaderTone, string> = {
  ok: 'bg-up/10 text-up',
  attention: 'bg-primary/10 text-primary',
  neutral: 'bg-muted text-muted-foreground',
}

/**
 * Shared header for the security cards: a status glyph in a quiet well leads
 * the card, the primary action sits on the right. Green/amber carry real state
 * (2FA on/off, review pending); neutral is "informational".
 */
export function SecurityCardHeader({
  icon: Icon,
  tone = 'neutral',
  title,
  description,
  children,
}: {
  icon: LucideIcon
  tone?: HeaderTone
  title: string
  /** Optional; the security cards carry their own body copy, so only pass when it adds facts. */
  description?: string
  /** Header-level action(s), right-aligned. */
  children?: React.ReactNode
}) {
  return (
    <CardHeader className="flex-row flex-wrap items-start justify-between gap-3">
      <div className="flex min-w-0 items-start gap-3">
        <span aria-hidden className={cn('mt-0.5 flex size-9 shrink-0 items-center justify-center rounded-lg', TONE_CLASS[tone])}>
          <Icon className="size-4.5" />
        </span>
        <div className="flex min-w-0 flex-col gap-1">
          <CardTitle>{title}</CardTitle>
          {description ? <CardDescription>{description}</CardDescription> : null}
        </div>
      </div>
      {children}
    </CardHeader>
  )
}
