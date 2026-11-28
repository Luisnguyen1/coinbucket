import { useTranslation } from 'react-i18next'

import { Button } from '@/components/ui/button'
import {
  Dialog,
  DialogContent,
  DialogDescription,
  DialogFooter,
  DialogTitle,
} from '@/components/ui/dialog'
import type { AdminPair } from '@/lib/api/types'

import { useUpdatePair } from '../hooks/use-admin-trading'

/**
 * ADX-001: xác nhận tạm dừng / cho giao dịch lại. Tạm dừng sẽ hủy toàn bộ lệnh đang mở của cặp
 * qua engine (tiền được giải phóng theo luồng cancel bình thường), nên phải cảnh báo rõ.
 */
export function PairStatusDialog({
  pair,
  open,
  onOpenChange,
}: {
  pair: AdminPair
  open: boolean
  onOpenChange: (open: boolean) => void
}) {
  const { t } = useTranslation()
  const update = useUpdatePair()
  const halting = pair.status === 'trading'
  const nextStatus = halting ? 'halted' : 'trading'

  const confirm = async () => {
    try {
      await update.mutateAsync({
        symbol: pair.symbol,
        values: {
          tickSize: null,
          stepSize: null,
          minNotional: null,
          bandPercent: null,
          status: nextStatus,
        },
      })
      onOpenChange(false)
    } catch {
      // Lỗi hiển thị ngay trong hộp thoại; người dùng có thể thử lại.
    }
  }

  return (
    <Dialog open={open} onOpenChange={onOpenChange}>
      <DialogContent>
        <DialogTitle>
          {halting
            ? t('admin.pairs.status.haltTitle', { symbol: pair.symbol })
            : t('admin.pairs.status.resumeTitle', { symbol: pair.symbol })}
        </DialogTitle>
        <DialogDescription>
          {halting ? t('admin.pairs.status.haltBody') : t('admin.pairs.status.resumeBody')}
        </DialogDescription>

        {update.isError ? (
          <p role="alert" className="text-sm text-destructive">
            {t('admin.pairs.status.error', {
              message: update.error instanceof Error ? update.error.message : '',
            })}
          </p>
        ) : null}

        <DialogFooter className="sm:justify-end">
          <Button type="button" variant="ghost" onClick={() => onOpenChange(false)}>
            {t('admin.common.cancel')}
          </Button>
          <Button
            type="button"
            variant={halting ? 'destructive' : 'default'}
            disabled={update.isPending}
            onClick={() => void confirm()}
          >
            {update.isPending
              ? t('admin.pairs.status.working')
              : halting
                ? t('admin.pairs.status.halt')
                : t('admin.pairs.status.resume')}
          </Button>
        </DialogFooter>
      </DialogContent>
    </Dialog>
  )
}
