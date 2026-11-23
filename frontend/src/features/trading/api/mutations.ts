import { useMutation, useQueryClient, type QueryClient } from '@tanstack/react-query'

import type { PlaceOrderRequest, PlaceOrderResponse, TradingOrder } from './types'
import { tradingApi } from './trading-api'
import { tradingKeys } from './trading-api'

/**
 * Places/cancels orders with idempotent submission. The idempotency key is minted
 * per user gesture (a fresh UUID per submission — NOT per mutation instance), so a
 * retry of the same intent can never double-place and a deliberate second click
 * gets a new key.
 */
export function usePlaceOrder() {
  const queryClient = useQueryClient()

  return useMutation({
    mutationFn: ({
      request,
      idempotencyKey,
    }: {
      request: PlaceOrderRequest
      idempotencyKey: string
    }) => tradingApi.placeOrder(request, idempotencyKey),
    onSuccess: (result, { request }) => {
      if (result.reason) return // rejected by the engine — no optimistic row
      appendOptimisticOpenOrder(queryClient, fromPlaced(request, result))
    },
  })
}

export function useCancelOrder() {
  const queryClient = useQueryClient()

  return useMutation({
    mutationFn: (order: TradingOrder) => tradingApi.cancelOrder(order.orderId),
    // Optimistic removal; a hub OrderUpdated (or refetch) restores truth on failure.
    onMutate: (order) => {
      for (const pair of [undefined, order.pair]) {
        queryClient.setQueryData<TradingOrder[]>(tradingKeys.orders.open(pair), (current) =>
          current?.filter((o) => o.orderId !== order.orderId),
        )
      }
    },
    onSettled: () => void queryClient.invalidateQueries({ queryKey: tradingKeys.orders.all() }),
  })
}

export function useCancelAllOrders() {
  const queryClient = useQueryClient()

  return useMutation({
    mutationFn: (filter: { pair?: string; side?: 'buy' | 'sell' }) =>
      tradingApi.cancelAll(filter.pair, filter.side),
    onSettled: () => void queryClient.invalidateQueries({ queryKey: tradingKeys.orders.all() }),
  })
}

/** Amends the quantity of a resting order (contract: PATCH /api/trading/orders/{id}). */
export function useAmendOrder() {
  const queryClient = useQueryClient()

  return useMutation({
    mutationFn: ({ orderId, quantity }: { orderId: string; quantity: string }) =>
      tradingApi.amendOrder(orderId, quantity),
    onSettled: () => void queryClient.invalidateQueries({ queryKey: tradingKeys.orders.all() }),
  })
}

/** Fresh idempotency key per submission — call at submit time, not at render time. */
export function newIdempotencyKey(): string {
  return crypto.randomUUID()
}

function fromPlaced(request: PlaceOrderRequest, result: PlaceOrderResponse): TradingOrder {
  return {
    orderId: result.orderId,
    clientOrderId: result.clientOrderId,
    pair: result.pair,
    side: request.side,
    type: request.type,
    // The server defaults a market order's tif to gtc (PlaceOrderHandler); mirror it.
    timeInForce: request.timeInForce ?? 'gtc',
    price: request.price ?? '',
    stopPrice: request.stopPrice,
    quantity: request.quantity,
    filledQuantity: '0',
    avgFillPrice: null,
    status: wireStatus(result.status),
    reason: null,
    createdAt: new Date().toISOString(),
    updatedAt: new Date().toISOString(),
  }
}

/** The 202 body's status is a bare string; narrow it to the wire vocabulary. */
function wireStatus(status: string): TradingOrder['status'] {
  const known: TradingOrder['status'][] = [
    'new',
    'partiallyFilled',
    'filled',
    'canceled',
    'rejected',
    'expired',
    'pendingTrigger',
  ]
  return known.includes(status as TradingOrder['status'])
    ? (status as TradingOrder['status'])
    : 'new'
}

function appendOptimisticOpenOrder(queryClient: QueryClient, order: TradingOrder) {
  // Insert into both the all-pairs and per-pair open-orders caches when present.
  for (const pair of [undefined, order.pair]) {
    const key = tradingKeys.orders.open(pair)
    if (queryClient.getQueryState(key) == null) continue
    queryClient.setQueryData<TradingOrder[]>(key, (current) =>
      current ? [order, ...current.filter((o) => o.orderId !== order.orderId)] : [order],
    )
  }
}
