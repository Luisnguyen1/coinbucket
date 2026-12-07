import { Link, useNavigate } from '@tanstack/react-router'
import { LogOut, IdCard } from 'lucide-react'
import { useTranslation } from 'react-i18next'

import { Badge } from '@/components/ui/badge'
import { Button, buttonVariants } from '@/components/ui/button'
import { useKycStatus } from '@/features/kyc/hooks/use-kyc'

import { useAuth, useLogout } from '../hooks/use-auth'

/** Header auth area: login/register links, or the user's name with a logout button. */
export function UserMenu() {
  const { t } = useTranslation()
  const { status, user } = useAuth()
  const logout = useLogout()
  const navigate = useNavigate()
  const kyc = useKycStatus({ enabled: status === 'authenticated' })
  const tier = kyc.data?.currentTier

  if (status === 'initializing') return null

  if (!user) {
    return (
      <div className="flex items-center gap-2">
        <Link to="/login" className={buttonVariants({ variant: 'ghost', size: 'sm' })}>
          {t('nav.login')}
        </Link>
        <Link to="/register" className={buttonVariants({ size: 'sm' })}>
          {t('nav.register')}
        </Link>
      </div>
    )
  }

  return (
    <div className="flex items-center gap-2">
      <Link
        to="/account/profile"
        className="hidden rounded-md px-1.5 py-0.5 text-sm text-muted-foreground transition-colors hover:text-foreground focus-visible:ring-[3px] focus-visible:ring-ring/50 focus-visible:outline-none sm:inline"
        title={t('auth.account')}
      >
        {user.displayName}
      </Link>
      {user.emailConfirmed ? null : (
        <span
          title={t('auth.unverified')}
          className="inline-flex items-center gap-1.5 rounded-full border border-primary/40 bg-primary/10 px-2 py-0.5 text-xs font-medium text-link"
        >
          <span aria-hidden className="size-1.5 shrink-0 rounded-full bg-primary" />
          <span className="hidden sm:inline">{t('auth.unverified')}</span>
        </span>
      )}
      <Link
        to="/account/verification"
        className="hidden rounded-lg px-2.5 py-1.5 text-sm font-medium text-muted-foreground transition-colors hover:text-foreground hover:bg-accent focus-visible:ring-[3px] focus-visible:ring-ring/50 focus-visible:outline-none sm:flex sm:items-center sm:gap-1.5"
        title={t('account.nav.verification')}
      >
        <IdCard aria-hidden className="size-4" />
        <span className="hidden sm:inline">{t('account.nav.verification')}</span>
        {tier && tier !== 'Tier0' && (
          <Badge variant="secondary" className="px-1.5 py-0 text-[10px] leading-4">
            {tier.replace('Tier', 'T')}
          </Badge>
        )}
      </Link>
      <Button
        variant="ghost"
        size="icon"
        aria-label={t('nav.logout')}
        onClick={() => logout.mutate(undefined, { onSettled: () => void navigate({ to: '/' }) })}
      >
        <LogOut aria-hidden className="size-4" />
      </Button>
    </div>
  )
}
