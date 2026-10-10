import { Link, useNavigate } from '@tanstack/react-router'
import { LogOut } from 'lucide-react'

import { Button, buttonVariants } from '@/components/ui/button'

import { useAuth, useLogout } from '../hooks/use-auth'

/** Header auth area: login/register links, or the user's name with a logout button. */
export function UserMenu() {
  const { status, user } = useAuth()
  const logout = useLogout()
  const navigate = useNavigate()

  if (status === 'initializing') return null

  if (!user) {
    return (
      <div className="flex items-center gap-2">
        <Link to="/login" className={buttonVariants({ variant: 'ghost', size: 'sm' })}>
          Log in
        </Link>
        <Link to="/register" className={buttonVariants({ size: 'sm' })}>
          Sign up
        </Link>
      </div>
    )
  }

  return (
    <div className="flex items-center gap-2">
      <span className="hidden text-sm text-muted-foreground sm:inline">{user.displayName}</span>
      <Button
        variant="ghost"
        size="icon"
        aria-label="Log out"
        onClick={() => logout.mutate(undefined, { onSettled: () => void navigate({ to: '/' }) })}
      >
        <LogOut className="size-4" />
      </Button>
    </div>
  )
}
