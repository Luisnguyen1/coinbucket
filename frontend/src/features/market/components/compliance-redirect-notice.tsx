import { Link } from '@tanstack/react-router'
import {
  ArrowRight,
  BarChart3,
  GitCompareArrows,
  ShieldCheck,
  SlidersHorizontal,
  Sparkles,
} from 'lucide-react'
import { useTranslation } from 'react-i18next'

import { Badge } from '@/components/ui/badge'
import { buttonVariants } from '@/components/ui/button'
import { Card, CardContent, CardDescription, CardHeader, CardTitle } from '@/components/ui/card'
import { cn } from '@/lib/utils'

/**
 * Non-custodial Vietnam legal compliance notice rendered on disabled legacy
 * exchange, wallet, conversion, and KYC routes so bookmarks resolve cleanly.
 */
export function ComplianceRedirectNotice() {
  const { t } = useTranslation()

  return (
    <div className="enter-up mx-auto w-full max-w-2xl py-4 sm:py-8">
      <Card>
        <CardHeader className="gap-4">
          <div className="flex flex-wrap items-center gap-3">
            <span
              aria-hidden
              className="flex size-10 shrink-0 items-center justify-center rounded-lg border border-primary/25 bg-primary/10 text-primary"
            >
              <ShieldCheck className="size-5" />
            </span>
            <Badge
              variant="outline"
              className="border-primary/30 bg-primary/10 text-link"
            >
              {t('compliance.badge')}
            </Badge>
          </div>
          <div className="flex flex-col gap-1.5">
            <CardTitle className="text-xl font-semibold tracking-tight sm:text-2xl">
              {t('compliance.title')}
            </CardTitle>
            <CardDescription className="text-sm leading-relaxed">
              {t('compliance.description')}
            </CardDescription>
          </div>
        </CardHeader>

        <CardContent className="border-t pt-5">
          <div className="flex flex-wrap items-center gap-2.5">
            <Link
              to="/"
              className={cn(buttonVariants({ variant: 'default', size: 'lg' }))}
            >
              <BarChart3 aria-hidden className="size-4" />
              {t('compliance.goMarkets')}
              <ArrowRight aria-hidden className="size-4" />
            </Link>
            <Link
              to="/compare"
              className={buttonVariants({ variant: 'outline', size: 'lg' })}
            >
              <GitCompareArrows aria-hidden className="size-4" />
              {t('compliance.goCompare')}
            </Link>
            <Link
              to={'/screener' as '/'}
              className={buttonVariants({ variant: 'outline', size: 'lg' })}
            >
              <SlidersHorizontal aria-hidden className="size-4" />
              {t('compliance.goScreener')}
            </Link>
            <Link
              to="/analyst"
              className={buttonVariants({ variant: 'outline', size: 'lg' })}
            >
              <Sparkles aria-hidden className="size-4 text-link" />
              {t('compliance.goAnalyst')}
            </Link>
          </div>
        </CardContent>
      </Card>
    </div>
  )
}
