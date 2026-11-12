import { ChevronDown, X } from 'lucide-react'
import { useState } from 'react'
import { useTranslation } from 'react-i18next'
import { toast } from 'sonner'

import { Badge } from '@/components/ui/badge'
import { Button } from '@/components/ui/button'
import { Skeleton } from '@/components/ui/skeleton'
import { Tabs, TabsContent, TabsList, TabsTrigger } from '@/components/ui/tabs'
import { cn } from '@/lib/utils'

import { useCancelAllOrders, useCancelOrder } from '../api/mutations'
import type { TradingOrder, TradingPair, UserTrade } from '../api/types'
import { useOpenOrders, useOrderHistory, useTradeHistory } from '../hooks/use-trading-queries'
import { orderErrorCopy, type TFn } from './order-copy'
import { decimalsOfIncrement, orderTotal } from '../lib/math'
import { useTerminalFormat } from '../lib/format'

const PAGE_SIZE = 10

/** lg breakpoint check at mount (jsdom lacks matchMedia — default open). */
function isDesktopAtMount(): boolean {
  return typeof window.matchMedia === 'function'
    ? window.matchMedia('(min-width: 1024px)').matches
    : true
}

/**
 * Wire statuses are camelCase (TradingEnumNames: "partiallyFilled", "pendingTrigger");
 * they map onto the existing snake_case i18n keys. pendingTrigger = a parked
 * stop-limit waiting for its trigger → the "Pending" copy.
 */
const STATUS_KEYS = {
  new: 'trading.orders.status.new',
  partiallyFilled: 'trading.orders.status.partially_filled',
  filled: 'trading.orders.status.filled',
  canceled: 'trading.orders.status.canceled',
  rejected: 'trading.orders.status.rejected',
  expired: 'trading.orders.status.expired',
  pendingTrigger: 'trading.orders.status.pending',
} as const satisfies Record<TradingOrder['status'], string>

/**
 * Orders workspace under the chart: Open Orders (live, cancel + cancel-all),
 * Order History and Trade History (both paginated, all pairs with pair column).
 */
export function OrdersStrip({
  pair,
  isAuthenticated,
  collapsible,
}: {
  pair: TradingPair
  isAuthenticated: boolean
  /** Mobile: the strip starts collapsed. */
  collapsible?: boolean
}) {
  const { t } = useTranslation()
  const [tab, setTab] = useState('open')
  // Collapsible starts expanded on lg+ (dedicated strip row) and collapsed on
  // mobile, where it sits at the bottom of the stack.
  const [expanded, setExpanded] = useState(() => (!collapsible ? true : isDesktopAtMount()))
  const [allPairs, setAllPairs] = useState(true)
  const cancel = useCancelOrder()
  const cancelAll = useCancelAllOrders()
  const tAny = t as unknown as TFn

  const filter = allPairs ? undefined : pair.symbol
  const openQuery = useOpenOrders(undefined, isAuthenticated) // live via OrderUpdated
  const [historyPage, setHistoryPage] = useState(0)
  const [tradesPage, setTradesPage] = useState(0)
  const historyQuery = useOrderHistory(
    filter,
    historyPage,
    PAGE_SIZE,
    isAuthenticated && tab === 'history',
  )
  const tradesQuery = useTradeHistory(
    filter,
    tradesPage,
    PAGE_SIZE,
    isAuthenticated && tab === 'trades',
  )

  const openOrders = openQuery.data ?? []

  function onCancel(order: TradingOrder) {
    cancel.mutate(order, {
      onSuccess: () => toast.success(t('trading.toast.canceled')),
      onError: (error) => toast.error(orderErrorCopy(error, tAny)),
    })
  }

  function onCancelAll() {
    cancelAll.mutate(
      { pair: pair.symbol },
      {
        onSuccess: () => toast.success(t('trading.toast.canceledAll')),
        onError: (error) => toast.error(orderErrorCopy(error, tAny)),
      },
    )
  }

  return (
    <section className="flex min-h-0 flex-col" aria-label={t('trading.orders.title')}>
      <div className="flex items-center gap-2 border-b px-2 py-1">
        {collapsible && (
          <button
            type="button"
            className="flex items-center gap-1 text-xs font-medium"
            aria-expanded={expanded}
            onClick={() => setExpanded((open) => !open)}
          >
            {t('trading.orders.title')}
            <ChevronDown
              aria-hidden
              className={cn('size-3.5 transition-transform', expanded && 'rotate-180')}
            />
          </button>
        )}
        {expanded && (
          <>
            <Tabs value={tab} onValueChange={setTab}>
              <TabsList className="h-7">
                <TabsTrigger value="open" className="text-xs">
                  {t('trading.orders.tabOpen')} ({openOrders.length})
                </TabsTrigger>
                <TabsTrigger value="history" className="text-xs">
                  {t('trading.orders.tabHistory')}
                </TabsTrigger>
                <TabsTrigger value="trades" className="text-xs">
                  {t('trading.orders.tabTrades')}
                </TabsTrigger>
              </TabsList>
            </Tabs>
            <label className="ml-auto flex items-center gap-1.5 text-[11px] text-muted-foreground">
              <input
                type="checkbox"
                checked={allPairs}
                onChange={(event) => setAllPairs(event.target.checked)}
                className="size-3 accent-[oklch(0.8_0.16_82)]"
              />
              {t('trading.orders.allPairs')}
            </label>
            {tab === 'open' && openOrders.length > 0 && (
              <Button
                size="sm"
                variant="outline"
                className="h-6 px-2 text-[11px]"
                disabled={cancelAll.isPending}
                onClick={onCancelAll}
              >
                {t('trading.orders.cancelAll')}
              </Button>
            )}
          </>
        )}
      </div>

      {expanded && (
        <Tabs value={tab} onValueChange={setTab} className="flex min-h-0 flex-1 flex-col">
          <TabsContent value="open" className="min-h-0 flex-1 overflow-auto">
            {!isAuthenticated ? (
              <EmptyState text={t('trading.orders.loginRequired')} />
            ) : openOrders.length === 0 ? (
              <EmptyState text={t('trading.orders.emptyOpen')} />
            ) : (
              <OrdersTable
                pair={pair}
                orders={openOrders}
                onCancel={onCancel}
                canceling={cancel.isPending}
              />
            )}
          </TabsContent>

          <TabsContent value="history" className="min-h-0 flex-1 overflow-auto">
            {!isAuthenticated ? (
              <EmptyState text={t('trading.orders.loginRequired')} />
            ) : (
              <PagedOrders
                pair={pair}
                query={historyQuery}
                page={historyPage}
                onPageChange={setHistoryPage}
                pageSize={PAGE_SIZE}
              />
            )}
          </TabsContent>

          <TabsContent value="trades" className="min-h-0 flex-1 overflow-auto">
            {!isAuthenticated ? (
              <EmptyState text={t('trading.orders.loginRequired')} />
            ) : (
              <PagedTrades
                query={tradesQuery}
                page={tradesPage}
                onPageChange={setTradesPage}
                pageSize={PAGE_SIZE}
              />
            )}
          </TabsContent>
        </Tabs>
      )}
    </section>
  )
}

function EmptyState({ text }: { text: string }) {
  return <p className="px-4 py-8 text-center text-xs text-muted-foreground">{text}</p>
}

function StripSkeleton() {
  return (
    <div className="flex flex-col gap-1 p-2">
      {Array.from({ length: 4 }, (_, i) => (
        <Skeleton key={i} className="h-5 w-full" />
      ))}
    </div>
  )
}

const TH = 'px-2 py-1 text-left text-[10px] font-medium whitespace-nowrap text-muted-foreground'
const TD = 'px-2 py-1 text-xs whitespace-nowrap'

function OrdersTable({
  pair,
  orders,
  onCancel,
  canceling,
}: {
  pair: TradingPair
  orders: TradingOrder[]
  onCancel: (order: TradingOrder) => void
  canceling: boolean
}) {
  const { t } = useTranslation()
  const fmt = useTerminalFormat()
  const priceDecimals = decimalsOfIncrement(pair.tickSize)
  const qtyDecimals = decimalsOfIncrement(pair.stepSize)

  return (
    <table className="w-full border-collapse">
      <thead className="sticky top-0 bg-background">
        <tr>
          <th className={TH}>{t('trading.orders.colTime')}</th>
          <th className={TH}>{t('trading.orders.colPair')}</th>
          <th className={TH}>{t('trading.orders.colType')}</th>
          <th className={TH}>{t('trading.orders.colSide')}</th>
          <th className={cn(TH, 'text-right')}>{t('trading.orders.colPrice')}</th>
          <th className={cn(TH, 'text-right')}>{t('trading.orders.colQuantity')}</th>
          <th className={cn(TH, 'text-right')}>{t('trading.orders.colFilled')}</th>
          <th className={cn(TH, 'text-right')}>{t('trading.orders.colTotal')}</th>
          <th className={TH}>{t('trading.orders.colStatus')}</th>
          <th className={TH}>{t('trading.orders.colActions')}</th>
        </tr>
      </thead>
      <tbody>
        {orders.map((order) => {
          const orderPairDecimals = order.pair === pair.symbol ? priceDecimals : 8
          const total = order.price ? orderTotalOf(order) : ''
          return (
            <tr key={order.orderId} className="border-b last:border-0">
              <td className={cn(TD, 'text-muted-foreground tabular-nums')}>
                {fmt.dateTime(order.createdAt)}
              </td>
              <td className={cn(TD, 'font-medium uppercase')}>{order.pair}</td>
              <td className={cn(TD, 'text-muted-foreground')}>{orderLabel(order.type, t)}</td>
              <td className={cn(TD, order.side === 'buy' ? 'text-up' : 'text-down')}>
                {t(`trading.side.${order.side}`)}
              </td>
              <td className={cn(TD, 'text-right tabular-nums')}>
                {order.price ? fmt.amount(order.price, orderPairDecimals) : '—'}
              </td>
              <td className={cn(TD, 'text-right tabular-nums')}>
                {fmt.amount(order.quantity, qtyDecimals)}
              </td>
              <td className={cn(TD, 'text-right tabular-nums')}>
                {fmt.amount(order.filledQuantity, qtyDecimals)}
              </td>
              <td className={cn(TD, 'text-right tabular-nums')}>
                {total ? fmt.amount(total, 2) : '—'}
              </td>
              <td className={TD}>
                <Badge variant="secondary" className="text-[10px]">
                  {t(STATUS_KEYS[order.status])}
                </Badge>
              </td>
              <td className={TD}>
                {isCancellable(order.status) && (
                  <Button
                    size="sm"
                    variant="ghost"
                    className="h-6 px-1.5"
                    aria-label={t('trading.orders.cancelOne', { id: shortId(order.orderId) })}
                    disabled={canceling}
                    onClick={() => onCancel(order)}
                  >
                    <X aria-hidden className="size-3.5" />
                  </Button>
                )}
              </td>
            </tr>
          )
        })}
      </tbody>
    </table>
  )
}

function isCancellable(status: TradingOrder['status']): boolean {
  // pendingTrigger = parked stop-limit; still resting on the book, so cancellable.
  return status === 'new' || status === 'partiallyFilled' || status === 'pendingTrigger'
}

function orderTotalOf(order: TradingOrder): string {
  // No total from the server: derive price × quantity for display.
  const a = Number(order.price)
  const b = Number(order.quantity)
  return Number.isFinite(a) && Number.isFinite(b) ? (a * b).toFixed(8) : ''
}

function orderLabel(type: TradingOrder['type'], t: ReturnType<typeof useTranslation>['t']) {
  if (type === 'limit') return t('trading.form.typeLimit')
  if (type === 'market') return t('trading.form.typeMarket')
  return t('trading.form.typeStopLimit') // wire: "stopLimit"
}

function Pagination({
  page,
  pageCount,
  onPageChange,
}: {
  page: number
  pageCount: number
  onPageChange: (page: number) => void
}) {
  const { t } = useTranslation()
  return (
    <div className="flex items-center justify-end gap-2 border-t px-2 py-1 text-[11px] text-muted-foreground">
      <Button
        size="sm"
        variant="outline"
        className="h-6 px-2"
        disabled={page === 0}
        onClick={() => onPageChange(page - 1)}
      >
        {t('trading.orders.prev')}
      </Button>
      <span className="tabular-nums">
        {t('trading.orders.pageOf', { page: page + 1, total: Math.max(pageCount, 1) })}
      </span>
      <Button
        size="sm"
        variant="outline"
        className="h-6 px-2"
        disabled={page + 1 >= pageCount}
        onClick={() => onPageChange(page + 1)}
      >
        {t('trading.orders.next')}
      </Button>
    </div>
  )
}

function PagedOrders({
  pair,
  query,
  page,
  onPageChange,
  pageSize,
}: {
  pair: TradingPair
  query: ReturnType<typeof useOrderHistory>
  page: number
  onPageChange: (page: number) => void
  pageSize: number
}) {
  const { t } = useTranslation()
  const data = query.data
  if (!data)
    return query.isLoading ? (
      <StripSkeleton />
    ) : (
      <EmptyState text={t('trading.orders.emptyHistory')} />
    )
  if (data.items.length === 0) return <EmptyState text={t('trading.orders.emptyHistory')} />
  return (
    <>
      <OrdersTable pair={pair} orders={data.items} onCancel={() => undefined} canceling={false} />
      <Pagination
        page={page}
        pageCount={Math.ceil(data.totalCount / pageSize)}
        onPageChange={onPageChange}
      />
    </>
  )
}

function PagedTrades({
  query,
  page,
  onPageChange,
  pageSize,
}: {
  query: ReturnType<typeof useTradeHistory>
  page: number
  onPageChange: (page: number) => void
  pageSize: number
}) {
  const { t } = useTranslation()
  const fmt = useTerminalFormat()
  const data = query.data
  if (!data)
    return query.isLoading ? (
      <StripSkeleton />
    ) : (
      <EmptyState text={t('trading.orders.emptyTrades')} />
    )
  if (data.items.length === 0) return <EmptyState text={t('trading.orders.emptyTrades')} />
  return (
    <>
      <table className="w-full border-collapse">
        <thead className="sticky top-0 bg-background">
          <tr>
            <th className={TH}>{t('trading.orders.colTime')}</th>
            <th className={TH}>{t('trading.orders.colPair')}</th>
            <th className={TH}>{t('trading.orders.colSide')}</th>
            <th className={TH}>{t('trading.orders.colRole')}</th>
            <th className={cn(TH, 'text-right')}>{t('trading.orders.colPrice')}</th>
            <th className={cn(TH, 'text-right')}>{t('trading.orders.colQuantity')}</th>
            <th className={cn(TH, 'text-right')}>{t('trading.orders.colTotal')}</th>
            <th className={cn(TH, 'text-right')}>{t('trading.orders.colFee')}</th>
          </tr>
        </thead>
        <tbody>
          {data.items.map((trade) => (
            <TradeRow key={trade.tradeId} trade={trade} fmt={fmt} />
          ))}
        </tbody>
      </table>
      <Pagination
        page={page}
        pageCount={Math.ceil(data.totalCount / pageSize)}
        onPageChange={onPageChange}
      />
    </>
  )
}

function TradeRow({ trade, fmt }: { trade: UserTrade; fmt: ReturnType<typeof useTerminalFormat> }) {
  const { t } = useTranslation()
  // MyTradeDto carries no total — derive price × quantity for display.
  const total = orderTotal(trade.price, trade.quantity)
  return (
    <tr className="border-b last:border-0">
      <td className={cn(TD, 'text-muted-foreground tabular-nums')}>
        {fmt.dateTime(trade.timestamp)}
      </td>
      <td className={cn(TD, 'font-medium uppercase')}>{trade.pair}</td>
      <td className={cn(TD, trade.side === 'buy' ? 'text-up' : 'text-down')}>
        {t(`trading.side.${trade.side}`)}
      </td>
      <td className={TD}>
        <Badge variant={trade.role === 'maker' ? 'up' : 'down'} className="text-[10px]">
          {trade.role}
        </Badge>
      </td>
      <td className={cn(TD, 'text-right tabular-nums')}>{fmt.amount(trade.price, 8)}</td>
      <td className={cn(TD, 'text-right tabular-nums')}>{fmt.amount(trade.quantity, 8)}</td>
      <td className={cn(TD, 'text-right tabular-nums')}>{fmt.amount(total, 2)}</td>
      <td className={cn(TD, 'text-right text-muted-foreground tabular-nums')}>
        {fmt.amount(trade.fee, 4)} {trade.feeAsset}
      </td>
    </tr>
  )
}

function shortId(id: string): string {
  return id.length > 8 ? id.slice(0, 8) : id
}
