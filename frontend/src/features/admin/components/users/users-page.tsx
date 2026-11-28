import { useEffect, useState } from 'react'
import { useQuery } from '@tanstack/react-query'
import {
  BadgeCheck,
  Eye,
  LogOut,
  MoreHorizontal,
  Search,
  SearchX,
  ShieldAlert,
  Snowflake,
  Sun,
} from 'lucide-react'
import { useTranslation } from 'react-i18next'

import { Badge } from '@/components/ui/badge'
import { Button } from '@/components/ui/button'
import {
  DropdownMenu,
  DropdownMenuContent,
  DropdownMenuItem,
  DropdownMenuSeparator,
  DropdownMenuTrigger,
} from '@/components/ui/dropdown-menu'
import { Input } from '@/components/ui/input'
import { Label } from '@/components/ui/label'
import { Skeleton } from '@/components/ui/skeleton'
import { TableBody, TableCell, TableHead, TableHeader, TableRow } from '@/components/ui/table'
import { adminQueries, type AdminUserSummary } from '@/features/admin/api/admin-api'
import { useAdminFormat } from '@/features/admin/lib/format'
import { useFormat } from '@/lib/format'
import { Pagination } from '@/features/market/components/pagination'

import {
  AdminDataTable,
  AdminEmptyState,
  AdminErrorState,
  AdminPageHeader,
  Monogram,
  nameInitials,
} from '../admin-states'
import { ForceLogoutDialog, UserReasonDialog } from './user-action-dialogs'
import { UserDetailDialog } from './user-detail-dialog'

const PAGE_SIZE = 20
/** Typing pauses this long before the URL (and therefore the query) follows. */
const SEARCH_DEBOUNCE_MS = 400

export type UsersSearchState = { search?: string; page: number }

type DialogState =
  | { kind: 'detail'; user: AdminUserSummary }
  | { kind: 'freeze'; user: AdminUserSummary }
  | { kind: 'unfreeze'; user: AdminUserSummary }
  | { kind: 'logout'; user: AdminUserSummary }
  | null

/**
 * Admin user console (ADM-002) over GET /api/auth/admin/users: debounced search, paged
 * results, per-row detail / freeze / unfreeze / force-logout actions.
 */
export function UsersPage({
  search,
  onSearchChange,
}: {
  search: UsersSearchState
  onSearchChange: (next: UsersSearchState) => void
}) {
  const { t } = useTranslation()
  const [draft, setDraft] = useState(search.search ?? '')
  const [dialog, setDialog] = useState<DialogState>(null)
  const users = useQuery(adminQueries.usersSearch({ ...search, pageSize: PAGE_SIZE }))

  // Keep the input in sync when the URL changes from outside (back/forward, shared links):
  // state adjustment during render is the React pattern for mirroring props without effects.
  const [syncedUrlSearch, setSyncedUrlSearch] = useState(search.search)
  if (search.search !== syncedUrlSearch) {
    setSyncedUrlSearch(search.search)
    setDraft(search.search ?? '')
  }

  // Debounce typing into the URL-driven search state.
  useEffect(() => {
    if (draft.trim() === (search.search ?? '')) return
    const timer = setTimeout(
      () => onSearchChange({ search: draft.trim() || undefined, page: 1 }),
      SEARCH_DEBOUNCE_MS,
    )
    return () => clearTimeout(timer)
  }, [draft, search.search, onSearchChange])

  const apply = () => onSearchChange({ search: draft.trim() || undefined, page: 1 })

  return (
    <div className="flex flex-col gap-6">
      <AdminPageHeader title={t('admin.users.title')} subtitle={t('admin.users.subtitle')} />

      <form
        className="flex items-end gap-2"
        onSubmit={(event) => {
          event.preventDefault()
          apply()
        }}
      >
        <div className="flex min-w-0 flex-1 flex-col gap-1.5 sm:max-w-sm">
          <Label htmlFor="admin-user-search" className="text-xs text-muted-foreground">
            {t('admin.users.searchLabel')}
          </Label>
          <div className="relative">
            <Search
              aria-hidden
              className="pointer-events-none absolute top-1/2 left-2.5 size-4 -translate-y-1/2 text-muted-foreground"
            />
            <Input
              id="admin-user-search"
              className="h-8 pl-8"
              placeholder={t('admin.users.searchPlaceholder')}
              value={draft}
              onChange={(event) => setDraft(event.target.value)}
            />
          </div>
        </div>
        <Button type="submit" variant="outline" size="sm">
          {t('admin.users.searchApply')}
        </Button>
      </form>

      {users.isError ? (
        <AdminErrorState error={users.error} onRetry={() => void users.refetch()} />
      ) : (
        <>
          <AdminDataTable>
            <TableHeader>
              <TableRow className="hover:bg-transparent">
                <TableHead>{t('admin.users.columns.email')}</TableHead>
                <TableHead>{t('admin.users.columns.displayName')}</TableHead>
                <TableHead className="w-40">{t('admin.users.columns.security')}</TableHead>
                <TableHead>{t('admin.users.columns.createdAt')}</TableHead>
                <TableHead className="w-12" aria-label={t('admin.users.actions.label')} />
              </TableRow>
            </TableHeader>
            <TableBody>
              {users.isLoading ? (
                Array.from({ length: 6 }, (_, row) => (
                  <TableRow key={row}>
                    {Array.from({ length: 5 }, (_, col) => (
                      <TableCell key={col}>
                        <Skeleton className="h-4 w-full max-w-24" />
                      </TableCell>
                    ))}
                  </TableRow>
                ))
              ) : users.data && users.data.items.length > 0 ? (
                users.data.items.map((user) => (
                  <UserRow
                    key={user.id}
                    user={user}
                    onAction={(kind) => setDialog({ kind, user })}
                  />
                ))
              ) : (
                <TableRow className="hover:bg-transparent">
                  <TableCell colSpan={5}>
                    <AdminEmptyState
                      icon={<SearchX aria-hidden className="size-5 text-muted-foreground" />}
                      title={t('admin.users.empty')}
                    />
                  </TableCell>
                </TableRow>
              )}
            </TableBody>
          </AdminDataTable>

          {users.data ? (
            <Pagination
              page={users.data.page}
              pageSize={users.data.pageSize}
              totalCount={users.data.totalCount}
              onPageChange={(page) => onSearchChange({ ...search, page })}
            />
          ) : null}
        </>
      )}

      {dialog ? (
        <>
          {dialog.kind === 'detail' ? (
            <UserDetailDialog
              user={dialog.user}
              open
              onOpenChange={(open) => {
                if (!open) setDialog(null)
              }}
            />
          ) : dialog.kind === 'freeze' || dialog.kind === 'unfreeze' ? (
            <UserReasonDialog
              user={dialog.user}
              mode={dialog.kind}
              open
              onOpenChange={(open) => {
                if (!open) setDialog(null)
              }}
            />
          ) : (
            <ForceLogoutDialog
              user={dialog.user}
              open
              onOpenChange={(open) => {
                if (!open) setDialog(null)
              }}
            />
          )}
        </>
      ) : null}
    </div>
  )
}

function UserRow({
  user,
  onAction,
}: {
  user: AdminUserSummary
  onAction: (kind: 'detail' | 'freeze' | 'unfreeze' | 'logout') => void
}) {
  const { t } = useTranslation()
  const { dateTime } = useFormat()
  const { shortId } = useAdminFormat()

  return (
    <TableRow>
      <TableCell>
        <span className="flex items-center gap-2.5">
          <Monogram initials={nameInitials(user.displayName, user.email)} />
          <span className="flex min-w-0 flex-col">
            <span className="flex items-center gap-1.5">
              <span className="truncate font-medium">{user.email}</span>
              {user.emailConfirmed ? (
                <BadgeCheck
                  aria-label={t('admin.users.badges.verified')}
                  className="size-4 shrink-0 text-up"
                />
              ) : null}
            </span>
            <span className="truncate font-mono text-xs text-muted-foreground" title={user.id}>
              {shortId(user.id)}
            </span>
          </span>
        </span>
      </TableCell>
      <TableCell className="max-w-48 truncate" title={user.displayName}>
        {user.displayName}
      </TableCell>
      <TableCell>
        <span className="flex items-center gap-1.5">
          {user.twoFactorEnabled ? (
            <Badge variant="secondary" className="font-mono text-xs">
              {t('admin.users.badges.twoFactor')}
            </Badge>
          ) : null}
          {user.lockedOut ? (
            <Badge variant="down" className="gap-1">
              <ShieldAlert aria-hidden className="size-3" />
              {t('admin.users.badges.locked')}
            </Badge>
          ) : null}
          {!user.twoFactorEnabled && !user.lockedOut ? (
            <span className="text-xs text-muted-foreground">{t('admin.users.detail.no')}</span>
          ) : null}
        </span>
      </TableCell>
      <TableCell className="text-muted-foreground tabular-nums">
        {dateTime(user.createdAt)}
      </TableCell>
      <TableCell className="text-right">
        <RowActions user={user} onAction={onAction} />
      </TableCell>
    </TableRow>
  )
}

function RowActions({
  user,
  onAction,
}: {
  user: AdminUserSummary
  onAction: (kind: 'detail' | 'freeze' | 'unfreeze' | 'logout') => void
}) {
  const { t } = useTranslation()

  return (
    <DropdownMenu>
      <DropdownMenuTrigger asChild>
        <Button
          type="button"
          variant="ghost"
          size="icon"
          className="size-8"
          aria-label={t('admin.users.actions.label')}
        >
          <MoreHorizontal aria-hidden className="size-4" />
        </Button>
      </DropdownMenuTrigger>
      <DropdownMenuContent align="end">
        <DropdownMenuItem onSelect={() => onAction('detail')}>
          <Eye aria-hidden />
          {t('admin.users.actions.view')}
        </DropdownMenuItem>
        <DropdownMenuSeparator />
        {user.lockedOut ? (
          <DropdownMenuItem onSelect={() => onAction('unfreeze')}>
            <Sun aria-hidden />
            {t('admin.users.actions.unfreeze')}
          </DropdownMenuItem>
        ) : (
          <DropdownMenuItem
            className="text-down focus:text-down"
            onSelect={() => onAction('freeze')}
          >
            <Snowflake aria-hidden />
            {t('admin.users.actions.freeze')}
          </DropdownMenuItem>
        )}
        <DropdownMenuItem onSelect={() => onAction('logout')}>
          <LogOut aria-hidden />
          {t('admin.users.actions.forceLogout')}
        </DropdownMenuItem>
      </DropdownMenuContent>
    </DropdownMenu>
  )
}
