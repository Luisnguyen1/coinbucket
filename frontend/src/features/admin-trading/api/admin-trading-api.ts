import { queryOptions } from '@tanstack/react-query'

import { api, unwrap } from '@/lib/api/client'
import type {
  AdminPair,
  CreatePairInput,
  FeeTier,
  UpdateFeeTierInput,
  UpdatePairInput,
} from '@/lib/api/types'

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
  pairs: () => [...adminTradingKeys.all, 'pairs'] as const,
  fees: () => [...adminTradingKeys.all, 'fees'] as const,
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
  /** ADX-001: danh sách cặp kèm bộ lọc và trạng thái để admin sửa. */
  pairs: () =>
    queryOptions({
      queryKey: adminTradingKeys.pairs(),
      queryFn: () => unwrap(api.GET('/api/trading/admin/pairs')),
    }),
  /** ADX-001: bảng phí maker/taker theo bậc VIP. */
  fees: () =>
    queryOptions({
      queryKey: adminTradingKeys.fees(),
      queryFn: () => unwrap(api.GET('/api/trading/admin/fees')),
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

  /** ADX-001: tạo cặp mới. Engine được đăng ký trước; nếu lỗi thì cặp vào trạng thái halted. */
  createPair: (input: CreatePairInput): Promise<AdminPair> =>
    unwrap(api.POST('/api/trading/admin/pairs', { body: input })),

  /** ADX-001: sửa bộ lọc hoặc tạm dừng/cho giao dịch lại; API tự ghi audit. */
  updatePair: (symbol: string, input: UpdatePairInput): Promise<AdminPair> =>
    unwrap(
      api.PUT('/api/trading/admin/pairs/{symbol}', {
        params: { path: { symbol } },
        body: input,
      }),
    ),

  /** ADX-001: cập nhật phí maker/taker của các bậc đã có; ngưỡng volume là cố định. */
  updateFeeSchedule: (tiers: UpdateFeeTierInput[]): Promise<FeeTier[]> =>
    unwrap(api.PUT('/api/trading/admin/fees', { body: { tiers } })),
}
