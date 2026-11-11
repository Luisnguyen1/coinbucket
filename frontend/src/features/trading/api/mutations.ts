import { useMutation, useQueryClient, type QueryClient } from '@tanstack/react-query'

import type { PlaceOrderRequest, TradingOrder } from './types'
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

function fromPlaced(
  request: PlaceOrderRequest,
  result: { orderId: string; clientOrderId: string; pair: string; status: TradingOrder['status'] },
): TradingOrder {
  return {
    orderId: result.orderId,
    clientOrderId: result.clientOrderId,
    pair: result.pair,
    side: request.side,
    type: request.type,
    timeInForce: request.timeInForce,
    price: request.price ?? '',
    stopPrice: request.stopPrice,
    quantity: request.quantity,
    filledQuantity: '0',
    status: result.status,
    createdAt: new Date().toISOString(),
  }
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
