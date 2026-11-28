import { CircleCheck, TriangleAlert } from 'lucide-react'
import { useTranslation } from 'react-i18next'

import { Badge } from '@/components/ui/badge'
import { Card } from '@/components/ui/card'
import type { OpsAlert } from '@/lib/api/types'

/** ADX-002: dải cảnh báo theo ngưỡng, đứng trên cùng dashboard vận hành. */
export function OpsAlertsBanner({ alerts }: { alerts: OpsAlert[] }) {
  const { t } = useTranslation()

  if (alerts.length === 0) {
    return (
      <Card className="flex-row items-center gap-3 border-up/30 bg-up/5 px-4 py-3">
        <CircleCheck aria-hidden className="size-5 shrink-0 text-up" />
        <p className="text-sm text-muted-foreground">{t('admin.ops.alerts.none')}</p>
      </Card>
    )
  }

  return (
    <Card className="gap-3 px-4 py-3">
      <div className="flex items-center gap-2">
        <TriangleAlert aria-hidden className="size-5 shrink-0 text-warning-strong" />
        <h2 className="text-sm font-medium">
          {t('admin.ops.alerts.title')} ({alerts.length})
        </h2>
      </div>
      <ul className="flex flex-col divide-y">
        {alerts.map((alert) => (
          <li
            key={`${alert.code}:${alert.symbol ?? ''}`}
            className="flex flex-wrap items-center gap-x-3 gap-y-1 py-2 text-sm first:pt-0 last:pb-0"
          >
            <Badge variant={alert.severity === 'Critical' ? 'destructive' : 'warning'}>
              {alert.severity === 'Critical'
                ? t('admin.ops.alerts.critical')
                : t('admin.ops.alerts.warning')}
            </Badge>
            <span className="font-mono text-[11px] text-muted-foreground">{alert.code}</span>
            <span className="min-w-0 flex-1">{alert.message}</span>
            {alert.symbol ? (
              <span className="font-mono text-xs text-muted-foreground">{alert.symbol}</span>
            ) : null}
          </li>
        ))}
      </ul>
    </Card>
  )
}
