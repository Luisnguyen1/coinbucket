import { queryOptions } from '@tanstack/react-query'

import { ApiError, api, unwrap } from '@/lib/api/client'
import type {
  AdminUserDetail,
  AdminUserSummary,
  AuditChainVerification,
  AuditEntry,
  TierLimit,
  TierLimitItem,
  KycReview,
  PagedResult,
  ProblemDetails,
} from '@/lib/api/types'

/**
 * Escape hatch for `/api/admin/kyc/*` paths that are missing from the generated
 * OpenAPI schema (`src/lib/api/schema.d.ts`). Regenerate with `npm run gen:api`
 * (API must be running), then replace `rawApi` calls with the typed `api` client.
 */
type RawApiResult = { data?: unknown; error?: unknown; response: Response }
const rawApi = api as unknown as {
  GET: (
    path: string,
    init?: { params?: { query?: Record<string, unknown>; path?: Record<string, string> } },
  ) => Promise<RawApiResult>
  POST: (
    path: string,
    init?: { params?: { path?: Record<string, string> }; body?: Record<string, unknown> },
  ) => Promise<RawApiResult>
}

/** Filter shape of GET /api/audit and /api/audit/export (dates are `yyyy-MM-dd` inputs). */
export type AuditFilters = {
  actorUserId?: string
  subjectType?: string
  subjectId?: string
  action?: string
  from?: string
  to?: string
}

export type KycQueueStatus = 'open' | 'approved' | 'rejected'
export type ReviewQueueStatus = 'InReview' | 'Pending' | 'ResubmissionRequested'

export type AuditSearchParams = AuditFilters & { page: number; pageSize: number }

export type KycQueueParams = { status?: KycQueueStatus; page: number; pageSize: number }
export type ReviewQueueParams = {
  status?: ReviewQueueStatus
  assignedToMe?: boolean
  page: number
  pageSize: number
}

export type AdminUsersSearchParams = { search?: string; page: number; pageSize: number }

/** Query key factory â€” every admin query key starts with ['admin']. */
export const adminKeys = {
  all: ['admin'] as const,
  audit: {
    root: () => [...adminKeys.all, 'audit'] as const,
    search: (params: AuditSearchParams) => [...adminKeys.audit.root(), 'search', params] as const,
    verify: () => [...adminKeys.audit.root(), 'verify'] as const,
  },
  kyc: {
    root: () => [...adminKeys.all, 'kyc'] as const,
    reviews: () => [...adminKeys.kyc.root(), 'reviews'] as const,
    reviewList: (params: KycQueueParams) => [...adminKeys.kyc.reviews(), params] as const,
    reviewQueue: (params: ReviewQueueParams) =>
      [...adminKeys.kyc.reviews(), 'queue', params] as const,
    reviewDetail: (id: string) => [...adminKeys.kyc.reviews(), 'detail', id] as const,
    /** Counters share the reviews namespace so decisions invalidate them too. */
    reviewCount: (status: KycQueueStatus) => [...adminKeys.kyc.reviews(), 'count', status] as const,
    limits: () => [...adminKeys.kyc.root(), 'limits'] as const,
    userKyc: (userId: string) => [...adminKeys.kyc.root(), 'user', userId] as const,
  },
  users: {
    root: () => [...adminKeys.all, 'users'] as const,
    search: (params: AdminUsersSearchParams) =>
      [...adminKeys.users.root(), 'search', params] as const,
    detail: (userId: string) => [...adminKeys.users.root(), 'detail', userId] as const,
  },
}

/** `yyyy-MM-dd` â†’ API instant. `from` starts at midnight UTC, `to` ends at the close of the day. */
function toInstant(date: string | undefined, edge: 'start' | 'end'): string | undefined {
  if (!date) return undefined
  return edge === 'start' ? `${date}T00:00:00.000Z` : `${date}T23:59:59.999Z`
}

function auditQuery(filters: AuditFilters) {
  return {
    actorUserId: filters.actorUserId?.trim() || undefined,
    subjectType: filters.subjectType?.trim() || undefined,
    subjectId: filters.subjectId?.trim() || undefined,
    action: filters.action?.trim() || undefined,
    from: toInstant(filters.from, 'start'),
    to: toInstant(filters.to, 'end'),
  }
}

export const adminQueries = {
  auditSearch: (params: AuditSearchParams) =>
    queryOptions({
      queryKey: adminKeys.audit.search(params),
      queryFn: () =>
        unwrap(
          api.GET('/api/audit', {
            params: { query: { ...auditQuery(params), ...paging(params) } },
          }),
        ),
    }),
  auditVerify: () =>
    queryOptions({
      queryKey: adminKeys.audit.verify(),
      queryFn: () => unwrap(api.GET('/api/audit/verify')),
      staleTime: 60_000,
    }),
  kycReviews: (params: KycQueueParams) =>
    queryOptions({
      queryKey: adminKeys.kyc.reviewList(params),
      queryFn: () =>
        unwrap(
          api.GET('/api/kyc/admin/reviews', {
            params: { query: { status: params.status, ...paging(params) } },
          }),
        ),
    }),
  /** Total count for one status, fetched with a 1-item page (only `totalCount` is read). */
  kycReviewCount: (status: KycQueueStatus) =>
    queryOptions({
      queryKey: adminKeys.kyc.reviewCount(status),
      queryFn: () =>
        unwrap(
          api.GET('/api/kyc/admin/reviews', {
            params: { query: { status, page: 1, pageSize: 1 } },
          }),
        ),
      select: (result: PagedResult<KycReview>) => result.totalCount,
    }),
  kycLimits: () =>
    queryOptions({
      queryKey: adminKeys.kyc.limits(),
      queryFn: () => unwrap(api.GET('/api/admin/kyc/limits')),
    }),
  reviewQueue: (params: ReviewQueueParams) =>
    queryOptions({
      queryKey: adminKeys.kyc.reviewQueue(params),
      queryFn: () =>
        unwrap(
          rawApi.GET('/api/admin/kyc/reviews', {
            params: {
              query: {
                status: params.status,
                assignedToMe: params.assignedToMe,
                ...paging(params),
              },
            },
          }),
        ) as Promise<PagedResult<ReviewQueueItem>>,
    }),
  reviewDetail: (verificationId: string) =>
    queryOptions({
      queryKey: adminKeys.kyc.reviewDetail(verificationId),
      queryFn: () =>
        unwrap(
          rawApi.GET('/api/admin/kyc/reviews/{verificationId}', {
            params: { path: { verificationId } },
          }),
        ) as Promise<ReviewDetail>,
    }),
  userKyc: (userId: string) =>
    queryOptions({
      queryKey: adminKeys.kyc.userKyc(userId),
      queryFn: () =>
        unwrap(
          rawApi.GET('/api/admin/kyc/users/{userId}', { params: { path: { userId } } }),
        ) as Promise<UserKycSummary>,
    }),
  usersSearch: (params: AdminUsersSearchParams) =>
    queryOptions({
      queryKey: adminKeys.users.search(params),
      queryFn: () =>
        unwrap(
          api.GET('/api/auth/admin/users', {
            params: {
              query: { search: params.search?.trim() || undefined, ...paging(params) },
            },
          }),
        ),
    }),
  userDetail: (userId: string) =>
    queryOptions({
      queryKey: adminKeys.users.detail(userId),
      queryFn: () =>
        unwrap(api.GET('/api/auth/admin/users/{id}', { params: { path: { id: userId } } })),
    }),
}

function paging(params: { page: number; pageSize: number }) {
  return { page: params.page, pageSize: params.pageSize }
}

/** True when an error is the API's 403 (role requirement) â€” drives the no-permission state. */
export function isForbidden(error: unknown): error is ApiError {
  return error instanceof ApiError && error.status === 403
}

/** Stable dotted error code from RFC 7807 problem details, when the API includes one. */
export function errorCode(error: unknown): string | undefined {
  if (!(error instanceof ApiError)) return undefined
  return error.problem?.code
}

export const adminApi = {
  /** Downloads the CSV export for the current filters through the authenticated client. */
  async exportAuditCsv(filters: AuditFilters): Promise<void> {
    const { data, response } = await api.GET('/api/audit/export', {
      params: { query: auditQuery(filters) },
      parseAs: 'text',
    })
    if (!response.ok) {
      // openapi-fetch parses problem+json error bodies even with parseAs: 'text'.
      const problem =
        typeof data === 'object' && data !== null ? (data as unknown as ProblemDetails) : undefined
      throw new ApiError(response.status, problem)
    }
    downloadCsv(data ?? '', `coinbucket-audit-${new Date().toISOString().slice(0, 10)}.csv`)
  },
  decideKycReview: (input: { reviewId: string; decision: 'approve' | 'reject'; reason?: string }) =>
    unwrap(
      api.POST('/api/kyc/admin/reviews/{reviewId}/decision', {
        params: { path: { reviewId: input.reviewId } },
        body: { decision: input.decision, reason: input.reason?.trim() || null },
      }),
    ),
  claimReview: (verificationId: string) =>
    unwrap(
      rawApi.POST('/api/admin/kyc/reviews/{verificationId}/claim', {
        params: { path: { verificationId } },
      }),
    ),
  addReviewNote: (input: { verificationId: string; note: string }) =>
    unwrap(
      rawApi.POST('/api/admin/kyc/reviews/{verificationId}/notes', {
        params: { path: { verificationId: input.verificationId } },
        body: { note: input.note },
      }),
    ),
  approveReview: (input: { verificationId: string; reason: string; note?: string }) =>
    unwrap(
      rawApi.POST('/api/admin/kyc/reviews/{verificationId}/approve', {
        params: { path: { verificationId: input.verificationId } },
        body: { reason: input.reason, note: input.note || null },
      }),
    ),
  rejectReview: (input: {
    verificationId: string
    reason: string
    allowResubmission: boolean
    note?: string
  }) =>
    unwrap(
      rawApi.POST('/api/admin/kyc/reviews/{verificationId}/reject', {
        params: { path: { verificationId: input.verificationId } },
        body: {
          reason: input.reason,
          allowResubmission: input.allowResubmission,
          note: input.note || null,
        },
      }),
    ),
  updateTierLimits: (limits: TierLimitItem[], reason: string) =>
    unwrap(api.PUT('/api/admin/kyc/limits', { body: { limits, reason } })),
  freezeUser: (input: { userId: string; reason: string }) =>
    unwrap(
      api.POST('/api/auth/admin/users/{id}/freeze', {
        params: { path: { id: input.userId } },
        body: { reason: input.reason },
      }),
    ),
  unfreezeUser: (input: { userId: string; reason: string }) =>
    unwrap(
      api.POST('/api/auth/admin/users/{id}/unfreeze', {
        params: { path: { id: input.userId } },
        body: { reason: input.reason },
      }),
    ),
  forceLogoutUser: (input: { userId: string; reason?: string }) =>
    unwrap(
      api.POST('/api/auth/admin/users/{id}/force-logout', {
        params: { path: { id: input.userId } },
        body: { reason: input.reason?.trim() || null },
      }),
    ),
}

function downloadCsv(csv: string, filename: string) {
  // BOM keeps Excel happy with UTF-8 Vietnamese text.
  const blob = new Blob([`\uFEFF${csv}`], { type: 'text/csv;charset=utf-8' })
  const url = URL.createObjectURL(blob)
  const anchor = document.createElement('a')
  anchor.href = url
  anchor.download = filename
  anchor.click()
  URL.revokeObjectURL(url)
}

export type ReviewQueueItem = {
  verificationId: string
  userId: string
  targetTier: string
  status: string
  submittedAt: string | null
  waitingMinutes: number
  assignedReviewerId: string | null
  rejectLabels: string[]
}

export type ReviewNote = { id: string; authorId: string; note: string; createdAt: string }
export type ProviderReview = {
  reviewStatus: string
  reviewAnswer: string | null
  rejectLabels: string[]
  clientComment: string | null
  documentValidUntil: string | null
}
export type ReviewDetail = {
  verificationId: string
  userId: string
  targetTier: string
  status: string
  submittedAt: string | null
  assignedReviewerId: string | null
  rejectLabels: string[]
  providerComment: string | null
  applicantTier: string
  emailVerified: boolean
  tierExpiresAt: string | null
  notes: ReviewNote[]
  providerReview: ProviderReview | null
  providerDashboardUrl: string | null
}
export type UserKycSummary = {
  userId: string
  tier: string
  emailVerified: boolean
  tierExpiresAt: string | null
  verifications: Array<{
    id: string
    targetTier: string
    status: string
    rejectLabels: string[]
    providerComment: string | null
    submittedAt: string | null
    decidedAt: string | null
    expiresAt: string | null
    provider: string
  }>
}

export type {
  AdminUserDetail,
  AdminUserSummary,
  AuditChainVerification,
  AuditEntry,
  TierLimit,
  TierLimitItem,
  KycReview,
}
