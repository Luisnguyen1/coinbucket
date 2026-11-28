import { useMemo } from 'react'
import { useTranslation } from 'react-i18next'

import { localeOf } from '@/lib/i18n'

/**
 * Định dạng số lượng tiền/crypto dạng chuỗi thập phân (ADR-0005) cho bảng admin.
 * Dùng Number để hiển thị; các giá trị vận hành luôn nằm trong dải Number an toàn.
 */
export function useAmountFormat() {
  const { i18n } = useTranslation()
  const locale = localeOf(i18n.language)

  return useMemo(() => {
    const amount = new Intl.NumberFormat(locale, { maximumFractionDigits: 8 })
    const money = new Intl.NumberFormat(locale, { maximumFractionDigits: 2 })

    return {
      /** Số lượng crypto: tối đa 8 chữ số thập phân. */
      amount: (value: string | null | undefined) => {
        if (value == null) return '—'
        const parsed = Number(value)
        return Number.isFinite(parsed) ? amount.format(parsed) : value
      },
      /** Giá trị quote (USDT): tối đa 2 chữ số thập phân. */
      money: (value: string | null | undefined) => {
        if (value == null) return '—'
        const parsed = Number(value)
        return Number.isFinite(parsed) ? money.format(parsed) : value
      },
    }
  }, [locale])
}
