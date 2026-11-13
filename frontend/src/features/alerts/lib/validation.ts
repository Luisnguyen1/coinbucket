import type { TFunction } from 'i18next'
import { z } from 'zod'

import type { PriceAlertKind } from '../api/types'

/** Kinds that take an absolute price level vs a relative percent. */
export function isPriceKind(kind: PriceAlertKind): boolean {
  return kind === 'above' || kind === 'below'
}

/**
 * Per-kind validation mirroring the backend CreatePriceAlertValidator:
 * above/below need a positive `value`; percentUp/percentDown need a positive
 * `percent` (frontend caps at 1000 to catch typos early). The backend always
 * wins — these are the first line, not the last.
 */
export const makeAlertSchema = (t: TFunction) =>
  z
    .object({
      kind: z.enum(['above', 'below', 'percentUp', 'percentDown']),
      value: z.string().trim(),
      percent: z.string().trim(),
    })
    .superRefine((values, ctx) => {
      if (isPriceKind(values.kind)) {
        if (values.value === '') {
          ctx.addIssue({
            code: 'custom',
            path: ['value'],
            message: t('market.alerts.validation.valueRequired'),
          })
          return
        }
        const value = Number(values.value)
        if (!Number.isFinite(value) || value <= 0) {
          ctx.addIssue({
            code: 'custom',
            path: ['value'],
            message: t('market.alerts.validation.valuePositive'),
          })
        }
        return
      }
      if (values.percent === '') {
        ctx.addIssue({
          code: 'custom',
          path: ['percent'],
          message: t('market.alerts.validation.percentRequired'),
        })
        return
      }
      const percent = Number(values.percent)
      if (!Number.isFinite(percent) || percent <= 0) {
        ctx.addIssue({
          code: 'custom',
          path: ['percent'],
          message: t('market.alerts.validation.percentPositive'),
        })
      } else if (percent > 1000) {
        ctx.addIssue({
          code: 'custom',
          path: ['percent'],
          message: t('market.alerts.validation.percentMax'),
        })
      }
    })

export type AlertFormValues = z.infer<ReturnType<typeof makeAlertSchema>>
