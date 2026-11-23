import { Lock } from 'lucide-react'
import { useTranslation } from 'react-i18next'
import { toast } from 'sonner'

import { Card, CardContent, CardDescription, CardHeader, CardTitle } from '@/components/ui/card'
import { Skeleton } from '@/components/ui/skeleton'
import { Switch } from '@/components/ui/switch'
import {
  Table,
  TableBody,
  TableCell,
  TableHead,
  TableHeader,
  TableRow,
} from '@/components/ui/table'
import { Tooltip, TooltipContent, TooltipProvider, TooltipTrigger } from '@/components/ui/tooltip'
import type { NotificationCategory } from '@/lib/api/types'
import { ApiError } from '@/lib/api/client'

import {
  useNotificationPreferences,
  useUpdateNotificationPreferences,
} from '../hooks/use-notifications'

const CATEGORIES = [
  { value: 'Security', key: 'account.notifications.category.security' },
  { value: 'Account', key: 'account.notifications.category.account' },
  { value: 'Trading', key: 'account.notifications.category.trading' },
  { value: 'Marketing', key: 'account.notifications.category.marketing' },
] as const satisfies { value: NotificationCategory; key: string }[]

/**
 * Preference matrix: 4 categories × email/in-app. Security is always on for both channels
 * (security alerts must never be muted) — locked with a tooltip explaining why.
 */
export function NotificationPreferences() {
  const { t } = useTranslation()
  const preferences = useNotificationPreferences()
  const update = useUpdateNotificationPreferences()

  if (preferences.isError) {
    return (
      <Card>
        <CardHeader>
          <CardTitle>{t('account.notifications.prefsTitle')}</CardTitle>
        </CardHeader>
        <CardContent>
          <p className="py-6 text-center text-sm text-destructive">
            {t('account.common.loadError', { message: preferences.error.message })}
          </p>
        </CardContent>
      </Card>
    )
  }

  if (preferences.isLoading || !preferences.data) {
    return (
      <Card>
        <CardHeader>
          <CardTitle>{t('account.notifications.prefsTitle')}</CardTitle>
          <CardDescription>{t('account.notifications.prefsDescription')}</CardDescription>
        </CardHeader>
        <CardContent className="flex flex-col gap-2">
          {[0, 1, 2, 3].map((i) => (
            <Skeleton key={i} className="h-11 w-full" />
          ))}
        </CardContent>
      </Card>
    )
  }

  const itemsByCategory = new Map(preferences.data.items.map((item) => [item.category, item]))

  const setPreference = (
    category: NotificationCategory,
    channel: 'emailEnabled' | 'inAppEnabled',
    value: boolean,
  ) => {
    // The API replaces the whole matrix; rebuild it from current values with this one flipped.
    // Security stays locked on for both channels no matter what.
    const items = CATEGORIES.map(({ value: cat }) => {
      const current = itemsByCategory.get(cat)
      const next = {
        category: cat,
        emailEnabled: cat === 'Security' ? true : (current?.emailEnabled ?? true),
        inAppEnabled: cat === 'Security' ? true : (current?.inAppEnabled ?? true),
      }
      return cat === category ? { ...next, [channel]: value } : next
    })

    update.mutate(items, {
      onError: (error) =>
        toast.error(
          error instanceof ApiError ? error.message : t('account.notifications.prefsSaveFailed'),
        ),
    })
  }

  return (
    <TooltipProvider delayDuration={150}>
      <Card>
        <CardHeader>
          <CardTitle>{t('account.notifications.prefsTitle')}</CardTitle>
          <CardDescription>{t('account.notifications.prefsDescription')}</CardDescription>
        </CardHeader>
        <CardContent>
          <Table>
            <TableHeader>
              <TableRow>
                <TableHead>{t('account.notifications.prefsCategory')}</TableHead>
                <TableHead className="text-center">
                  {t('account.notifications.prefsEmail')}
                </TableHead>
                <TableHead className="text-center">
                  {t('account.notifications.prefsInApp')}
                </TableHead>
              </TableRow>
            </TableHeader>
            <TableBody>
              {CATEGORIES.map(({ value, key }) => {
                const item = itemsByCategory.get(value)
                const locked = value === 'Security'
                return (
                  <TableRow key={value}>
                    <TableCell className="font-medium">
                      <span className="inline-flex items-center gap-2">
                        {t(key)}
                        {locked && (
                          <Tooltip>
                            <TooltipTrigger asChild>
                              <span
                                aria-label={t('account.notifications.lockedTooltip')}
                                className="inline-flex text-muted-foreground"
                              >
                                <Lock aria-hidden className="size-3.5" />
                              </span>
                            </TooltipTrigger>
                            <TooltipContent>
                              {t('account.notifications.lockedTooltip')}
                            </TooltipContent>
                          </Tooltip>
                        )}
                      </span>
                    </TableCell>
                    <TableCell className="text-center">
                      <Switch
                        aria-label={`${t(key)} — ${t('account.notifications.prefsEmail')}`}
                        checked={locked ? true : (item?.emailEnabled ?? true)}
                        disabled={locked || update.isPending}
                        onCheckedChange={(checked) => setPreference(value, 'emailEnabled', checked)}
                      />
                    </TableCell>
                    <TableCell className="text-center">
                      <Switch
                        aria-label={`${t(key)} — ${t('account.notifications.prefsInApp')}`}
                        checked={locked ? true : (item?.inAppEnabled ?? true)}
                        disabled={locked || update.isPending}
                        onCheckedChange={(checked) => setPreference(value, 'inAppEnabled', checked)}
                      />
                    </TableCell>
                  </TableRow>
                )
              })}
            </TableBody>
          </Table>
        </CardContent>
      </Card>
    </TooltipProvider>
  )
}
