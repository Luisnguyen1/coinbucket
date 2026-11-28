import {
  ChevronDown,
  CircleCheck,
  CircleDashed,
  CircleDot,
  CircleSlash,
  CircleX,
  Clock,
  FileText,
  Inbox,
  LockKeyhole,
  ReceiptText,
  Timer,
  X,
} from 'lucide-react'
import type { LucideIcon } from 'lucide-react'
import type { TFunction } from 'i18next'
import { useState } from 'react'
import { useTranslation } from 'react-i18next'
import { Link } from '@tanstack/react-router'
import { toast } from 'sonner'

import {
  AlertDialog,
  AlertDialogAction,
  AlertDialogCancel,
  AlertDialogContent,
  AlertDialogDescription,
  AlertDialogFooter,
  AlertDialogHeader,
  AlertDialogTitle,
  AlertDialogTrigger,
} from '@/components/ui/alert-dialog'
import { Badge } from '@/components/ui/badge'
import { Button, buttonVariants } from '@/components/ui/button'
import { Skeleton } from '@/components/ui/skeleton'
import { Tabs, TabsContent, TabsList, TabsTrigger } from '@/components/ui/tabs'
import { cn } from '@/lib/utils'

import { useCancelAllOrders, useCancelOrder } from '../api/mutations'
import type { OrderStatus, TradingOrder, TradingPair, UserTrade } from '../api/types'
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
 * stop-limit waiting for its trigger → the "Pending" copy. Each status gets a
 * lucide glyph + a semantic tint (direction colors stay reserved for buy/sell).
 */
const STATUS_META = {
  new: { key: 'trading.orders.status.new', icon: CircleDot, variant: 'info' },
  partiallyFilled: {
    key: 'trading.orders.status.partially_filled',
    icon: CircleDashed,
    variant: 'warning',
  },
  filled: { key: 'trading.orders.status.filled', icon: CircleCheck, variant: 'success' },
  canceled: { key: 'trading.orders.status.canceled', icon: CircleSlash, variant: 'secondary' },
  rejected: { key: 'trading.orders.status.rejected', icon: CircleX, variant: 'destructive' },
  expired: { key: 'trading.orders.status.expired', icon: Clock, variant: 'secondary' },
  pendingTrigger: { key: 'trading.orders.status.pending', icon: Timer, variant: 'warning' },
} as const satisfies Record<
  OrderStatus,
  {
    key: string
    icon: LucideIcon
    variant: 'info' | 'warning' | 'success' | 'secondary' | 'destructive'
  }
>

function StatusChip({ status }: { status: OrderStatus }) {
  const { t } = useTranslation()
  const meta = STATUS_META[status]
  const Icon = meta.icon
  return (
    <Badge variant={meta.variant} className="gap-1 px-1.5 text-[10px]">
      <Icon aria-hidden className="size-2.5" />
      {t(meta.key)}
    </Badge>
  )
}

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
              <AlertDialog>
                <AlertDialogTrigger asChild>
                  <Button
                    size="sm"
                    variant="outline"
                    className="h-6 border-destructive/30 px-2 text-[11px] text-destructive hover:bg-destructive/10 hover:text-destructive"
                    disabled={cancelAll.isPending}
                  >
                    {t('trading.orders.cancelAll')}
                  </Button>
                </AlertDialogTrigger>
                <AlertDialogContent>
                  <AlertDialogHeader>
                    <AlertDialogTitle>{t('trading.orders.cancelAllTitle')}</AlertDialogTitle>
                    <AlertDialogDescription>
                      {t('trading.orders.cancelAllBody', { pair: pair.symbol })}
                    </AlertDialogDescription>
                  </AlertDialogHeader>
                  <AlertDialogFooter>
                    <AlertDialogCancel>{t('trading.orders.keepOrders')}</AlertDialogCancel>
                    <AlertDialogAction onClick={onCancelAll}>
                      {t('trading.orders.confirmCancelAll')}
                    </AlertDialogAction>
                  </AlertDialogFooter>
                </AlertDialogContent>
              </AlertDialog>
            )}
          </>
        )}
      </div>

      {expanded && (
        <Tabs value={tab} onValueChange={setTab} className="flex min-h-0 flex-1 flex-col">
          <TabsContent value="open" className="min-h-0 flex-1 overflow-auto">
            {!isAuthenticated ? (
              <EmptyState
                icon={LockKeyhole}
                text={t('trading.orders.loginRequired')}
                action={
                  <Link
                    to="/login"
                    className={cn(
                      buttonVariants({ variant: 'outline', size: 'sm' }),
                      'h-7 text-xs',
                    )}
                  >
                    {t('nav.login')}
                  </Link>
                }
              />
            ) : openOrders.length === 0 ? (
              <EmptyState icon={Inbox} text={t('trading.orders.emptyOpen')} />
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
              <EmptyState
                icon={LockKeyhole}
                text={t('trading.orders.loginRequired')}
                action={
                  <Link
                    to="/login"
                    className={cn(
                      buttonVariants({ variant: 'outline', size: 'sm' }),
                      'h-7 text-xs',
                    )}
                  >
                    {t('nav.login')}
                  </Link>
                }
              />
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
              <EmptyState
                icon={LockKeyhole}
                text={t('trading.orders.loginRequired')}
                action={
                  <Link
                    to="/login"
                    className={cn(
                      buttonVariants({ variant: 'outline', size: 'sm' }),
                      'h-7 text-xs',
                    )}
                  >
                    {t('nav.login')}
                  </Link>
                }
              />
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

/** Designed empty state: glyph disc + copy + optional action (e.g. login CTA). */
function EmptyState({
  icon: Icon,
  text,
  action,
}: {
  icon: LucideIcon
  text: string
  action?: React.ReactNode
}) {
  return (
    <div className="flex flex-col items-center gap-2 px-4 py-8 text-center">
      <span
        aria-hidden
        className="flex size-9 items-center justify-center rounded-full bg-accent text-muted-foreground"
      >
        <Icon className="size-4" />
      </span>
      <p className="max-w-xs text-xs leading-relaxed text-muted-foreground">{text}</p>
      {action}
    </div>
  )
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
            <tr
              key={order.orderId}
              className="border-b transition-colors last:border-0 hover:bg-accent/40"
            >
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
                <StatusChip status={order.status} />
              </td>
              <td className={TD}>
                {isCancellable(order.status) && (
                  <Button
                    size="sm"
                    variant="ghost"
                    className="h-6 px-1.5 text-muted-foreground hover:bg-destructive/10 hover:text-destructive"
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

function orderLabel(type: TradingOrder['type'], t: TFunction) {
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
      <EmptyState icon={FileText} text={t('trading.orders.emptyHistory')} />
    )
  if (data.items.length === 0)
    return <EmptyState icon={FileText} text={t('trading.orders.emptyHistory')} />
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
      <EmptyState icon={ReceiptText} text={t('trading.orders.emptyTrades')} />
    )
  if (data.items.length === 0)
    return <EmptyState icon={ReceiptText} text={t('trading.orders.emptyTrades')} />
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
    <tr className="border-b transition-colors last:border-0 hover:bg-accent/40">
      <td className={cn(TD, 'text-muted-foreground tabular-nums')}>
        {fmt.dateTime(trade.timestamp)}
      </td>
      <td className={cn(TD, 'font-medium uppercase')}>{trade.pair}</td>
      <td className={cn(TD, trade.side === 'buy' ? 'text-up' : 'text-down')}>
        {t(`trading.side.${trade.side}`)}
      </td>
      <td className={TD}>
        <Badge variant="secondary" className="text-[10px]">
          {t(trade.role === 'maker' ? 'trading.orders.roleMaker' : 'trading.orders.roleTaker')}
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
