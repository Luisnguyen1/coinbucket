import { Link, useNavigate } from '@tanstack/react-router'
import { LogOut } from 'lucide-react'
import { useTranslation } from 'react-i18next'

import { Button, buttonVariants } from '@/components/ui/button'

import { useAuth, useLogout } from '../hooks/use-auth'

/** Header auth area: login/register links, or the user's name with a logout button. */
export function UserMenu() {
  const { t } = useTranslation()
  const { status, user } = useAuth()
  const logout = useLogout()
  const navigate = useNavigate()

  if (status === 'initializing') return null

  if (!user) {
    return (
      <div className="flex shrink-0 items-center gap-1.5">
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
    <div className="flex shrink-0 items-center gap-1.5">
      <Link
        to="/account/profile"
        className="hidden max-w-[110px] truncate rounded-md px-1.5 py-0.5 text-[13px] text-muted-foreground transition-colors hover:text-foreground focus-visible:ring-[3px] focus-visible:ring-ring/50 focus-visible:outline-none lg:inline"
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
          <span className="hidden 2xl:inline">{t('auth.unverified')}</span>
        </span>
      )}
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
