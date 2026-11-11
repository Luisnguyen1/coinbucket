import { Search, ServerOff } from 'lucide-react'
import { useTranslation } from 'react-i18next'

import { Button } from '@/components/ui/button'
import { Card } from '@/components/ui/card'
import { Input } from '@/components/ui/input'
import { Label } from '@/components/ui/label'

import { AdminEmptyState, AdminPageHeader } from './admin-states'

/**
 * ADM-002 (read-only). No admin user-search endpoint exists yet, so this is a wired-up
 * shell with an honest empty state — nothing fakes data. When the endpoint ships, the
 * search row is the mount point for the query.
 */
export function UsersPage() {
  const { t } = useTranslation()

  return (
    <div className="flex flex-col gap-6">
      <AdminPageHeader title={t('admin.users.title')} subtitle={t('admin.users.subtitle')} />

      {/* Intentionally inert: enabled the moment the user-search API exists. */}
      <form className="flex items-end gap-2" aria-disabled="true">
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
              placeholder="email / id"
              disabled
              readOnly
            />
          </div>
        </div>
        <Button type="button" variant="outline" size="sm" disabled>
          {t('admin.audit.filters.apply')}
        </Button>
      </form>

      <Card>
        <AdminEmptyState
          icon={<ServerOff aria-hidden className="size-5 text-muted-foreground" />}
          title={t('admin.users.apiPending')}
          body={t('admin.users.body')}
        />
      </Card>
    </div>
  )
}
