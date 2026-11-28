import { queryOptions } from '@tanstack/react-query'

import { api, unwrap } from '@/lib/api/client'

/** Trạng thái lọc của trang quyết toán; khớp với query `status` của API. */
export type SettlementStatus = 'failed' | 'pending' | 'settled' | 'all'

export type SettlementJobsParams = {
  status: SettlementStatus
  page: number
  pageSize: number
}

/** Query key factory — mọi key đều nằm dưới ['admin', 'trading']. */
export const adminTradingKeys = {
  all: ['admin', 'trading'] as const,
  overview: () => [...adminTradingKeys.all, 'ops', 'overview'] as const,
  settlements: () => [...adminTradingKeys.all, 'settlements'] as const,
  settlementList: (params: SettlementJobsParams) =>
    [...adminTradingKeys.settlements(), params] as const,
}

export const adminTradingQueries = {
  /** ADX-002: dashboard tự làm mới mỗi 5 giây để thấy engine/backlog thay đổi. */
  opsOverview: () =>
    queryOptions({
      queryKey: adminTradingKeys.overview(),
      queryFn: () => unwrap(api.GET('/api/admin/trading/ops/overview')),
      refetchInterval: 5_000,
    }),
  settlementJobs: (params: SettlementJobsParams) =>
    queryOptions({
      queryKey: adminTradingKeys.settlementList(params),
      queryFn: () =>
        unwrap(
          api.GET('/api/admin/trading/settlements', {
            params: {
              query: { status: params.status, page: params.page, pageSize: params.pageSize },
            },
          }),
        ),
    }),
}

export const adminTradingApi = {
  /** Thử lại một job quyết toán lỗi; API yêu cầu lý do >= 10 ký tự và ghi audit. */
  retrySettlement: async (input: { tradeId: string; reason: string }): Promise<void> => {
    await unwrap(
      api.POST('/api/admin/trading/settlements/{tradeId}/retry', {
        params: { path: { tradeId: input.tradeId } },
        body: { reason: input.reason },
      }),
    )
  },
}
